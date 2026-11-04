using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Zumbi Inchado: não dá golpe — ao chegar perto do alvo para, incha (pavio curto) e explode.
    /// Também explode ao morrer por tiro, ferindo outros zumbis (dá para usar a favor) e estruturas.
    /// </summary>
    public class ZombieExploder : ZombieBehaviour
    {
        [SerializeField] float triggerDistance = 2.1f;
        [SerializeField] float fuseTime = 0.9f;
        [SerializeField] float radius = 4.2f;
        [SerializeField] float damage = 70f;
        [SerializeField, Range(0f, 1f)] float playerDamageMultiplier = 0.55f;
        [SerializeField] float force = 14f;
        [SerializeField] LayerMask explosionMask;
        [Tooltip("Osso/peça que incha durante o pavio (barriga).")]
        [SerializeField] Transform swellBone;

        Renderer[] renderers;
        Vector3 swellBase;
        float fuseAt = -1f;
        bool exploded;

        protected override void Awake()
        {
            base.Awake();
            renderers = GetComponentsInChildren<Renderer>(true);
            if (swellBone != null) swellBase = swellBone.localScale;
        }

        void OnEnable() => Zombie.Health.Died += OnDied;
        void OnDisable() => Zombie.Health.Died -= OnDied;

        public override void OnSpawned()
        {
            fuseAt = -1f;
            exploded = false;
            foreach (Renderer r in renderers) if (r != null) r.enabled = true;
            if (swellBone != null) swellBone.localScale = swellBase;
        }

        public override bool HoldPosition(Transform goal, float distance) => fuseAt > 0f;

        public override bool TryAttack(Transform goal, float distance, float now)
        {
            if (fuseAt < 0f && distance <= triggerDistance)
            {
                fuseAt = now + fuseTime;
                Zombie.PlayAttackAnimation();
                SoundManager.PlayAt(SoundId.ZombieGrowl, transform.position);
            }
            return true;      // nunca dá golpe corpo a corpo
        }

        void Update()
        {
            if (fuseAt < 0f || exploded) return;
            float k = 1f - Mathf.Clamp01((fuseAt - Time.time) / fuseTime);
            if (swellBone != null) swellBone.localScale = swellBase * (1f + 0.55f * k + 0.06f * Mathf.Sin(Time.time * 60f) * k);
            if (Time.time >= fuseAt && Zombie.Health.IsAlive)
                Zombie.Health.TakeDamage(Zombie.Health.Current + 1f, transform.position + Vector3.up, Vector3.up * 6f);
        }

        void OnDied()
        {
            if (exploded) return;
            exploded = true;
            fuseAt = -1f;
            Vector3 center = transform.position + Vector3.up * 1f;
            Explosions.Detonate(center, radius, damage, playerDamageMultiplier, force, explosionMask, Zombie, 1.1f);
            for (int i = 0; i < 4; i++) VFXManager.Blood(center + Random.insideUnitSphere * 0.4f, Random.onUnitSphere, burst: true);
            foreach (Renderer r in renderers) if (r != null) r.enabled = false;      // estourou: não sobra corpo
        }
    }
}
