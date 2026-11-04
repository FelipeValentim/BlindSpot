using System;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Projétil sem Rigidbody: avança por raycast a cada frame (não atravessa alvos em alta velocidade)
    /// e volta para o pool ao colidir ou expirar. Em superfícies não-danificáveis gera poeira/faíscas;
    /// em corpos com física (ragdoll) aplica impulso no ponto de impacto.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        [SerializeField] TrailRenderer trail;
        [Tooltip("Raio do teste à queima-roupa: acerta alvos que já estão sobrepostos ao cano no disparo.")]
        [SerializeField] float pointBlankRadius = 0.25f;
        [Tooltip("Multiplicador do impulso aplicado a corpos físicos (ragdolls, destroços).")]
        [SerializeField] float physicsPush = 2.5f;

        static readonly Collider[] PointBlankBuffer = new Collider[8];

        Vector3 velocity;
        float damage, knockback, expireAt;
        LayerMask hitMask;
        Action<Projectile> release;
        bool flying;

        public void Launch(Vector3 position, Vector3 direction, float speed, float damage, float lifetime,
                           LayerMask hitMask, float knockback, Action<Projectile> release)
        {
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            velocity = direction * speed;
            this.damage = damage;
            this.knockback = knockback;
            this.hitMask = hitMask;
            this.release = release;
            expireAt = Time.time + lifetime;
            flying = true;

            gameObject.SetActive(true);
            if (trail != null) trail.Clear();

            // Raycasts não detectam colliders que contêm a origem: trata o caso à queima-roupa.
            int count = Physics.OverlapSphereNonAlloc(position, pointBlankRadius, PointBlankBuffer, hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IDamageable target = PointBlankBuffer[i].GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive) continue;
                HitContext.Precise = true;
                target.TakeDamage(damage, position, direction * knockback);
                HitContext.Precise = false;
                Despawn();
                return;
            }
        }

        void Update()
        {
            if (!flying) return;

            Vector3 position = transform.position;
            Vector3 step = velocity * Time.deltaTime;
            float distance = step.magnitude;

            if (distance > 0f && Physics.Raycast(position, step / distance, out RaycastHit hit, distance, hitMask, QueryTriggerInteraction.Ignore))
            {
                OnHit(hit);
                Despawn();
                return;
            }

            transform.position = position + step;
            if (Time.time >= expireAt) Despawn();
        }

        void OnHit(RaycastHit hit)
        {
            Vector3 dir = velocity.normalized;
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();

            if (target != null && target.IsAlive)
            {
                HitContext.Precise = true;                                // tiro mirado: conta zona de acerto e marcador
                target.TakeDamage(damage, hit.point, dir * knockback);   // o alvo decide o VFX (sangue, lascas...)
                HitContext.Precise = false;
            }
            else if (target == null)
            {
                VFXManager.Play(VfxId.ImpactDust, hit.point, Quaternion.LookRotation(hit.normal));
                SoundManager.PlayAt(SoundId.Impact, hit.point);
            }

            Rigidbody body = hit.rigidbody;
            if (body != null && !body.isKinematic)
            {
                body.AddForceAtPosition(dir * knockback * physicsPush, hit.point, ForceMode.Impulse);
                if (target != null && !target.IsAlive) VFXManager.Blood(hit.point, dir);   // tiro em corpo caído
            }
        }

        void Despawn()
        {
            if (!flying) return;
            flying = false;
            if (release != null) release(this);
            else gameObject.SetActive(false);
        }
    }
}
