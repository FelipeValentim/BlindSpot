using UnityEngine;

namespace Blindspot
{
    /// <summary>Luz ambiente da arena: oscilação de lâmpada falhando ou giroflex de alarme.</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public enum Mode { Steady, Flicker, Beacon }

        [SerializeField] Mode mode = Mode.Flicker;
        [SerializeField] float baseIntensity = 6f;
        [Tooltip("Flicker: quedas aleatórias de intensidade.")]
        [SerializeField, Range(0f, 1f)] float flickerAmount = 0.6f;
        [SerializeField] float flickerSpeed = 14f;
        [Tooltip("Beacon: graus por segundo.")]
        [SerializeField] float beaconSpeed = 220f;
        [SerializeField] Renderer emissiveBulb;

        Light lightSource;
        float seed;
        MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        Color baseEmission;

        void Awake()
        {
            lightSource = GetComponent<Light>();
            seed = Random.value * 100f;
            if (emissiveBulb != null)
            {
                mpb = new MaterialPropertyBlock();
                baseEmission = emissiveBulb.sharedMaterial.GetColor(EmissionId);
            }
        }

        void Update()
        {
            switch (mode)
            {
                case Mode.Flicker:
                    float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
                    float k = n < 0.35f ? Mathf.Lerp(1f - flickerAmount, 1f, n / 0.35f) : 1f;
                    lightSource.intensity = baseIntensity * k;
                    if (mpb != null)
                    {
                        mpb.SetColor(EmissionId, baseEmission * k);
                        emissiveBulb.SetPropertyBlock(mpb);
                    }
                    break;
                case Mode.Beacon:
                    transform.Rotate(0f, beaconSpeed * Time.deltaTime, 0f, Space.World);
                    break;
            }
        }
    }
}
