using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Ambiência do mapa: fundo contínuo em loop (2D, estéreo: vento nos pinheiros / tempestade de neve) com fade de
    /// entrada e, de tempos em tempos, um som distante 3D ao redor do jogador (corvos / lobos) — pode vir de qualquer
    /// lado, inclusive das costas. Emissores próprios: os sons longos não disputam as vozes do SoundManager com os tiros.
    /// Os arquivos vêm de Tools/Audio/freesound_sfx.py (build_ambience / slots AmbCrow e AmbWolf).
    /// </summary>
    public class AmbientAudio : MonoBehaviour
    {
        [SerializeField] AudioClip bed;
        [SerializeField, Range(0f, 1f)] float bedVolume = 0.4f;
        [SerializeField] float fadeIn = 3f;

        [Header("Sons distantes")]
        [SerializeField] bool playDistant = true;
        [SerializeField] SoundId distantSound = SoundId.AmbCrow;
        [Tooltip("Intervalo entre sons distantes (s).")]
        [SerializeField] Vector2 distantInterval = new Vector2(14f, 32f);
        [Tooltip("Distância do jogador (m).")]
        [SerializeField] Vector2 distantRange = new Vector2(24f, 42f);

        AudioSource bedSource, distantSource;
        float startedAt, nextDistant;

        void Awake()
        {
            bedSource = gameObject.AddComponent<AudioSource>();
            bedSource.clip = bed;
            bedSource.loop = true;
            bedSource.playOnAwake = false;
            bedSource.spatialBlend = 0f;
            bedSource.volume = 0f;
            bedSource.priority = 16;                 // nunca roubado por tiros
            bedSource.bypassReverbZones = true;

            var go = new GameObject("DistantAmbience");
            go.transform.SetParent(transform, false);
            distantSource = go.AddComponent<AudioSource>();
            distantSource.playOnAwake = false;
            distantSource.spatialBlend = 1f;
            distantSource.rolloffMode = AudioRolloffMode.Logarithmic;
            distantSource.minDistance = 20f;         // a 24–42 m soa a ~50–80% (longe, mas audível)
            distantSource.maxDistance = 140f;
            distantSource.dopplerLevel = 0f;
            distantSource.spread = 40f;
            distantSource.priority = 64;
        }

        void Start()
        {
            startedAt = Time.unscaledTime;
            if (bed != null) bedSource.Play();
            nextDistant = Time.time + Random.Range(5f, distantInterval.x);
        }

        void Update()
        {
            float k = fadeIn > 0f ? Mathf.Clamp01((Time.unscaledTime - startedAt) / fadeIn) : 1f;
            bedSource.volume = bedVolume * k * k;

            if (!playDistant || Time.time < nextDistant) return;
            nextDistant = Time.time + Random.Range(distantInterval.x, distantInterval.y);
            Transform listener = Camera.main != null ? Camera.main.transform : transform;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            distantSource.transform.position = listener.position + dir * Random.Range(distantRange.x, distantRange.y) + Vector3.up * Random.Range(3f, 9f);
            SoundManager.PlayOn(distantSound, distantSource);
        }
    }
}
