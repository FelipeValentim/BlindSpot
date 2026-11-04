using UnityEngine;

namespace Blindspot
{
    /// <summary>Estação médica: cura o player que estiver por perto até esgotar o estoque; depois some.</summary>
    public class MedStation : MonoBehaviour
    {
        [SerializeField] float radius = 3.5f;
        [SerializeField] float healPerSecond = 8f;
        [SerializeField] float totalHeal = 150f;
        [SerializeField] Light pulseLight;
        [SerializeField] Transform supply;

        Health player;
        float left, baseIntensity;
        Vector3 supplyScale;

        void Awake()
        {
            var ph = FindAnyObjectByType<PlayerHealth>();
            if (ph != null) player = ph.GetComponent<Health>();
            if (pulseLight != null) baseIntensity = pulseLight.intensity;
            if (supply != null) supplyScale = supply.localScale;
        }

        void OnEnable() => left = totalHeal;

        void Update()
        {
            if (!GameManager.IsGameplayActive || player == null) return;
            bool healing = player.IsAlive && player.Current < player.Max
                           && (player.transform.position - transform.position).sqrMagnitude <= radius * radius;
            if (pulseLight != null)
                pulseLight.intensity = baseIntensity * (healing ? 1.4f + 0.6f * Mathf.Sin(Time.time * 8f) : 0.6f + 0.2f * Mathf.Sin(Time.time * 2f));
            if (!healing) return;

            float amount = Mathf.Min(left, healPerSecond * Time.deltaTime);
            player.Heal(amount);
            left -= amount;
            if (supply != null) supply.localScale = Vector3.Scale(supplyScale, new Vector3(1f, Mathf.Max(0.05f, left / totalHeal), 1f));
            if (left <= 0f)
            {
                VFXManager.Play(VfxId.ImpactDust, transform.position + Vector3.up * 0.5f, Quaternion.identity, 1.2f);
                Destroy(gameObject);
            }
        }
    }
}
