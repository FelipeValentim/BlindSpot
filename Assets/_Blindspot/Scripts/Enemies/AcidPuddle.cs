using UnityEngine;

namespace Blindspot
{
    /// <summary>Poça de ácido: queima o player que pisar nela por alguns segundos e encolhe até sumir.</summary>
    public class AcidPuddle : MonoBehaviour
    {
        [SerializeField] float radius = 1.4f;
        [SerializeField] float damagePerSecond = 7f;
        [SerializeField] float lifetime = 4.5f;

        Health player;
        Vector3 baseScale;
        float bornAt, tickAcc;

        void Awake()
        {
            var ph = FindAnyObjectByType<PlayerHealth>();
            if (ph != null) player = ph.GetComponent<Health>();
            baseScale = transform.localScale;
        }

        void OnEnable() => bornAt = Time.time;

        void Update()
        {
            float age = Time.time - bornAt;
            float k = Mathf.Clamp01(age / 0.15f) * (1f - Mathf.Clamp01((age - lifetime + 0.8f) / 0.8f));
            transform.localScale = new Vector3(baseScale.x * k, baseScale.y, baseScale.z * k);
            if (age >= lifetime) { Destroy(gameObject); return; }

            if (player == null || !player.IsAlive) return;
            Vector3 d = player.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > radius * radius * k * k) return;
            tickAcc += damagePerSecond * Time.deltaTime;
            if (tickAcc >= 2f)                                   // dano em pequenos pulsos (feedback de dano a cada ~0,3 s)
            {
                player.TakeDamage(tickAcc, player.transform.position, Vector3.zero);
                tickAcc = 0f;
            }
        }
    }
}
