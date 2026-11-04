using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Explosão com dano por distância, empurrão (ragdolls/rigidbodies), VFX, som e shake.
    /// Compartilhada por barril, mina terrestre, zumbi Inchado, isca sonora e torreta pesada.
    /// </summary>
    public static class Explosions
    {
        static readonly Collider[] Buffer = new Collider[96];
        static readonly HashSet<IDamageable> HitSet = new HashSet<IDamageable>();

        /// <param name="playerDamageMultiplier">Fração do dano que chega ao player (0 = não fere o player).</param>
        /// <param name="ignore">Quem detonou (não leva o próprio dano).</param>
        public static void Detonate(Vector3 center, float radius, float damage, float playerDamageMultiplier, float force,
                                    LayerMask mask, Object ignore = null, float vfxScale = 1f, bool sound = true)
        {
            VFXManager.Play(VfxId.Explosion, center, Quaternion.identity, vfxScale);
            VFXManager.Decal(center - Vector3.up * 0.4f, 1.6f * vfxScale);
            if (sound) SoundManager.PlayAt(SoundId.Explosion, center);
            GameEvents.RaiseExplosion(center, radius, Mathf.Clamp01(0.5f + vfxScale * 0.5f));

            HitSet.Clear();
            IDamageable self = ignore is Component c0 ? c0.GetComponentInParent<IDamageable>() : null;
            if (self != null) HitSet.Add(self);

            int count = Physics.OverlapSphereNonAlloc(center, radius, Buffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = Buffer[i];
                // ClosestPoint só aceita primitivas/MeshCollider convexo (terreno e ruínas são malhas côncavas).
                bool supportsClosest = !(col is MeshCollider mc) || mc.convex;
                Vector3 closest = supportsClosest ? col.ClosestPoint(center) : col.bounds.ClosestPoint(center);
                float falloff = 1f - Mathf.Clamp01(Vector3.Distance(center, closest) / radius);

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && HitSet.Add(target))
                {
                    bool isPlayer = col.GetComponentInParent<PlayerHealth>() != null;
                    float dmg = damage * (0.35f + 0.65f * falloff) * (isPlayer ? playerDamageMultiplier : 1f);
                    Vector3 push = ((closest - center).normalized + Vector3.up * 0.6f) * (force * (0.4f + falloff));
                    if (dmg > 0f) target.TakeDamage(dmg, closest, push);
                }

                Rigidbody body = col.attachedRigidbody;
                if (body != null && !body.isKinematic)
                    body.AddExplosionForce(force * 1.5f, center, radius, 1.2f, ForceMode.Impulse);
            }
        }
    }
}
