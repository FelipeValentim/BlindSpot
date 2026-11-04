using UnityEngine;

namespace Blindspot
{
    /// <summary>Câmera do fundo do menu: deriva lenta e respiração (sensação de "ao vivo" sem distrair da UI).</summary>
    public class MenuCameraDrift : MonoBehaviour
    {
        [SerializeField] Vector3 positionAmplitude = new Vector3(0.6f, 0.15f, 0.3f);
        [SerializeField] Vector3 rotationAmplitude = new Vector3(0.6f, 2.5f, 0.3f);
        [SerializeField] float period = 26f;

        Vector3 basePos;
        Quaternion baseRot;

        void Awake()
        {
            basePos = transform.position;
            baseRot = transform.rotation;
        }

        void Update()
        {
            float t = Time.unscaledTime * 2f * Mathf.PI / period;
            Vector3 p = new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.7f + 0.4f), Mathf.Cos(t * 0.6f));
            transform.position = basePos + Vector3.Scale(p, positionAmplitude);
            transform.rotation = baseRot * Quaternion.Euler(Vector3.Scale(new Vector3(Mathf.Sin(t * 1.3f), Mathf.Sin(t), Mathf.Sin(t * 0.7f)), rotationAmplitude));
        }
    }
}
