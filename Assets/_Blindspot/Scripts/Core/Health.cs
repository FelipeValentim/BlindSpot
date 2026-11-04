using System;
using UnityEngine;

namespace Blindspot
{
    /// <summary>Qualquer coisa que pode levar dano (player, zumbi, barricada, barril).</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        /// <param name="point">Ponto exato do impacto (ex.: hit.point do raycast).</param>
        /// <param name="direction">Direção do impacto já multiplicada pela força (knockback / ragdoll).</param>
        void TakeDamage(float amount, Vector3 point, Vector3 direction);
    }

    /// <summary>
    /// Contexto do dano em andamento. O Projectile do jogador marca <see cref="Precise"/> durante o TakeDamage:
    /// só tiros mirados contam zona de acerto (cabeça/perna) e acendem o marcador da mira — explosão, torreta e
    /// armadilha não.
    /// </summary>
    public static class HitContext
    {
        public static bool Precise;
    }

    /// <summary>
    /// Vida genérica e reutilizável (reseta ao ser reativada — compatível com pooling).
    /// Guarda o último impacto para que ragdoll e VFX usem o ponto/força exatos do tiro que matou.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] float maxHealth = 100f;
        [Tooltip("Tempo de invulnerabilidade após receber dano (i-frames).")]
        [SerializeField, Min(0f)] float invulnerabilityTime = 0f;

        float invulnerableUntil;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public Vector3 LastHitPoint { get; private set; }
        public Vector3 LastHitDirection { get; private set; }

        public event Action<float, float> Changed;              // atual, máximo
        public event Action<float, Vector3, Vector3> Damaged;   // valor, ponto, direção*força
        public event Action Died;
        /// <summary>Ajusta o dano antes de aplicar (zonas de acerto do zumbi): (valor, ponto) → valor final.</summary>
        public Func<float, Vector3, float> DamageModifier;

        void OnEnable() => ResetHealth();

        public void ResetHealth()
        {
            Current = maxHealth;
            invulnerableUntil = 0f;
            Changed?.Invoke(Current, maxHealth);
        }

        public void SetMax(float value, bool refill = true)
        {
            maxHealth = Mathf.Max(1f, value);
            if (refill) ResetHealth();
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke(Current, maxHealth);
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!IsAlive || amount <= 0f || Time.time < invulnerableUntil) return;
            if (DamageModifier != null) amount = DamageModifier(amount, point);

            LastHitPoint = point;
            LastHitDirection = direction;
            Current = Mathf.Max(0f, Current - amount);
            invulnerableUntil = Time.time + invulnerabilityTime;
            Changed?.Invoke(Current, maxHealth);
            Damaged?.Invoke(amount, point, direction);
            if (Current <= 0f) Died?.Invoke();
        }
    }
}
