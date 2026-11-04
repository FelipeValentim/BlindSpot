using UnityEngine;

namespace Blindspot
{
    /// <summary>Estrutura simples (estação médica...): quando a vida zera, solta poeira e some.</summary>
    [RequireComponent(typeof(Health))]
    public class DestroyOnDeath : MonoBehaviour
    {
        Health health;

        void Awake() => health = GetComponent<Health>();
        void OnEnable() => health.Died += OnDied;
        void OnDisable() => health.Died -= OnDied;

        void OnDied()
        {
            VFXManager.Play(VfxId.ImpactDust, transform.position + Vector3.up * 0.5f, Quaternion.identity, 1.6f);
            SoundManager.PlayAt(SoundId.BarricadePlace, transform.position);
            Destroy(gameObject);
        }
    }
}
