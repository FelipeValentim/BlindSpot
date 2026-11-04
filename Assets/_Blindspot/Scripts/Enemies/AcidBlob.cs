using UnityEngine;

namespace Blindspot
{
    /// <summary>Bola de ácido do Cuspidor: voo balístico; ao tocar algo fere o player próximo e deixa uma poça corrosiva.</summary>
    public class AcidBlob : MonoBehaviour
    {
        public const float GravityScale = 0.8f;

        [SerializeField] float damage = 12f;
        [SerializeField] float splashRadius = 1.3f;
        [SerializeField] float lifetime = 4f;
        [SerializeField] LayerMask hitMask;
        [SerializeField] AcidPuddle puddlePrefab;

        Vector3 velocity;
        float dieAt;
        Object owner;

        public void Launch(Vector3 v, Object source)
        {
            velocity = v;
            owner = source;
            dieAt = Time.time + lifetime;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 from = transform.position;
            velocity += Physics.gravity * GravityScale * dt;
            Vector3 to = from + velocity * dt;
            if (Physics.Linecast(from, to, out RaycastHit hit, hitMask, QueryTriggerInteraction.Ignore))
            {
                Splash(hit.point, hit.normal);
                return;
            }
            transform.position = to;
            if (Time.time >= dieAt) Destroy(gameObject);
        }

        void Splash(Vector3 point, Vector3 normal)
        {
            var player = FindAnyObjectByType<PlayerHealth>();
            if (player != null)
            {
                Vector3 p = player.transform.position + Vector3.up * 0.9f;
                if ((p - point).sqrMagnitude <= splashRadius * splashRadius || (player.transform.position - point).sqrMagnitude <= splashRadius * splashRadius)
                    player.GetComponent<Health>().TakeDamage(damage, point, velocity.normalized * 2f);
            }
            SoundManager.PlayAt(SoundId.ZombieHit, point);
            VFXManager.Blood(point, normal);
            if (puddlePrefab != null && Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, hitMask, QueryTriggerInteraction.Ignore))
                Instantiate(puddlePrefab, ground.point + Vector3.up * 0.02f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            Destroy(gameObject);
        }
    }
}
