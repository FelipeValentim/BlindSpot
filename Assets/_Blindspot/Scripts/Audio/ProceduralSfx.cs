using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Sintetiza SFX provisórios em runtime (ruído filtrado + osciladores), para o protótipo
    /// ter áudio sem nenhum arquivo. Substitua por clips reais no SoundManager quando tiver.
    /// </summary>
    public static class ProceduralSfx
    {
        const int Rate = 44100;
        static readonly System.Random Rng = new System.Random(1337);

        public static AudioClip Create(SoundId id)
        {
            switch (id)
            {
                case SoundId.ShootPistol:    return Gun("sfx_pistol", 0.22f, 24f, 0.35f, 150f);
                case SoundId.ShootSMG:       return Gun("sfx_smg", 0.12f, 38f, 0.50f, 180f);
                case SoundId.ShootShotgun:   return Gun("sfx_shotgun", 0.50f, 10f, 0.16f, 85f);
                case SoundId.ShootRifle:     return Gun("sfx_rifle", 0.3f, 18f, 0.4f, 120f);
                case SoundId.ShootLMG:       return Gun("sfx_lmg", 0.34f, 15f, 0.45f, 95f);     // provisório se faltar o .wav
                case SoundId.Reload:         return Reload();
                case SoundId.MagOut:
                case SoundId.ShellInsert:    return Click("sfx_mag_out", 0.06f);
                case SoundId.MagIn:
                case SoundId.BoltRack:
                case SoundId.PumpAction:     return Thump("sfx_mag_in", 0.12f, 0.6f, 180f, 40f);
                case SoundId.Footstep:       return Thump("sfx_step", 0.09f, 0.10f, 95f, 45f);
                case SoundId.ZombieGrowl:    return Growl("sfx_growl", 0.9f, 72f, false);
                case SoundId.ZombieHit:      return Thump("sfx_zhit", 0.12f, 0.35f, 130f, 30f);
                case SoundId.ZombieDeath:    return Growl("sfx_zdeath", 0.7f, 95f, true);
                case SoundId.PlayerHurt:     return Sweep("sfx_hurt", 0.25f, 260f, 110f);
                case SoundId.Explosion:      return Explosion();
                case SoundId.WaveStart:      return Notes("sfx_wave", new[] { 220f, 330f }, 0.28f, true);
                case SoundId.WeaponUnlock:   return Notes("sfx_unlock", new[] { 523f, 659f, 784f, 1047f }, 0.09f, false);
                case SoundId.EmptyClick:     return Click("sfx_empty", 0.04f);
                case SoundId.BarricadePlace: return Thump("sfx_barricade", 0.25f, 0.25f, 70f, 14f);
                case SoundId.Impact:         return Ricochet();
                default:                     return Click("sfx_default", 0.05f);
            }
        }

        static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);
        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Estampido: ruído com low-pass + "thump" grave com queda de frequência + crack inicial.
        static AudioClip Gun(string name, float length, float decay, float lowpass, float thumpHz)
        {
            var d = Buffer(length);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * decay);
                lp += lowpass * (Noise() - lp);
                phase += 2f * Mathf.PI * thumpHz * (1f - 0.6f * t / length) / Rate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * decay * 0.6f);
                float crack = t < 0.006f ? Noise() : 0f;
                d[i] = Mathf.Clamp((lp * 1.4f + thump * 0.8f + crack * 0.6f) * env, -1f, 1f);
            }
            return Make(name, d);
        }

        static AudioClip Thump(string name, float length, float noiseAmount, float hz, float decay)
        {
            var d = Buffer(length);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                lp += 0.2f * (Noise() - lp);
                phase += 2f * Mathf.PI * hz * (1f - 0.4f * t / length) / Rate;
                d[i] = (Mathf.Sin(phase) + lp * noiseAmount * 3f) * Mathf.Exp(-t * decay) * 0.8f;
            }
            return Make(name, d);
        }

        // Rosnado: dente-de-serra grave com vibrato + ruído, envelope de ataque/soltura.
        static AudioClip Growl(string name, float length, float baseHz, bool descending)
        {
            var d = Buffer(length);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float k = t / length;
                float hz = baseHz * (descending ? Mathf.Lerp(1.2f, 0.55f, k) : 1f + 0.15f * Mathf.Sin(t * 7f)) + Noise() * 6f;
                phase += hz / Rate;
                float saw = 2f * (phase - Mathf.Floor(phase + 0.5f));
                lp += 0.08f * (saw + Noise() * 0.6f - lp);
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((length - t) / 0.25f);
                float tremolo = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 11f);
                d[i] = Mathf.Clamp(lp * 2.2f * env * tremolo, -1f, 1f);
            }
            return Make(name, d);
        }

        static AudioClip Sweep(string name, float length, float fromHz, float toHz)
        {
            var d = Buffer(length);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                phase += Mathf.Lerp(fromHz, toHz, t / length) / Rate;
                float square = (phase - Mathf.Floor(phase)) < 0.5f ? 1f : -1f;
                d[i] = square * 0.35f * Mathf.Exp(-t * 6f);
            }
            return Make(name, d);
        }

        static AudioClip Explosion()
        {
            var d = Buffer(1.1f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                brown = Mathf.Clamp(brown + Noise() * 0.06f, -1f, 1f) * 0.995f;
                d[i] = Mathf.Clamp(brown * 3f * Mathf.Exp(-t * 3.5f), -1f, 1f);
            }
            return Make("sfx_explosion", d);
        }

        static AudioClip Notes(string name, float[] freqs, float noteLength, bool square)
        {
            var d = Buffer(noteLength * freqs.Length);
            int perNote = Mathf.CeilToInt(noteLength * Rate);
            for (int i = 0; i < d.Length; i++)
            {
                int n = Mathf.Min(freqs.Length - 1, i / perNote);
                float tn = (float)(i % perNote) / Rate;
                float s = Mathf.Sin(2f * Mathf.PI * freqs[n] * tn);
                if (square) s = Mathf.Sign(s) * 0.6f;
                d[i] = s * 0.35f * Mathf.Exp(-tn * 6f) * Mathf.Clamp01(tn / 0.005f);
            }
            return Make(name, d);
        }

        static AudioClip Click(string name, float length)
        {
            var d = Buffer(length);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Noise() * Mathf.Exp(-t * 180f) * 0.8f;
            }
            return Make(name, d);
        }

        // Impacto de bala em concreto/metal: estalo curto + "ping" agudo.
        static AudioClip Ricochet()
        {
            var d = Buffer(0.09f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                d[i] = Mathf.Clamp(Noise() * Mathf.Exp(-t * 90f) * 0.7f + Mathf.Sin(t * 2f * Mathf.PI * 2600f) * Mathf.Exp(-t * 45f) * 0.25f, -1f, 1f);
            }
            return Make("sfx_impact", d);
        }

        static AudioClip Reload()
        {
            var d = Buffer(0.5f);
            float[] clicks = { 0f, 0.18f, 0.36f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float v = 0f;
                foreach (float c in clicks)
                {
                    float dt = t - c;
                    if (dt >= 0f && dt < 0.05f) v += Noise() * Mathf.Exp(-dt * 120f) + Mathf.Sin(dt * 2f * Mathf.PI * 1800f) * Mathf.Exp(-dt * 200f) * 0.4f;
                }
                d[i] = Mathf.Clamp(v * 0.7f, -1f, 1f);
            }
            return Make("sfx_reload", d);
        }
    }
}
