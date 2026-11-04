using UnityEngine;

namespace Blindspot
{
    /// <summary>Flash de luz curto (muzzle flash, explosão). Disparado pelo VFXManager via Trigger().</summary>
    [RequireComponent(typeof(Light))]
    public class VfxLightFlash : MonoBehaviour
    {
        [SerializeField] float peakIntensity = 6f;
        [SerializeField] float duration = 0.06f;
        [SerializeField] AnimationCurve falloff = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);

        Light lightSource;
        float startTime = -999f;

        void Awake()
        {
            lightSource = GetComponent<Light>();
            lightSource.intensity = 0f;
            lightSource.enabled = false;
        }

        public void Trigger()
        {
            startTime = Time.time;
            lightSource.enabled = true;
        }

        void Update()
        {
            if (!lightSource.enabled) return;
            float t = (Time.time - startTime) / Mathf.Max(0.001f, duration);
            if (t >= 1f) { lightSource.intensity = 0f; lightSource.enabled = false; return; }
            lightSource.intensity = peakIntensity * falloff.Evaluate(t);
        }
    }
}
