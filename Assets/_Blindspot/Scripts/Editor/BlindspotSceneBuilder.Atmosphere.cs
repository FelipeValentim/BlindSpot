using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Efeitos de luz e atmosfera (28/11/2026, adaptados do Technical Driver):
    /// 1) sombra de nuvem: cookie tileável no sol (VFX/Textures/T_CloudShadow.png), rolado pelo componente Atmosphere;
    /// 2) folhagem translúcida contra o sol: materiais de folhagem no shader GERADO "Blindspot/Foliage"
    ///    (Tools/gen_foliage_shader.py + Shaders/BSTranslucency.hlsl), keyword _BS_TRANSLUCENT;
    /// 3) névoa por altura + brilho do sol + raios de sol: FullScreenPassRendererFeature "Atmosphere" no PC_Renderer
    ///    (Shaders/Atmosphere.shader), ANTES do pós (antes dos transparentes travou a GPU com D3D12 no Technical Driver);
    /// 5) partículas de ambiente na floresta (AmbientFX + AmbientParticles): poeira no contraluz, paina e agulhas caindo;
    /// 6) ajuste de cor: nos perfis de pós de cada mapa (Create*PostFx).
    /// (4, lens flare, ficou de fora de propósito: sol de frente atrapalharia a mira.)
    /// Parâmetros em jogo: componente Atmosphere (objeto "Atmosphere" da cena), preset por mapa em AtmosPreset().
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        const string FoliageShader = "Blindspot/Foliage";
        const string AtmosShader = "Blindspot/Atmosphere";

        /// <summary>Materiais de folhagem (translúcidos contra o sol). Casca, madeira e pedra continuam no URP Lit.</summary>
        static readonly HashSet<string> FoliageMats = new HashSet<string>
        {
            "BS_Pine", "BS_Pine2", "BS_Bush", "BS_GrassA", "BS_GrassB", "BS_Vine", "BS_Vine2", "BS_Moss",
            "BS_PineFrost", "BS_PineFrost2", "BS_BushFrost", "BS_GrassDry", "BS_GrassDry2", "BS_VineDead",
            "BS_PineTip", "BS_Fern",
        };

        /// <summary>
        /// Também no shader Foliage, mas SEM translucidez: o vento/passagem (BSWind.hlsl) move tudo que faz parte das
        /// árvores e plantas do cenário v2 (tronco, madeira, neve por cima das copas, flor, frutinha). Quem não tem os pesos
        /// na UV0 (pedra, terreno, barril, modelos antigos) recebe UV zero e fica parado.
        /// </summary>
        static readonly HashSet<string> WindOnlyMats = new HashSet<string>
        {
            "BS_Bark", "BS_DeadWood", "BS_Snow", "BS_Snow2", "BS_Flower", "BS_BarrelRed",
        };

        enum AtmosKind { Forest, Snow, Quarry, Menu }

        /// <summary>Shader do material da paleta: vegetação no Foliage (se o shader gerado existir), o resto no URP Lit.</summary>
        static string PaletteShader(string name) =>
            (FoliageMats.Contains(name) || WindOnlyMats.Contains(name)) && Shader.Find(FoliageShader) != null
                ? FoliageShader : "Universal Render Pipeline/Lit";

        static void SetupFoliageKeywords()
        {
            foreach (string n in FoliageMats)
            {
                var m = Mat(n);
                if (m == null || m.shader == null || m.shader.name != FoliageShader) continue;
                m.EnableKeyword("_BS_TRANSLUCENT");
                EditorUtility.SetDirty(m);
            }
        }

        static void SetupAtmosphere(Light sun, AtmosKind kind, Camera cam)
        {
            if (sun == null) return;
            AtmosphereFeature();
            CloudCookie(sun);
            var atm = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            atm.sun = sun;
            atm.cloudCookie = sun.cookie;
            AtmosPreset(atm, kind);
            if (kind == AtmosKind.Forest) BuildAmbientFx(cam, atm.windDirection);
            // vento e passagem da vegetação (cenário v2): mesma direção das nuvens; a neve venta mais (nevasca)
            var fw = new GameObject("FoliageWind").AddComponent<FoliageWind>();
            fw.direction = atm.windDirection;
            fw.strength = kind == AtmosKind.Forest ? 0.55f : kind == AtmosKind.Quarry ? 0.4f : 0.9f;
            fw.speed = kind == AtmosKind.Forest ? 0.9f : kind == AtmosKind.Quarry ? 0.8f : 1.2f;
            fw.gustAmount = kind == AtmosKind.Forest ? 0.55f : 0.8f;
        }

        /// <summary>Valores por mapa (conferidos com a sonda AtmosphereProbe: antes/depois nas mesmas câmeras).</summary>
        static void AtmosPreset(Atmosphere a, AtmosKind kind)
        {
            switch (kind)
            {
                case AtmosKind.Forest:      // fim de tarde dourado em contraluz: a folhagem acende, bruma quente
                    a.cloudSize = 200f; a.cloudSpeed = 2.2f; a.windDirection = new Vector2(1f, 0.35f);
                    a.translucency = 1.3f; a.translucencyPower = 4f; a.translucencyShadow = 0.55f;
                    a.heightFogDensity = 0.006f; a.heightFogFalloff = 0.05f; a.heightFogBase = 0f; a.heightFogMax = 0.4f;    // 0,55 lavava o contraluz
                    a.heightFogColor = new Color(0.78f, 0.66f, 0.52f); a.heightFogColorMix = 0.5f;
                    a.sunScatter = 1.1f; a.sunScatterPower = 7f; a.godRays = 0.45f; a.godRayDecay = 0.95f;   // já há feixes falsos (LightShafts); 1,6 lavava a câmera do jogo
                    break;
                case AtmosKind.Snow:        // nevasca: nuvens rápidas, bruma fria, pouco contraluz nas agulhas com geada
                case AtmosKind.Menu:
                    a.cloudSize = 260f; a.cloudSpeed = 3.5f; a.windDirection = new Vector2(1f, -0.25f);
                    a.translucency = 0.5f; a.translucencyPower = 4f; a.translucencyShadow = 0.7f;
                    a.heightFogDensity = 0.008f; a.heightFogFalloff = 0.05f; a.heightFogBase = 0f; a.heightFogMax = 0.6f;
                    a.heightFogColor = new Color(0.72f, 0.78f, 0.86f); a.heightFogColorMix = 0.6f;
                    a.sunScatter = 0.8f; a.sunScatterPower = 6f; a.godRays = 0.25f; a.godRayDecay = 0.94f;
                    break;
                case AtmosKind.Quarry:      // pedreira ao pôr do sol: poeira parada no fundo da cava
                    a.cloudSize = 240f; a.cloudSpeed = 1.5f; a.windDirection = new Vector2(-1f, 0.2f);
                    a.translucency = 1.0f; a.translucencyPower = 4f; a.translucencyShadow = 0.6f;
                    a.heightFogDensity = 0.009f; a.heightFogFalloff = 0.06f; a.heightFogBase = 0f; a.heightFogMax = 0.55f;   // 1ª versão quase não aparecia
                    a.heightFogColor = new Color(0.62f, 0.46f, 0.42f); a.heightFogColorMix = 0.5f;
                    a.sunScatter = 1.4f; a.sunScatterPower = 6f; a.godRays = 0.6f; a.godRayDecay = 0.95f;
                    break;
            }
        }

        // ------------------------------------------------------------ 1) sombra de nuvem
        static void CloudCookie(Light sun)
        {
            string p = $"{VfxDir}/Textures/T_CloudShadow.png";
            if (!File.Exists(p))
            {
                const int N = 512;
                float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
                float Val(float u, float v, int per, int s)
                {
                    float x = u * per, y = v * per;
                    int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                    float fx = x - x0, fy = y - y0;
                    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    int W(int k) => ((k % per) + per) % per;
                    return Mathf.Lerp(Mathf.Lerp(Hash(W(x0), W(y0), s), Hash(W(x0 + 1), W(y0), s), fx),
                                      Mathf.Lerp(Hash(W(x0), W(y0 + 1), s), Hash(W(x0 + 1), W(y0 + 1), s), fx), fy);
                }
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N, v = y / (float)N, f = 0f, amp = 0.5f, tot = 0f;
                        for (int o = 0; o < 5; o++) { f += Val(u, v, 3 << o, 7 + o * 13) * amp; tot += amp; amp *= 0.5f; }
                        f /= tot;
                        // nuvens (~45 % do céu), borda macia; a sombra deixa 30 % da luz direta. Com o sol baixo dos mapas
                        // (13-24°) a luz direta no chão já é fraca: com 60 % a nuvem mudava só 3,6 % dos pixels (medido)
                        float nuvem = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.46f, 0.62f, f));
                        byte b = (byte)Mathf.RoundToInt((1f - 0.7f * nuvem) * 255f);
                        px[y * N + x] = new Color32(b, b, b, b);
                    }
                t.SetPixels32(px);
                t.Apply();
                File.WriteAllBytes(p, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(p);
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            sun.cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            var data = sun.GetComponent<UniversalAdditionalLightData>();
            if (data == null) data = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.lightCookieSize = new Vector2(200f, 200f);
            data.lightCookieOffset = Vector2.zero;
        }

        // ------------------------------------------------------------ 3) névoa por altura + raios (renderer feature)
        static void AtmosphereFeature()
        {
            var sh = Shader.Find(AtmosShader);
            if (sh == null) { Debug.LogError($"[Blindspot] shader {AtmosShader} não achado"); return; }
            string mp = $"{MatsDir}/BS_FX_Atmosphere.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, mp); }
            mat.shader = sh;
            EditorUtility.SetDirty(mat);
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a)) return;
            var so = new SerializedObject(a);
            var list = so.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
            {
                var rd = list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
                if (rd == null) continue;
                FullScreenPassRendererFeature f = null;
                foreach (var x in rd.rendererFeatures) if (x is FullScreenPassRendererFeature fs && x.name == "Atmosphere") f = fs;
                if (f == null)
                {
                    f = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    f.name = "Atmosphere";
                    AssetDatabase.AddObjectToAsset(f, rd);
                    rd.rendererFeatures.Add(f);
                    var rso = new SerializedObject(rd);
                    var map = rso.FindProperty("m_RendererFeatureMap");
                    if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long id))
                    {
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                        rso.ApplyModifiedProperties();
                    }
                }
                f.passMaterial = mat;
                f.passIndex = 0;
                f.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
                f.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color;
                f.fetchColorBuffer = true;
                f.SetActive(true);
                EditorUtility.SetDirty(f);
                rd.SetDirty();
                EditorUtility.SetDirty(rd);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ 5) partículas de ambiente (floresta)
        static void BuildAmbientFx(Camera cam, Vector2 wind)
        {
            var dot = AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/Textures/T_SoftCircle.png");
            var leaf = MakeTexture("T_Needle", (u, v) => Mathf.Clamp01((1f - (u * u) / 0.04f - (v * v) / 0.9f) * 6f));      // agulha fina
            var fluff = MakeTexture("T_Fluff", (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v), ang = Mathf.Atan2(v, u);
                float fios = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 30f) * Mathf.Clamp01(1f - r) * 0.8f;   // paina: fios radiais
                return Mathf.Clamp01(fios + Mathf.Exp(-r * r * 40f));
            });
            var root = new GameObject("AmbientFX");
            var ap = root.AddComponent<AmbientParticles>();
            ap.target = cam;
            Vector3 w = new Vector3(wind.x, 0f, wind.y).normalized;
            // poeira dourada no contraluz (aditiva, quase parada)
            AmbientSystem("Dust", root.transform, ParticleMat("BS_VFX_AmbientDust", "Universal Render Pipeline/Particles/Unlit", dot, 2), 260,
                new Vector2(7f, 11f), new Vector2(0.02f, 0.045f), new Color(1f, 0.86f, 0.6f, 0.45f), new Color(1f, 0.75f, 0.5f, 0.3f),
                new Vector3(14f, 5f, 14f), new Vector3(0f, 1.2f, 0f), w * 0.15f + Vector3.up * 0.02f, 0.25f, false);
            // paina/sementes à deriva no vento
            AmbientSystem("Seeds", root.transform, ParticleMat("BS_VFX_AmbientSeeds", "Universal Render Pipeline/Particles/Unlit", fluff, 0), 90,
                new Vector2(10f, 15f), new Vector2(0.05f, 0.09f), new Color(1f, 0.97f, 0.9f, 0.85f), new Color(0.95f, 0.9f, 0.8f, 0.7f),
                new Vector3(26f, 6f, 26f), new Vector3(0f, 2f, 0f), w * 0.8f + Vector3.up * 0.05f, 0.35f, true);
            // agulhas e folhinhas secas caindo
            AmbientSystem("Needles", root.transform, ParticleMat("BS_VFX_AmbientNeedles", "Universal Render Pipeline/Particles/Unlit", leaf, 0), 140,
                new Vector2(9f, 12f), new Vector2(0.06f, 0.11f), new Color(0.42f, 0.32f, 0.18f, 1f), new Color(0.30f, 0.34f, 0.17f, 1f),
                new Vector3(24f, 1f, 24f), new Vector3(0f, 8f, 0f), w * 0.25f + Vector3.down * 0.7f, 0.5f, true);
        }

        static ParticleSystem AmbientSystem(string name, Transform parent, Material mat, int max, Vector2 life, Vector2 size, Color c0, Color c1,
            Vector3 box, Vector3 offset, Vector3 drift, float noise, bool spin)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 10f;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = 0f;
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;     // o emissor segue a câmera, as partículas ficam no mundo
            var em = ps.emission; em.rateOverTime = max / Mathf.Max(1f, life.y);
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; sh.position = offset;
            var vol = ps.velocityOverLifetime;
            vol.enabled = drift != Vector3.zero;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = drift.x; vol.y = drift.y; vol.z = drift.z;
            var nz = ps.noise; nz.enabled = noise > 0f; nz.strength = noise; nz.frequency = 0.3f; nz.scrollSpeed = 0.2f; nz.quality = ParticleSystemNoiseQuality.Low;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (spin) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f); }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.04f;                                       // nada de partícula gigante na frente da câmera
            ps.Play();
            return ps;
        }
    }
}
