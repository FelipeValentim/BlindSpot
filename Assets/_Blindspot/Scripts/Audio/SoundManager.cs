using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Blindspot
{
    public enum SoundId
    {
        ShootPistol, ShootSMG, ShootShotgun, Reload, Footstep,
        ZombieGrowl, ZombieHit, ZombieDeath, PlayerHurt, Explosion,
        WaveStart, WeaponUnlock, EmptyClick, BarricadePlace, Impact,
        ShootRifle,  // novos ids sempre no fim: o enum é serializado como inteiro
        MagOut, MagIn, BoltRack, ShellInsert, PumpAction,
        HitMarker, Headshot,
        ShellDrop, ShellDropShotgun, AmbCrow, AmbWolf,
        TeslaZap, FlameBurst, MortarLaunch,
        ShootLMG    // metralhadora "Martelo" (Freesound CC0)
    }

    [Serializable]
    public class SoundDefinition
    {
        public SoundId id;
        [Tooltip("Um clip é sorteado a cada execução. Vazio = som procedural provisório.")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Pitch sorteado entre X e Y a cada execução — evita a repetição 'robótica'.")]
        public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
        [Tooltip("0 = 2D, 1 = totalmente 3D (posicional).")]
        [Range(0f, 1f)] public float spatialBlend = 0f;
        public float minDistance = 2f;
        public float maxDistance = 35f;
        [Tooltip("Intervalo mínimo entre execuções deste som (evita empilhar 30 hits no mesmo frame).")]
        public float minInterval = 0.02f;
    }

    /// <summary>
    /// Gerenciador de áudio central (Singleton).
    ///   SoundManager.Play(id)              -> 2D (UI, player)
    ///   SoundManager.PlayAt(id, posição)   -> pool de vozes posicionadas no mundo
    ///   SoundManager.PlayOn(id, source)    -> AudioSource 3D do próprio emissor (rosnado do zumbi)
    /// Toda execução recebe pitch aleatório dentro de pitchRange.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [SerializeField] SoundDefinition[] sounds = Array.Empty<SoundDefinition>();
        [SerializeField, Range(0f, 1f)] float masterVolume = 0.8f;
        [SerializeField, Range(4, 64)] int voiceCount = 24;
        [SerializeField] AudioMixerGroup sfxMixerGroup;
        [Tooltip("Gera sons sintetizados para entradas sem AudioClip (útil no protótipo).")]
        [SerializeField] bool generatePlaceholderClips = true;

        SoundDefinition[] table;
        float[] lastPlayed;
        AudioSource[] voices;
        int nextVoice;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildTable();
            BuildVoices();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

#if UNITY_EDITOR
        /// <summary>Usado pelo BlindspotSceneBuilder para injetar os clips gerados (Tools/Audio/bs_sfx.py).</summary>
        public void EditorSetSounds(SoundDefinition[] definitions) => sounds = definitions;
#endif

        public static void Play(SoundId id)
        {
            if (Instance != null) Instance.PlayVoice(id, Vector3.zero, false);
        }

        public static void PlayAt(SoundId id, Vector3 position)
        {
            if (Instance != null) Instance.PlayVoice(id, position, true);
        }

        public static void PlayOn(SoundId id, AudioSource emitter)
        {
            if (Instance != null && emitter != null) Instance.PlayOnEmitter(id, emitter);
        }

        void BuildTable()
        {
            int count = Enum.GetValues(typeof(SoundId)).Length;
            table = new SoundDefinition[count];
            lastPlayed = new float[count];
            for (int i = 0; i < count; i++) lastPlayed[i] = -999f;

            foreach (SoundDefinition s in sounds)
                if (s != null) table[(int)s.id] = s;

            for (int i = 0; i < count; i++)
            {
                SoundId id = (SoundId)i;
                if (table[i] == null) table[i] = Defaults(id);
                if ((table[i].clips == null || table[i].clips.Length == 0) && generatePlaceholderClips)
                    table[i].clips = new[] { ProceduralSfx.Create(id) };
            }
        }

        void BuildVoices()
        {
            voices = new AudioSource[voiceCount];
            for (int i = 0; i < voiceCount; i++)
            {
                var go = new GameObject("Voice_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                // Ar livre: os clips já são secos — nada de reverb de sala por cima.
                src.bypassReverbZones = true;
                src.reverbZoneMix = 0f;
                src.spread = 25f;                   // 3D levemente aberto: tiro próximo não "fura" um ouvido só
                src.outputAudioMixerGroup = sfxMixerGroup;
                voices[i] = src;
            }
        }

        bool TryPick(SoundId id, out SoundDefinition def, out AudioClip clip)
        {
            def = table[(int)id];
            clip = null;
            if (def.clips == null || def.clips.Length == 0) return false;

            float now = Time.unscaledTime;
            if (now - lastPlayed[(int)id] < def.minInterval) return false;
            lastPlayed[(int)id] = now;

            clip = def.clips[UnityEngine.Random.Range(0, def.clips.Length)];
            return clip != null;
        }

        static float RandomPitch(SoundDefinition d) => UnityEngine.Random.Range(d.pitchRange.x, d.pitchRange.y);

        void PlayVoice(SoundId id, Vector3 position, bool positional)
        {
            if (!TryPick(id, out SoundDefinition def, out AudioClip clip)) return;

            AudioSource src = voices[nextVoice];           // round-robin: rouba a voz mais antiga
            nextVoice = (nextVoice + 1) % voices.Length;

            src.transform.position = positional ? position : transform.position;
            src.spatialBlend = positional ? def.spatialBlend : 0f;
            src.minDistance = def.minDistance;
            src.maxDistance = def.maxDistance;
            src.pitch = RandomPitch(def);
            src.volume = def.volume * masterVolume;
            src.clip = clip;
            src.Play();
        }

        void PlayOnEmitter(SoundId id, AudioSource emitter)
        {
            if (!TryPick(id, out SoundDefinition def, out AudioClip clip)) return;
            emitter.bypassReverbZones = true;
            emitter.reverbZoneMix = 0f;
            emitter.pitch = RandomPitch(def);
            emitter.PlayOneShot(clip, def.volume * masterVolume);
        }

        /// <summary>Valores padrão por som — sobrescreva adicionando a entrada no array 'sounds' do Inspector.</summary>
        public static SoundDefinition Defaults(SoundId id)
        {
            var d = new SoundDefinition { id = id };
            switch (id)
            {
                case SoundId.ShootPistol:   d.volume = 0.55f; d.pitchRange = new Vector2(0.92f, 1.08f); break;
                case SoundId.ShootSMG:      d.volume = 0.40f; d.pitchRange = new Vector2(0.90f, 1.10f); break;
                case SoundId.ShootShotgun:  d.volume = 0.75f; d.pitchRange = new Vector2(0.90f, 1.05f); break;
                case SoundId.ShootRifle:    d.volume = 0.55f; d.pitchRange = new Vector2(0.94f, 1.06f); break;
                case SoundId.ShootLMG:      d.volume = 0.58f; d.pitchRange = new Vector2(0.90f, 1.04f); break;   // um pouco mais grave que o fuzil
                case SoundId.Reload:        d.volume = 0.50f; d.pitchRange = new Vector2(0.95f, 1.08f); break;
                case SoundId.MagOut:        d.volume = 0.45f; d.pitchRange = new Vector2(0.95f, 1.08f); break;
                case SoundId.MagIn:         d.volume = 0.55f; d.pitchRange = new Vector2(0.95f, 1.06f); break;
                case SoundId.BoltRack:      d.volume = 0.55f; d.pitchRange = new Vector2(0.96f, 1.06f); break;
                case SoundId.ShellInsert:   d.volume = 0.45f; d.pitchRange = new Vector2(0.92f, 1.1f); d.minInterval = 0.05f; break;
                case SoundId.PumpAction:    d.volume = 0.65f; d.pitchRange = new Vector2(0.96f, 1.04f); break;
                case SoundId.Footstep:      d.volume = 0.22f; d.pitchRange = new Vector2(0.80f, 1.20f); d.minInterval = 0.1f; break;
                case SoundId.ZombieGrowl:   d.volume = 0.65f; d.pitchRange = new Vector2(0.75f, 1.15f); d.spatialBlend = 1f; d.minDistance = 2f; d.maxDistance = 22f; d.minInterval = 0.05f; break;
                case SoundId.ZombieHit:     d.volume = 0.45f; d.pitchRange = new Vector2(0.85f, 1.15f); d.spatialBlend = 0.9f; d.minInterval = 0.03f; break;
                case SoundId.ZombieDeath:   d.volume = 0.55f; d.pitchRange = new Vector2(0.80f, 1.10f); d.spatialBlend = 0.9f; d.minInterval = 0.04f; break;
                case SoundId.PlayerHurt:    d.volume = 0.70f; d.pitchRange = new Vector2(0.95f, 1.05f); d.minInterval = 0.15f; break;
                case SoundId.Explosion:     d.volume = 0.90f; d.pitchRange = new Vector2(0.90f, 1.10f); d.spatialBlend = 0.7f; d.maxDistance = 60f; break;
                case SoundId.WaveStart:     d.volume = 0.60f; d.pitchRange = Vector2.one; break;
                case SoundId.WeaponUnlock:  d.volume = 0.60f; d.pitchRange = Vector2.one; break;
                case SoundId.EmptyClick:    d.volume = 0.50f; d.pitchRange = new Vector2(0.95f, 1.05f); d.minInterval = 0.1f; break;
                case SoundId.BarricadePlace:d.volume = 0.60f; d.pitchRange = new Vector2(0.90f, 1.10f); d.spatialBlend = 0.5f; d.minInterval = 0.08f; break;
                case SoundId.HitMarker:     d.volume = 0.30f; d.pitchRange = new Vector2(0.96f, 1.04f); d.minInterval = 0.04f; break;
                case SoundId.Headshot:      d.volume = 0.65f; d.pitchRange = new Vector2(0.92f, 1.06f); d.minInterval = 0.05f; break;
                case SoundId.ShellDrop:        d.volume = 0.22f; d.pitchRange = new Vector2(0.88f, 1.15f); d.spatialBlend = 0.85f; d.minDistance = 1.5f; d.maxDistance = 14f; d.minInterval = 0.07f; break;
                case SoundId.ShellDropShotgun: d.volume = 0.32f; d.pitchRange = new Vector2(0.9f, 1.08f); d.spatialBlend = 0.85f; d.minDistance = 1.5f; d.maxDistance = 14f; d.minInterval = 0.1f; break;
                case SoundId.AmbCrow:          d.volume = 0.42f; d.pitchRange = new Vector2(0.92f, 1.06f); d.minInterval = 1f; break;   // emissor próprio (AmbientAudio)
                case SoundId.AmbWolf:          d.volume = 0.5f;  d.pitchRange = new Vector2(0.94f, 1.04f); d.minInterval = 2f; break;
                case SoundId.TeslaZap:         d.volume = 0.45f; d.pitchRange = new Vector2(0.9f, 1.15f); d.spatialBlend = 0.8f; d.maxDistance = 45f; d.minInterval = 0.06f; break;
                case SoundId.FlameBurst:       d.volume = 0.4f;  d.pitchRange = new Vector2(0.9f, 1.1f); d.spatialBlend = 0.8f; d.maxDistance = 35f; d.minInterval = 0.12f; break;
                case SoundId.MortarLaunch:     d.volume = 0.55f; d.pitchRange = new Vector2(0.92f, 1.06f); d.spatialBlend = 0.75f; d.maxDistance = 60f; d.minInterval = 0.08f; break;
                case SoundId.Impact:        d.volume = 0.20f; d.pitchRange = new Vector2(0.85f, 1.2f); d.spatialBlend = 0.8f; d.minInterval = 0.09f; break;   // ricochete gravado: discreto
            }
            return d;
        }
    }
}
