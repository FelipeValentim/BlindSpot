using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Trilha que os inimigos seguem: pontos densos (~1 m, já na altura do terreno) assados pelo builder. Inimigos
    /// andam por DISTÂNCIA percorrida — "progresso" exato para a prioridade de alvo (primeiro/último da fila), sem NavMesh.
    /// </summary>
    public class TDPath : MonoBehaviour
    {
        [SerializeField] Vector3[] points = System.Array.Empty<Vector3>();
        [Tooltip("Meia largura da trilha (m): torres não podem ser construídas a menos disso + raio da base.")]
        [SerializeField] float halfWidth = 1.7f;

        float[] cumulative;

        public float Length { get; private set; }
        public float HalfWidth => halfWidth;
        public Vector3 Start => points.Length > 0 ? points[0] : transform.position;
        public Vector3 End => points.Length > 0 ? points[points.Length - 1] : transform.position;

#if UNITY_EDITOR
        public void EditorSetPoints(Vector3[] pts, float width) { points = pts; halfWidth = width; Build(); }
#endif

        void Awake() => Build();

        void Build()
        {
            cumulative = new float[points.Length];
            float d = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                d += Vector3.Distance(points[i - 1], points[i]);
                cumulative[i] = d;
            }
            Length = d;
        }

        /// <summary>Posição e direção (plana) a uma distância do início, deslocada para o lado ('lateral' m).</summary>
        public void Sample(float distance, float lateral, out Vector3 position, out Vector3 forward)
        {
            if (cumulative == null || cumulative.Length != points.Length) Build();
            if (points.Length < 2) { position = transform.position; forward = transform.forward; return; }
            distance = Mathf.Clamp(distance, 0f, Length);
            // busca binária do segmento
            int lo = 0, hi = cumulative.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (cumulative[mid] <= distance) lo = mid; else hi = mid;
            }
            float seg = cumulative[hi] - cumulative[lo];
            float t = seg > 1e-5f ? (distance - cumulative[lo]) / seg : 0f;
            Vector3 a = points[lo], b = points[hi];
            position = Vector3.LerpUnclamped(a, b, t);
            forward = b - a; forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            if (lateral != 0f) position += Vector3.Cross(Vector3.up, forward) * lateral;
        }

        /// <summary>Distância horizontal do ponto até a trilha (para validar construção).</summary>
        public float DistanceTo(Vector3 p)
        {
            float best = float.MaxValue;
            Vector2 q = new Vector2(p.x, p.z);
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = new Vector2(points[i].x, points[i].z), b = new Vector2(points[i + 1].x, points[i + 1].z), ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, (q - (a + ab * t)).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < points.Length - 1; i++) Gizmos.DrawLine(points[i] + Vector3.up * 0.3f, points[i + 1] + Vector3.up * 0.3f);
        }
    }
}
