using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Torreta automática: procura o zumbi vivo mais próximo com linha de visada, gira a cabeça e atira sozinha.
    /// Leve (rajada rápida, dano por tiro) ou pesada (lenta, dano em área com mini-explosão). Munição limitada:
    /// ao acabar se desmonta. Zumbis que esbarram nela a atacam (camada Barricade).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class Sentry : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] Transform muzzle;
        [SerializeField] LineRenderer tracer;
        [SerializeField] Light statusLight;

        [Header("Tiro")]
        [SerializeField] float range = 16f;
        [SerializeField] float fireRate = 7f;
        [SerializeField] float damage = 9f;
        [SerializeField] float spreadDegrees = 2.5f;
        [SerializeField] float knockback = 1f;
        [SerializeField] int ammo = 220;
        [SerializeField] float turnSpeed = 300f;
        [SerializeField] SoundId fireSound = SoundId.ShootSMG;
        [SerializeField] float muzzleFlashScale = 0.8f;

        [Header("Área (torreta pesada)")]
        [SerializeField] bool splash;
        [SerializeField] float splashRadius = 2.6f;
        [SerializeField] LayerMask splashMask;

        [Header("Mira")]
        [SerializeField] LayerMask enemyMask;
        [SerializeField] LayerMask sightMask;

        static readonly Collider[] Buffer = new Collider[48];
        Health health;
        ZombieAI targetZombie;
        float nextScan, nextShot, tracerOff;
        int ammoLeft;

        void Awake() => health = GetComponent<Health>();

        void OnEnable()
        {
            ammoLeft = ammo;
            health.Died += OnDied;
            if (tracer != null) tracer.enabled = false;
        }

        void OnDisable() => health.Died -= OnDied;

        void Update()
        {
            if (!GameManager.IsGameplayActive || !health.IsAlive) return;
            float now = Time.time;
            if (tracer != null && tracer.enabled && now >= tracerOff) tracer.enabled = false;

            if (now >= nextScan)
            {
                nextScan = now + 0.2f;
                targetZombie = FindTarget();
            }
            if (statusLight != null) statusLight.color = targetZombie != null ? new Color(1f, 0.25f, 0.15f) : new Color(0.3f, 1f, 0.4f);
            if (targetZombie == null || targetZombie.IsDead || !targetZombie.isActiveAndEnabled) { targetZombie = null; return; }

            Vector3 aimPoint = targetZombie.transform.position + Vector3.up * 1.1f;
            Vector3 flat = Vector3.ProjectOnPlane(aimPoint - head.position, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) return;
            Quaternion want = Quaternion.LookRotation(flat);
            head.rotation = Quaternion.RotateTowards(head.rotation, want, turnSpeed * Time.deltaTime);

            if (Quaternion.Angle(head.rotation, want) < 6f && now >= nextShot) Fire(aimPoint);
        }

        ZombieAI FindTarget()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, range, Buffer, enemyMask, QueryTriggerInteraction.Ignore);
            ZombieAI best = null;
            float bestD = float.MaxValue;
            Vector3 eye = muzzle != null ? muzzle.position : transform.position + Vector3.up;
            for (int i = 0; i < n; i++)
            {
                ZombieAI z = Buffer[i].GetComponentInParent<ZombieAI>();
                if (z == null || z.IsDead) continue;
                Vector3 p = z.transform.position + Vector3.up * 1.1f;
                float d = (p - eye).sqrMagnitude;
                if (d >= bestD) continue;
                if (Physics.Linecast(eye, p, sightMask, QueryTriggerInteraction.Ignore)) continue;   // atrás de parede
                best = z; bestD = d;
            }
            return best;
        }

        void Fire(Vector3 aimPoint)
        {
            nextShot = Time.time + 1f / Mathf.Max(0.05f, fireRate);
            Vector3 origin = muzzle.position;
            Vector3 dir = Quaternion.Euler(Random.Range(-spreadDegrees, spreadDegrees) * 0.5f, Random.Range(-spreadDegrees, spreadDegrees), 0f)
                        * (aimPoint - origin).normalized;
            Vector3 end = origin + dir * range;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, range, enemyMask | sightMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                if (splash) Explosions.Detonate(hit.point, splashRadius, damage, 0f, 6f, splashMask, this, 0.55f, sound: false);
                else
                {
                    IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                    if (target != null && target.IsAlive) target.TakeDamage(damage, hit.point, dir * knockback);
                    else VFXManager.Play(VfxId.ImpactDust, hit.point, Quaternion.LookRotation(hit.normal));
                }
            }
            VFXManager.Play(VfxId.MuzzleFlash, origin, muzzle.rotation, muzzleFlashScale, muzzle);
            SoundManager.PlayAt(fireSound, origin);
            if (tracer != null)
            {
                tracer.enabled = true;
                tracer.SetPosition(0, origin);
                tracer.SetPosition(1, end);
                tracerOff = Time.time + 0.045f;
            }
            if (--ammoLeft <= 0) Disassemble();
        }

        void Disassemble()
        {
            VFXManager.Play(VfxId.ImpactDust, transform.position + Vector3.up * 0.6f, Quaternion.identity, 1.6f);
            SoundManager.PlayAt(SoundId.BarricadePlace, transform.position);
            Destroy(gameObject);
        }

        void OnDied()
        {
            Explosions.Detonate(transform.position + Vector3.up * 0.6f, 2.5f, 20f, 0.2f, 5f, splashMask, this, 0.6f);
            Destroy(gameObject);
        }
    }
}
