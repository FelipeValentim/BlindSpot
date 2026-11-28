using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// CENÁRIO v2 (28/11/2026, super prompt low poly): vegetação, pedras e madeira caída de Tools/Blender/bs_vegetation.py
    /// (Models/Vegetation/BS_*V2_*[_Snow].fbx, LODs _LOD0.._LOD2 viram LODGroup no import). Substitui os pinheiros/
    /// arbustos/grama/pedras de bs_environment.py na floresta, na neve e no fundo do menu.
    /// Regras: samambaia ao pé das árvores, madeira caída no bosque, pedras em GRUPOS (uma grande + seixos), poucos
    /// afloramentos, flores nas clareiras; neve = capim seco, montes de neve e pedras de gelo. Vento/passagem: FoliageWind.
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        static readonly string[] PinesV2 = { "BS_PineV2_A", "BS_PineV2_B", "BS_PineV2_C", "BS_PineV2_D" };
        static readonly string[] SprucesV2 = { "BS_SpruceV2_A", "BS_SpruceV2_B", "BS_SpruceV2_C" };
        static readonly string[] DeadV2 = { "BS_DeadV2_A", "BS_DeadV2_B", "BS_DeadV2_C" };
        static readonly string[] BushesV2 = { "BS_BushV2_A", "BS_BushV2_B", "BS_BushV2_C" };
        static readonly string[] FernsV2 = { "BS_FernV2_A", "BS_FernV2_B", "BS_FernV2_C" };
        static readonly string[] DriftsV2 = { "BS_SnowDriftV2_A", "BS_SnowDriftV2_B", "BS_SnowDriftV2_C" };
        static readonly string[] IceRocksV2 = { "BS_IceRockV2_A", "BS_IceRockV2_B", "BS_IceRockV2_C" };

        /// <summary>Tipo de LOD/colisão por família (o nome diz a família).</summary>
        enum VegKind { Tree, Bush, Plant, Rock, Wood, Small }

        static VegKind KindOf(string model) =>
            model.Contains("PineV2") || model.Contains("SpruceV2") || model.Contains("DeadV2") ? VegKind.Tree :
            model.Contains("BushV2") ? VegKind.Bush :
            model.Contains("GrassV2") || model.Contains("FernV2") ? VegKind.Plant :
            model.Contains("LogV2") || model.Contains("StumpV2") ? VegKind.Wood :
            model.Contains("BranchV2") ? VegKind.Small : VegKind.Rock;

        static GameObject PlaceVeg(string model, Transform parent, Vector3 xz, float yaw, float scale, float sink = 0.04f)
        {
            var holder = new GameObject(model);
            holder.transform.SetParent(parent, false);
            var inst = InstantiateModel("Vegetation/" + model + envSuffix, holder.transform);
            VegKind kind = KindOf(model);
            switch (kind)
            {
                case VegKind.Tree:                                     // cápsula só no tronco (copa sem colisão)
                    var cap = holder.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 2f, 0f); cap.radius = 0.3f; cap.height = 4f;
                    break;
                case VegKind.Rock:
                case VegKind.Wood:                                     // forma real, só do LOD0 (nada de caixa do modelo)
                    foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
                        if (mf.name.EndsWith("_LOD0") && mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    break;
            }
            // distâncias de LOD por tipo (altura na tela); grama/samambaia somem a ~30 m (milhares de tufos = CPU)
            var lg = inst.GetComponent<LODGroup>();
            if (lg == null)                                            // FBX de um nível só (grama, samambaia, toco): o import não cria
            {                                                          // LODGroup -> sem ele os milhares de tufos nunca somem de longe
                lg = inst.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.1f, inst.GetComponentsInChildren<Renderer>()) });
                lg.RecalculateBounds();
            }
            if (lg != null)
            {
                var lods = lg.GetLODs();
                float[] h = kind == VegKind.Tree ? new[] { 0.3f, 0.1f, 0.012f }
                          : kind == VegKind.Plant ? new[] { 0.035f }
                          : kind == VegKind.Small ? new[] { 0.03f }
                          : new[] { 0.14f, 0.02f };
                if (lods.Length == 1) lods[0].screenRelativeTransitionHeight = h[h.Length - 1];       // LOD único: só o corte de longe
                else for (int i = 0; i < lods.Length; i++)
                        lods[i].screenRelativeTransitionHeight = i < h.Length ? h[i] : h[h.Length - 1] * Mathf.Pow(0.5f, i - h.Length + 1);
                lg.SetLODs(lods);
                lg.fadeMode = LODFadeMode.None;
                lg.animateCrossFading = false;
            }
            foreach (var r in holder.GetComponentsInChildren<MeshRenderer>())
                if (kind == VegKind.Plant || kind == VegKind.Small) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // tufo pequeno: sombra não aparece, custa
            Vector3 pos = GroundPoint(xz) + Vector3.down * sink;
            holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            holder.transform.localScale = Vector3.one * scale;
            foreach (Transform t in holder.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            return holder;
        }

        /// <summary>Espalha o cenário v2 no mapa de ondas (floresta ou neve). `blocked(x, z, margem)` = estrada/ruína/viaduto.</summary>
        static void ScatterVegetationV2(Transform env, System.Random rng, bool snow, Func<float, float, float, bool> blocked)
        {
            float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            string Pick(string[] a) => a[rng.Next(a.Length)];
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(env, false); return g; }

            // ---- árvores: mesma grade de antes; mistura por mapa (neve: mais abetos e mais mortas) ----
            var trees = Group("Trees");
            var treeSpots = new List<Vector3>();
            for (float x = -62f; x <= 62f; x += 4.2f)
                for (float z = -62f; z <= 62f; z += 4.2f)
                {
                    float px = x + Rnd(-1.6f, 1.6f), pz = z + Rnd(-1.6f, 1.6f);
                    float edge = Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz));
                    if (blocked(px, pz, 7f) || new Vector2(px, pz).magnitude < 17f) continue;
                    if ((float)rng.NextDouble() > (edge > 44f ? 0.92f : 0.5f)) continue;
                    double r = rng.NextDouble();
                    string m = snow ? (r < 0.25 ? Pick(DeadV2) : r < 0.7 ? Pick(SprucesV2) : Pick(PinesV2))
                                    : (r < 0.08 ? Pick(DeadV2) : r < 0.38 ? Pick(SprucesV2) : Pick(PinesV2));
                    PlaceVeg(m, trees, new Vector3(px, 0f, pz), Rnd(0f, 360f), Rnd(0.85f, 1.25f), sink: 0.08f);
                    treeSpots.Add(new Vector3(px, 0f, pz));
                }

            // ---- ao pé das árvores: samambaias (floresta) e madeira caída (bosque) ----
            var under = Group("Understory");
            foreach (var t in treeSpots)
            {
                if (!snow && rng.NextDouble() < 0.4)
                    for (int k = 0; k < rng.Next(1, 3); k++)
                    {
                        float a = Rnd(0f, Mathf.PI * 2f), d = Rnd(1.2f, 2.8f);
                        float fx = t.x + Mathf.Cos(a) * d, fz = t.z + Mathf.Sin(a) * d;
                        if (!blocked(fx, fz, 3.5f)) PlaceVeg(Pick(FernsV2), under, new Vector3(fx, 0f, fz), Rnd(0f, 360f), Rnd(0.85f, 1.3f), 0.03f);
                    }
                if (rng.NextDouble() < 0.07)
                {
                    float a = Rnd(0f, Mathf.PI * 2f), d = Rnd(1.8f, 3.2f);
                    float wx = t.x + Mathf.Cos(a) * d, wz = t.z + Mathf.Sin(a) * d;
                    if (blocked(wx, wz, 6f)) continue;
                    double r = rng.NextDouble();
                    string m = r < 0.4 ? "BS_LogV2_A" : r < 0.75 ? "BS_StumpV2_A" : "BS_BranchV2_A";
                    PlaceVeg(m, under, new Vector3(wx, 0f, wz), Rnd(0f, 360f), Rnd(0.85f, 1.2f), m == "BS_LogV2_A" ? 0.1f : 0.04f);
                }
            }

            // ---- arbustos (neve: mais zimbro rasteiro) ----
            var bushes = Group("Bushes");
            for (int i = 0; i < 170; i++)
            {
                float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                if (blocked(x, z, 4.5f) || new Vector2(x, z).magnitude < 7f) continue;
                string m = snow && rng.NextDouble() < 0.45 ? "BS_BushV2_B" : Pick(BushesV2);
                PlaceVeg(m, bushes, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.75f, 1.3f), 0.06f);
            }

            // ---- grama: 4 tipos; flores mais nas clareiras (perto do centro); neve: só tufos secos furando a neve ----
            var grass = Group("Grass");
            for (int i = 0; i < (snow ? 650 : 1900); i++)
            {
                float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                if (blocked(x, z, 3.8f)) continue;
                bool clearing = new Vector2(x, z).magnitude < 26f;
                double r = rng.NextDouble();
                string m = snow ? (r < 0.5 ? "BS_GrassV2_B" : "BS_GrassV2_D")
                                : r < (clearing ? 0.25 : 0.08) ? "BS_GrassV2_C" : r < 0.45 ? "BS_GrassV2_A" : r < 0.75 ? "BS_GrassV2_D" : "BS_GrassV2_B";
                PlaceVeg(m, grass, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.85f, 1.3f), 0.02f);
            }

            // ---- pedras em GRUPOS: uma grande (média/laje/afloramento) + 1-3 seixos em volta ----
            var rocks = Group("Rocks");
            int outcrops = 0;
            for (int i = 0; i < 26; i++)
            {
                float x = Rnd(-58f, 58f), z = Rnd(-58f, 58f);
                if (blocked(x, z, 6f) || new Vector2(x, z).magnitude < 9f) continue;
                double r = rng.NextDouble();
                string main = snow && r < 0.3 ? Pick(IceRocksV2)
                            : r < 0.12 && outcrops < 6 && !blocked(x, z, 9f) ? "BS_RockV2_C" : r < 0.6 ? "BS_RockV2_B" : "BS_RockV2_D";
                if (main == "BS_RockV2_C") outcrops++;
                PlaceVeg(main, rocks, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.8f, 1.3f), 0.06f);
                for (int k = 0; k < rng.Next(1, 4); k++)
                {
                    float a = Rnd(0f, Mathf.PI * 2f), d = Rnd(1.4f, 2.6f);
                    PlaceVeg("BS_RockV2_A", rocks, new Vector3(x + Mathf.Cos(a) * d, 0f, z + Mathf.Sin(a) * d), Rnd(0f, 360f), Rnd(0.7f, 1.3f), 0.04f);
                }
            }

            if (snow)
            {
                var drifts = Group("SnowDrifts");
                for (int i = 0; i < 160; i++)
                {
                    float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                    if (blocked(x, z, 4.5f) || new Vector2(x, z).magnitude < 6f) continue;
                    PlaceVeg(Pick(DriftsV2), drifts, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.75f, 1.4f), 0.06f);
                }
            }
        }

        /// <summary>Fundo do menu (orla da floresta congelada): mesmos modelos v2 com neve.</summary>
        static void MenuVegetationV2(Transform backdrop, System.Random rng)
        {
            float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            string Pick(string[] a) => a[rng.Next(a.Length)];
            for (int i = 0; i < 46; i++)                              // paredão de árvores em arco atrás da cena
            {
                float a = Rnd(-1.25f, 1.25f), r = Rnd(16f, 34f);
                double p = rng.NextDouble();
                string m = p < 0.18 ? Pick(DeadV2) : p < 0.6 ? Pick(SprucesV2) : Pick(PinesV2);
                PlaceVeg(m, backdrop, new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r + 4f), Rnd(0f, 360f), Rnd(0.9f, 1.3f), 0.08f);
            }
            foreach (var (p, s) in new[] { (new Vector3(-5f, 0f, 5f), 1.1f), (new Vector3(2f, 0f, 12f), 1.3f), (new Vector3(9f, 0f, 6f), 0.9f) })
                PlaceVeg(Pick(IceRocksV2), backdrop, p, Rnd(0f, 360f), s, 0.06f);
            for (int i = 0; i < 40; i++)
                PlaceVeg(Pick(DriftsV2), backdrop, new Vector3(Rnd(-14f, 14f), 0f, Rnd(2f, 26f)), Rnd(0f, 360f), Rnd(0.75f, 1.3f), 0.06f);
            for (int i = 0; i < 90; i++)
                PlaceVeg(rng.NextDouble() < 0.5 ? "BS_GrassV2_B" : "BS_GrassV2_D", backdrop, new Vector3(Rnd(-12f, 12f), 0f, Rnd(1f, 20f)), Rnd(0f, 360f), Rnd(0.85f, 1.25f), 0.02f);
        }
    }
}
