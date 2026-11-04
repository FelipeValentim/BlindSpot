using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Isca sonora: rádio que apita e atrai os zumbis num raio (o ZombieAI troca de alvo para a isca mais próxima).
    /// Depois de alguns segundos — ou se for destruída — explode no meio da horda.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Decoy : MonoBehaviour
    {
        static readonly List<Decoy> Active = new List<Decoy>();

        [SerializeField] float attractRadius = 22f;
        [SerializeField] float lifetime = 10f;
        [SerializeField] float explosionRadius = 4.8f;
        [SerializeField] float explosionDamage = 170f;
        [SerializeField] LayerMask explosionMask;
        [SerializeField] Light blinkLight;

        Health health;
        float explodeAt, nextBeep;
        bool exploded;

        /// <summary>Isca ativa mais próxima dentro do raio de atração (ou null).</summary>
        public static Transform FindNearest(Vector3 position)
        {
            Transform best = null;
            float bestD = float.MaxValue;
            foreach (Decoy d in Active)
            {
                float dist = (d.transform.position - position).sqrMagnitude;
                if (dist < d.attractRadius * d.attractRadius && dist < bestD) { best = d.transform; bestD = dist; }
            }
            return best;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        void Awake() => health = GetComponent<Health>();

        void OnEnable()
        {
            Active.Add(this);
            explodeAt = Time.time + lifetime;
            exploded = false;
            health.Died += Explode;
        }

        void OnDisable()
        {
            Active.Remove(this);
            health.Died -= Explode;
        }

        void Update()
        {
            float left = explodeAt - Time.time;
            float period = Mathf.Lerp(0.12f, 0.6f, Mathf.Clamp01(left / lifetime));     // apita mais rápido perto de explodir
            if (Time.time >= nextBeep)
            {
                nextBeep = Time.time + period;
                SoundManager.PlayAt(SoundId.EmptyClick, transform.position);
                if (blinkLight != null) blinkLight.enabled = !blinkLight.enabled;
            }
            if (left <= 0f) Explode();
        }

        void Explode()
        {
            if (exploded) return;
            exploded = true;
            Explosions.Detonate(transform.position + Vector3.up * 0.4f, explosionRadius, explosionDamage, 0.3f, 16f, explosionMask, this, 1.2f);
            Destroy(gameObject);
        }
    }
}
