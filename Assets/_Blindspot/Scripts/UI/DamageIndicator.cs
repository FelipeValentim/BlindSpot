using UnityEngine;
using UnityEngine.UI;

namespace Blindspot
{
    /// <summary>
    /// Indicador de direção do dano: arco vermelho em volta da mira apontando para quem bateu — zumbi nas costas
    /// aparece embaixo, à esquerda fica à esquerda. O arco guarda a direção no MUNDO: se o jogador girar enquanto ele
    /// some, continua apontando para a origem. Golpes seguidos do mesmo lado reaproveitam o mesmo arco (sem empilhar).
    /// </summary>
    public class DamageIndicator : MonoBehaviour
    {
        [Tooltip("Images Filled/Radial360 com origem no topo, sentido horário (centralizadas na mira).")]
        [SerializeField] Image[] arcs;
        [SerializeField] float duration = 1.4f;
        [SerializeField, Range(0.05f, 0.3f)] float arcFill = 0.12f;
        [SerializeField] Color color = new Color(0.95f, 0.12f, 0.08f, 0.85f);
        [Tooltip("Golpe a menos de X graus de um arco ainda visível reaproveita esse arco.")]
        [SerializeField] float mergeAngle = 25f;

        Vector3[] dirs;
        float[] born;
        int cursor;

        void Awake()
        {
            dirs = new Vector3[arcs.Length];
            born = new float[arcs.Length];
            for (int i = 0; i < arcs.Length; i++)
            {
                born[i] = -99f;
                arcs[i].fillAmount = arcFill;
                SetAlpha(arcs[i], 0f);
            }
        }

        void OnEnable() => GameEvents.PlayerHitFrom += OnHit;
        void OnDisable() => GameEvents.PlayerHitFrom -= OnHit;

        void OnHit(Vector3 fromDirection)
        {
            fromDirection.y = 0f;
            if (fromDirection.sqrMagnitude < 1e-4f || arcs.Length == 0) return;
            fromDirection.Normalize();
            int slot = -1;
            for (int i = 0; i < arcs.Length; i++)
                if (Time.time - born[i] < duration && Vector3.Angle(dirs[i], fromDirection) < mergeAngle) { slot = i; break; }
            if (slot < 0) { slot = cursor; cursor = (cursor + 1) % arcs.Length; }
            dirs[slot] = fromDirection;
            born[slot] = Time.time;
        }

        void Update()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            for (int i = 0; i < arcs.Length; i++)
            {
                float age = (Time.time - born[i]) / duration;
                if (age >= 1f || age < 0f)
                {
                    if (arcs[i].color.a > 0f) SetAlpha(arcs[i], 0f);
                    continue;
                }
                arcs[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, ArcAngle(fwd, dirs[i], arcFill));
                float a = age < 0.06f ? age / 0.06f : 1f - Mathf.SmoothStep(0f, 1f, (age - 0.3f) / 0.7f);   // acende rápido, segura, some
                SetAlpha(arcs[i], color.a * a);
            }
        }

        /// <summary>
        /// Rotação Z (graus) do arco para centralizá-lo na direção do dano. O preenchimento radial começa no topo e vai
        /// no sentido horário; girar +fill·180° centraliza o arco no topo (= frente da câmera) e depois −ângulo leva para
        /// a direção (positivo = à direita, para o qual a UI gira no sentido horário).
        /// </summary>
        public static float ArcAngle(Vector3 cameraForwardFlat, Vector3 fromDirection, float fill) =>
            fill * 180f - Vector3.SignedAngle(cameraForwardFlat, fromDirection, Vector3.up);

        void SetAlpha(Image img, float a)
        {
            Color c = color; c.a = a;
            img.color = c;
        }
    }
}
