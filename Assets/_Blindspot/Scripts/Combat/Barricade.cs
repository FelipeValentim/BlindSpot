using System;
using UnityEngine;

namespace Blindspot
{
    /// <summary>Barricada destrutível. Zumbis presos nela a atacam (ver ZombieAI). Usa NavMeshObstacle com carving.</summary>
    [RequireComponent(typeof(Health))]
    public class Barricade : MonoBehaviour
    {
        [SerializeField] Transform visual;

        Health health;
        Vector3 baseScale;
        float punch;

        public event Action<Barricade> Destroyed;

        void Awake()
        {
            health = GetComponent<Health>();
            if (visual != null) baseScale = visual.localScale;
        }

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

        void Update()
        {
            if (visual == null || punch <= 0f) return;
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 5f);
            visual.localScale = baseScale * (1f - punch * 0.06f);
        }

        void OnDamaged(float amount, Vector3 point, Vector3 direction)
        {
            punch = 1f;
            Vector3 normal = direction.sqrMagnitude > 0.0001f ? -direction.normalized : transform.forward;
            VFXManager.Play(VfxId.ImpactDust, point, Quaternion.LookRotation(normal));
            SoundManager.PlayAt(SoundId.BarricadePlace, point);
        }

        void OnDied()
        {
            Vector3 center = transform.position + Vector3.up * 0.8f;
            for (int i = 0; i < 3; i++)
                VFXManager.Play(VfxId.ImpactDust, center + UnityEngine.Random.insideUnitSphere * 0.6f, Quaternion.LookRotation(UnityEngine.Random.onUnitSphere), 1.8f);
            SoundManager.PlayAt(SoundId.Explosion, transform.position);
            GameEvents.RaiseExplosion(center, 3f, 0.4f);
            Destroyed?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
