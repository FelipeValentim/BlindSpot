using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Mede o quanto uma mão do personagem ENTRA na malha da arma (vale para qualquer arma e qualquer skin, sem ajuste à mão).
    /// Pega os vértices da malha do personagem cujo osso dominante é a mão ou um dedo, já deformados na pose atual
    /// (BakeMesh), e testa cada um contra cada peça da arma: dentro = raio cruzando a peça um número ímpar de vezes;
    /// profundidade = distância até a superfície mais próxima da peça.
    /// Limitação: as peças juntadas numa malha que se sobrepõem contam como "fora" na interseção (paridade par) — é uma medida
    /// conservadora: o que ela acusa está mesmo dentro.
    /// Usado pelo Weapon Hold Preview e pelo PoseRender. Referência: até ~1 cm é a "pele" (dedos encostando);
    /// acima de ~1,5 cm a mão aparece atravessando a arma -> mover o empty Grip_L/Grip_R para a superfície da peça.
    /// </summary>
    public static class HandPenetration
    {
        public struct Result
        {
            public int inside, total;
            public float maxDepth;
            public string deepestPart;        // peça da arma onde está o ponto mais fundo
            public Vector3 deepestLocal;      // esse ponto no espaço do modelo da arma (para achar a região no Blender)
            public override string ToString() =>
                total == 0 ? "sem malha da mão" :
                $"{inside}/{total} vért. dentro, máx {maxDepth * 100f:0.0} cm" + (inside > 0 ? $" ({deepestPart} {deepestLocal.ToString("F3")})" : "");
        }

        public static Result Measure(Transform hand, Transform weapon)
        {
            var res = new Result();
            if (hand == null || weapon == null) return res;

            // triângulos da arma no mundo, por peça (cada peça é um sólido fechado)
            var parts = new List<Vector3[]>();
            var names = new List<string>();
            foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.gameObject.activeInHierarchy || mf.sharedMesh == null) continue;
                var M = mf.transform.localToWorldMatrix;
                using (var da = Mesh.AcquireReadOnlyMeshData(mf.sharedMesh))      // lê mesmo com "Read/Write" desligado no FBX
                {
                    var d = da[0];
                    var v = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
                    d.GetVertices(v);
                    var w = new List<Vector3>();                                    // todos os materiais juntos: um sólido pode ter vários
                    for (int s = 0; s < d.subMeshCount; s++)
                    {
                        var t = new NativeArray<int>(d.GetSubMesh(s).indexCount, Allocator.Temp);
                        d.GetIndices(t, s);
                        for (int i = 0; i < t.Length; i++) w.Add(M.MultiplyPoint3x4(v[t[i]]));
                        t.Dispose();
                    }
                    parts.Add(w.ToArray());
                    names.Add(mf.name);
                    v.Dispose();
                }
            }

            var handBones = new HashSet<Transform>(hand.GetComponentsInChildren<Transform>(true));
            Transform body = hand;
            while (body.parent != null && body.GetComponent<Animator>() == null) body = body.parent;
            var baked = new Mesh();
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.gameObject.activeInHierarchy || !smr.enabled || smr.sharedMesh == null) continue;
                var bones = smr.bones; var bw = smr.sharedMesh.boneWeights;
                if (bw.Length == 0) continue;
                smr.BakeMesh(baked, false);                                       // sem escala: aplica a matriz completa abaixo
                var bv = baked.vertices; var M = smr.transform.localToWorldMatrix;
                for (int i = 0; i < bv.Length && i < bw.Length; i++)
                {
                    int bi = bw[i].boneIndex0;                                    // osso de maior peso
                    if (bi < 0 || bi >= bones.Length || bones[bi] == null || !handBones.Contains(bones[bi])) continue;
                    res.total++;
                    Vector3 p = M.MultiplyPoint3x4(bv[i]);
                    for (int k = 0; k < parts.Count; k++)
                    {
                        if (!Inside(p, parts[k])) continue;
                        res.inside++;
                        float dep = Depth(p, parts[k]);
                        if (dep > res.maxDepth) { res.maxDepth = dep; res.deepestPart = names[k]; res.deepestLocal = weapon.InverseTransformPoint(p); }
                        break;
                    }
                }
            }
            Object.DestroyImmediate(baked);
            return res;
        }

        static readonly Vector3 RayDir = new Vector3(0.5773f, 0.5801f, 0.5745f).normalized;   // levemente torto: evita raspar arestas

        static bool Inside(Vector3 p, Vector3[] tri)
        {
            int hits = 0;
            for (int i = 0; i < tri.Length; i += 3)
                if (RayHit(p, RayDir, tri[i], tri[i + 1], tri[i + 2])) hits++;
            return (hits & 1) == 1;
        }

        static float Depth(Vector3 p, Vector3[] tri)
        {
            float best = float.MaxValue;
            for (int i = 0; i < tri.Length; i += 3)
                best = Mathf.Min(best, (ClosestOnTri(p, tri[i], tri[i + 1], tri[i + 2]) - p).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        // Möller–Trumbore
        static bool RayHit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-9f) return false;
            float f = 1f / det; Vector3 s = o - a;
            float u = f * Vector3.Dot(s, h); if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = f * Vector3.Dot(d, q); if (v < 0f || u + v > 1f) return false;
            return f * Vector3.Dot(e2, q) > 1e-6f;
        }

        // Ericson, Real-Time Collision Detection 5.1.5
        static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }
    }
}
