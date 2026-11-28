using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// VALE DA MINA — mapa do modo Defesa. Pedreira abandonada ao entardecer: os mortos saem da mina desabada no paredão
    /// oeste e seguem os trilhos dos vagões pelo fundo da cava até a rampa leste, onde fica o forte dos sobreviventes.
    /// Patamares de pedra (bancadas) dão altura para as torres; paredão alto em volta. Modelos: Tools/Blender/bs_quarry.py
    /// (a trilha TDTrail é a mesma TRAIL_UNITY do script — mude nos dois).
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        const string QuarryScenePath = ScenesDir + "/Scene_TD_ValeDaMina.unity";
        const string QuarryModels = "Quarry/";

        static readonly Vector2[] TDTrail =
        {
            new Vector2(-40f, 24f), new Vector2(-18f, 24f), new Vector2(-18f, 8f), new Vector2(-30f, 8f), new Vector2(-30f, -12f),
            new Vector2(-6f, -12f), new Vector2(-6f, 20f), new Vector2(12f, 20f), new Vector2(12f, -24f), new Vector2(28f, -24f),
            new Vector2(28f, 4f), new Vector2(49f, 4f), new Vector2(54f, 4f),
        };
        static Vector2[] tdTrailSmooth;
        static readonly Vector3 TDPlayerSpawn = new Vector3(3f, 0f, 2f);

        [MenuItem("Blindspot/Build Vale da Mina (modo Defesa)", priority = 4)]
        public static void BuildQuarryScene()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Blindspot] Saia do Play Mode antes de montar a cena."); return; }
            PrepareAssets();
            CreateQuarryPostFx();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            envSuffix = "";
            tdMode = true;
            try
            {
                var sun = SetupQuarryLighting();
                var env = BuildQuarry();
                var player = BuildPlayer(out PlayerController controller, out Transform cameraTarget, out Transform rearAnchor);
                player.transform.SetPositionAndRotation(GroundPoint(TDPlayerSpawn), Quaternion.Euler(0f, -100f, 0f));
                var flashlight = FindDeep(player.transform, "Flashlight");
                if (flashlight != null) flashlight.GetComponent<Light>().enabled = false;
                BuildDust(player.transform);

                var mainCam = BuildMainCamera(cameraTarget, controller);
                mainCam.clearFlags = CameraClearFlags.Skybox;
                mainCam.farClipPlane = 260f;
                SetupAtmosphere(sun, AtmosKind.Quarry, mainCam);   // nuvens, translucidez, poeira no fundo da cava (BuildDust já põe partículas)
                var rearView = BuildRearCamera(rearAnchor, player.transform);
                BuildHud(player.GetComponent<WeaponSystem>(), rearView);
                Wire(controller, "mainCamera", mainCam);
                Wire(controller, "rearView", rearView);

                BuildManagers();
                BuildAmbience("Amb_Forest", SoundId.AmbCrow, 0.35f, true);
                BuildTowerDefense(env.transform, player, controller);

                EditorSceneManager.SaveScene(scene, QuarryScenePath);
                CaptureThumbnail(mainCam, "Thumb_Quarry", new Vector3(34f, 24f, -44f), Quaternion.LookRotation(new Vector3(-6f, 0f, 6f) - new Vector3(34f, 24f, -44f)));
                UpdateBuildSettings();
                Selection.activeGameObject = player;
                Debug.Log("[Blindspot] Cena montada: " + QuarryScenePath);
            }
            finally { tdMode = false; }
        }

        // ================================================================================== luz / pós

        static Light SetupQuarryLighting()
        {
            // Entardecer na pedreira: sol baixo e alaranjado do oeste — paredões acesos de laranja, a cava em sombra lilás.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.6f, 0.36f);
            sun.intensity = 2.3f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.transform.rotation = Quaternion.Euler(24f, 115f, 0f);
            AddFillLight(sun, new Color(0.6f, 0.55f, 0.95f), 0.4f);

            string skyPath = $"{MatsDir}/BS_Skybox_QuarryDusk.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_SunSizeConvergence", 3f);
            sky.SetFloat("_AtmosphereThickness", 1.25f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.42f, 0.62f));            // céu lilás de fim de tarde
            sky.SetColor("_GroundColor", new Color(0.32f, 0.24f, 0.22f));
            sky.SetFloat("_Exposure", 1.05f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.4f, 0.56f);       // sombra lilás
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.34f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.13f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0065f;
            RenderSettings.fogColor = new Color(0.52f, 0.4f, 0.42f);                // poeira no ar ao pôr do sol

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 90f;
                EditorUtility.SetDirty(urp);
            }
            var volume = new GameObject("PostFX Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{SettingsDir}/BS_PostFX_Quarry.asset");
            return sun;
        }

        static void CreateQuarryPostFx()
        {
            string path = $"{SettingsDir}/BS_PostFX_Quarry.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f); bloom.intensity.Override(1.3f); bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(1f, 0.82f, 0.62f));
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.2f); color.contrast.Override(15f); color.saturation.Override(-5f);   // 28/11: sombra roxa menos fechada
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.5f, 0.47f, 0.6f)); split.highlights.Override(new Color(1f, 0.72f, 0.5f)); split.balance.Override(-10f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.98f, 0.96f, 1.03f, 0.14f));   // cava em sombra: abrir mais
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f); vignette.smoothness.Override(0.5f);
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(45f); dof.gaussianEnd.Override(140f); dof.gaussianMaxRadius.Override(0.8f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
        }

        /// <summary>Poeira dourada flutuando na luz do fim de tarde (segue o jogador).</summary>
        static void BuildDust(Transform player)
        {
            var go = new GameObject("DustMotes");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, 3f, 4f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 6f; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.6f, 0.55f), new Color(1f, 0.7f, 0.45f, 0.35f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 900;
            var emission = ps.emission; emission.rateOverTime = 110f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(30f, 7f, 30f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.2f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.25f; noise.scrollSpeed = 0.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat("BS_VFX_Dust", "Universal Render Pipeline/Particles/Unlit",
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/Textures/T_SoftCircle.png"), 2);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }

        // ================================================================================== cenário

        static GameObject PlaceQ(string model, Transform parent, Vector3 xz, float yaw, float scale, Col col, float sink = 0.05f)
        {
            var holder = new GameObject(model);
            holder.transform.SetParent(parent, false);
            InstantiateModel(QuarryModels + model, holder.transform);
            if (col == Col.Box || col == Col.Mesh) MeshColliders(holder);       // formato da malha (ver enum Col)
            holder.transform.SetPositionAndRotation(GroundPoint(xz) + Vector3.down * sink, Quaternion.Euler(0f, yaw, 0f));
            holder.transform.localScale = Vector3.one * scale;
            foreach (Transform t in holder.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            return holder;
        }

        /// <summary>Luz quente no empty "LightPoint" do modelo (lampião/janela/holofote), com tremulação leve.</summary>
        static void LampLight(GameObject holder, Color color, float intensity, float range)
        {
            Transform p = FindDeep(holder.transform, "LightPoint");
            if (p == null) return;
            var l = PointLight(p, color, intensity, range);
            l.transform.localPosition = Vector3.zero;
            l.gameObject.isStatic = false;
            var flicker = l.gameObject.AddComponent<LightFlicker>();
            SetFloat(flicker, "baseIntensity", intensity);
            SetFloat(flicker, "flickerAmount", 0.12f);                          // chama de lampião, não lâmpada falhando
            SetFloat(flicker, "flickerSpeed", 6f);
        }

        static bool NearTrail(float x, float z, float r) => PolylineDistance(TDTrailSmooth(), x, z) < r;
        static bool InFort(float x, float z) => x >= 43f && z >= -12f && z <= 20f;

        static GameObject BuildQuarry()
        {
            var rng = new System.Random(77);
            float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var env = new GameObject("Environment");
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(env.transform, false); return g; }

            // ---- terreno + trilhos ----
            var terrain = InstantiateModel(QuarryModels + "BS_QuarryTerrain", env.transform);
            terrain.name = "Terrain";
            var tmf = terrain.GetComponentInChildren<MeshFilter>();
            terrainCollider = tmf.gameObject.AddComponent<MeshCollider>();
            terrainCollider.sharedMesh = tmf.sharedMesh;
            foreach (Transform t in terrain.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            var rails = InstantiateModel(QuarryModels + "BS_QuarryRails", env.transform);
            rails.name = "Rails";
            foreach (Transform t in rails.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            foreach (var mr in rails.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
            Physics.SyncTransforms();

            // ---- mina (entrada dos mortos) ----
            var mine = Group("Mine");
            var portal = PlaceQ("BS_MinePortal", mine, new Vector3(-41.8f, 0f, 24f), 90f, 1f, Col.None);
            LampLight(portal, new Color(1f, 0.25f, 0.12f), 5f, 10f);                                  // brilho vermelho de alerta
            PlaceQ("BS_MineCart", mine, new Vector3(-35f, 0f, 27.6f), 4f, 1f, Col.Box);
            PlaceQ("BS_MineCartTipped", mine, new Vector3(-24f, 0f, 18.8f), 32f, 1f, Col.Box);
            PlaceQ("BS_CrateStack", mine, new Vector3(-37.5f, 0f, 19.5f), 20f, 1f, Col.Box);
            PlaceQ("BS_DynamiteCrate", mine, new Vector3(-38.5f, 0f, 28.5f), -15f, 1f, Col.Box);
            PlaceQ("BS_DynamiteCrate", mine, new Vector3(-12f, 0f, -19.5f), 40f, 1f, Col.Box);

            // ---- marcos da pedreira ----
            var works = Group("Mining");
            var head = PlaceQ("BS_Headframe", works, new Vector3(6f, 0f, 44f), 0f, 1f, Col.None);
            LampLight(head, new Color(1f, 0.7f, 0.38f), 3f, 9f);
            PlaceQ("BS_Excavator", works, new Vector3(-21f, 0f, -26f), 15f, 1f, Col.Box);
            PlaceQ("BS_Conveyor", works, new Vector3(-14f, 0f, -31f), -90f, 1f, Col.None);
            var shackA = PlaceQ("BS_MinerShack", works, new Vector3(-34f, 0f, 14.5f), 90f, 1f, Col.Box);
            LampLight(shackA, new Color(1f, 0.7f, 0.38f), 2.5f, 6f);
            var shackB = PlaceQ("BS_MinerShack", works, new Vector3(38.6f, 0f, -20f), -90f, 1f, Col.Box);
            LampLight(shackB, new Color(1f, 0.7f, 0.38f), 2.5f, 6f);
            PlaceQ("BS_MineCart", works, new Vector3(5f, 0f, 26f), 90f, 1f, Col.Box);
            foreach (var (p, s) in new[] { (new Vector3(-14f, 0f, -24f), 1f), (new Vector3(21f, 0f, -6f), 0.9f), (new Vector3(2f, 0f, 30f), 1.1f),
                                           (new Vector3(30f, 0f, 26f), 1f), (new Vector3(-18f, 0f, -2f), 0.8f), (new Vector3(-28f, 0f, 30f), 0.7f) })
                PlaceQ(rng.NextDouble() < 0.5 ? "BS_OrePile_A" : "BS_OrePile_B", works, p, Rnd(0f, 360f), s, Col.Box, sink: 0.1f);

            // fundo da cava: carro abandonado, cercas caídas e cascalho miúdo (sem área vazia demais)
            PlaceEnv("BS_CarWreck_A", works, new Vector3(22f, 0f, 11f), 35f, 1f, Col.Box, sink: 0.12f);
            PlaceEnv("BS_CarWreck_B", works, new Vector3(-24f, 0f, -36f), -70f, 1f, Col.Box, sink: 0.12f);
            foreach (var (p, yaw) in new[] { (new Vector3(-12f, 0f, 2f), 20f), (new Vector3(20f, 0f, -14f), -60f), (new Vector3(-36f, 0f, -24f), 80f) })
                PlaceEnv("BS_FenceBroken", works, p, yaw, 1f, Col.Box);
            for (int i = 0; i < 90; i++)
            {
                float x = Rnd(-36f, 36f), z = Rnd(-36f, 36f);
                if (NearTrail(x, z, 2.8f)) continue;
                PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Rock_A" : "BS_Rock_B", works, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.18f, 0.45f), Col.None, sink: 0.05f);
            }

            // ---- forte dos sobreviventes (fim da trilha) ----
            var fort = Group("Fort");
            var gate = PlaceQ("BS_FortGate", fort, new Vector3(46.5f, 0f, 4f), -90f, 1f, Col.None);
            LampLight(gate, new Color(1f, 0.9f, 0.7f), 4f, 12f);
            foreach (float z in new[] { -8.6f, -3.8f, 11.8f, 16.6f })
                PlaceQ("BS_Palisade", fort, new Vector3(46.5f, 0f, z), 90f + Rnd(-3f, 3f), 1f, Col.Box, sink: 0.15f);
            foreach (float x in new[] { 49.8f, 54.6f })
            {
                PlaceQ("BS_Palisade", fort, new Vector3(x, 0f, -11.2f), Rnd(-3f, 3f), 1f, Col.Box, sink: 0.15f);
                PlaceQ("BS_Palisade", fort, new Vector3(x, 0f, 19.2f), 180f + Rnd(-3f, 3f), 1f, Col.Box, sink: 0.15f);
            }
            foreach (var p in new[] { new Vector3(49.2f, 0f, -8.2f), new Vector3(49.2f, 0f, 16.2f) })
                LampLight(PlaceQ("BS_Watchtower", fort, p, -90f, 1f, Col.Box), new Color(1f, 0.7f, 0.38f), 3f, 9f);
            foreach (var p in new[] { new Vector3(51f, 0f, -1.5f), new Vector3(51f, 0f, 9.5f) })
                LampLight(PlaceQ("BS_LampPost", fort, p, -90f, 1f, Col.None), new Color(1f, 0.7f, 0.38f), 3f, 8f);
            PlaceQ("BS_CrateStack", fort, new Vector3(55f, 0f, 13f), 10f, 1f, Col.Box);
            PlaceQ("BS_CrateStack", fort, new Vector3(54f, 0f, -5.5f), -30f, 1f, Col.Box);
            var fortShack = PlaceQ("BS_MinerShack", fort, new Vector3(55.5f, 0f, 16f), 180f, 0.9f, Col.Box);
            LampLight(fortShack, new Color(1f, 0.7f, 0.38f), 2.5f, 6f);
            foreach (var (off, ang) in new[] { (new Vector3(1.6f, 0f, 2.2f), 0f), (new Vector3(1.6f, 0f, -2.2f), 0f), (new Vector3(3.2f, 0f, 0f), 90f) })
            {
                var bags = InstantiateModel(PropsModels + "BS_Sandbags", fort);
                bags.transform.SetPositionAndRotation(GroundPoint(new Vector3(54f, 0f, 4f) + off), Quaternion.Euler(0f, ang, 0f));
            }
            var baseLight = PointLight(fort, new Color(0.45f, 1f, 0.5f), 3f, 9f);
            baseLight.transform.position = GroundPoint(new Vector3(54f, 0f, 4f)) + Vector3.up * 2.4f;
            baseLight.gameObject.name = "BaseLight";
            PlaceEnv("BS_PowerPole", fort, new Vector3(56.5f, 0f, 10f), 0f, 0.8f, Col.None);

            // ---- lampiões ao longo dos trilhos (alternando os lados) ----
            var lamps = Group("TrailLamps");
            var smooth = TDTrailSmooth();
            float acc = 8f; bool left = true;
            var lampSpots = new List<Vector2>();
            for (int i = 0; i < smooth.Length - 1; i++)
            {
                Vector2 a = smooth[i], b = smooth[i + 1];
                float len = Vector2.Distance(a, b);
                Vector2 dir = (b - a) / Mathf.Max(1e-4f, len), side = new Vector2(-dir.y, dir.x);
                for (float d = acc; d < len; d += 30f)
                {
                    Vector2 q = Vector2.Lerp(a, b, d / len) + side * (left ? 3.3f : -3.3f);
                    left = !left;
                    if (InFort(q.x, q.y) || NearTrail(q.x, q.y, 2.9f) || lampSpots.Exists(o => (o - q).sqrMagnitude < 14f * 14f)) continue;
                    lampSpots.Add(q);
                    Vector2 toTrail = -side * (left ? -1f : 1f);
                    var lamp = PlaceQ("BS_LampPost", lamps, new Vector3(q.x, 0f, q.y), Mathf.Atan2(toTrail.x, toTrail.y) * Mathf.Rad2Deg, 1f, Col.None);
                    LampLight(lamp, new Color(1f, 0.68f, 0.36f), 3f, 8.5f);
                }
                acc = Mathf.Max(0f, acc - len) % 30f;
            }

            // ---- pedras, mato e árvores ----
            var rocks = Group("Boulders");
            for (int i = 0; i < 70; i++)
            {
                float x = Rnd(-56f, 56f), z = Rnd(-56f, 56f);
                if (NearTrail(x, z, 5.5f) || InFort(x, z) || new Vector2(x - TDPlayerSpawn.x, z - TDPlayerSpawn.z).magnitude < 5f) continue;
                GroundHit(new Vector3(x, 0f, z), out Vector3 rockNormal);
                if (rockNormal.y < 0.85f) continue;
                PlaceQ(rng.NextDouble() < 0.5 ? "BS_Boulder_A" : "BS_Boulder_B", rocks, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.6f, 1.5f), Col.Box, sink: 0.25f);
            }
            var grass = Group("Grass");
            for (int i = 0; i < 700; i++)
            {
                float x = Rnd(-58f, 58f), z = Rnd(-58f, 58f);
                float e = Mathf.Pow(Mathf.Pow(Mathf.Abs(x) / 52f, 4f) + Mathf.Pow(Mathf.Abs(z) / 52f, 4f), 0.25f);
                if (e < 0.66f && rng.NextDouble() < 0.75) continue;                  // fundo da cava: pouco mato (cascalho)
                if (NearTrail(x, z, 2.6f) || InFort(x, z)) continue;
                PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Grass_A" : "BS_Grass_B", grass, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.7f, 1.5f), Col.None, sink: 0.02f);
            }
            var trees = Group("RimTrees");
            string[] pines = { "BS_Pine_A", "BS_Pine_B", "BS_Pine_C" };
            for (float x = -58f; x <= 58f; x += 3.6f)
                for (float z = -58f; z <= 58f; z += 3.6f)
                {
                    float px = x + Rnd(-1.4f, 1.4f), pz = z + Rnd(-1.4f, 1.4f);
                    if (Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz)) < 50.5f || InFort(px, pz) || rng.NextDouble() < 0.35) continue;
                    bool dead = rng.NextDouble() < 0.25;
                    PlaceEnv(dead ? "BS_DeadTree" : pines[rng.Next(pines.Length)], trees, new Vector3(px, 0f, pz), Rnd(0f, 360f), Rnd(0.8f, 1.25f), Col.Trunk, sink: 0.2f);
                }
            var bushes = Group("Bushes");
            for (int i = 0; i < 90; i++)
            {
                float x = Rnd(-57f, 57f), z = Rnd(-57f, 57f);
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < 40f || NearTrail(x, z, 3.5f) || InFort(x, z)) continue;
                PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Bush_A" : "BS_Bush_B", bushes, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.7f, 1.3f), Col.None, sink: 0.1f);
            }

            // ---- limites invisíveis ----
            var bounds = Group("MapBounds");
            foreach (var (c, size) in new[] { (new Vector3(0f, 10f, 58.5f), new Vector3(120f, 40f, 1f)), (new Vector3(0f, 10f, -58.5f), new Vector3(120f, 40f, 1f)),
                                              (new Vector3(58.5f, 10f, 0f), new Vector3(1f, 40f, 120f)), (new Vector3(-58.5f, 10f, 0f), new Vector3(1f, 40f, 120f)) })
            {
                var w = new GameObject("Bound");
                w.transform.SetParent(bounds, false);
                w.transform.position = c;
                w.AddComponent<BoxCollider>().size = size;
                w.layer = LayerEnv; w.isStatic = true;
            }
            return env;
        }
    }
}
