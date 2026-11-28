using System;
using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Efeitos das torres com pool (zero instanciação em combate): traçantes (linha reta curta), raios da tesla
    /// (linha quebrada que tremula) e granadas em arco do canhão/morteiro (esfera que voa e chama o impacto).
    /// </summary>
    public class TDEffects : MonoBehaviour
    {
        public static TDEffects Instance { get; private set; }

        [SerializeField] Material tracerMaterial;
        [SerializeField] Material lightningMaterial;
        [SerializeField] Material shellMaterial;
        [SerializeField] int lineCount = 48;
        [SerializeField] int shellCount = 32;

        class Line { public LineRenderer lr; public float until; public bool lightning; public Vector3[] pts; }
        class Shell { public Transform t; public Vector3 from, to; public float start, duration, arc; public Action<Vector3> impact; }

        readonly List<Line> lines = new List<Line>();
        readonly List<Shell> shells = new List<Shell>();
        readonly Stack<Shell> freeShells = new Stack<Shell>();
        int lineCursor;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < lineCount; i++)
            {
                var go = new GameObject("TDLine_" + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                lr.enabled = false;
                lines.Add(new Line { lr = lr, pts = new Vector3[8] });
            }
            Mesh sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            for (int i = 0; i < shellCount; i++)
            {
                var go = new GameObject("TDShell_" + i);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = sphere;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = shellMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                freeShells.Push(new Shell { t = go.transform });
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.05f, float duration = 0.05f)
        {
            if (Instance == null) return;
            Line l = Instance.NextLine();
            l.lightning = false;
            l.lr.sharedMaterial = Instance.tracerMaterial;
            l.lr.positionCount = 2;
            l.lr.SetPosition(0, from); l.lr.SetPosition(1, to);
            l.lr.startWidth = width; l.lr.endWidth = width * 0.5f;
            l.lr.startColor = color; l.lr.endColor = color;
            l.lr.enabled = true;
            l.until = Time.time + duration;
        }

        /// <summary>Raio entre dois pontos: linha quebrada que tremula até sumir.</summary>
        public static void Lightning(Vector3 from, Vector3 to, Color color, float width = 0.08f, float duration = 0.12f)
        {
            if (Instance == null) return;
            Line l = Instance.NextLine();
            l.lightning = true;
            l.lr.sharedMaterial = Instance.lightningMaterial;
            l.pts[0] = from; l.pts[l.pts.Length - 1] = to;
            l.lr.positionCount = l.pts.Length;
            l.lr.startWidth = width; l.lr.endWidth = width * 0.6f;
            l.lr.startColor = color; l.lr.endColor = color;
            Jitter(l);
            l.lr.enabled = true;
            l.until = Time.time + duration;
        }

        /// <summary>Granada em arco: chama 'impact' no ponto de chegada.</summary>
        public static void Lob(Vector3 from, Vector3 to, float speed, float arcHeight, float scale, Action<Vector3> impact)
        {
            if (Instance == null) { impact?.Invoke(to); return; }
            Shell s = Instance.freeShells.Count > 0 ? Instance.freeShells.Pop() : null;
            if (s == null) { impact?.Invoke(to); return; }                   // pool cheio: impacto imediato (não perde dano)
            s.from = from; s.to = to; s.arc = arcHeight; s.impact = impact;
            s.start = Time.time;
            s.duration = Mathf.Max(0.08f, Vector3.Distance(from, to) / Mathf.Max(1f, speed));
            s.t.localScale = Vector3.one * scale;
            s.t.position = from;
            s.t.gameObject.SetActive(true);
            Instance.shells.Add(s);
        }

        Line NextLine()
        {
            Line l = lines[lineCursor];
            lineCursor = (lineCursor + 1) % lines.Count;
            return l;
        }

        static void Jitter(Line l)
        {
            Vector3 a = l.pts[0], b = l.pts[l.pts.Length - 1];
            float len = Vector3.Distance(a, b);
            for (int i = 1; i < l.pts.Length - 1; i++)
            {
                float t = i / (float)(l.pts.Length - 1);
                l.pts[i] = Vector3.Lerp(a, b, t) + UnityEngine.Random.insideUnitSphere * Mathf.Min(0.45f, len * 0.08f);
            }
            l.lr.SetPositions(l.pts);
        }

        void Update()
        {
            float now = Time.time;
            foreach (Line l in lines)
            {
                if (!l.lr.enabled) continue;
                if (now >= l.until) { l.lr.enabled = false; continue; }
                if (l.lightning) Jitter(l);
            }
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                Shell s = shells[i];
                float t = (now - s.start) / s.duration;
                if (t >= 1f)
                {
                    s.t.gameObject.SetActive(false);
                    shells.RemoveAt(i);
                    freeShells.Push(s);
                    Action<Vector3> hit = s.impact;
                    s.impact = null;
                    hit?.Invoke(s.to);
                    continue;
                }
                s.t.position = Vector3.Lerp(s.from, s.to, t) + Vector3.up * (4f * s.arc * t * (1f - t));
            }
        }
    }
}
