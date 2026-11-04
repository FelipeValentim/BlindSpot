using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Barril explosivo (clássico do Boxhead): ao zerar a vida, explode com dano por distância,
    /// arremessa ragdolls, causa reação em cadeia em outros barris e dispara screen shake.
    /// Cuidado: também fere o player (com multiplicador reduzido).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ExplosiveBarrel : MonoBehaviour
    {
        [SerializeField] float radius = 4.5f;
        [SerializeField] float damage = 150f;
        [SerializeField, Range(0f, 1f)] float playerDamageMultiplier = 0.35f;
        [SerializeField] float force = 16f;
        [SerializeField] LayerMask affectMask = ~0;
        [Tooltip("Atraso antes de explodir — cria o efeito dominó em cadeia.")]
        [SerializeField] float fuseDelay = 0.12f;

        Health health;
        bool exploded;

        /// <summary>Avisa o PlacementSystem (barril colocado pelo player) para liberar a vaga.</summary>
        public event System.Action<ExplosiveBarrel> Exploded;

        /// <summary>Detona agora (mina terrestre pisada, isca no fim do tempo).</summary>
        public void Trigger()
        {
            if (!exploded && health.IsAlive) health.TakeDamage(health.Current + 1f, transform.position, Vector3.zero);
        }

        void Awake() => health = GetComponent<Health>();

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void OnDamaged(float amount, Vector3 point, Vector3 direction)
        {
            if (!health.IsAlive) return;
            Vector3 normal = direction.sqrMagnitude > 0.0001f ? -direction.normalized : Vector3.up;
            VFXManager.Play(VfxId.ImpactDust, point, Quaternion.LookRotation(normal));
            SoundManager.PlayAt(SoundId.Impact, point);
        }

        void OnDied()
        {
            if (!exploded) StartCoroutine(Explode());
        }

        IEnumerator Explode()
        {
            exploded = true;
            yield return new WaitForSeconds(fuseDelay);

            Vector3 center = transform.position + Vector3.up * 0.5f;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Explosions.Detonate(center, radius, damage, playerDamageMultiplier, force, affectMask, this, 1f);
            Exploded?.Invoke(this);
            gameObject.SetActive(false);
        }
    }
}
