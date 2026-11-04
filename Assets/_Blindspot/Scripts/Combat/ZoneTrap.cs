using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Armadilha de área (trigger) contra zumbis:
    ///  • Arame farpado — lentidão contínua + dano por segundo; gasta "durabilidade" a cada dano causado.
    ///  • Espinhos — golpe forte + prende (stun) quem pisa; poucos usos.
    ///  • Mina terrestre — explode no primeiro zumbi que pisa.
    /// O player não ativa (só zumbis).
    /// </summary>
    public class ZoneTrap : MonoBehaviour
    {
        public enum Kind { BarbedWire, Spikes, Landmine }

        [SerializeField] Kind kind = Kind.BarbedWire;
        [Header("Arame / espinhos")]
        [SerializeField] float damage = 6f;
        [Tooltip("Arame: intervalo do dano contínuo. Espinhos: tempo até o mesmo zumbi poder ser ferido de novo.")]
        [SerializeField] float tickInterval = 0.5f;
        [SerializeField, Range(0.05f, 1f)] float slowFactor = 0.4f;
        [SerializeField] float stunDuration = 1.6f;
        [Tooltip("Arame: dano total antes de arrebentar. Espinhos: número de ativações.")]
        [SerializeField] float durability = 420f;
        [SerializeField] Transform visual;

        [Header("Mina")]
        [SerializeField] float explosionRadius = 3.6f;
        [SerializeField] float explosionDamage = 190f;
        [SerializeField] LayerMask explosionMask;
        [SerializeField] float armDelay = 0.12f;
        [SerializeField] Light blinkLight;

        readonly Dictionary<ZombieAI, float> nextHit = new Dictionary<ZombieAI, float>();
        float left, detonateAt = -1f;

        void OnEnable() { left = durability; detonateAt = -1f; }

        void Update()
        {
            if (blinkLight != null) blinkLight.enabled = Mathf.Repeat(Time.time, 1f) < (detonateAt > 0f ? 0.5f : 0.12f);
            if (detonateAt > 0f && Time.time >= detonateAt)
            {
                detonateAt = -1f;
                Explosions.Detonate(transform.position + Vector3.up * 0.3f, explosionRadius, explosionDamage, 0.35f, 15f, explosionMask, this, 1.1f);
                Destroy(gameObject);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            ZombieAI z = other.GetComponentInParent<ZombieAI>();
            if (z == null || z.IsDead) return;
            if (kind == Kind.Landmine) { if (detonateAt < 0f) { detonateAt = Time.time + armDelay; SoundManager.PlayAt(SoundId.EmptyClick, transform.position); } return; }
            Hit(z, other.ClosestPoint(transform.position));
        }

        void OnTriggerStay(Collider other)
        {
            if (kind != Kind.BarbedWire) return;
            ZombieAI z = other.GetComponentInParent<ZombieAI>();
            if (z == null || z.IsDead) return;
            z.ApplySlow(slowFactor, 0.35f);
            Hit(z, other.ClosestPoint(transform.position));
        }

        void Hit(ZombieAI z, Vector3 point)
        {
            float now = Time.time;
            if (nextHit.TryGetValue(z, out float t) && now < t) return;
            nextHit[z] = now + tickInterval;

            z.Health.TakeDamage(damage, point, Vector3.zero);
            if (kind == Kind.Spikes)
            {
                z.Stun(stunDuration);
                SoundManager.PlayAt(SoundId.ZombieHit, point);
                if (visual != null) visual.localPosition = Vector3.up * 0.04f;   // espinhos "saltam"
                left -= 1f;
            }
            else left -= damage;

            if (left <= 0f)
            {
                VFXManager.Play(VfxId.ImpactDust, transform.position + Vector3.up * 0.3f, Quaternion.identity, 1.4f);
                Destroy(gameObject);
            }
        }

        void LateUpdate()
        {
            if (visual != null && kind == Kind.Spikes) visual.localPosition = Vector3.Lerp(visual.localPosition, Vector3.zero, Time.deltaTime * 4f);
        }
    }
}
