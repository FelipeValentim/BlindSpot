using UnityEngine;

namespace Blindspot
{
    /// <summary>Ponte entre o Health do player e o barramento de eventos do jogo.</summary>
    [RequireComponent(typeof(Health))]
    public class PlayerHealth : MonoBehaviour
    {
        Health health;

        void Awake() => health = GetComponent<Health>();

        void OnEnable()
        {
            health.Changed += OnChanged;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Changed -= OnChanged;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void Start() => OnChanged(health.Current, health.Max);

        void OnChanged(float current, float max) =>
            GameEvents.RaiseHealthChanged(Mathf.CeilToInt(current), Mathf.CeilToInt(max));

        void OnDamaged(float amount, Vector3 point, Vector3 direction)
        {
            SoundManager.Play(SoundId.PlayerHurt);
            GameEvents.RaisePlayerDamaged();   // zera o killstreak no GameManager
            // "direction" é o empurrão (da origem para o player): o indicador aponta para o lado oposto. Poça de ácido = zero.
            Vector3 from = -direction; from.y = 0f;
            if (from.sqrMagnitude > 1e-4f) GameEvents.RaisePlayerHitFrom(from.normalized);
        }

        void OnDied() => GameEvents.RaisePlayerDied();
    }
}
