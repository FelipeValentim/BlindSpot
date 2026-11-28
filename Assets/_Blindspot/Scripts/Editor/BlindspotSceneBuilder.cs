using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Monta a cena completa do Blindspot: materiais, import dos FBX riggados, Animator Controllers,
    /// VFX (texturas, materiais e prefabs de partículas), ragdolls, armas, arena com iluminação dramática,
    /// player, Cinemachine (+Impulse), retrovisor, HUD, managers e NavMesh.
    /// Menu: Blindspot > Build MVP Scene (idempotente: recria tudo).
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        const string Root = "Assets/_Blindspot";
        const string ModelsDir = Root + "/Models";
        const string MatsDir = Root + "/Materials";
        const string PrefabsDir = Root + "/Prefabs";
        const string VfxDir = Root + "/VFX";
        const string AnimDir = Root + "/Animation";
        const string SettingsDir = Root + "/Settings";
        const string DataDir = Root + "/Data";
        const string SfxDir = Root + "/Audio/SFX";
        const string ScenesDir = Root + "/Scenes";
        const string ScenePath = ScenesDir + "/Blindspot_Arena.unity";
        const string ArenaBackupPath = ScenesDir + "/Scene_Arena_Backup.unity";
        const string ForestScenePath = ScenesDir + "/Scene_ApocalypticForest.unity";
        const string SnowScenePath = ScenesDir + "/Scene_SnowForest.unity";
        const string MenuScenePath = ScenesDir + "/Scene_MainMenu.unity";
        const string UiDir = Root + "/UI";
        const string EnvDir = ModelsDir + "/Environment";

        /// <summary>Retrovisor (Blindspot) temporariamente escondido. Mude para true para reativar a mecânica.</summary>
        const bool MirrorEnabled = false;

        const int LayerPlayer = 6, LayerEnemy = 7, LayerEnv = 8, LayerProjectile = 9, LayerBarricade = 10, LayerUI = 5;

        static readonly string[] RiggedModels = { "BS_Player", "BS_PlayerCommando", "BS_Zombie", "BS_ZombieRunner", "BS_ZombieTank", "BS_ZombieBloater", "BS_ZombieSpitter" };
        static readonly string[] NonLoopClips = { "Attack", "Hit", "Land" };

        static readonly Dictionary<string, Color> Palette = new Dictionary<string, Color>
        {
            { "BS_Skin", new Color(0.86f, 0.66f, 0.50f) }, { "BS_Hair", new Color(0.17f, 0.12f, 0.09f) },
            // Player v5: paleta terrosa de sobrevivente (oliva / cáqui / couro) com a mochila laranja como acento
            { "BS_Shirt", new Color(0.58f, 0.56f, 0.52f) }, { "BS_Vest", new Color(0.24f, 0.25f, 0.24f) },
            { "BS_Pants", new Color(0.46f, 0.40f, 0.30f) }, { "BS_Boots", new Color(0.20f, 0.15f, 0.11f) },
            { "BS_Bandana", new Color(0.62f, 0.16f, 0.12f) }, { "BS_Eye", new Color(0.05f, 0.05f, 0.05f) },
            { "BS_Jacket", new Color(0.34f, 0.35f, 0.24f) }, { "BS_Glove", new Color(0.13f, 0.12f, 0.11f) },
            { "BS_SkinShade", new Color(0.70f, 0.50f, 0.38f) }, { "BS_JacketDark", new Color(0.23f, 0.24f, 0.17f) },
            { "BS_VestDark", new Color(0.15f, 0.16f, 0.16f) }, { "BS_Strap", new Color(0.13f, 0.12f, 0.11f) },
            { "BS_Leather", new Color(0.38f, 0.25f, 0.15f) }, { "BS_Tape", new Color(0.62f, 0.60f, 0.55f) },
            // Sargento Lobo (personagem jogável alternativo, Tools/Blender/bs_commando.py — mesmos valores sRGB)
            { "BS_SkinTan", new Color(0.80f, 0.55f, 0.40f) }, { "BS_HairDark", new Color(0.10f, 0.07f, 0.05f) },
            { "BS_HairGray", new Color(0.33f, 0.32f, 0.31f) }, { "BS_Stubble", new Color(0.50f, 0.35f, 0.26f) },
            { "BS_Scar", new Color(0.88f, 0.88f, 0.85f) }, { "BS_TankKhaki", new Color(0.45f, 0.41f, 0.29f) },
            { "BS_Camo1", new Color(0.33f, 0.36f, 0.22f) }, { "BS_Camo2", new Color(0.22f, 0.24f, 0.15f) },
            { "BS_ZRag", new Color(0.36f, 0.33f, 0.28f) },
            { "BS_Lips", new Color(0.55f, 0.32f, 0.28f) }, { "BS_ZSkinDark", new Color(0.28f, 0.32f, 0.26f) },
            { "BS_ZMouth", new Color(0.18f, 0.03f, 0.03f) }, { "BS_ZHair", new Color(0.12f, 0.11f, 0.10f) },
            { "BS_ZSkin", new Color(0.50f, 0.56f, 0.45f) }, { "BS_ZSkin2", new Color(0.64f, 0.65f, 0.58f) },
            { "BS_ZSkin3", new Color(0.42f, 0.46f, 0.39f) }, { "BS_ZShirt", new Color(0.45f, 0.36f, 0.28f) },
            { "BS_ZPants", new Color(0.27f, 0.27f, 0.34f) }, { "BS_ZTop", new Color(0.58f, 0.57f, 0.53f) },
            { "BS_ZTankSuit", new Color(0.80f, 0.42f, 0.12f) }, { "BS_ZEye", new Color(1.00f, 0.15f, 0.10f) },
            { "BS_ZBile", new Color(0.72f, 0.78f, 0.30f) }, { "BS_Acid", new Color(0.55f, 0.95f, 0.20f) },
            // itens construíveis (bs_props.py)
            { "BS_Sand", new Color(0.62f, 0.55f, 0.40f) }, { "BS_SandDark", new Color(0.50f, 0.44f, 0.32f) },
            { "BS_Olive", new Color(0.33f, 0.37f, 0.24f) }, { "BS_MedWhite", new Color(0.86f, 0.86f, 0.82f) },
            { "BS_MedRed", new Color(0.78f, 0.12f, 0.10f) },
            { "BS_LedRed", new Color(1.00f, 0.15f, 0.10f) }, { "BS_LedGreen", new Color(0.20f, 1.00f, 0.35f) },
            // torres do modo Defesa (Tools/Blender/bs_towers.py)
            { "BS_Copper", new Color(0.72f, 0.42f, 0.22f) }, { "BS_TeslaGlow", new Color(0.35f, 0.85f, 1.00f) }, { "BS_FlameGlow", new Color(1.00f, 0.45f, 0.10f) },
            { "BS_TowerPlate", new Color(0.42f, 0.44f, 0.40f) }, { "BS_FuelTank", new Color(0.76f, 0.58f, 0.12f) },
            // veículos (Tools/Blender/bs_vehicles.py)
            { "BS_CarYellow", new Color(0.98f, 0.70f, 0.05f) }, { "BS_CarStripe", new Color(0.05f, 0.05f, 0.055f) }, { "BS_CarTrim", new Color(0.07f, 0.07f, 0.075f) },
            { "BS_CarGlass", new Color(0.10f, 0.12f, 0.14f) }, { "BS_CarLight", new Color(1.00f, 0.95f, 0.85f) }, { "BS_CarTail", new Color(0.85f, 0.06f, 0.05f) },
            { "BS_CarCaliper", new Color(0.80f, 0.08f, 0.06f) }, { "BS_CarRim", new Color(0.08f, 0.08f, 0.09f) }, { "BS_CarInterior", new Color(0.10f, 0.09f, 0.09f) },
            { "BS_CarSpoke", new Color(0.34f, 0.34f, 0.37f) },
            // interior dos carros (primeira pessoa) — mesmas cores do PALETTE do bs_vehicles.py
            { "BS_CarLining", new Color(0.20f, 0.19f, 0.18f) }, { "BS_CarDash", new Color(0.19f, 0.18f, 0.17f) },
            { "BS_CarSeat", new Color(0.15f, 0.14f, 0.14f) }, { "BS_CarSeatInsert", new Color(0.30f, 0.28f, 0.26f) },
            { "BS_CarCarpet", new Color(0.08f, 0.08f, 0.085f) }, { "BS_CarGaugeFace", new Color(0.04f, 0.04f, 0.05f) },
            { "BS_CarNeedle", new Color(1.0f, 0.30f, 0.05f) }, { "BS_CarScreen", new Color(1.0f, 0.55f, 0.12f) },
            { "BS_CarMirror", new Color(0.55f, 0.62f, 0.70f) }, { "BS_CarGrip", new Color(0.05f, 0.05f, 0.05f) },
            { "BS_CarDome", new Color(0.90f, 0.88f, 0.80f) }, { "BS_CarOrange", new Color(0.96f, 0.40f, 0.05f) }, { "BS_CarLens", new Color(0.92f, 0.94f, 0.96f) },
            // Vale da Mina (Tools/Blender/bs_quarry.py)
            { "BS_QRock", new Color(0.62f, 0.44f, 0.31f) }, { "BS_QRock2", new Color(0.53f, 0.36f, 0.26f) }, { "BS_QRock3", new Color(0.70f, 0.55f, 0.40f) },
            { "BS_QGravel", new Color(0.40f, 0.38f, 0.35f) }, { "BS_QDust", new Color(0.52f, 0.47f, 0.40f) }, { "BS_QTrail", new Color(0.35f, 0.27f, 0.20f) },
            { "BS_QGrass", new Color(0.40f, 0.42f, 0.24f) }, { "BS_Rail", new Color(0.30f, 0.22f, 0.18f) }, { "BS_Sleeper", new Color(0.33f, 0.24f, 0.17f) },
            { "BS_Tin", new Color(0.46f, 0.50f, 0.52f) }, { "BS_TinRust", new Color(0.50f, 0.30f, 0.18f) }, { "BS_LampGlow", new Color(1.00f, 0.70f, 0.35f) },
            { "BS_Shadow", new Color(0.03f, 0.03f, 0.03f) }, { "BS_Log", new Color(0.42f, 0.30f, 0.19f) }, { "BS_LogEnd", new Color(0.66f, 0.52f, 0.34f) },
            { "BS_Excavator", new Color(0.86f, 0.62f, 0.12f) },
            { "BS_Blood", new Color(0.45f, 0.05f, 0.05f) }, { "BS_Flesh", new Color(0.62f, 0.22f, 0.22f) },
            { "BS_Bone", new Color(0.86f, 0.83f, 0.72f) },
            { "BS_GunMetal", new Color(0.18f, 0.18f, 0.20f) }, { "BS_GunDark", new Color(0.09f, 0.09f, 0.10f) },
            { "BS_Wood", new Color(0.55f, 0.35f, 0.17f) }, { "BS_Brass", new Color(0.79f, 0.64f, 0.15f) },
            { "BS_Concrete", new Color(0.55f, 0.55f, 0.53f) }, { "BS_ConcreteDark", new Color(0.38f, 0.38f, 0.37f) },
            { "BS_Hazard", new Color(0.95f, 0.75f, 0.10f) }, { "BS_CrateWood", new Color(0.62f, 0.44f, 0.24f) },
            { "BS_CrateFrame", new Color(0.40f, 0.26f, 0.13f) }, { "BS_BarrelRed", new Color(0.72f, 0.14f, 0.12f) },
            { "BS_Floor", new Color(0.19f, 0.20f, 0.22f) }, { "BS_FloorPaint", new Color(0.80f, 0.62f, 0.12f) },
            // Personagem v3 + cenário (mesmos nomes da paleta do Blender)
            { "BS_Pack", new Color(0.80f, 0.44f, 0.16f) }, { "BS_PackDark", new Color(0.30f, 0.20f, 0.14f) },
            { "BS_Pine", new Color(0.17f, 0.27f, 0.17f) }, { "BS_Pine2", new Color(0.23f, 0.34f, 0.20f) },
            { "BS_Bark", new Color(0.30f, 0.22f, 0.16f) }, { "BS_DeadWood", new Color(0.40f, 0.36f, 0.31f) },
            { "BS_Bush", new Color(0.28f, 0.36f, 0.20f) }, { "BS_GrassA", new Color(0.42f, 0.48f, 0.24f) },
            { "BS_GrassB", new Color(0.56f, 0.55f, 0.30f) }, { "BS_Rock", new Color(0.46f, 0.46f, 0.44f) },
            { "BS_RockDark", new Color(0.33f, 0.33f, 0.32f) }, { "BS_Rust", new Color(0.45f, 0.24f, 0.14f) },
            { "BS_CarBlue", new Color(0.30f, 0.40f, 0.48f) }, { "BS_CarRed", new Color(0.52f, 0.18f, 0.14f) },
            { "BS_Glass", new Color(0.10f, 0.13f, 0.15f) }, { "BS_Tire", new Color(0.08f, 0.08f, 0.08f) },
            { "BS_TerrainGrass", new Color(0.33f, 0.38f, 0.22f) }, { "BS_TerrainGrass2", new Color(0.38f, 0.41f, 0.25f) },
            { "BS_TerrainDirt", new Color(0.40f, 0.33f, 0.24f) }, { "BS_Road", new Color(0.20f, 0.20f, 0.21f) },
            { "BS_Vine", new Color(0.26f, 0.40f, 0.18f) }, { "BS_Vine2", new Color(0.34f, 0.47f, 0.22f) },
            { "BS_Plank", new Color(0.46f, 0.36f, 0.26f) }, { "BS_PoleWood", new Color(0.32f, 0.25f, 0.18f) },
            { "BS_Moss", new Color(0.30f, 0.38f, 0.20f) },
            // Inverno (bs_environment.py generate_environment(snow=True))
            { "BS_Snow", new Color(0.86f, 0.89f, 0.93f) }, { "BS_Snow2", new Color(0.80f, 0.84f, 0.89f) },
            { "BS_SnowDirt", new Color(0.66f, 0.68f, 0.72f) }, { "BS_RoadIce", new Color(0.35f, 0.38f, 0.42f) },
            { "BS_PineFrost", new Color(0.15f, 0.23f, 0.21f) }, { "BS_PineFrost2", new Color(0.20f, 0.28f, 0.26f) },
            { "BS_BushFrost", new Color(0.31f, 0.35f, 0.32f) }, { "BS_GrassDry", new Color(0.58f, 0.52f, 0.38f) },
            { "BS_GrassDry2", new Color(0.67f, 0.61f, 0.46f) }, { "BS_VineDead", new Color(0.34f, 0.30f, 0.24f) },
            { "BS_Ice", new Color(0.68f, 0.80f, 0.88f) },
            { "Madeira1", new Color(0.36f, 0.23f, 0.12f).gamma }, { "Madeira2", new Color(0.29f, 0.18f, 0.09f).gamma },
            { "Madeira3", new Color(0.22f, 0.14f, 0.08f).gamma }, { "Poste", new Color(0.17f, 0.11f, 0.07f).gamma },
            { "Prego", new Color(0.10f, 0.10f, 0.11f).gamma }, { "Saco", new Color(0.55f, 0.47f, 0.30f).gamma },
        };

        static Font uiFont;
        static int envMask => (1 << LayerEnv) | 1;

        [MenuItem("Blindspot/Build MVP Scene", priority = 0)]
        public static void BuildScene()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Blindspot] Saia do Play Mode antes de montar a cena."); return; }

            PrepareAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            SetupLighting();
            var arena = BuildArena(out Transform[] spawnPoints);
            BuildLamps(arena.transform);
            var player = BuildPlayer(out PlayerController controller, out Transform cameraTarget, out Transform rearAnchor);
            var mainCam = BuildMainCamera(cameraTarget, controller);
            var rearView = BuildRearCamera(rearAnchor, player.transform);
            BuildHud(player.GetComponent<WeaponSystem>(), rearView);

            Wire(controller, "mainCamera", mainCam);
            Wire(controller, "rearView", rearView);

            BuildManagers();
            BuildSpawner(player.transform, spawnPoints);
            BakeNavMesh(arena, ScenesDir + "/Blindspot_Arena_NavMesh.asset");

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            Selection.activeGameObject = player;
            Debug.Log("[Blindspot] Cena montada: " + ScenePath + " — aperte Play!");
        }

        /// <summary>Materiais, import, armas, VFX, animators e prefabs — comum a todas as cenas.</summary>
        static void PrepareAssets()
        {
            EnsureFolders();
            EnsureLayers();
            EnsureNavMeshAgentSettings();
            CreateMaterials();
            ConfigureModels();
            CreateWeaponData();
            CreateVfxAssets();
            CreateAnimatorControllers();
            CreateProjectilePrefab();
            CreateAcidPrefabs();
            CreateZombiePrefabs();
            CreateBarricadePrefab();
            CreateBarrelPrefab();
            CreatePlaceables();
            CreatePostFxProfile();
            AssetDatabase.SaveAssets();
        }

        // ================================================================== SETUP

        static void EnsureFolders()
        {
            foreach (string dir in new[] { MatsDir, PrefabsDir, VfxDir, VfxDir + "/Textures", AnimDir, SettingsDir, DataDir, ScenesDir })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                string parent = dir.Substring(0, dir.LastIndexOf('/'));
                AssetDatabase.CreateFolder(parent, dir.Substring(dir.LastIndexOf('/') + 1));
            }
        }

        static void EnsureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            void Set(int index, string name)
            {
                var p = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = name;
                else if (p.stringValue != name) Debug.LogWarning($"[Blindspot] Layer {index} já usada por '{p.stringValue}', esperado '{name}'.");
            }
            Set(LayerPlayer, "Player"); Set(LayerEnemy, "Enemy"); Set(LayerEnv, "Environment");
            Set(LayerProjectile, "Projectile"); Set(LayerBarricade, "Barricade"); Set(LayerVehicle, "Vehicle");
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            Physics.IgnoreLayerCollision(LayerPlayer, LayerEnemy, true);
            // carro não esbarra fisicamente em zumbis (atropelamento é detectado pelo VehicleController); rodas não sobem em corpos
            Physics.IgnoreLayerCollision(LayerVehicle, LayerEnemy, true);
        }

        /// <summary>
        /// Agente "Humanoid" do bake com o raio do zumbi padrão (0,38 m). Com o padrão 0,5 m a NavMesh fechava a porta de
        /// casas e os zumbis ficavam parados na janela (caminho parcial) em vez de contornar até a porta.
        /// </summary>
        static void EnsureNavMeshAgentSettings()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var agent = so.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.38f;
            agent.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            agent.FindPropertyRelative("agentClimb").floatValue = 0.45f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material GetOrCreateMaterial(string name, Color color, float emission = 0f, string shader = "Universal Render Pipeline/Lit")
        {
            string path = $"{MatsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader.name != shader) mat.shader = Shader.Find(shader);
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
            mat.enableInstancing = true;
            if (emission > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void CreateMaterials()
        {
            var emissive = new Dictionary<string, float> { { "BS_ZEye", 4f }, { "BS_Acid", 2.5f }, { "BS_ZBile", 0.8f }, { "BS_LedRed", 5f }, { "BS_LedGreen", 5f }, { "BS_TeslaGlow", 4f }, { "BS_FlameGlow", 4f }, { "BS_LampGlow", 4f }, { "BS_CarLight", 3f }, { "BS_CarTail", 2f }, { "BS_CarNeedle", 2.5f }, { "BS_CarScreen", 1.6f } };
            foreach (var kv in Palette) GetOrCreateMaterial(kv.Key, kv.Value, emissive.TryGetValue(kv.Key, out float e) ? e : 0f, PaletteShader(kv.Key));   // folhagem: Blindspot/Foliage (translúcida)
            GhostMaterial("BS_GhostValid", new Color(0.35f, 1f, 0.45f, 0.38f));
            GhostMaterial("BS_GhostInvalid", new Color(1f, 0.25f, 0.2f, 0.38f));
            GetOrCreateMaterial("BS_Tracer", new Color(1f, 0.82f, 0.4f), 6f);
            GetOrCreateMaterial("BS_LampWarm", new Color(1f, 0.66f, 0.32f), 5f);
            GetOrCreateMaterial("BS_LampRed", new Color(1f, 0.12f, 0.08f), 6f);
            GetOrCreateMaterial("BS_BloodDecal", new Color(0.30f, 0.02f, 0.02f), 0f, "Universal Render Pipeline/Unlit");
            foreach (string twoSided in new[] { "BS_GrassA", "BS_GrassB", "BS_Vine", "BS_Vine2", "BS_Hair", "BS_GrassDry", "BS_GrassDry2", "BS_VineDead", "BS_ZRag", "BS_ZShirt", "BS_ZTop", "BS_ZPants", "BS_ZTankSuit" })
            {
                var m = Mat(twoSided);
                m.SetFloat("_Cull", 0f);          // lâminas de grama/trepadeiras/farrapos visíveis dos dois lados
                m.doubleSidedGI = true;
                EditorUtility.SetDirty(m);
            }
            SetupFoliageKeywords();                  // _BS_TRANSLUCENT nas folhagens (BlindspotSceneBuilder.Atmosphere.cs)
            // gelo com brilho especular, neve com leve sheen — o resto continua fosco
            Mat("BS_Ice").SetFloat("_Smoothness", 0.62f);
            Mat("BS_Snow").SetFloat("_Smoothness", 0.28f);
            Mat("BS_Snow2").SetFloat("_Smoothness", 0.22f);
            Mat("BS_CarYellow").SetFloat("_Smoothness", 0.62f); Mat("BS_CarOrange").SetFloat("_Smoothness", 0.62f);   // pintura com verniz
            Mat("BS_CarStripe").SetFloat("_Smoothness", 0.5f);
            Mat("BS_CarGlass").SetFloat("_Smoothness", 0.92f);
            Mat("BS_CarRim").SetFloat("_Metallic", 0.7f); Mat("BS_CarRim").SetFloat("_Smoothness", 0.6f);
            Mat("BS_CarSpoke").SetFloat("_Metallic", 0.85f); Mat("BS_CarSpoke").SetFloat("_Smoothness", 0.65f);
            CreateCarMaterials();
        }

        const string UalPath = Root + "/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx";

        /// <summary>
        /// Universal Animation Library (Quaternius, CC0): Humanoid, clipes "UAL_*" sem root motion (o CharacterController move).
        /// </summary>
        static void ConfigureUal()
        {
            var importer = AssetImporter.GetAtPath(UalPath) as ModelImporter;
            if (importer == null) { Debug.LogWarning("[Blindspot] UAL não encontrada em " + UalPath); return; }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.Substring(c.name.LastIndexOf('|') + 1);
                c.name = "UAL_" + n;
                c.loopTime = n.EndsWith("_Loop");
                // O manequim da UAL está de costas na Unity (Armature com yaw de 180°). Com a rotação da raiz "baked" o retarget
                // deixava o player de costas; como root motion (descartado: applyRootMotion = false) o corpo segue a frente do avatar.
                c.lockRootRotation = false; c.keepOriginalOrientation = false;
                c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;

            importer.SaveAndReimport();
        }

        static AnimationClip Ual(string name)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(UalPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == "UAL_" + name);
            if (clip == null) Debug.LogError("[Blindspot] Clipe UAL_" + name + " não encontrado");
            return clip;
        }

        /// <summary>FBX riggados: clipes renomeados/loop (player Humanoid, zumbis Generic). Estáticos: sem animação. Remapeia materiais da paleta.</summary>
        static void ConfigureModels()
        {
            ConfigureUal();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                bool rigged = RiggedModels.Contains(Path.GetFileNameWithoutExtension(path));

                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                if (rigged)
                {
                    // Player = Humanoid (recebe os clipes de mocap da UAL por retargeting); zumbis seguem Generic (ragdoll/clipes próprios)
                    importer.animationType = Path.GetFileNameWithoutExtension(path) == "BS_Player" ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.importAnimation = true;
                    importer.SaveAndReimport();
                    var clips = importer.defaultClipAnimations;
                    foreach (var c in clips)
                    {
                        string n = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                        c.name = n;
                        c.loopTime = !NonLoopClips.Contains(n);
                    }
                    importer.clipAnimations = clips;
                }
                else
                {
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.importAnimation = false;
                }

                foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    var target = AssetDatabase.LoadAssetAtPath<Material>($"{MatsDir}/{embedded.name}.mat");
                    if (target != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name), target);
                }
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// SFX gerados por Tools/Audio/bs_sfx.py: Audio/SFX/&lt;SoundId&gt;_&lt;n&gt;.wav viram as variações sorteadas de cada som.
        /// Ids sem arquivo ficam de fora e o SoundManager usa o ProceduralSfx.
        /// </summary>
        static SoundDefinition[] LoadSoundDefinitions()
        {
            var defs = new List<SoundDefinition>();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                // mapa de neve: passos usam as variações "FootstepSnow_*" (neve fofa) se existirem
                string prefix = id == SoundId.Footstep && envSuffix == "_Snow" && AssetDatabase.FindAssets("FootstepSnow_ t:AudioClip", new[] { SfxDir }).Length > 0
                    ? "FootstepSnow" : id.ToString();
                var clips = AssetDatabase.FindAssets($"{prefix}_ t:AudioClip", new[] { SfxDir })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(prefix + "_"))
                    .OrderBy(p => p)
                    .Select(p =>
                    {
                        var importer = (AudioImporter)AssetImporter.GetAtPath(p);
                        var settings = importer.defaultSampleSettings;
                        settings.loadType = AudioClipLoadType.DecompressOnLoad;   // clips curtos: sem custo de CPU no disparo
                        settings.compressionFormat = AudioCompressionFormat.Vorbis;
                        settings.quality = 0.7f;
                        importer.defaultSampleSettings = settings;
                        importer.forceToMono = true;
                        importer.SaveAndReimport();
                        return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                    })
                    .ToArray();
                if (clips.Length == 0) continue;

                SoundDefinition d = SoundManager.Defaults(id);
                d.clips = clips;
                if (id == SoundId.Footstep) d.volume = 0.32f;   // passos pesados: um pouco mais presentes
                if ((id == SoundId.ShellDrop || id == SoundId.ShellDropShotgun) && envSuffix == "_Snow") d.volume *= 0.35f;   // cai na neve fofa
                defs.Add(d);
            }
            return defs.ToArray();
        }

        static GameObject LoadModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/{name}.fbx");

        static AnimationClip Clip(string model, string name)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath($"{ModelsDir}/{model}.fbx").OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            var clip = clips.FirstOrDefault(c => c.name == name) ?? clips.FirstOrDefault(c => c.name.EndsWith("|" + name));
            if (clip == null) Debug.LogError($"[Blindspot] Clipe '{name}' não encontrado em {model}.fbx");
            return clip;
        }

        static void CreateWeaponData()
        {
            WeaponData Make(string file, Action<WeaponData> configure)
            {
                string path = $"{DataDir}/{file}.asset";
                var w = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
                if (w == null) { w = ScriptableObject.CreateInstance<WeaponData>(); AssetDatabase.CreateAsset(w, path); }
                configure(w);
                EditorUtility.SetDirty(w);
                return w;
            }

            Make("Weapon_Pistol", w =>
            {
                w.displayName = "Pistola"; w.modelPrefab = LoadModel("BS_Pistol"); w.fireMode = FireMode.SemiAuto;
                w.fireRate = 5f; w.damage = 34f; w.pelletsPerShot = 1; w.spreadAngle = 0.6f; w.projectileSpeed = 90f;
                w.projectileLifetime = 1.2f; w.knockback = 1.5f; w.infiniteAmmo = false; w.magazineSize = 15; w.reloadTime = 1.3f; w.reloadStyle = ReloadStyle.Magazine;
                w.unlockAtStreak = 0; w.shootSound = SoundId.ShootPistol;
                w.recoil = 1.2f; w.screenShake = 0f; w.kickBack = 0.035f; w.kickAngle = 9f; w.muzzleFlashScale = 0.8f;
                w.recoilYaw = 1.5f; w.holdOffset = new Vector3(0.1f, -0.09f, 0.46f); w.stanceYaw = 8f;   // isósceles: braços estendidos, pistola na linha dos olhos
                w.twoHanded = true; w.supportUnderBarrel = false; w.shellKind = ShellKind.Pistol;
            });
            Make("Weapon_Uzi", w =>
            {
                w.displayName = "Uzi"; w.modelPrefab = LoadModel("BS_SMG"); w.fireMode = FireMode.FullAuto;
                w.fireRate = 13f; w.damage = 16f; w.pelletsPerShot = 1; w.spreadAngle = 2.2f; w.projectileSpeed = 95f;
                w.projectileLifetime = 1.1f; w.knockback = 0.8f; w.infiniteAmmo = false; w.magazineSize = 40; w.reloadTime = 1.6f; w.reloadStyle = ReloadStyle.Magazine;
                w.unlockAtStreak = 8; w.shootSound = SoundId.ShootSMG;
                w.recoil = 0.45f; w.screenShake = 0f; w.kickBack = 0.025f; w.kickAngle = 4.5f; w.muzzleFlashScale = 0.9f;
                w.recoilYaw = 2.2f; w.holdOffset = new Vector3(0.15f, -0.12f, 0.25f); w.stanceYaw = 26f;   // coronha dobrada no ombro (21 cm atrás do punho)
                w.twoHanded = true; w.supportUnderBarrel = true; w.shellKind = ShellKind.Pistol;
            });
            Make("Weapon_Shotgun", w =>
            {
                w.displayName = "Shotgun"; w.modelPrefab = LoadModel("BS_Shotgun"); w.fireMode = FireMode.SemiAuto;
                w.fireRate = 1.4f; w.damage = 20f; w.pelletsPerShot = 8; w.spreadAngle = 10f; w.projectileSpeed = 75f;
                w.projectileLifetime = 0.45f; w.knockback = 3f; w.infiniteAmmo = false; w.magazineSize = 6; w.reloadTime = 0.32f; w.reloadStyle = ReloadStyle.Shells;
                w.unlockAtStreak = 20; w.shootSound = SoundId.ShootShotgun;
                w.recoil = 3.5f; w.screenShake = 0f; w.kickBack = 0.08f; w.kickAngle = 14f; w.muzzleFlashScale = 1.6f;
                w.recoilYaw = 3f; w.holdOffset = new Vector3(0.07f, -0.11f, 0.09f); w.stanceYaw = 52f;   // postura de lado: soleira no ombro direito, mão na telha ao alcance (medido no Weapon Hold Preview)
                w.twoHanded = true; w.supportUnderBarrel = true; w.shellKind = ShellKind.ShotgunHull;
            });
            // Fuzil: cadência média-alta, preciso e com alcance — a arma de "segurar a horda à distância".
            Make("Weapon_Rifle", w =>
            {
                w.displayName = "Fuzil"; w.modelPrefab = LoadModel("BS_Rifle"); w.fireMode = FireMode.FullAuto;
                w.fireRate = 9f; w.damage = 30f; w.pelletsPerShot = 1; w.spreadAngle = 0.9f; w.projectileSpeed = 130f;
                w.projectileLifetime = 1.5f; w.knockback = 1.8f; w.infiniteAmmo = false; w.magazineSize = 30; w.reloadTime = 1.9f; w.reloadStyle = ReloadStyle.Magazine;
                w.unlockAtStreak = 35; w.shootSound = SoundId.ShootRifle;
                w.recoil = 0.85f; w.screenShake = 0f; w.kickBack = 0.045f; w.kickAngle = 5.5f; w.muzzleFlashScale = 1.2f;
                w.recoilYaw = 1.8f; w.holdOffset = new Vector3(0.07f, -0.12f, 0.19f); w.stanceYaw = 52f;   // postura de lado: soleira no ombro direito, mão de apoio ao alcance
                w.twoHanded = true; w.supportUnderBarrel = true; w.shellKind = ShellKind.Rifle;
            });
            // Metralhadora "Martelo" (desenho próprio, bs_weapons.py lmg()): 100 tiros em fita, cadência alta e recuo forte,
            // menos precisa que o fuzil. A arma de "segurar a horda" — recarga longa (abre a tampa e troca a caixa).
            Make("Weapon_LMG", w =>
            {
                w.displayName = "Martelo"; w.modelPrefab = LoadModel("BS_LMG"); w.fireMode = FireMode.FullAuto;
                w.fireRate = 11f; w.damage = 28f; w.pelletsPerShot = 1; w.spreadAngle = 2f; w.projectileSpeed = 120f;
                w.projectileLifetime = 1.5f; w.knockback = 2.2f; w.infiniteAmmo = false; w.magazineSize = 100; w.reloadTime = 3.6f; w.reloadStyle = ReloadStyle.Belt;
                w.unlockAtStreak = 50; w.shootSound = SoundId.ShootLMG;
                w.recoil = 1.1f; w.screenShake = 0f; w.kickBack = 0.06f; w.kickAngle = 7f; w.muzzleFlashScale = 1.4f;
                w.recoilYaw = 2.8f; w.holdOffset = new Vector3(0.07f, -0.12f, 0.19f); w.stanceYaw = 52f;   // postura de lado como o fuzil (medir no Weapon Hold Preview)
                w.twoHanded = true; w.supportUnderBarrel = true; w.shellKind = ShellKind.Rifle;
            });
        }

        // ================================================================== VFX

        static Texture2D softTex, starTex;
        static Material matAdd, matStar, matSmoke, matChunk, matTrail;

        static void CreateVfxAssets()
        {
            softTex = MakeTexture("T_SoftCircle", (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
            });
            starTex = MakeTexture("T_Star", (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float core = Mathf.Pow(Mathf.Clamp01(1f - d * 2.2f), 1.5f);
                float rays = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(x) * 14f) * (1f - Mathf.Abs(y)),
                                       Mathf.Clamp01(1f - Mathf.Abs(y) * 14f) * (1f - Mathf.Abs(x)));
                return Mathf.Clamp01(core + rays * 0.9f);
            });

            matAdd = ParticleMat("BS_VFX_Additive", "Universal Render Pipeline/Particles/Unlit", softTex, 2);
            matStar = ParticleMat("BS_VFX_Star", "Universal Render Pipeline/Particles/Unlit", starTex, 2);
            matSmoke = ParticleMat("BS_VFX_Smoke", "Universal Render Pipeline/Particles/Unlit", softTex, 0);
            matChunk = ParticleMat("BS_VFX_Chunk", "Universal Render Pipeline/Particles/Lit", null, -1);
            matTrail = ParticleMat("BS_VFX_Trail", "Universal Render Pipeline/Particles/Unlit", null, 2);

            CreateBloodPrefab("VFX_BloodSplatter", 10, 14, new Vector2(2.5f, 6f), 28f, 1f);
            CreateBloodPrefab("VFX_BloodBurst", 22, 30, new Vector2(3f, 8f), 55f, 1.4f);
            CreateImpactDustPrefab();
            CreateMuzzleFlashPrefab();
            CreateExplosionPrefab();
            CreateBulletTrailPrefab();
            CreateShellPrefab();
        }

        static Texture2D MakeTexture(string name, Func<float, float, float> alpha)
        {
            const int size = 64;
            string path = $"{VfxDir}/Textures/{name}.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(u, v)));
                }
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), path), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <param name="blend">-1 opaco, 0 alpha blend, 2 aditivo</param>
        static Material ParticleMat(string name, string shader, Texture tex, int blend)
        {
            string path = $"{VfxDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", Color.white);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            if (blend < 0)
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }
            else
            {
                bool add = blend == 2;
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", blend);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static ParticleSystem NewPS(string name, Transform parent, Material mat, float duration = 1f)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = duration;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 128;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void Burst(ParticleSystem ps, int min, int max)
        {
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)min, (short)max) });
        }

        static void AsMesh(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            r.shadowCastingMode = ShadowCastingMode.On;
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        }

        static void Cone(ParticleSystem ps, float angle, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
        }

        static void ShrinkOverLife(ParticleSystem ps, bool grow = false)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, grow ? AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.4f) : AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        static void FadeOverLife(ParticleSystem ps, Color start, Color end)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                      new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        static void WorldCollision(ParticleSystem ps, float bounce)
        {
            var co = ps.collision;
            co.enabled = true;
            co.type = ParticleSystemCollisionType.World;
            co.mode = ParticleSystemCollisionMode.Collision3D;
            co.collidesWith = envMask;
            co.dampen = 0.6f;
            co.bounce = bounce;
            co.lifetimeLoss = 0.15f;
            co.quality = ParticleSystemCollisionQuality.Medium;
        }

        static void SavePs(ParticleSystem root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, $"{VfxDir}/{name}.prefab");
            Object.DestroyImmediate(root.gameObject);
        }

        static void CreateBloodPrefab(string name, int min, int max, Vector2 speed, float angle, float size)
        {
            var chunks = NewPS(name, null, matChunk, 0.8f);
            var m = chunks.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f * size, 0.085f * size);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.03f, 0.03f), new Color(0.32f, 0.01f, 0.02f));
            m.gravityModifier = 2.2f;
            Burst(chunks, min, max);
            Cone(chunks, angle, 0.03f);
            AsMesh(chunks);
            ShrinkOverLife(chunks);
            WorldCollision(chunks, 0.12f);

            var mist = NewPS("Mist", chunks.transform, matSmoke, 0.4f);
            var mm = mist.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.18f * size, 0.34f * size);
            mm.startColor = new Color(0.5f, 0.02f, 0.02f, 0.85f);
            Burst(mist, 2, 4);
            Cone(mist, angle * 1.2f, 0.02f);
            ShrinkOverLife(mist, grow: true);
            FadeOverLife(mist, new Color(0.55f, 0.03f, 0.03f, 0.85f), new Color(0.3f, 0.01f, 0.01f, 0f));
            SavePs(chunks, name);
        }

        static void CreateImpactDustPrefab()
        {
            var chunks = NewPS("VFX_ImpactDust", null, matChunk, 0.6f);
            var m = chunks.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.55f, 0.52f), new Color(0.32f, 0.32f, 0.3f));
            m.gravityModifier = 2f;
            Burst(chunks, 5, 8);
            Cone(chunks, 35f, 0.02f);
            AsMesh(chunks);
            ShrinkOverLife(chunks);
            WorldCollision(chunks, 0.25f);

            var sparks = NewPS("Sparks", chunks.transform, matAdd, 0.3f);
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
            sm.startColor = new Color(3f, 2f, 0.8f, 1f);
            sm.gravityModifier = 0.6f;
            Burst(sparks, 3, 6);
            Cone(sparks, 40f, 0.01f);
            var sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.lengthScale = 2.5f;
            sr.velocityScale = 0.04f;

            var puff = NewPS("Puff", chunks.transform, matSmoke, 0.8f);
            var pm = puff.main;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            pm.startColor = new Color(0.6f, 0.6f, 0.62f, 0.5f);
            Burst(puff, 1, 2);
            Cone(puff, 25f, 0.02f);
            ShrinkOverLife(puff, grow: true);
            FadeOverLife(puff, new Color(0.6f, 0.6f, 0.62f, 0.5f), new Color(0.5f, 0.5f, 0.52f, 0f));
            SavePs(chunks, "VFX_ImpactDust");
        }

        static void CreateMuzzleFlashPrefab()
        {
            var flash = NewPS("VFX_MuzzleFlash", null, matStar, 0.15f);
            var m = flash.main;
            m.simulationSpace = ParticleSystemSimulationSpace.Local;
            m.startLifetime = 0.05f;
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(4f, 2.8f, 1.4f, 1f);
            Burst(flash, 1, 1);

            var cone = NewPS("Cone", flash.transform, matAdd, 0.15f);
            var cm = cone.main;
            cm.simulationSpace = ParticleSystemSimulationSpace.Local;
            cm.startLifetime = 0.045f;
            cm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            cm.startColor = new Color(3.5f, 2f, 0.8f, 1f);
            Burst(cone, 3, 5);
            Cone(cone, 10f, 0.005f);
            var cr = cone.GetComponent<ParticleSystemRenderer>();
            cr.renderMode = ParticleSystemRenderMode.Stretch;
            cr.lengthScale = 3f;
            cr.velocityScale = 0.03f;

            var smoke = NewPS("Smoke", flash.transform, matSmoke, 0.6f);
            var smm = smoke.main;
            smm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            smm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            smm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            smm.startColor = new Color(0.7f, 0.7f, 0.72f, 0.35f);
            Burst(smoke, 1, 2);
            Cone(smoke, 15f, 0.01f);
            ShrinkOverLife(smoke, grow: true);
            FadeOverLife(smoke, new Color(0.7f, 0.7f, 0.72f, 0.35f), new Color(0.6f, 0.6f, 0.62f, 0f));

            AddFlashLight(flash.transform, new Color(1f, 0.72f, 0.38f), 4.5f, 6f, 0.06f, new Vector3(0f, 0f, 0.05f));
            SavePs(flash, "VFX_MuzzleFlash");
        }

        /// <summary>
        /// Cápsulas: um sistema só, sem emissão própria (VFXManager.EjectShell emite 1 por tiro, com tamanho/cor do tipo).
        /// Cilindro com colisão no mundo; gira no ar e para ao assentar; encolhe no fim da vida.
        /// </summary>
        static void CreateShellPrefab()
        {
            var ps = NewPS("VFX_Shells", null, matChunk, 1f);
            var m = ps.main;
            m.loop = true; m.playOnAwake = true;                 // fica sempre "tocando"; a emissão é só por Emit()
            m.startLifetime = 4.5f;
            m.startSpeed = 0f;
            m.startSize3D = true;
            m.startRotation3D = true;
            m.gravityModifier = 1f;
            m.maxParticles = 120;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
            var shape = ps.shape; shape.enabled = false;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.alignment = ParticleSystemRenderSpace.World;
            // gira forte no ar e para em ~0,6 s (já no chão)
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            var hi = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.1f, 1f), new Keyframe(0.14f, 0f), new Keyframe(1f, 0f));
            var lo = new AnimationCurve(new Keyframe(0f, -1f), new Keyframe(0.1f, -1f), new Keyframe(0.14f, 0f), new Keyframe(1f, 0f));
            rot.x = new ParticleSystem.MinMaxCurve(20f, lo, hi);
            rot.y = new ParticleSystem.MinMaxCurve(8f, lo, hi);
            rot.z = new ParticleSystem.MinMaxCurve(20f, lo, hi);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            WorldCollision(ps, 0.35f);
            var co = ps.collision; co.dampen = 0.45f; co.lifetimeLoss = 0f; co.enableDynamicColliders = false;
            co.quality = ParticleSystemCollisionQuality.High;     // peça pequena e rápida: a "Medium" (cache de voxels) deixava atravessar o chão
            SavePs(ps, "VFX_Shells");
        }

        static void AddFlashLight(Transform parent, Color color, float range, float peak, float duration, Vector3 offset)
        {
            var go = new GameObject("FlashLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            var flash = go.AddComponent<VfxLightFlash>();
            SetFloat(flash, "peakIntensity", peak);
            SetFloat(flash, "duration", duration);
        }

        static void CreateExplosionPrefab()
        {
            var fire = NewPS("VFX_Explosion", null, matAdd, 2.5f);
            var m = fire.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 2f);
            m.startColor = new Color(4f, 2.2f, 0.7f, 1f);
            Burst(fire, 14, 20);
            var fs = fire.shape; fs.enabled = true; fs.shapeType = ParticleSystemShapeType.Sphere; fs.radius = 0.5f;
            ShrinkOverLife(fire, grow: true);
            FadeOverLife(fire, new Color(4f, 2.4f, 0.8f, 1f), new Color(1.2f, 0.2f, 0.05f, 0f));

            var smoke = NewPS("Smoke", fire.transform, matSmoke, 2.5f);
            var sm = smoke.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3f);
            sm.startSize = new ParticleSystem.MinMaxCurve(1.3f, 2.6f);
            sm.startColor = new Color(0.16f, 0.16f, 0.18f, 0.8f);
            Burst(smoke, 10, 14);
            var ss = smoke.shape; ss.enabled = true; ss.shapeType = ParticleSystemShapeType.Sphere; ss.radius = 0.7f;
            var vol = smoke.velocityOverLifetime;
            vol.enabled = true;
            vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(1.4f); vol.z = new ParticleSystem.MinMaxCurve(0f);
            ShrinkOverLife(smoke, grow: true);
            FadeOverLife(smoke, new Color(0.16f, 0.16f, 0.18f, 0.8f), new Color(0.1f, 0.1f, 0.12f, 0f));

            var debris = NewPS("Debris", fire.transform, matChunk, 2.5f);
            var dm = debris.main;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(6f, 13f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.1f, 0.08f), new Color(0.12f, 0.12f, 0.13f));
            dm.gravityModifier = 2.5f;
            Burst(debris, 16, 22);
            var dsh = debris.shape; dsh.enabled = true; dsh.shapeType = ParticleSystemShapeType.Hemisphere; dsh.radius = 0.3f;
            AsMesh(debris);
            WorldCollision(debris, 0.3f);

            var sparks = NewPS("Sparks", fire.transform, matAdd, 1f);
            var spm = sparks.main;
            spm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            spm.startSpeed = new ParticleSystem.MinMaxCurve(8f, 17f);
            spm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            spm.startColor = new Color(4f, 2.5f, 0.9f, 1f);
            spm.gravityModifier = 1f;
            Burst(sparks, 25, 35);
            var sps = sparks.shape; sps.enabled = true; sps.shapeType = ParticleSystemShapeType.Hemisphere; sps.radius = 0.2f;
            var spr = sparks.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Stretch; spr.lengthScale = 3f; spr.velocityScale = 0.03f;

            AddFlashLight(fire.transform, new Color(1f, 0.55f, 0.2f), 14f, 22f, 0.35f, Vector3.up * 0.5f);
            SavePs(fire, "VFX_Explosion");
        }

        static void CreateBulletTrailPrefab()
        {
            var go = new GameObject("VFX_BulletTrail");
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.08f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.06f, 1f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sharedMaterial = matTrail;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            PrefabUtility.SaveAsPrefabAsset(go, $"{VfxDir}/VFX_BulletTrail.prefab");
            Object.DestroyImmediate(go);
        }

        static ParticleSystem LoadVfx(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{VfxDir}/{name}.prefab").GetComponent<ParticleSystem>();

        // ================================================================== ANIMAÇÃO

        static string PlayerControllerPath => $"{AnimDir}/AC_Player.controller";
        static string ZombieControllerPath(string model) => $"{AnimDir}/AC_{model}.controller";

        static void CreateAnimatorControllers()
        {
            // Player (Humanoid + mocap UAL). Speed em m/s com sinal; os clipes só vão para a frente, a ré toca ao contrário
            // e o strafe é feito girando o quadril (PlayerAnimator). timeScale = velocidade do jogo / velocidade nativa
            // do clipe (medida com root motion: Walk 0,98 · Jog 5,36 · Sprint 8,25 · Crouch 0,75 m/s) -> pé sem patinar.
            AssetDatabase.DeleteAsset(PlayerControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(PlayerControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Airborne", AnimatorControllerParameterType.Bool);

            ChildMotion M(Motion m, float threshold, float timeScale) => new ChildMotion { motion = m, threshold = threshold, timeScale = timeScale };
            var stand = ac.CreateBlendTreeInController("Stand", out BlendTree standTree, 0);
            standTree.blendType = BlendTreeType.Simple1D;
            standTree.blendParameter = "Speed";
            standTree.useAutomaticThresholds = false;
            standTree.children = new[]
            {
                // correr 5,0 / sprint 7,6 m/s: cadência 0,93/0,92 (perto da natural — 0,86 deixava a corrida "saltitante")
                M(Ual("Jog_Fwd_Loop"), -5f, -0.93f), M(Ual("Walk_Loop"), -2.2f, -1.8f),
                M(Ual("Idle_Loop"), 0f, 1f),
                M(Ual("Walk_Loop"), 2.2f, 1.8f), M(Ual("Jog_Fwd_Loop"), 5f, 0.93f), M(Ual("Sprint_Loop"), 7.6f, 0.92f),
            };

            var crouch = ac.CreateBlendTreeInController("Crouch", out BlendTree crouchTree, 0);
            crouchTree.blendType = BlendTreeType.Simple1D;
            crouchTree.blendParameter = "Speed";
            crouchTree.useAutomaticThresholds = false;
            crouchTree.children = new[] { M(Ual("Crouch_Fwd_Loop"), -1.5f, -2f), M(Ual("Crouch_Idle_Loop"), 0f, 1f), M(Ual("Crouch_Fwd_Loop"), 1.5f, 2f) };

            var psm = ac.layers[0].stateMachine;
            psm.defaultState = stand;
            // Pulo: os clipes de pulo da UAL abrem os joelhos (~0,6 m) — "perna aberta". Usa os clipes próprios do player
            // (BS_Player.fbx, também Humanoid): joelho da frente levantado, pernas fechadas.
            var jumpStart = psm.AddState("JumpStart"); jumpStart.motion = Clip("BS_Player", "JumpAir");
            var air = psm.AddState("JumpAir"); air.motion = Clip("BS_Player", "JumpAir");
            var land = psm.AddState("Land"); land.motion = Clip("BS_Player", "Land");

            // Transições em tempo fixo, interrompíveis, sem cortes: o peso "assenta" em vez de trocar de pose.
            var toCrouch = stand.AddTransition(crouch); toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            toCrouch.hasExitTime = false; toCrouch.duration = 0.28f; toCrouch.interruptionSource = TransitionInterruptionSource.Destination;
            var toStand = crouch.AddTransition(stand); toStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            toStand.hasExitTime = false; toStand.duration = 0.3f; toStand.interruptionSource = TransitionInterruptionSource.Destination;
            var toJump = psm.AddAnyStateTransition(jumpStart); toJump.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
            toJump.hasExitTime = false; toJump.duration = 0.12f; toJump.canTransitionToSelf = false;
            var startToAir = jumpStart.AddTransition(air); startToAir.hasExitTime = true; startToAir.exitTime = 0.85f; startToAir.duration = 0.2f;
            var startToLand = jumpStart.AddTransition(land); startToLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
            startToLand.hasExitTime = false; startToLand.duration = 0.1f;
            var toLand = air.AddTransition(land); toLand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
            toLand.hasExitTime = false; toLand.duration = 0.1f;
            // só o impacto da aterrissagem (o clipe inteiro tem recuperação longa); correndo, já sai para a locomoção
            var landToStand = land.AddTransition(stand); landToStand.hasExitTime = true; landToStand.exitTime = 0.6f; landToStand.duration = 0.2f;
            var landRun = land.AddTransition(stand); landRun.AddCondition(AnimatorConditionMode.Greater, 1.5f, "Speed");
            landRun.hasExitTime = true; landRun.exitTime = 0.25f; landRun.duration = 0.18f;
            var landToCrouch = land.AddTransition(crouch); landToCrouch.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            landToCrouch.hasExitTime = false; landToCrouch.duration = 0.2f;

            // Entrar/sair do carro (VehicleDriver toca por CrossFade; sem transições automáticas). Clipes da UAL.
            var carWalk = psm.AddState("Car_Walk"); carWalk.motion = Ual("Walk_Loop"); carWalk.speed = 1.45f / 0.98f;   // 1,45 m/s sem patinar
            var carOpen = psm.AddState("Car_Open"); carOpen.motion = Ual("Interact"); carOpen.speed = 1.4f;
            var carSitIn = psm.AddState("Car_SitEnter"); carSitIn.motion = Ual("Sitting_Enter"); carSitIn.speed = 1.25f;
            var carDrive = psm.AddState("Car_Drive"); carDrive.motion = Ual("Driving_Loop");
            var carSitOut = psm.AddState("Car_SitExit"); carSitOut.motion = Ual("Sitting_Exit"); carSitOut.speed = 1.0f;
            // mãos no volante por IK (DriverRig.OnAnimatorIK) -> IK Pass na camada base
            var layers = ac.layers; layers[0].iKPass = true; ac.layers = layers;
            EditorUtility.SetDirty(ac);

            // Zumbis: Locomotion 1D (Speed) + Attack/Hit via Any State.
            ZombieController("BS_Zombie", "Walk");
            ZombieController("BS_ZombieRunner", "Run");
            ZombieController("BS_ZombieTank", "Walk");
            ZombieController("BS_ZombieBloater", "Walk");
            ZombieController("BS_ZombieSpitter", "Walk");
        }

        static void ZombieController(string model, string moveClip)
        {
            string path = ZombieControllerPath(model);
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "MoveSpeedMul", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

            var loco = ac.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.AddChild(Clip(model, "Idle"), 0f);
            tree.AddChild(Clip(model, moveClip), 1f);
            loco.speedParameter = "MoveSpeedMul";
            loco.speedParameterActive = true;

            var sm = ac.layers[0].stateMachine;
            var attack = sm.AddState("Attack");
            attack.motion = Clip(model, "Attack");
            var hit = sm.AddState("Hit");
            hit.motion = Clip(model, "Hit");

            var toAttack = sm.AddAnyStateTransition(attack);
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            toAttack.duration = 0.14f; toAttack.hasExitTime = false; toAttack.canTransitionToSelf = false;
            var fromAttack = attack.AddTransition(loco);
            fromAttack.hasExitTime = true; fromAttack.exitTime = 0.8f; fromAttack.duration = 0.28f;

            var toHit = sm.AddAnyStateTransition(hit);
            toHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            toHit.duration = 0.08f; toHit.hasExitTime = false; toHit.canTransitionToSelf = false;
            var fromHit = hit.AddTransition(loco);
            fromHit.hasExitTime = true; fromHit.exitTime = 0.7f; fromHit.duration = 0.25f;
            EditorUtility.SetDirty(ac);
        }

        // ================================================================== PREFABS

        static void CreateProjectilePrefab()
        {
            var root = new GameObject("Projectile") { layer = LayerProjectile };
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Tracer";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.04f, 0.04f, 0.3f);
            var mr = body.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mat("BS_Tracer");
            mr.shadowCastingMode = ShadowCastingMode.Off;

            var trailGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VfxDir}/VFX_BulletTrail.prefab"), root.transform);
            var projectile = root.AddComponent<Projectile>();
            Wire(projectile, "trail", trailGo.GetComponent<TrailRenderer>());
            SetLayerRecursively(root, LayerProjectile);
            SavePrefab(root, "Projectile");
        }

        struct ZombieConfig
        {
            public string prefab, model, variant;
            public float hp, speed, speedVar, animRef, range, damage, cooldown, windup, radius, height, agentRadius, accel, stopping;
            public float maxKnock, knockDamping, deathImpulse, hitStun, ragdollScale, massScale;
            public int score;
        }

        static void CreateZombiePrefabs()
        {
            CreateZombie(new ZombieConfig
            {
                prefab = "Zombie", model = "BS_Zombie", variant = "Padrão", hp = 60f, speed = 3f, speedVar = 0.5f, animRef = 2.6f,
                range = 1.25f, damage = 10f, cooldown = 0.9f, windup = 0.3f, radius = 0.38f, height = 1.8f, agentRadius = 0.38f,
                accel = 20f, stopping = 1f, maxKnock = 4f, knockDamping = 10f, deathImpulse = 7f, hitStun = 0.08f,
                ragdollScale = 1f, massScale = 1f, score = 10
            });
            CreateZombie(new ZombieConfig
            {
                prefab = "ZombieRunner", model = "BS_ZombieRunner", variant = "Corredor", hp = 35f, speed = 5.4f, speedVar = 0.6f, animRef = 5.5f,
                range = 1.2f, damage = 7f, cooldown = 0.7f, windup = 0.22f, radius = 0.3f, height = 1.75f, agentRadius = 0.32f,
                accel = 35f, stopping = 0.95f, maxKnock = 5f, knockDamping = 10f, deathImpulse = 6f, hitStun = 0.1f,
                ragdollScale = 0.85f, massScale = 0.7f, score = 15
            });
            CreateZombie(new ZombieConfig
            {
                prefab = "ZombieTank", model = "BS_ZombieTank", variant = "Tanque", hp = 260f, speed = 1.9f, speedVar = 0.2f, animRef = 1.6f,
                range = 1.7f, damage = 28f, cooldown = 1.5f, windup = 0.45f, radius = 0.55f, height = 2.05f, agentRadius = 0.55f,
                accel = 12f, stopping = 1.35f, maxKnock = 1f, knockDamping = 20f, deathImpulse = 14f, hitStun = 0.03f,
                ragdollScale = 1.6f, massScale = 2.5f, score = 40
            });
            int blastMask = envMask | (1 << LayerEnemy) | (1 << LayerPlayer) | (1 << LayerBarricade);
            // Inchado: lento e resistente; não morde — incha e explode perto do alvo (e ao morrer)
            CreateZombie(new ZombieConfig
            {
                prefab = "ZombieBloater", model = "BS_ZombieBloater", variant = "Inchado", hp = 110f, speed = 2.3f, speedVar = 0.3f, animRef = 1.9f,
                range = 1.6f, damage = 0f, cooldown = 2f, windup = 0.3f, radius = 0.5f, height = 1.75f, agentRadius = 0.5f,
                accel = 14f, stopping = 1.2f, maxKnock = 2f, knockDamping = 14f, deathImpulse = 9f, hitStun = 0.05f,
                ragdollScale = 1.35f, massScale = 1.8f, score = 25
            }, (root, visual) =>
            {
                var ex = root.AddComponent<ZombieExploder>();
                Wire(ex, "swellBone", FindDeep(visual, "Spine"));
                SetMask(ex, "explosionMask", blastMask);
            });
            // Cuspidor: frágil, mantém distância e cospe ácido em arco
            CreateZombie(new ZombieConfig
            {
                prefab = "ZombieSpitter", model = "BS_ZombieSpitter", variant = "Cuspidor", hp = 55f, speed = 3.2f, speedVar = 0.4f, animRef = 2.8f,
                range = 1.3f, damage = 8f, cooldown = 1f, windup = 0.3f, radius = 0.32f, height = 1.95f, agentRadius = 0.34f,
                accel = 22f, stopping = 1f, maxKnock = 4.5f, knockDamping = 10f, deathImpulse = 7f, hitStun = 0.1f,
                ragdollScale = 0.9f, massScale = 0.8f, score = 30
            }, (root, visual) =>
            {
                var sp = root.AddComponent<ZombieSpitter>();
                Wire(sp, "blobPrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/AcidBlob.prefab").GetComponent<AcidBlob>());
                Wire(sp, "mouth", FindDeep(visual, "Head"));
                SetMask(sp, "sightMask", envMask);
            });
        }

        /// <summary>Bola de ácido (projétil balístico com rastro) + poça corrosiva do Cuspidor.</summary>
        static void CreateAcidPrefabs()
        {
            var puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            puddle.name = "AcidPuddle";
            Object.DestroyImmediate(puddle.GetComponent<Collider>());
            puddle.transform.localScale = new Vector3(2.4f, 0.01f, 2.4f);
            var pr = puddle.GetComponent<MeshRenderer>();
            pr.sharedMaterial = Mat("BS_Acid"); pr.shadowCastingMode = ShadowCastingMode.Off;
            puddle.AddComponent<AcidPuddle>();
            puddle.layer = 2;
            PrefabUtility.SaveAsPrefabAsset(puddle, $"{PrefabsDir}/AcidPuddle.prefab");
            Object.DestroyImmediate(puddle);

            var blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blob.name = "AcidBlob";
            Object.DestroyImmediate(blob.GetComponent<Collider>());
            blob.transform.localScale = Vector3.one * 0.22f;
            var br = blob.GetComponent<MeshRenderer>();
            br.sharedMaterial = Mat("BS_Acid"); br.shadowCastingMode = ShadowCastingMode.Off;
            var trail = blob.AddComponent<TrailRenderer>();
            trail.time = 0.25f; trail.widthCurve = AnimationCurve.Linear(0f, 0.18f, 1f, 0f);
            trail.sharedMaterial = Mat("BS_Acid"); trail.shadowCastingMode = ShadowCastingMode.Off;
            var ab = blob.AddComponent<AcidBlob>();
            SetMask(ab, "hitMask", envMask | (1 << LayerPlayer) | (1 << LayerBarricade));
            Wire(ab, "puddlePrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/AcidPuddle.prefab").GetComponent<AcidPuddle>());
            blob.layer = 2;
            PrefabUtility.SaveAsPrefabAsset(blob, $"{PrefabsDir}/AcidBlob.prefab");
            Object.DestroyImmediate(blob);
        }

        static Material GhostMaterial(string name, Color color)
        {
            var m = GetOrCreateMaterial(name, color, 0f, "Universal Render Pipeline/Unlit");
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== ITENS CONSTRUÍVEIS

        const string PropsModels = "Props/";

        static GameObject PropRoot(string name, string model, int layer, out Transform visual, out Bounds bounds)
        {
            var root = new GameObject(name);
            var v = InstantiateModel(PropsModels + model, root.transform);
            v.name = "Visual";
            visual = v.transform;
            bounds = LocalBounds(root);
            root.layer = layer;
            return root;
        }

        static void SolidCollider(GameObject root, Bounds b, bool carve)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center; box.size = b.size;
            if (!carve) return;
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = b.center; obstacle.size = b.size;
            obstacle.carving = true; obstacle.carveOnlyStationary = true;
        }

        static Light PointLight(Transform parent, Color color, float intensity, float range)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Prefabs dos itens novos + PlaceableData (Data/Placeable_*.asset) com ícone renderizado do modelo.</summary>
        static void CreatePlaceables()
        {
            int blast = envMask | (1 << LayerEnemy) | (1 << LayerPlayer) | (1 << LayerBarricade);
            int enemy = 1 << LayerEnemy;

            // Sacos de areia: barricada muito resistente
            {
                var root = PropRoot("Sandbags", "BS_Sandbags", LayerBarricade, out Transform vis, out Bounds b);
                SolidCollider(root, b, true);
                SetFloat(root.AddComponent<Health>(), "maxHealth", 650f);
                Wire(root.AddComponent<Barricade>(), "visual", vis);
                SetLayerRecursively(root, LayerBarricade);
                SavePrefab(root, "Place_Sandbags");
            }
            // Arame farpado: lentidão + dano contínuo
            {
                var root = PropRoot("BarbedWire", "BS_BarbedWire", 2, out Transform vis, out Bounds b);
                var box = root.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = b.center; box.size = b.size + new Vector3(0f, 0f, 0.8f);
                var t = root.AddComponent<ZoneTrap>();
                SetEnum(t, "kind", (int)ZoneTrap.Kind.BarbedWire);
                SetFloat(t, "damage", 6f); SetFloat(t, "tickInterval", 0.5f); SetFloat(t, "slowFactor", 0.35f); SetFloat(t, "durability", 450f);
                SetLayerRecursively(root, 2);
                SavePrefab(root, "Place_BarbedWire");
            }
            // Mina terrestre
            {
                var root = PropRoot("Landmine", "BS_Landmine", 2, out Transform vis, out Bounds b);
                var sph = root.AddComponent<SphereCollider>(); sph.isTrigger = true; sph.center = new Vector3(0f, 0.4f, 0f); sph.radius = 0.85f;
                var t = root.AddComponent<ZoneTrap>();
                SetEnum(t, "kind", (int)ZoneTrap.Kind.Landmine);
                SetMask(t, "explosionMask", blast);
                var led = FindDeep(vis, "LightPoint");
                Wire(t, "blinkLight", PointLight(led != null ? led : root.transform, new Color(1f, 0.15f, 0.1f), 1.5f, 1.2f));
                SetLayerRecursively(root, 2);
                SavePrefab(root, "Place_Landmine");
            }
            // Armadilha de espinhos
            {
                var root = PropRoot("SpikeTrap", "BS_SpikeTrap", 2, out Transform vis, out Bounds b);
                var box = root.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = new Vector3(b.center.x, 0.5f, b.center.z); box.size = new Vector3(b.size.x, 1f, b.size.z);
                var t = root.AddComponent<ZoneTrap>();
                SetEnum(t, "kind", (int)ZoneTrap.Kind.Spikes);
                SetFloat(t, "damage", 45f); SetFloat(t, "tickInterval", 2f); SetFloat(t, "stunDuration", 1.6f); SetFloat(t, "durability", 14f);
                Wire(t, "visual", FindDeep(vis, "Spikes"));
                SetLayerRecursively(root, 2);
                SavePrefab(root, "Place_SpikeTrap");
            }
            // Torretas (leve: rajada; pesada: canhão com dano em área)
            foreach (bool heavy in new[] { false, true })
            {
                var root = PropRoot(heavy ? "HeavyTurret" : "Sentry", heavy ? "BS_HeavyTurret" : "BS_Sentry", LayerBarricade, out Transform vis, out Bounds b);
                SolidCollider(root, b, true);
                SetFloat(root.AddComponent<Health>(), "maxHealth", heavy ? 320f : 160f);
                var sentry = root.AddComponent<Sentry>();
                Wire(sentry, "head", FindDeep(vis, "Head"));
                Wire(sentry, "muzzle", FindDeep(vis, "Muzzle"));
                var lrGo = new GameObject("Tracer");
                lrGo.transform.SetParent(root.transform, false);
                var lr = lrGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = true; lr.positionCount = 2; lr.widthMultiplier = heavy ? 0.06f : 0.03f;
                lr.sharedMaterial = Mat("BS_Tracer"); lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;
                Wire(sentry, "tracer", lr);
                var lp = FindDeep(vis, "LightPoint");
                Wire(sentry, "statusLight", PointLight(lp != null ? lp : root.transform, new Color(0.3f, 1f, 0.4f), 1.2f, 1.5f));
                SetMask(sentry, "enemyMask", enemy);
                SetMask(sentry, "sightMask", envMask);
                SetMask(sentry, "splashMask", blast & ~(1 << LayerPlayer));
                if (heavy)
                {
                    SetFloat(sentry, "range", 22f); SetFloat(sentry, "fireRate", 1.1f); SetFloat(sentry, "damage", 70f);
                    SetFloat(sentry, "spreadDegrees", 1f); SetFloat(sentry, "knockback", 6f); SetInt(sentry, "ammo", 45);
                    SetFloat(sentry, "turnSpeed", 140f); SetEnum(sentry, "fireSound", (int)SoundId.ShootShotgun);
                    SetFloat(sentry, "muzzleFlashScale", 1.8f); SetBool(sentry, "splash", true); SetFloat(sentry, "splashRadius", 2.8f);
                }
                else { SetEnum(sentry, "fireSound", (int)SoundId.ShootSMG); }
                SetLayerRecursively(root, LayerBarricade);
                SavePrefab(root, heavy ? "Place_HeavyTurret" : "Place_Sentry");
            }
            // Estação médica
            {
                var root = PropRoot("MedStation", "BS_MedStation", LayerBarricade, out Transform vis, out Bounds b);
                SolidCollider(root, b, true);
                SetFloat(root.AddComponent<Health>(), "maxHealth", 220f);
                root.AddComponent<DestroyOnDeath>();
                var med = root.AddComponent<MedStation>();
                var lp = FindDeep(vis, "LightPoint");
                Wire(med, "pulseLight", PointLight(lp != null ? lp : root.transform, new Color(0.4f, 1f, 0.5f), 2.5f, 4f));
                Wire(med, "supply", FindDeep(vis, "Supply"));
                SetLayerRecursively(root, LayerBarricade);
                SavePrefab(root, "Place_MedStation");
            }
            // Isca sonora
            {
                var root = PropRoot("Decoy", "BS_Decoy", LayerBarricade, out Transform vis, out Bounds b);
                SolidCollider(root, b, false);
                SetFloat(root.AddComponent<Health>(), "maxHealth", 140f);
                var d = root.AddComponent<Decoy>();
                SetMask(d, "explosionMask", blast);
                var lp = FindDeep(vis, "LightPoint");
                Wire(d, "blinkLight", PointLight(lp != null ? lp : root.transform, new Color(1f, 0.15f, 0.1f), 3f, 2.5f));
                SetLayerRecursively(root, LayerBarricade);
                SavePrefab(root, "Place_Decoy");
            }

            // ---- dados (ordem = slots 1..0 da barra de construção) ----
            var defs = new (string file, string name, string desc, string prefab, int wave, int max, float cd, Vector3 foot, bool flat, Vector3 view)[]
            {
                ("Placeable_Barricade", "Barricada", "Bloqueia a passagem. Os zumbis param para quebrá-la.", "Barricade", 1, 3, 0.75f, new Vector3(1.3f, 0.7f, 0.3f), false, new Vector3(20f, -35f, 0f)),
                ("Placeable_Barrel", "Barril explosivo", "Atire nele quando a horda passar: explosão em área.", "ExplosiveBarrel", 1, 4, 1f, new Vector3(0.35f, 0.45f, 0.35f), false, new Vector3(20f, -30f, 0f)),
                ("Placeable_BarbedWire", "Arame farpado", "Deixa os zumbis lentos e fere quem atravessa.", "Place_BarbedWire", 2, 4, 2f, new Vector3(1.2f, 0.3f, 0.35f), true, new Vector3(20f, -30f, 0f)),
                ("Placeable_Sandbags", "Sacos de areia", "Muro baixo muito resistente.", "Place_Sandbags", 3, 3, 3f, new Vector3(1.35f, 0.45f, 0.45f), false, new Vector3(25f, -30f, 0f)),
                ("Placeable_Landmine", "Mina terrestre", "Explode quando um zumbi pisa nela.", "Place_Landmine", 3, 5, 3f, new Vector3(0.25f, 0.1f, 0.25f), true, new Vector3(45f, -30f, 0f)),
                ("Placeable_Sentry", "Torreta automática", "Atira sozinha nos zumbis próximos (munição limitada).", "Place_Sentry", 4, 2, 15f, new Vector3(0.45f, 0.5f, 0.45f), false, new Vector3(15f, -40f, 0f)),
                ("Placeable_SpikeTrap", "Armadilha de espinhos", "Golpe forte que prende quem pisa por alguns segundos.", "Place_SpikeTrap", 5, 4, 4f, new Vector3(0.6f, 0.1f, 0.6f), true, new Vector3(40f, -30f, 0f)),
                ("Placeable_MedStation", "Estação médica", "Cura você enquanto estiver por perto.", "Place_MedStation", 6, 1, 40f, new Vector3(0.38f, 0.35f, 0.3f), false, new Vector3(20f, -35f, 0f)),
                ("Placeable_Decoy", "Isca sonora", "Atrai os zumbis por 10 s e depois explode.", "Place_Decoy", 7, 2, 20f, new Vector3(0.2f, 0.15f, 0.12f), false, new Vector3(20f, -35f, 0f)),
                ("Placeable_HeavyTurret", "Torreta pesada", "Canhão lento com dano em área.", "Place_HeavyTurret", 9, 1, 30f, new Vector3(0.8f, 0.55f, 0.8f), false, new Vector3(15f, -40f, 0f)),
            };
            foreach (var d in defs)
            {
                string path = $"{DataDir}/{d.file}.asset";
                var data = AssetDatabase.LoadAssetAtPath<PlaceableData>(path);
                if (data == null) { data = ScriptableObject.CreateInstance<PlaceableData>(); AssetDatabase.CreateAsset(data, path); }
                data.displayName = d.name; data.description = d.desc;
                data.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{d.prefab}.prefab");
                data.unlockWave = d.wave; data.maxActive = d.max; data.cooldown = d.cd; data.footprint = d.foot; data.flat = d.flat;
                data.icon = CaptureIcon(data.prefab, "Icon_" + d.file, d.view);
                EditorUtility.SetDirty(data);
            }
        }

        static PlaceableData[] LoadPlaceables() => new[]
        {
            "Placeable_Barricade", "Placeable_Barrel", "Placeable_BarbedWire", "Placeable_Sandbags", "Placeable_Landmine",
            "Placeable_Sentry", "Placeable_SpikeTrap", "Placeable_MedStation", "Placeable_Decoy", "Placeable_HeavyTurret",
        }.Select(n => AssetDatabase.LoadAssetAtPath<PlaceableData>($"{DataDir}/{n}.asset")).ToArray();

        static void CreateZombie(ZombieConfig c, Action<GameObject, Transform> configure = null)
        {
            var root = new GameObject(c.prefab);
            var visual = InstantiateModel(c.model, root.transform);
            visual.name = "Visual";
            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ZombieControllerPath(c.model));
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, c.height * 0.5f, 0f);
            capsule.radius = c.radius;
            capsule.height = c.height;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = c.agentRadius;
            agent.height = c.height;
            agent.speed = c.speed;
            agent.acceleration = c.accel;
            agent.angularSpeed = 120f;   // o ZombieAI faz a rotação suave (updateRotation = false)
            agent.stoppingDistance = c.stopping;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            var health = root.AddComponent<Health>();
            SetFloat(health, "maxHealth", c.hp);

            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Logarithmic;
            voice.minDistance = 2f;
            voice.maxDistance = 22f;
            voice.dopplerLevel = 0f;

            var ragdoll = root.AddComponent<Ragdoll>();
            BuildRagdoll(visual.transform, c.ragdollScale, c.massScale, out Rigidbody[] bodies, out Collider[] cols, out Rigidbody pelvis);
            Wire(ragdoll, "animator", animator);
            WireArray(ragdoll, "bodies", bodies);
            WireArray(ragdoll, "colliders", cols);
            Wire(ragdoll, "pelvis", pelvis);

            var ai = root.AddComponent<ZombieAI>();
            SetString(ai, "variantName", c.variant);
            SetFloat(ai, "baseSpeed", c.speed);
            SetFloat(ai, "speedVariance", c.speedVar);
            SetFloat(ai, "animationReferenceSpeed", c.animRef);
            SetFloat(ai, "attackRange", c.range);
            SetFloat(ai, "attackDamage", c.damage);
            SetFloat(ai, "attackCooldown", c.cooldown);
            SetFloat(ai, "attackWindup", c.windup);
            SetFloat(ai, "maxKnockback", c.maxKnock);
            SetFloat(ai, "knockbackDamping", c.knockDamping);
            SetFloat(ai, "deathImpulse", c.deathImpulse);
            SetFloat(ai, "hitStun", c.hitStun);
            SetInt(ai, "scoreValue", c.score);
            SetMask(ai, "barricadeMask", 1 << LayerBarricade);
            Wire(ai, "voice", voice);
            Wire(ai, "animator", animator);
            Wire(ai, "ragdoll", ragdoll);
            Wire(ai, "visualRoot", visual.transform);
            Wire(ai, "mainCollider", capsule);
            WireArray(ai, "renderers", visual.GetComponentsInChildren<Renderer>());

            SetLayerRecursively(root, LayerEnemy);
            configure?.Invoke(root, visual.transform);
            SavePrefab(root, c.prefab);
        }

        /// <summary>Ragdoll a partir dos ossos do rig: caixas (pelve/tronco), esfera (cabeça), cápsulas (membros) + CharacterJoints.</summary>
        static void BuildRagdoll(Transform rig, float s, float massScale, out Rigidbody[] bodies, out Collider[] cols, out Rigidbody pelvisBody)
        {
            Transform B(string n) => FindDeep(rig, n);
            var bodyList = new List<Rigidbody>();
            var colList = new List<Collider>();

            Rigidbody Body(Transform t, float mass)
            {
                var rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass * massScale;
                rb.isKinematic = true;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.8f;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                bodyList.Add(rb);
                return rb;
            }

            int Dominant(Vector3 v)
            {
                Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
                return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
            }

            void Capsule(Transform bone, Transform child, float radius)
            {
                Vector3 local = bone.InverseTransformPoint(child.position);
                var c = bone.gameObject.AddComponent<CapsuleCollider>();
                c.direction = Dominant(local);
                c.center = local * 0.5f;
                c.radius = radius;
                c.height = local.magnitude + radius;
                colList.Add(c);
            }

            void Box(Transform bone, Vector3 worldCenter, Vector3 worldSize)
            {
                var c = bone.gameObject.AddComponent<BoxCollider>();
                c.center = bone.InverseTransformPoint(worldCenter);
                Vector3 size = Vector3.zero;
                size[Dominant(bone.InverseTransformDirection(Vector3.right))] = worldSize.x;
                size[Dominant(bone.InverseTransformDirection(Vector3.up))] = worldSize.y;
                size[Dominant(bone.InverseTransformDirection(Vector3.forward))] = worldSize.z;
                c.size = size;
                colList.Add(c);
            }

            void AddJoint(Transform bone, Rigidbody parent, float swing, float twistLow, float twistHigh)
            {
                var j = bone.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent;
                j.enableProjection = true;
                j.enablePreprocessing = false;
                j.lowTwistLimit = new SoftJointLimit { limit = twistLow };
                j.highTwistLimit = new SoftJointLimit { limit = twistHigh };
                j.swing1Limit = new SoftJointLimit { limit = swing };
                j.swing2Limit = new SoftJointLimit { limit = swing };
            }

            Transform hips = B("Hips"), spine = B("Spine"), neck = B("Neck"), head = B("Head");

            pelvisBody = Body(hips, 12f);
            Box(hips, hips.position + Vector3.up * 0.04f * s, new Vector3(0.34f, 0.22f, 0.24f) * s);

            var spineBody = Body(spine, 12f);
            float spineLen = Vector3.Distance(spine.position, neck.position);
            Box(spine, Vector3.Lerp(spine.position, neck.position, 0.5f), new Vector3(0.36f * s, spineLen, 0.24f * s));
            AddJoint(spine, pelvisBody, 25f, -15f, 15f);

            var headBody = Body(head, 5f);
            var hc = head.gameObject.AddComponent<SphereCollider>();
            Vector3 headUp = (head.position - neck.position).normalized;
            hc.center = head.InverseTransformPoint(head.position + headUp * 0.11f * s);
            hc.radius = 0.12f * s;
            colList.Add(hc);
            AddJoint(head, spineBody, 35f, -30f, 30f);

            foreach (string side in new[] { "L", "R" })
            {
                Transform ua = B("UpperArm_" + side), la = B("LowerArm_" + side), hand = B("Hand_" + side);
                Transform ul = B("UpperLeg_" + side), ll = B("LowerLeg_" + side), foot = B("Foot_" + side);

                var uaBody = Body(ua, 3f); Capsule(ua, la, 0.06f * s); AddJoint(ua, spineBody, 70f, -40f, 40f);
                var laBody = Body(la, 2f); Capsule(la, hand, 0.05f * s); AddJoint(la, uaBody, 50f, -60f, 10f);
                var ulBody = Body(ul, 7f); Capsule(ul, ll, 0.08f * s); AddJoint(ul, pelvisBody, 50f, -20f, 40f);
                Body(ll, 4f); Capsule(ll, foot, 0.065f * s); AddJoint(ll, ulBody, 45f, -70f, 5f);
            }

            bodies = bodyList.ToArray();
            cols = colList.ToArray();
        }

        static void CreateBarricadePrefab()
        {
            var root = new GameObject("Barricade");
            var visual = InstantiateModel("BS_Barricade", root.transform);
            visual.name = "Visual";
            Bounds b = LocalBounds(root);
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = b.center;
            obstacle.size = b.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            var health = root.AddComponent<Health>();
            SetFloat(health, "maxHealth", 200f);
            var barricade = root.AddComponent<Barricade>();
            Wire(barricade, "visual", visual.transform);
            SetLayerRecursively(root, LayerBarricade);
            SavePrefab(root, "Barricade");
        }

        static void CreateBarrelPrefab()
        {
            var root = new GameObject("ExplosiveBarrel");
            InstantiateModel("BS_Barrel", root.transform).name = "Visual";
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.47f, 0f);
            capsule.radius = 0.33f;
            capsule.height = 0.95f;
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = capsule.center;
            obstacle.radius = 0.36f;
            obstacle.height = 0.95f;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            var modifier = root.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            var health = root.AddComponent<Health>();
            SetFloat(health, "maxHealth", 30f);
            var barrel = root.AddComponent<ExplosiveBarrel>();
            SetMask(barrel, "affectMask", envMask | (1 << LayerEnemy) | (1 << LayerPlayer) | (1 << LayerBarricade));
            SetLayerRecursively(root, LayerEnv);
            SavePrefab(root, "ExplosiveBarrel");
        }

        static void CreatePostFxProfile()
        {
            string path = $"{SettingsDir}/BS_PostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.36f);
            vignette.smoothness.Override(0.45f);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.75f);
            color.contrast.Override(22f);
            color.saturation.Override(-12f);
            color.colorFilter.Override(new Color(0.93f, 0.97f, 1.04f));
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
        }

        // ================================================================== CENA

        static void SetupLighting()
        {
            // Luar frio e baixo, com sombras marcadas (contra-luz azulada).
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.72f, 0.95f);
            moon.intensity = 1.5f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.9f;
            moon.transform.rotation = Quaternion.Euler(42f, -150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.41f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.21f, 0.24f, 0.31f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.10f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.018f;
            RenderSettings.fogColor = new Color(0.07f, 0.09f, 0.13f);

            var volume = new GameObject("PostFX Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{SettingsDir}/BS_PostFX.asset");
        }

        static GameObject BuildArena(out Transform[] spawnPoints)
        {
            const float half = 20f;
            var arena = new GameObject("Arena");

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(arena.transform);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(half * 2f + 4f, 1f, half * 2f + 4f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = Mat("BS_Floor");

            Decal(arena.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.35f, 0.02f, half * 1.6f));
            Decal(arena.transform, new Vector3(0f, 0.01f, 0f), new Vector3(half * 1.6f, 0.02f, 0.35f));

            var walls = new GameObject("Walls").transform;
            walls.SetParent(arena.transform);
            for (int i = 0; i < 10; i++)
            {
                float p = -half + 2f + i * 4f;
                PlaceModel("BS_WallSegment", walls, new Vector3(p, 0f, half + 0.25f), 0f);
                PlaceModel("BS_WallSegment", walls, new Vector3(p, 0f, -half - 0.25f), 180f);
                PlaceModel("BS_WallSegment", walls, new Vector3(half + 0.25f, 0f, p), 90f);
                PlaceModel("BS_WallSegment", walls, new Vector3(-half - 0.25f, 0f, p), -90f);
            }

            var props = new GameObject("Props").transform;
            props.SetParent(arena.transform);
            PlaceModel("BS_WallSegment", props, new Vector3(-10f, 0f, 13f), 0f);
            PlaceModel("BS_WallSegment", props, new Vector3(11f, 0f, -13f), 0f);
            foreach (var c in new[] { new Vector3(-8f, 0f, 5f), new Vector3(-6.9f, 0f, 5.2f), new Vector3(-7.5f, 1f, 5.1f),
                                      new Vector3(9f, 0f, -6f), new Vector3(9f, 0f, -4.9f), new Vector3(7.9f, 0f, -6f),
                                      new Vector3(1f, 0f, 12f), new Vector3(-13f, 0f, -14f), new Vector3(14f, 0f, 9f) })
                PlaceModel("BS_Crate", props, c, UnityEngine.Random.Range(-15f, 15f));

            var hazards = new GameObject("ExplosiveBarrels").transform;
            hazards.SetParent(arena.transform);
            var barrelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/ExplosiveBarrel.prefab");
            foreach (var p in new[] { new Vector3(6f, 0f, 8f), new Vector3(6.7f, 0f, 8.6f), new Vector3(-10f, 0f, -8f),
                                      new Vector3(-9.3f, 0f, -8.7f), new Vector3(13f, 0f, 13f), new Vector3(-15f, 0f, 9f) })
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(barrelPrefab, hazards);
                b.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            }

            var barricades = new GameObject("Barricades").transform;
            var barricadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/Barricade.prefab");
            foreach (var (pos, yaw) in new[] { (new Vector3(-4f, 0f, -11f), 0f), (new Vector3(12f, 0f, 1f), 90f), (new Vector3(-13f, 0f, 2f), 90f) })
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(barricadePrefab, barricades);
                b.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            }

            var spawnRoot = new GameObject("SpawnPoints").transform;
            var list = new List<Transform>();
            float e = half - 2.5f;
            foreach (var pos in new[]
            {
                new Vector3(-14f, 0f, e), new Vector3(-5f, 0f, e), new Vector3(5f, 0f, e), new Vector3(14f, 0f, e),
                new Vector3(-14f, 0f, -e), new Vector3(-5f, 0f, -e), new Vector3(5f, 0f, -e), new Vector3(14f, 0f, -e),
                new Vector3(e, 0f, -8f), new Vector3(e, 0f, 8f), new Vector3(-e, 0f, -8f), new Vector3(-e, 0f, 8f),
            })
            {
                var sp = new GameObject($"Spawn_{list.Count:00}").transform;
                sp.SetParent(spawnRoot);
                sp.position = pos;
                list.Add(sp);
            }
            spawnPoints = list.ToArray();

            foreach (Transform t in arena.GetComponentsInChildren<Transform>())
            {
                if (t.GetComponentInParent<ExplosiveBarrel>() != null) continue;
                t.gameObject.layer = LayerEnv;
                t.gameObject.isStatic = true;
            }

            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << LayerEnv;
            arena.AddComponent<RuntimeNavMeshBaker>();
            return arena;
        }

        /// <summary>Lâmpadas de sódio quentes nos muros (algumas falhando) + giroflex vermelho de alarme.</summary>
        static void BuildLamps(Transform arena)
        {
            var root = new GameObject("Lights_Arena").transform;
            root.SetParent(arena, false);
            const float w = 19.85f;
            var lamps = new (Vector3 pos, Vector3 inward, bool flicker)[]
            {
                (new Vector3(-12f, 2.55f, w), Vector3.back, false), (new Vector3(5f, 2.55f, w), Vector3.back, true),
                (new Vector3(-5f, 2.55f, -w), Vector3.forward, false), (new Vector3(12f, 2.55f, -w), Vector3.forward, false),
                (new Vector3(w, 2.55f, -10f), Vector3.left, false), (new Vector3(w, 2.55f, 6f), Vector3.left, true),
                (new Vector3(-w, 2.55f, 10f), Vector3.right, false), (new Vector3(-w, 2.55f, -5f), Vector3.right, false),
            };
            int i = 0;
            foreach (var (pos, inward, flicker) in lamps)
            {
                var holder = new GameObject($"SodiumLamp_{i++}").transform;
                holder.SetParent(root, false);
                holder.SetPositionAndRotation(pos, Quaternion.LookRotation(inward));
                var housing = Primitive(holder, new Vector3(0f, 0.08f, 0.12f), new Vector3(0.55f, 0.16f, 0.32f), "BS_GunDark");
                housing.name = "Housing";
                var bulb = Primitive(holder, new Vector3(0f, -0.01f, 0.14f), new Vector3(0.42f, 0.05f, 0.22f), "BS_LampWarm");
                bulb.name = "Bulb";
                bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(holder, false);
                lightGo.transform.localPosition = new Vector3(0f, -0.5f, 0.8f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.62f, 0.3f);
                light.range = 14f;
                light.intensity = 11f;
                light.shadows = LightShadows.None;
                var fl = lightGo.AddComponent<LightFlicker>();
                SetEnum(fl, "mode", flicker ? (int)LightFlicker.Mode.Flicker : (int)LightFlicker.Mode.Steady);
                SetFloat(fl, "baseIntensity", 11f);
                Wire(fl, "emissiveBulb", bulb.GetComponent<MeshRenderer>());
            }

            // Giroflex de alarme no muro norte: tensão em vermelho varrendo a arena.
            var beacon = new GameObject("AlarmBeacon").transform;
            beacon.SetParent(root, false);
            beacon.position = new Vector3(0f, 3.05f, w - 0.1f);
            Primitive(beacon, Vector3.zero, new Vector3(0.3f, 0.12f, 0.3f), "BS_GunDark").name = "Base";
            var lens = Primitive(beacon, new Vector3(0f, 0.14f, 0f), new Vector3(0.22f, 0.18f, 0.22f), "BS_LampRed");
            lens.name = "Lens";
            lens.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var spotGo = new GameObject("Spot");
            spotGo.transform.SetParent(beacon, false);
            spotGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            spotGo.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.1f, 0.06f);
            spot.range = 30f;
            spot.spotAngle = 45f;
            spot.intensity = 30f;
            spot.shadows = LightShadows.None;
            var beaconFx = spotGo.AddComponent<LightFlicker>();
            SetEnum(beaconFx, "mode", (int)LightFlicker.Mode.Beacon);
            SetFloat(beaconFx, "baseIntensity", 30f);

            foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = LayerEnv;
        }

        static GameObject BuildPlayer(out PlayerController controller, out Transform cameraTarget, out Transform rearAnchor)
        {
            var player = new GameObject("Player") { tag = "Player" };

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f; cc.skinWidth = 0.05f;

            var visual = InstantiateModel("BS_Player", player.transform);
            visual.name = "Visual";
            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerControllerPath);
            // personagens alternativos com o MESMO esqueleto: troca só a malha/materiais (PlayerSkin, escolha no menu)
            var skin = player.AddComponent<PlayerSkin>();
            Wire(skin, "body", visual.GetComponentInChildren<SkinnedMeshRenderer>(true));
            WireArray(skin, "skins", PlayableSkins());
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            cameraTarget = new GameObject("CameraTarget").transform;
            cameraTarget.SetParent(player.transform, false);
            cameraTarget.localPosition = new Vector3(0f, 1.55f, 0f);

            var rearFire = new GameObject("RearFirePoint").transform;
            rearFire.SetParent(player.transform, false);
            rearFire.localPosition = new Vector3(0f, 1.3f, -0.45f);

            // Lanterna tática: legibilidade à frente + clima de sobrevivência noturna (presa ao pivô da arma, abaixo).
            var flashlight = new GameObject("Flashlight").AddComponent<Light>();
            flashlight.transform.SetParent(player.transform, false);
            flashlight.transform.localPosition = new Vector3(0.12f, 1.38f, 0.28f);
            flashlight.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            flashlight.type = LightType.Spot;
            flashlight.range = 22f;
            flashlight.spotAngle = 58f;
            flashlight.innerSpotAngle = 30f;
            flashlight.intensity = 30f;
            flashlight.color = new Color(1f, 0.95f, 0.85f);
            flashlight.shadows = LightShadows.Soft;

            rearAnchor = new GameObject("RearCamAnchor").transform;
            rearAnchor.SetParent(player.transform, false);
            rearAnchor.localPosition = new Vector3(0f, 1.7f, -0.2f);

            // Pivô da arma (posicionado a cada frame pelo PlayerWeaponRig) + soquete onde os modelos são instanciados.
            var weaponPivot = new GameObject("WeaponPivot").transform;
            weaponPivot.SetParent(player.transform, false);
            weaponPivot.localPosition = new Vector3(0.1f, 1.3f, 0.35f);
            var socket = new GameObject("WeaponSocket").transform;
            socket.SetParent(weaponPivot, false);
            // Lanterna montada na arma, à frente do cano: segue a mira e não projeta a sombra da própria arma/braços
            // no chão (no peito, atrás da arma, gerava uma "silhueta" gigante dentro do cone).
            flashlight.transform.SetParent(weaponPivot, false);
            flashlight.transform.localPosition = new Vector3(0f, 0.03f, 0.75f);
            flashlight.transform.localRotation = Quaternion.Euler(3f, 0f, 0f);
            flashlight.shadowNearPlane = 0.35f;

            var health = player.AddComponent<Health>();
            SetFloat(health, "maxHealth", 100f);
            SetFloat(health, "invulnerabilityTime", 0.6f);
            player.AddComponent<PlayerHealth>();

            int aimMask = envMask | (1 << LayerEnemy);
            controller = player.AddComponent<PlayerController>();
            Wire(controller, "cameraTarget", cameraTarget);
            Wire(controller, "rearFirePoint", rearFire);
            SetMask(controller, "aimMask", aimMask);

            var weapons = new[] { "Weapon_Pistol", "Weapon_Uzi", "Weapon_Shotgun", "Weapon_Rifle", "Weapon_LMG" }
                .Select(n => AssetDatabase.LoadAssetAtPath<WeaponData>($"{DataDir}/{n}.asset")).ToArray();
            var weaponSystem = player.AddComponent<WeaponSystem>();
            WireArray(weaponSystem, "loadout", weapons);
            Wire(weaponSystem, "weaponSocket", socket);
            Wire(weaponSystem, "projectilePrefab", AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/Projectile.prefab").GetComponent<Projectile>());
            Wire(weaponSystem, "aimProvider", controller);
            SetMask(weaponSystem, "hitMask", aimMask);

            var anim = player.AddComponent<PlayerAnimator>();
            Wire(anim, "animator", animator);
            Wire(anim, "controller", controller);
            var aimRig = player.AddComponent<PlayerAimRig>();
            Wire(aimRig, "controller", controller);
            Wire(aimRig, "spine", FindDeep(visual.transform, "Spine"));
            Wire(aimRig, "head", FindDeep(visual.transform, "Neck"));
            SetFloat(aimRig, "spineWeight", 0.55f);
            SetFloat(aimRig, "headWeight", 0.35f);

            var weaponRig = player.AddComponent<PlayerWeaponRig>();
            Wire(weaponRig, "controller", controller);
            Wire(weaponRig, "weapons", weaponSystem);
            Wire(weaponRig, "shellMaterial", Mat("BS_BarrelRed"));
            Wire(weaponRig, "weaponPivot", weaponPivot);
            foreach (string bone in new[] { "Chest", "Neck", "Head" })
                Wire(weaponRig, bone.ToLowerInvariant(), FindDeep(visual.transform, bone));
            foreach (string side in new[] { "R", "L" })
            {
                Wire(weaponRig, "upperArm" + side, FindDeep(visual.transform, "UpperArm_" + side));
                Wire(weaponRig, "lowerArm" + side, FindDeep(visual.transform, "LowerArm_" + side));
                Wire(weaponRig, "hand" + side, FindDeep(visual.transform, "Hand_" + side));
            }

            if (tdMode) return player;                                    // modo Defesa: TDBuildSystem entra no BuildTowerDefense
            var placer = player.AddComponent<PlacementSystem>();
            WireArray(placer, "items", LoadPlaceables());
            Wire(placer, "controller", controller);
            SetMask(placer, "blockingMask", envMask | (1 << LayerEnemy) | (1 << LayerBarricade));
            SetMask(placer, "flatBlockingMask", envMask | (1 << LayerBarricade));
            Wire(placer, "ghostValid", Mat("BS_GhostValid"));
            Wire(placer, "ghostInvalid", Mat("BS_GhostInvalid"));

            SetLayerRecursively(player, LayerPlayer);
            var obstacle = player.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = new Vector3(0f, 0.9f, 0f);
            obstacle.radius = 0.45f;
            obstacle.height = 1.8f;
            obstacle.carving = false;
            return player;
        }

        static Camera BuildMainCamera(Transform cameraTarget, PlayerController controller)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.transform.position = new Vector3(0.85f, 2.2f, -4f);

            var vcamGo = new GameObject("PlayerFollowCamera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Follow = cameraTarget;
            vcam.Lens.FieldOfView = 60f;
            vcam.Lens.NearClipPlane = 0.1f;
            vcam.Lens.FarClipPlane = 200f;

            var follow = vcamGo.AddComponent<CinemachineThirdPersonFollow>();
            follow.ShoulderOffset = new Vector3(0.62f, 0.3f, 0f);
            follow.VerticalArmLength = 0.45f;
            follow.CameraSide = 1f;
            follow.CameraDistance = 3.3f;   // valores iniciais; o TacticalCamera assume no Awake
            follow.Damping = new Vector3(0.1f, 0.25f, 0.3f);
            follow.AvoidObstacles.Enabled = true;
            follow.AvoidObstacles.CollisionFilter = 1 << LayerEnv;
            follow.AvoidObstacles.CameraRadius = 0.2f;
            follow.AvoidObstacles.DampingIntoCollision = 0.05f;
            follow.AvoidObstacles.DampingFromCollision = 0.4f;

            vcamGo.AddComponent<CinemachineImpulseListener>();   // recebe o screen shake do CameraJuice
            var tactical = vcamGo.AddComponent<TacticalCamera>();  // perfis explorar / mirar / sprint / agachado
            Wire(tactical, "player", controller);
            return cam;
        }

        static RearViewCamera BuildRearCamera(Transform anchor, Transform yawSource)
        {
            var go = new GameObject("RearCamera");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.cullingMask = ~((1 << LayerPlayer) | (1 << LayerUI));
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 60f;
            cam.depth = -10f;
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderShadows = false;
            urp.renderPostProcessing = false;
            urp.antialiasing = AntialiasingMode.None;

            var rear = go.AddComponent<RearViewCamera>();
            SetBool(rear, "mirrorEnabled", MirrorEnabled);
            Wire(rear, "rearCamera", cam);
            Wire(rear, "anchor", anchor);
            Wire(rear, "yawSource", yawSource);
            return rear;
        }

        static void BuildManagers()
        {
            var managers = new GameObject("_Managers");
            managers.AddComponent<GameManager>();
            managers.AddComponent<SoundManager>().EditorSetSounds(LoadSoundDefinitions());

            var vfx = managers.AddComponent<VFXManager>();
            var so = new SerializedObject(vfx);
            var list = so.FindProperty("effects");
            var entries = new (VfxId id, string prefab, int pool)[]
            {
                (VfxId.BloodSplatter, "VFX_BloodSplatter", 24), (VfxId.BloodBurst, "VFX_BloodBurst", 10),
                (VfxId.ImpactDust, "VFX_ImpactDust", 16), (VfxId.MuzzleFlash, "VFX_MuzzleFlash", 6), (VfxId.Explosion, "VFX_Explosion", 4),
            };
            list.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("id").enumValueIndex = (int)entries[i].id;
                el.FindPropertyRelative("prefab").objectReferenceValue = LoadVfx(entries[i].prefab);
                el.FindPropertyRelative("poolSize").intValue = entries[i].pool;
            }
            so.FindProperty("decalMaterial").objectReferenceValue = Mat("BS_BloodDecal");
            so.FindProperty("groundMask").intValue = 1 << LayerEnv;
            so.FindProperty("shellPrefab").objectReferenceValue = LoadVfx("VFX_Shells");
            so.ApplyModifiedPropertiesWithoutUndo();

            var juice = managers.AddComponent<CameraJuice>();
            Wire(juice, "weaponImpulse", ImpulseSource(managers.transform, "Impulse_Weapon", CinemachineImpulseDefinition.ImpulseShapes.Recoil, 0.12f));
            Wire(juice, "explosionImpulse", ImpulseSource(managers.transform, "Impulse_Explosion", CinemachineImpulseDefinition.ImpulseShapes.Explosion, 0.5f));
        }

        static CinemachineImpulseSource ImpulseSource(Transform parent, string name, CinemachineImpulseDefinition.ImpulseShapes shape, float duration)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<CinemachineImpulseSource>();
            src.ImpulseDefinition.ImpulseShape = shape;
            src.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            src.ImpulseDefinition.ImpulseDuration = duration;
            src.DefaultVelocity = Vector3.down;
            EditorUtility.SetDirty(src);
            return src;
        }

        static void BuildSpawner(Transform player, Transform[] spawnPoints)
        {
            var spawner = new GameObject("WaveSpawner").AddComponent<WaveSpawner>();
            Wire(spawner, "player", player);
            WireArray(spawner, "spawnPoints", spawnPoints);
            var so = new SerializedObject(spawner);
            var list = so.FindProperty("variants");
            var variants = new (string prefab, float weight, float perWave, int minWave)[]
            {
                // prefab, peso, peso extra por onda, onda mínima
                ("Zombie", 1f, 0f, 1), ("ZombieRunner", 0.3f, 0.1f, 2), ("ZombieBloater", 0.15f, 0.06f, 3),
                ("ZombieTank", 0.1f, 0.05f, 4), ("ZombieSpitter", 0.15f, 0.06f, 5),
            };
            list.arraySize = variants.Length;
            for (int i = 0; i < variants.Length; i++)
            {
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{variants[i].prefab}.prefab").GetComponent<ZombieAI>();
                el.FindPropertyRelative("weight").floatValue = variants[i].weight;
                el.FindPropertyRelative("weightPerWave").floatValue = variants[i].perWave;
                el.FindPropertyRelative("minWave").intValue = variants[i].minWave;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // modo LIVRE: os mesmos zumbis viram itens da 2ª página do modo construção (Z) — índice = variante acima
            var zombieDefs = new (string name, string desc)[]
            {
                ("Zumbi", "O morto comum: lento, mas nunca para."),
                ("Corredor", "Rápido e magro: chega antes que você recarregue."),
                ("Inchado", "Explode quando morre ou quando te alcança."),
                ("Tanque", "Enorme e resistente: derruba barricadas."),
                ("Cuspidor", "Fica longe e cospe ácido."),
            };
            var zombieItems = new List<Object>();
            for (int i = 0; i < variants.Length && i < zombieDefs.Length; i++)
            {
                string path = $"{DataDir}/Placeable_Z_{variants[i].prefab}.asset";
                var data = AssetDatabase.LoadAssetAtPath<PlaceableData>(path);
                if (data == null) { data = ScriptableObject.CreateInstance<PlaceableData>(); AssetDatabase.CreateAsset(data, path); }
                data.displayName = zombieDefs[i].name; data.description = zombieDefs[i].desc;
                data.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{variants[i].prefab}.prefab");
                data.zombieVariant = i; data.placeRange = 30f; data.unlockWave = 1; data.maxActive = 99; data.cooldown = 0.15f;
                data.footprint = new Vector3(0.25f, 0.85f, 0.25f); data.flat = false; data.placeSound = SoundId.ZombieGrowl;
                data.icon = CaptureIcon(data.prefab, "Icon_Z_" + variants[i].prefab, new Vector3(8f, 160f, 0f));
                EditorUtility.SetDirty(data);
                zombieItems.Add(data);
            }
            var placer = player.GetComponent<PlacementSystem>();
            if (placer != null) WireArray(placer, "zombieItems", zombieItems.ToArray());
        }


        // ================================================================== FLORESTA PÓS-APOCALÍPTICA

        /// <summary>Mesma estrada do gerador do Blender (bs_environment.py → ROAD_UNITY), em coordenadas XZ da Unity.</summary>
        static readonly Vector2[] Road =
        {
            new Vector2(-75f, -10f), new Vector2(-45f, -5f), new Vector2(-20f, 4f), new Vector2(4f, 11f),
            new Vector2(28f, 6f), new Vector2(50f, -4f), new Vector2(75f, -14f),
        };
        static readonly Vector3 RuinPos = new Vector3(-20f, 0f, -18f);
        static readonly Vector3 OverpassPos = new Vector3(30f, 0f, 6f);
        static MeshCollider terrainCollider;

        /// <summary>
        /// Colisor de objeto de cenário. Box = colisor com o FORMATO DA MALHA (MeshCollider estático por peça): uma caixa do
        /// tamanho total do modelo criava paredes invisíveis (poste caído = laje da largura da cruzeta atravessando a estrada,
        /// cerca quebrada fechando os vãos, pedra com quinas no ar). Trunk = cápsula só no tronco (copa sem colisão).
        /// </summary>
        enum Col { None, Trunk, Box, Mesh }

        /// <summary>MeshCollider em cada malha do modelo (estático, côncavo: exato para carro, player, tiros e NavMesh).</summary>
        static void MeshColliders(GameObject holder)
        {
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        [MenuItem("Blindspot/Build Apocalyptic Forest Scene", priority = 1)]
        public static void BuildForestScene() => BuildOutdoorScene(false);

        [MenuItem("Blindspot/Build Snow Forest Scene", priority = 2)]
        public static void BuildSnowScene() => BuildOutdoorScene(true);

        [MenuItem("Blindspot/Build ALL (Menu + Floresta + Neve + Vale da Mina)", priority = 20)]
        public static void BuildAllScenes()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Blindspot] Saia do Play Mode antes de montar a cena."); return; }
            BuildOutdoorScene(false);
            BuildOutdoorScene(true);
            BuildQuarryScene();
            BuildMainMenuScene();
        }

        /// <summary>Sufixo dos modelos do cenário ("" floresta, "_Snow" inverno) — usado por PlaceEnv/BuildForest.</summary>
        static string envSuffix = "";

        /// <summary>Floresta pós-apocalíptica (golden hour) ou a mesma região coberta de neve (fim de tarde gelado).</summary>
        static void BuildOutdoorScene(bool snow)
        {
            if (Application.isPlaying) { Debug.LogWarning("[Blindspot] Saia do Play Mode antes de montar a cena."); return; }

            BackupArenaScene();
            PrepareAssets();
            CreateForestPostFx();
            CreateSnowPostFx();
            CreateLightShaftAssets();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            envSuffix = snow ? "_Snow" : "";
            try
            {
                var sun = snow ? SetupSnowLighting() : SetupForestLighting();
                var env = BuildForest(sun, snow, out Transform[] spawnPoints);
                var player = BuildPlayer(out PlayerController controller, out Transform cameraTarget, out Transform rearAnchor);
                player.transform.SetPositionAndRotation(GroundPoint(new Vector3(0f, 0f, -2f)), Quaternion.Euler(0f, 15f, 0f));
                var flashlight = FindDeep(player.transform, "Flashlight");
                if (flashlight != null) flashlight.GetComponent<Light>().enabled = snow;   // neve ao entardecer: lanterna ligada
                if (snow) BuildSnowfall(player.transform);

                var mainCam = BuildMainCamera(cameraTarget, controller);
                mainCam.clearFlags = CameraClearFlags.Skybox;
                mainCam.farClipPlane = 260f;
                SetupAtmosphere(sun, snow ? AtmosKind.Snow : AtmosKind.Forest, mainCam);   // nuvens, translucidez, bruma, partículas
                var rearView = BuildRearCamera(rearAnchor, player.transform);
                BuildHud(player.GetComponent<WeaponSystem>(), rearView);
                Wire(controller, "mainCamera", mainCam);
                Wire(controller, "rearView", rearView);

                BuildManagers();
                BuildAmbience(snow ? "Amb_Snow" : "Amb_Forest", snow ? SoundId.AmbWolf : SoundId.AmbCrow, 0.4f, true);
                BuildSpawner(player.transform, spawnPoints);
                BuildVehicles(player, mainCam);
                string path = snow ? SnowScenePath : ForestScenePath;
                BakeNavMesh(env, path.Replace(".unity", "_NavMesh.asset"));

                EditorSceneManager.SaveScene(scene, path);
                CaptureThumbnail(mainCam, snow ? "Thumb_Snow" : "Thumb_Forest");
                UpdateBuildSettings();
                Selection.activeGameObject = player;
                Debug.Log("[Blindspot] Cena montada: " + path + " — aperte Play!");
            }
            finally { envSuffix = ""; }
        }

        /// <summary>Fundo em loop do mapa (Audio/Ambience, estéreo em streaming) + sons distantes ocasionais (corvo/lobo).</summary>
        static void BuildAmbience(string bedName, SoundId distant, float volume, bool distantSounds)
        {
            string path = $"{Root}/Audio/Ambience/{bedName}.wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogWarning("[Blindspot] Ambiência ausente (rode build_ambience() do freesound_sfx.py): " + path); return; }
            var st = importer.defaultSampleSettings;
            st.loadType = AudioClipLoadType.Streaming; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = 0.45f;
            importer.defaultSampleSettings = st; importer.forceToMono = false; importer.loadInBackground = true;
            importer.SaveAndReimport();
            var amb = new GameObject("Ambience").AddComponent<AmbientAudio>();
            Wire(amb, "bed", AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            SetFloat(amb, "bedVolume", volume);
            SetBool(amb, "playDistant", distantSounds);
            SetEnum(amb, "distantSound", (int)distant);
        }

        /// <summary>Menu primeiro (índice 0), depois os mapas jogáveis e as cenas de teste que existirem.</summary>
        static void UpdateBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (string p in new[] { MenuScenePath, ForestScenePath, SnowScenePath, QuarryScenePath, ScenePath, ArenaBackupPath })
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null) list.Add(new EditorBuildSettingsScene(p, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ================================================================== MENU PRINCIPAL

        [MenuItem("Blindspot/Build Main Menu", priority = 3)]
        public static void BuildMainMenuScene()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Blindspot] Saia do Play Mode antes de montar a cena."); return; }
            PrepareAssets();
            CreateSnowPostFx();
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // ---- Fundo 3D vivo: orla da floresta congelada ao entardecer, horda parada na névoa ----
            SetupAtmosphere(SetupSnowLighting(), AtmosKind.Menu, null);
            BuildAmbience("Amb_Snow", SoundId.AmbWolf, 0.28f, false);    // só o vento (o menu não tem SoundManager)
            var backdrop = new GameObject("Backdrop").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground"; ground.transform.SetParent(backdrop, false);
            ground.transform.localScale = new Vector3(14f, 1f, 14f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = Mat("BS_Snow");
            envSuffix = "_Snow";
            try
            {
                var rng = new System.Random(7);
                float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
                string[] pines = { "BS_Pine_A", "BS_Pine_B", "BS_Pine_C" };
                for (int i = 0; i < 46; i++)                              // paredão de pinheiros em arco atrás da cena
                {
                    float a = Rnd(-1.25f, 1.25f), r = Rnd(16f, 34f);
                    PlaceEnv(rng.NextDouble() < 0.18 ? "BS_DeadTree" : pines[rng.Next(3)], backdrop, new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r + 4f), Rnd(0f, 360f), Rnd(0.9f, 1.35f), Col.None, sink: 0.1f);
                }
                PlaceEnv("BS_RuinBuilding", backdrop, new Vector3(-9f, 0f, 22f), 200f, 1f, Col.None, sink: 0.1f);
                PlaceEnv("BS_CarWreck_A", backdrop, new Vector3(4.5f, 0f, 9f), -62f, 1f, Col.None, sink: 0.1f);
                PlaceEnv("BS_PowerPole", backdrop, new Vector3(7f, 0f, 15f), 0f, 1f, Col.None, new Vector3(4f, 20f, -6f));
                PlaceEnv("BS_FenceBroken", backdrop, new Vector3(-3.5f, 0f, 7f), 15f, 1f, Col.None);
                foreach (var (p, s) in new[] { (new Vector3(-5f, 0f, 5f), 1.2f), (new Vector3(2f, 0f, 12f), 1.5f), (new Vector3(9f, 0f, 6f), 0.9f) })
                    PlaceEnv("BS_IceRock", backdrop, p, Rnd(0f, 360f), s, Col.None, sink: 0.2f);
                for (int i = 0; i < 40; i++)
                    PlaceEnv(rng.NextDouble() < 0.5 ? "BS_SnowDrift_A" : "BS_SnowDrift_B", backdrop, new Vector3(Rnd(-14f, 14f), 0f, Rnd(2f, 26f)), Rnd(0f, 360f), Rnd(0.7f, 1.5f), Col.None, sink: 0.12f);
                for (int i = 0; i < 90; i++)
                    PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Grass_A" : "BS_Grass_B", backdrop, new Vector3(Rnd(-12f, 12f), 0f, Rnd(1f, 20f)), Rnd(0f, 360f), Rnd(0.8f, 1.5f), Col.None, sink: 0.02f);
            }
            finally { envSuffix = ""; }

            // horda imóvel na névoa, encarando a câmera
            foreach (var (model, pos, yaw) in new[] { ("BS_Zombie", new Vector3(1.6f, 0f, 11f), 188f), ("BS_ZombieRunner", new Vector3(-2.4f, 0f, 14f), 168f),
                                                      ("BS_ZombieTank", new Vector3(5.5f, 0f, 17f), 205f), ("BS_Zombie", new Vector3(-6.5f, 0f, 18f), 160f) })
            {
                var z = InstantiateModel(model, backdrop);
                z.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                var anim = z.GetComponent<Animator>() ?? z.AddComponent<Animator>();
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ZombieControllerPath(model));
                anim.applyRootMotion = false;
            }

            // tambor em chamas: único ponto quente contra o frio (contraste quente/frio)
            var fire = PlaceModel("BS_Barrel", backdrop, new Vector3(-2f, 0f, 6.5f), 0f);
            var fireLight = new GameObject("FireLight").AddComponent<Light>();
            fireLight.transform.SetParent(fire.transform, false);
            fireLight.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            fireLight.type = LightType.Point; fireLight.color = new Color(1f, 0.55f, 0.22f); fireLight.intensity = 6f; fireLight.range = 9f;
            fireLight.shadows = LightShadows.Soft;
            fireLight.gameObject.AddComponent<LightFlicker>();

            // personagem escolhido (seção PERSONAGEM): de pé à direita, virado para a câmera, no idle do player.
            // O PlayerSkin troca só malha/materiais (todos os jogáveis têm o mesmo esqueleto).
            var hero = InstantiateModel("BS_Player", backdrop);
            hero.name = "CharacterPreview";
            hero.transform.SetPositionAndRotation(new Vector3(1.65f, 0f, 1.1f), Quaternion.Euler(0f, 210f, 0f));
            // luz quente fraca vinda do lado do tambor em chamas: sem ela o personagem vira silhueta contra a neve
            var heroLight = new GameObject("CharacterLight").AddComponent<Light>();
            heroLight.transform.SetParent(backdrop, false);
            heroLight.transform.position = new Vector3(0.6f, 1.7f, -0.2f);
            heroLight.type = LightType.Point; heroLight.color = new Color(1f, 0.72f, 0.5f); heroLight.intensity = 2.2f; heroLight.range = 3.6f;
            heroLight.shadows = LightShadows.None;
            var heroAnim = hero.GetComponent<Animator>() ?? hero.AddComponent<Animator>();
            heroAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerControllerPath);
            heroAnim.applyRootMotion = false;
            var heroSkin = hero.AddComponent<PlayerSkin>();
            Wire(heroSkin, "body", hero.GetComponentInChildren<SkinnedMeshRenderer>(true));
            WireArray(heroSkin, "skins", PlayableSkins());

            // câmera do menu com pós-processamento + neve caindo
            var camGo = new GameObject("MenuCamera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox; cam.fieldOfView = 50f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(-1.5f, 1.75f, -3.5f), Quaternion.Euler(4f, 8f, 0f));
            camGo.AddComponent<MenuCameraDrift>();
            BuildSnowfall(camGo.transform);

            BuildMenuUi(heroSkin);

            EditorSceneManager.SaveScene(scene, MenuScenePath);
            UpdateBuildSettings();
            Debug.Log("[Blindspot] Menu montado: " + MenuScenePath + " (índice 0 no Build Settings).");
        }

        static void CreateEventSystem() => AddUiInputModule(new GameObject("EventSystem", typeof(EventSystem)));

        /// <summary>
        /// Módulo de UI do Input System. Montando várias cenas na mesma execução, o asset de ações padrão da cena anterior
        /// já foi descartado e AssignDefaultActions lança exceção — sem ações atribuídas o módulo cria as padrão em runtime.
        /// </summary>
        static void AddUiInputModule(GameObject es)
        {
            var module = es.AddComponent<InputSystemUIInputModule>();
            try { module.AssignDefaultActions(); }
            catch (InvalidOperationException) { module.actionsAsset = null; }
        }

        /// <summary>Personagens jogáveis (índice salvo em PlayerPrefs "Blindspot.Character"): 0 = o próprio BS_Player.
        /// Novo personagem = FBX com o MESMO esqueleto (PLAYER_JOINTS) + entrada aqui e em <see cref="Characters"/>.</summary>
        static GameObject[] PlayableSkins() => new GameObject[] { null, LoadModel("BS_PlayerCommando") };

        static readonly (string name, string desc)[] Characters =
        {
            ("SOBREVIVENTE", "Jaqueta, colete e mochila: o equipamento de quem ficou para trás."),
            ("SARGENTO LOBO", "Veterano de selva: regata, cartucheira, faca na coxa e cicatriz na sobrancelha."),
        };

        static void BuildMenuUi(PlayerSkin characterPreview)
        {
            var canvasGo = new GameObject("MenuUI", typeof(RectTransform)) { layer = LayerUI };
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;
            CreateEventSystem();

            // véu escuro da esquerda para a direita (legibilidade do texto sobre o fundo 3D)
            var veilTex = MakeTexture("T_MenuVeil", (x, y) => Mathf.Clamp01(0.92f - (x + 1f) * 0.42f));
            var veil = Stretch("Veil", root).gameObject.AddComponent<RawImage>();
            veil.texture = veilTex; veil.color = new Color(0.02f, 0.03f, 0.05f, 1f); veil.raycastTarget = false;

            var title = Txt(Rect("Title", root, TopLeft, TopLeft, TopLeft, new Vector2(110f, -110f), new Vector2(1100f, 150f)), "BLINDSPOT", 128, TextAnchor.UpperLeft, Color.white);
            title.fontStyle = FontStyle.Bold;
            Txt(Rect("Subtitle", root, TopLeft, TopLeft, TopLeft, new Vector2(116f, -262f), new Vector2(900f, 40f)), "SOBREVIVA À HORDA", 30, TextAnchor.UpperLeft, Palette["BS_Hazard"]).fontStyle = FontStyle.Bold;
            Img(Rect("Rule", root, TopLeft, TopLeft, TopLeft, new Vector2(116f, -312f), new Vector2(120f, 4f)), Palette["BS_Hazard"]);
            // ---- abas de modo: ONDAS (sobrevivência) / DEFESA (tower defense) ----
            var menu = canvasGo.AddComponent<MainMenu>();
            var so = new SerializedObject(menu);
            var modeNames = new[] { ("ONDAS", "Sobreviva à horda que vem de todos os lados."), ("DEFESA", "Construa torres e segure os mortos na trilha, com a arma na mão."),
                ("LIVRE", "Sem zumbis e com tudo liberado: dirija, explore, construa à vontade e coloque zumbis onde quiser.") };
            var modeList = so.FindProperty("modes");
            modeList.arraySize = modeNames.Length;
            var groups = new Transform[modeNames.Length];
            for (int i = 0; i < modeNames.Length; i++)
            {
                var tab = Rect("Tab_" + modeNames[i].Item1, root, TopLeft, TopLeft, TopLeft, new Vector2(116f + i * 250f, -400f), new Vector2(230f, 54f));
                var tabBg = Img(tab, new Color(1f, 1f, 1f, 0.1f));
                tabBg.raycastTarget = true;
                var tabButton = tab.gameObject.AddComponent<Button>();
                tabButton.targetGraphic = tabBg;
                var tabLabel = Txt(Stretch("Label", tab), modeNames[i].Item1, 26, TextAnchor.MiddleCenter, Color.white);
                var group = new GameObject("Mode_" + modeNames[i].Item1, typeof(RectTransform)).transform;
                group.SetParent(root, false);
                ((RectTransform)group).anchorMin = Vector2.zero; ((RectTransform)group).anchorMax = Vector2.one;
                ((RectTransform)group).offsetMin = Vector2.zero; ((RectTransform)group).offsetMax = Vector2.zero;
                Txt(Rect("ModeDesc", group, TopLeft, TopLeft, TopLeft, new Vector2(118f, -466f), new Vector2(1100f, 30f)), modeNames[i].Item2, 20, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.7f));
                groups[i] = group;
                var el = modeList.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("button").objectReferenceValue = tabButton;
                el.FindPropertyRelative("background").objectReferenceValue = tabBg;
                el.FindPropertyRelative("label").objectReferenceValue = tabLabel;
                el.FindPropertyRelative("group").objectReferenceValue = group.gameObject;
            }
            Txt(Rect("DefenseKeys", groups[1], BottomLeft, BottomLeft, BottomLeft, new Vector2(116f, 140f), new Vector2(1300f, 26f)),
                "B construir torre  ·  E upgrades/vender  ·  G iniciar onda  ·  H início automático  ·  T velocidade 2×", 18, TextAnchor.LowerLeft, new Color(1f, 0.85f, 0.4f, 0.8f));
            Txt(Rect("FreeKeys", groups[2], BottomLeft, BottomLeft, BottomLeft, new Vector2(116f, 140f), new Vector2(1300f, 26f)),
                "B construir (tudo liberado, sem limite)  ·  Z colocar zumbis  ·  TAB troca itens/zumbis  ·  F dirigir  ·  V câmera", 18, TextAnchor.LowerLeft, new Color(1f, 0.85f, 0.4f, 0.8f));

            var maps = new (string scene, string name, string desc, string thumb, Color fallback, int mode)[]
            {
                ("Scene_ApocalypticForest", "FLORESTA PÓS-APOCALÍPTICA", "Fim de tarde dourado, ruínas tomadas pelo mato.", "Thumb_Forest", new Color(0.42f, 0.36f, 0.22f), 0),
                ("Scene_SnowForest", "FLORESTA CONGELADA", "Nevasca ao entardecer. Gelo, névoa e silêncio.", "Thumb_Snow", new Color(0.55f, 0.62f, 0.72f), 0),
                ("Scene_TD_ValeDaMina", "VALE DA MINA", "Pedreira ao pôr do sol. Os mortos saem da mina e seguem os trilhos.", "Thumb_Quarry", new Color(0.62f, 0.44f, 0.31f), 1),
                ("Scene_ApocalypticForest", "FLORESTA PÓS-APOCALÍPTICA", "Livre: carros, armas e construções à vontade.", "Thumb_Forest", new Color(0.42f, 0.36f, 0.22f), 2),
                ("Scene_SnowForest", "FLORESTA CONGELADA", "Livre: a nevasca só para você (e os zumbis que colocar).", "Thumb_Snow", new Color(0.55f, 0.62f, 0.72f), 2),
            };
            var list = so.FindProperty("maps");
            list.arraySize = maps.Length;
            var slotInMode = new int[modeNames.Length];
            for (int i = 0; i < maps.Length; i++)
            {
                var m = maps[i];
                int slotIndex = slotInMode[m.mode]++;
                var card = Rect("Card_" + m.thumb, groups[m.mode], TopLeft, TopLeft, TopLeft, new Vector2(116f + slotIndex * 580f, -510f), new Vector2(540f, 380f));
                var border = Img(card, new Color(1f, 1f, 1f, 0.15f));
                border.raycastTarget = true;
                var pic = Stretch("Thumb", card, 5f);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/{m.thumb}.png");
                var picImg = Img(pic, sprite != null ? Color.white : m.fallback);
                picImg.sprite = sprite; picImg.preserveAspect = false; picImg.raycastTarget = false;
                var shade = Rect("Shade", card, BottomLeft, new Vector2(1f, 0f), BottomLeft, Vector2.zero, new Vector2(0f, 150f));
                shade.offsetMin = new Vector2(5f, 5f); shade.offsetMax = new Vector2(-5f, 150f);
                Img(shade, new Color(0f, 0f, 0f, 0.72f)).raycastTarget = false;
                Txt(Rect("Name", card, BottomLeft, BottomLeft, BottomLeft, new Vector2(26f, 92f), new Vector2(500f, 40f)), m.name, 28, TextAnchor.LowerLeft, Color.white).fontStyle = FontStyle.Bold;
                Txt(Rect("Desc", card, BottomLeft, BottomLeft, BottomLeft, new Vector2(26f, 56f), new Vector2(500f, 30f)), m.desc, 18, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.75f));
                Txt(Rect("Play", card, BottomLeft, BottomLeft, BottomLeft, new Vector2(26f, 18f), new Vector2(300f, 30f)), m.mode == 1 ? "DEFENDER  ▶" : m.mode == 2 ? "EXPLORAR  ▶" : "JOGAR  ▶", 22, TextAnchor.LowerLeft, Palette["BS_Hazard"]).fontStyle = FontStyle.Bold;
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = border;
                var colors = button.colors; colors.highlightedColor = Color.white; colors.pressedColor = new Color(0.8f, 0.8f, 0.8f); button.colors = colors;
                var hover = card.gameObject.AddComponent<MenuCardHover>();
                Wire(hover, "border", border);
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("sceneName").stringValue = m.scene;
                el.FindPropertyRelative("button").objectReferenceValue = button;
                el.FindPropertyRelative("freeMode").boolValue = m.mode == 2;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- PERSONAGEM: ◀ nome ▶ + descrição; o modelo 3D do fundo troca junto ----
            var cp = Rect("Character", root, TopRight, TopRight, TopRight, new Vector2(-60f, -110f), new Vector2(560f, 196f));
            Img(cp, new Color(0f, 0f, 0f, 0.5f));
            Txt(Rect("Label", cp, TopLeft, TopLeft, TopLeft, new Vector2(26f, -18f), new Vector2(500f, 26f)), "PERSONAGEM", 20, TextAnchor.UpperLeft, Palette["BS_Hazard"]);
            Button Arrow(string n, float x, string glyph)
            {
                var r = Rect(n, cp, TopLeft, TopLeft, TopLeft, new Vector2(x, -56f), new Vector2(60f, 60f));
                var bg = Img(r, new Color(1f, 1f, 1f, 0.1f)); bg.raycastTarget = true;
                var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
                var c = b.colors; c.highlightedColor = new Color(1f, 0.85f, 0.4f, 1f); b.colors = c;
                Txt(Stretch("Glyph", r), glyph, 30, TextAnchor.MiddleCenter, Color.white);
                return b;
            }
            var prev = Arrow("Prev", 26f, "◀");
            var next = Arrow("Next", 474f, "▶");
            var charName = Txt(Rect("Name", cp, TopLeft, TopLeft, TopLeft, new Vector2(96f, -56f), new Vector2(368f, 60f)), Characters[0].name, 34, TextAnchor.MiddleCenter, Color.white);
            var charDesc = Txt(Rect("Desc", cp, TopLeft, TopLeft, TopLeft, new Vector2(26f, -128f), new Vector2(508f, 54f)), Characters[0].desc, 18, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.75f));
            charDesc.horizontalOverflow = HorizontalWrapMode.Wrap; charDesc.fontStyle = FontStyle.Normal;
            var chars = so.FindProperty("characters");
            chars.arraySize = Characters.Length;
            for (int i = 0; i < Characters.Length; i++)
            {
                chars.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue = Characters[i].name;
                chars.GetArrayElementAtIndex(i).FindPropertyRelative("description").stringValue = Characters[i].desc;
            }
            so.FindProperty("characterPreview").objectReferenceValue = characterPreview;
            so.FindProperty("prevCharacter").objectReferenceValue = prev;
            so.FindProperty("nextCharacter").objectReferenceValue = next;
            so.FindProperty("characterName").objectReferenceValue = charName;
            so.FindProperty("characterDesc").objectReferenceValue = charDesc;
            so.ApplyModifiedPropertiesWithoutUndo();

            var quitRect = Rect("QuitButton", root, BottomLeft, BottomLeft, BottomLeft, new Vector2(116f, 70f), new Vector2(200f, 56f));
            var quitImg = Img(quitRect, new Color(1f, 1f, 1f, 0.1f));
            quitImg.raycastTarget = true;
            var quit = quitRect.gameObject.AddComponent<Button>();
            quit.targetGraphic = quitImg;
            Txt(Stretch("Label", quitRect), "SAIR", 24, TextAnchor.MiddleCenter, Color.white);
            Txt(Rect("Hint", root, BottomRight, BottomRight, BottomRight, new Vector2(-60f, 70f), new Vector2(900f, 30f)),
                "WASD mover  ·  Mouse mirar/atirar  ·  1-4 armas  ·  R recarregar  ·  ESC+M volta ao menu", 18, TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.5f));

            var faderRt = Stretch("Fader", root);
            Img(faderRt, Color.black).raycastTarget = true;
            var fader = faderRt.gameObject.AddComponent<CanvasGroup>();
            fader.alpha = 1f;

            Wire(menu, "quitButton", quit);
            Wire(menu, "fader", fader);
            SetLayerRecursively(canvasGo, LayerUI);
        }

        /// <summary>Copia a arena atual (uma única vez) para manter um mapa de testes intocado.</summary>
        static void BackupArenaScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ArenaBackupPath) != null) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null && AssetDatabase.CopyAsset(ScenePath, ArenaBackupPath))
                Debug.Log("[Blindspot] Backup da arena salvo em " + ArenaBackupPath);
        }

        static void CreateForestPostFx()
        {
            string path = $"{SettingsDir}/BS_PostFX_Forest.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f); bloom.intensity.Override(1.4f); bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.75f));
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f); color.contrast.Override(15f); color.saturation.Override(-8f);   // 28/11: menos contraste (contraluz esmagava)
            color.colorFilter.Override(new Color(1.03f, 0.99f, 0.93f));
            // contraste frio/quente: sombras puxadas para o azul, luzes para o âmbar (tensão do entardecer)
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.36f, 0.46f, 0.6f)); split.highlights.Override(new Color(1f, 0.8f, 0.58f)); split.balance.Override(-15f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.94f, 0.97f, 1.05f, 0.09f));   // contraluz: chão e personagem não podem sumir no preto (28/11: sombras abertas)
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f); vignette.smoothness.Override(0.5f);
            var dof = profile.Add<DepthOfField>(true);           // fundo levemente desfocado (profundidade de cena)
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(38f); dof.gaussianEnd.Override(130f); dof.gaussianMaxRadius.Override(1f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
        }

        /// <summary>Inverno: frio e dessaturado, sombras azuladas, o único calor vem do sol baixo e da lanterna.</summary>
        static void CreateSnowPostFx()
        {
            string path = $"{SettingsDir}/BS_PostFX_Snow.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(1.1f); bloom.scatter.Override(0.75f);
            bloom.tint.Override(new Color(0.9f, 0.95f, 1f));
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(-7f); wb.tint.Override(2f);                 // 28/11: menos azul saturado
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f); color.contrast.Override(15f); color.saturation.Override(-24f);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.4f, 0.46f, 0.56f)); split.highlights.Override(new Color(1f, 0.86f, 0.72f)); split.balance.Override(-20f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.97f, 0.98f, 1.02f, 0.06f));     // sombras da neve menos chumbadas
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f); vignette.smoothness.Override(0.55f); vignette.color.Override(new Color(0.03f, 0.05f, 0.09f));
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(30f); dof.gaussianEnd.Override(110f); dof.gaussianMaxRadius.Override(1f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
        }

        static Light SetupSnowLighting()
        {
            // Fim de tarde de inverno: sol muito baixo e alaranjado rasante (sombras longas) contra um céu frio e névoa azulada.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.72f, 0.5f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.transform.rotation = Quaternion.Euler(17f, 235f, 0f);    // baixo, mas não rasante: a 9° as sombras dos troncos viravam "riscos"
            AddFillLight(sun, new Color(0.62f, 0.72f, 1f), 0.35f);

            string skyPath = $"{MatsDir}/BS_Skybox_WinterDusk.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.56f, 0.68f));
            sky.SetColor("_GroundColor", new Color(0.55f, 0.58f, 0.64f));
            sky.SetFloat("_Exposure", 0.95f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.5f, 0.58f, 0.72f);       // céu frio enche as sombras de azul
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.5f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.38f, 0.42f);   // neve rebate luz por baixo
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = new Color(0.66f, 0.72f, 0.8f);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
            {
                urpAsset.shadowDistance = 80f;
                EditorUtility.SetDirty(urpAsset);
            }

            var volume = new GameObject("PostFX Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{SettingsDir}/BS_PostFX_Snow.asset");
            return sun;
        }

        /// <summary>Neve caindo: caixa de emissão presa acima do player (partículas em espaço de mundo, deriva com vento).</summary>
        static void BuildSnowfall(Transform player)
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, 14f, 4f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.75f), new Color(0.88f, 0.92f, 1f, 0.95f));
            main.gravityModifier = 0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 6000;
            var emission = ps.emission; emission.rateOverTime = 650f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(46f, 1f, 46f);
            shape.rotation = new Vector3(90f, 0f, 0f);                     // emite para baixo
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.2f); vel.y = new ParticleSystem.MinMaxCurve(-0.3f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.4f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.35f; noise.scrollSpeed = 0.3f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
            col.collidesWith = 1 << LayerEnv; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMat("BS_VFX_Snowflake", "Universal Render Pipeline/Particles/Unlit",
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/Textures/T_SoftCircle.png"), 0);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            go.layer = LayerEnv;
        }

        /// <summary>Renderiza a câmera principal da cena recém-montada para uma miniatura usada no menu de mapas.</summary>
        static void CaptureThumbnail(Camera cam, string name, Vector3? shotPos = null, Quaternion? shotRot = null)
        {
            try
            {
                if (!AssetDatabase.IsValidFolder(UiDir)) AssetDatabase.CreateFolder(Root, "UI");
                // enquadramento de "cartão-postal": alto, atrás do player, olhando a clareira e a estrada
                var shot = new GameObject("ThumbCam").AddComponent<Camera>();
                shot.CopyFrom(cam);
                shot.transform.SetPositionAndRotation(shotPos ?? GroundPoint(new Vector3(-7f, 0f, -16f)) + Vector3.up * 5.5f, shotRot ?? Quaternion.Euler(14f, 22f, 0f));
                shot.fieldOfView = 55f;
                var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
                shot.targetTexture = rt;
                shot.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                string path = $"{UiDir}/{name}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                shot.targetTexture = null;
                Object.DestroyImmediate(shot.gameObject); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
            catch (Exception e) { Debug.LogWarning("[Blindspot] Miniatura não gerada (" + name + "): " + e.Message); }
        }

        /// <summary>
        /// Luz de preenchimento oposta ao sol, sem sombra: no contraluz (câmera olhando para o sol) a frente do
        /// personagem, dos zumbis e do chão virava silhueta preta. Fria e fraca para manter o contraste quente × frio.
        /// </summary>
        static void AddFillLight(Light sun, Color color, float intensity)
        {
            var fill = new GameObject("Fill Light").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = color;
            fill.intensity = intensity;
            fill.shadows = LightShadows.None;
            Vector3 e = sun.transform.eulerAngles;
            fill.transform.rotation = Quaternion.Euler(32f, e.y + 180f, 0f);
        }

        static Light SetupForestLighting()
        {
            // Golden hour: sol baixo e quente em contraluz, sombras longas e duras, ambiente frio -> contraste quente/frio.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.79f, 0.55f);
            sun.intensity = 2.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.95f;
            sun.transform.rotation = Quaternion.Euler(13f, 200f, 0f);
            AddFillLight(sun, new Color(0.7f, 0.78f, 0.95f), 0.5f);

            string skyPath = $"{MatsDir}/BS_Skybox_GoldenHour.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
            sky.SetFloat("_SunSize", 0.045f);
            sky.SetFloat("_SunSizeConvergence", 4f);
            sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetColor("_SkyTint", new Color(0.62f, 0.62f, 0.68f));
            sky.SetColor("_GroundColor", new Color(0.35f, 0.33f, 0.3f));
            sky.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.5f, 0.62f);       // sombra azulada (céu) vs. sol âmbar
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.38f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.16f, 0.15f);   // sombras de contato escuras, sem virar preto
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.015f;
            RenderSettings.fogColor = new Color(0.66f, 0.58f, 0.48f);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
            {
                urpAsset.shadowDistance = 80f;
                EditorUtility.SetDirty(urpAsset);
            }

            var volume = new GameObject("PostFX Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{SettingsDir}/BS_PostFX_Forest.asset");
            return sun;
        }

        static void CreateLightShaftAssets()
        {
            // Textura: bordas suaves e fade nas pontas.
            MakeTexture("T_LightShaft", (x, y) =>
            {
                float u = (x + 1f) * 0.5f, v = (y + 1f) * 0.5f;
                return Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f) * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 1.4f);
            });
            var mat = ParticleMat("BS_VFX_LightShaft", "Universal Render Pipeline/Particles/Unlit",
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/Textures/T_LightShaft.png"), 2);
            mat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f, 0.16f));
            mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);

            // Malha: dois quads cruzados, eixo longo em +Y (escala define largura/comprimento).
            string meshPath = $"{VfxDir}/LightShaft.asset";
            AssetDatabase.DeleteAsset(meshPath);
            var mesh = new Mesh { name = "LightShaft" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f),
                new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.5f), new Vector3(0f, 1f, 0.5f), new Vector3(0f, 1f, -0.5f),
            };
            mesh.uv = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1), new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        static float RoadDistance(float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 0; i < Road.Length - 1; i++)
            {
                Vector2 a = Road[i], b = Road[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        static Vector3 GroundPoint(Vector3 xz) => GroundHit(xz, out Vector3 _);

        static Vector3 GroundHit(Vector3 xz, out Vector3 normal)
        {
            normal = Vector3.up;
            if (terrainCollider != null && terrainCollider.Raycast(new Ray(new Vector3(xz.x, 80f, xz.z), Vector3.down), out RaycastHit hit, 200f))
            {
                normal = hit.normal;
                return hit.point;
            }
            return new Vector3(xz.x, 0f, xz.z);
        }

        static GameObject PlaceEnv(string model, Transform parent, Vector3 xz, float yaw, float scale, Col col, Vector3? eulerOverride = null, float sink = 0.05f)
        {
            var holder = new GameObject(model);
            holder.transform.SetParent(parent, false);
            InstantiateModel("Environment/" + model + envSuffix, holder.transform);
            switch (col)
            {
                case Col.Trunk:
                    var cap = holder.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 2f, 0f); cap.radius = 0.32f; cap.height = 4f;
                    break;
                case Col.Box:
                case Col.Mesh:
                    MeshColliders(holder);
                    break;
            }
            Vector3 pos = GroundPoint(xz) + Vector3.down * sink;
            holder.transform.SetPositionAndRotation(pos, eulerOverride.HasValue ? Quaternion.Euler(eulerOverride.Value) : Quaternion.Euler(0f, yaw, 0f));
            holder.transform.localScale = Vector3.one * scale;
            foreach (Transform t in holder.GetComponentsInChildren<Transform>())
            {
                t.gameObject.layer = LayerEnv;
                t.gameObject.isStatic = true;
            }
            return holder;
        }

        static GameObject BuildForest(Light sun, bool snow, out Transform[] spawnPoints)
        {
            var rng = new System.Random(2026);
            float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var env = new GameObject("Environment");
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(env.transform, false); return g; }

            // ---- Terreno ----
            var terrain = InstantiateModel("Environment/BS_Terrain" + envSuffix, env.transform);
            terrain.name = "Terrain";
            var tmf = terrain.GetComponentInChildren<MeshFilter>();
            terrainCollider = tmf.gameObject.AddComponent<MeshCollider>();
            terrainCollider.sharedMesh = tmf.sharedMesh;
            foreach (Transform t in terrain.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            // Asfalto contínuo (malha própria seguindo o traçado, 4 cm acima do terreno; a colisão é a do terreno)
            var roadStrip = InstantiateModel("Environment/BS_RoadStrip" + envSuffix, env.transform);
            roadStrip.name = "RoadStrip";
            foreach (Transform t in roadStrip.GetComponentsInChildren<Transform>()) { t.gameObject.layer = LayerEnv; t.gameObject.isStatic = true; }
            Physics.SyncTransforms();

            bool NearRuin(float x, float z, float r) => new Vector2(x - RuinPos.x, z - RuinPos.z).magnitude < r;
            bool NearOverpass(float x, float z) => Mathf.Abs(x - OverpassPos.x) < 6.5f && Mathf.Abs(z - OverpassPos.z) < 18f;

            // ---- Estruturas ----
            var structures = Group("Structures");
            PlaceEnv("BS_RuinBuilding", structures, RuinPos, 25f, 1f, Col.Mesh, sink: 0.15f);
            PlaceEnv("BS_Overpass", structures, OverpassPos, 0f, 1f, Col.Mesh, sink: 0.2f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                if (i == 4) continue;   // abertura para entrar
                var c = RuinPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 10f;
                PlaceEnv("BS_FenceBroken", structures, c, -a * Mathf.Rad2Deg + Rnd(-12f, 12f), 1f, Col.Box);
            }

            // ---- Estrada: faixas, postes, carros ----
            var road = Group("Road");
            for (int i = 0; i < Road.Length - 1; i++)
            {
                Vector2 a = Road[i], b = Road[i + 1];
                float len = Vector2.Distance(a, b);
                Vector3 dir = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized;
                for (float d = 2f; d < len; d += 4.5f)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / len);
                    if (Mathf.Abs(p.x) > 62f || Mathf.Abs(p.y) > 62f) continue;
                    Vector3 g = GroundHit(new Vector3(p.x, 0f, p.y), out Vector3 n);
                    var dash = Primitive(road, Vector3.zero, new Vector3(0.14f, 0.02f, 2.2f), "BS_FloorPaint");
                    dash.name = "RoadDash";
                    var dashCol = dash.GetComponent<Collider>();
                    if (dashCol != null) Object.DestroyImmediate(dashCol);
                    dash.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    dash.transform.SetPositionAndRotation(g + n * 0.075f, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.LookRotation(dir));
                    dash.isStatic = true; dash.layer = LayerEnv;
                }
            }
            int poleIndex = 0;
            for (int i = 0; i < Road.Length - 1; i++)
            {
                Vector2 a = Road[i], b = Road[i + 1];
                float len = Vector2.Distance(a, b);
                Vector2 dir = (b - a).normalized, side = new Vector2(-dir.y, dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                for (float d = 6f; d < len; d += 15f, poleIndex++)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / len) + side * 6.5f;
                    if (Mathf.Abs(p.x) > 60f || Mathf.Abs(p.y) > 60f || NearOverpass(p.x, p.y)) continue;
                    bool fallen = poleIndex % 3 == 1;
                    var pos = new Vector3(p.x, 0f, p.y);
                    if (fallen) PlaceEnv("BS_PowerPole", road, pos, 0f, 1f, Col.Box, new Vector3(84f, yaw + Rnd(-25f, 25f), 0f), sink: -0.2f);
                    else PlaceEnv("BS_PowerPole", road, pos, yaw, 1f, Col.Box, new Vector3(Rnd(-4f, 4f), yaw, Rnd(-3f, 3f)));
                }
            }
            var cars = new (float t, int seg, float off, float yawOff, string model)[]
            {
                (0.55f, 1, 1.4f, 12f, "BS_CarWreck_A"), (0.3f, 2, -1.6f, -18f, "BS_CarWreck_B"),
                (0.75f, 3, 2.5f, 70f, "BS_CarWreck_A"), (0.4f, 4, -1.2f, 8f, "BS_CarWreck_B"), (0.2f, 0, 2.2f, -35f, "BS_CarWreck_B"),
            };
            var carPositions = new List<Vector3>();
            foreach (var c in cars)
            {
                Vector2 a = Road[c.seg], b = Road[c.seg + 1];
                Vector2 dir = (b - a).normalized, side = new Vector2(-dir.y, dir.x);
                Vector2 p = Vector2.Lerp(a, b, c.t) + side * c.off;
                if (Mathf.Abs(p.x) > 60f) p.x = Mathf.Sign(p.x) * 55f;
                var pos = new Vector3(p.x, 0f, p.y);
                PlaceEnv(c.model, road, pos, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + c.yawOff, 1f, Col.Box, sink: 0.12f);
                carPositions.Add(pos);
            }

            // ---- Vegetação ----
            var trees = Group("Trees");
            string[] pines = { "BS_Pine_A", "BS_Pine_B", "BS_Pine_C" };
            for (float x = -62f; x <= 62f; x += 4.2f)
                for (float z = -62f; z <= 62f; z += 4.2f)
                {
                    float px = x + Rnd(-1.6f, 1.6f), pz = z + Rnd(-1.6f, 1.6f);
                    float edge = Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz));
                    if (RoadDistance(px, pz) < 7f || new Vector2(px, pz).magnitude < 17f || NearRuin(px, pz, 10f) || NearOverpass(px, pz)) continue;
                    if ((float)rng.NextDouble() > (edge > 44f ? 0.92f : 0.5f)) continue;
                    bool dead = rng.NextDouble() < (snow ? 0.22 : 0.08);   // inverno: mais árvores secas
                    PlaceEnv(dead ? "BS_DeadTree" : pines[rng.Next(pines.Length)], trees, new Vector3(px, 0f, pz), Rnd(0f, 360f), Rnd(0.85f, 1.3f), Col.Trunk, sink: 0.2f);
                }

            var bushes = Group("Bushes");
            for (int i = 0; i < 170; i++)
            {
                float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                if (RoadDistance(x, z) < 4.5f || new Vector2(x, z).magnitude < 7f) continue;
                PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Bush_A" : "BS_Bush_B", bushes, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.7f, 1.4f), Col.None, sink: 0.1f);
            }

            var grass = Group("Grass");
            for (int i = 0; i < (snow ? 650 : 1900); i++)           // inverno: só tufos secos furando a neve
            {
                float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                if (RoadDistance(x, z) < 3.8f) continue;
                PlaceEnv(rng.NextDouble() < 0.5 ? "BS_Grass_A" : "BS_Grass_B", grass, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.8f, 1.7f), Col.None, sink: 0.02f);
            }
            if (snow)
            {
                var drifts = Group("SnowDrifts");
                for (int i = 0; i < 160; i++)
                {
                    float x = Rnd(-60f, 60f), z = Rnd(-60f, 60f);
                    if (RoadDistance(x, z) < 4.5f || new Vector2(x, z).magnitude < 6f) continue;
                    PlaceEnv(rng.NextDouble() < 0.5 ? "BS_SnowDrift_A" : "BS_SnowDrift_B", drifts, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.7f, 1.6f), Col.None, sink: 0.12f);
                }
            }

            var rocks = Group("Rocks");
            for (int i = 0; i < 50; i++)
            {
                float x = Rnd(-58f, 58f), z = Rnd(-58f, 58f);
                if (RoadDistance(x, z) < 5f || new Vector2(x, z).magnitude < 8f) continue;
                string rock = snow && rng.NextDouble() < 0.35 ? "BS_IceRock" : rng.NextDouble() < 0.5 ? "BS_Rock_A" : "BS_Rock_B";
                PlaceEnv(rock, rocks, new Vector3(x, 0f, z), Rnd(0f, 360f), Rnd(0.6f, 1.7f), Col.Box, sink: 0.25f);
            }

            // ---- Gameplay: barris explosivos perto dos carros/ruína + barricadas na clareira ----
            var hazards = Group("ExplosiveBarrels");
            var barrelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/ExplosiveBarrel.prefab");
            var barrelSpots = carPositions.Select(c => c + new Vector3(2.4f, 0f, 1.5f)).Concat(new[] { RuinPos + new Vector3(4f, 0f, -6f), new Vector3(8f, 0f, -6f) });
            foreach (var spot in barrelSpots)
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(barrelPrefab, hazards);
                b.transform.SetPositionAndRotation(GroundPoint(spot), Quaternion.Euler(0f, Rnd(0f, 360f), 0f));
            }
            var barricades = Group("Barricades");
            var barricadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/Barricade.prefab");
            foreach (var (pos, yaw) in new[] { (new Vector3(-9f, 0f, 4f), 70f), (new Vector3(9f, 0f, -7f), -30f), (new Vector3(-3f, 0f, -11f), 10f) })
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(barricadePrefab, barricades);
                b.transform.SetPositionAndRotation(GroundPoint(pos), Quaternion.Euler(0f, yaw, 0f));
            }

            // ---- Raios de luz (god rays falsos, aditivos) ----
            var shafts = Group("LightShafts");
            var shaftMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{VfxDir}/LightShaft.asset");
            var shaftMat = AssetDatabase.LoadAssetAtPath<Material>($"{VfxDir}/BS_VFX_LightShaft.mat");
            Quaternion toSun = Quaternion.FromToRotation(Vector3.up, -sun.transform.forward);
            for (int i = 0; i < (snow ? 0 : 18); i++)          // céu nublado de inverno: sem raios de sol
            {
                float ang = Rnd(0f, Mathf.PI * 2f), r = Rnd(10f, 38f);
                var go = new GameObject("Shaft_" + i);
                go.transform.SetParent(shafts, false);
                go.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = shaftMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.transform.SetPositionAndRotation(GroundPoint(new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r)) + Vector3.up * 0.5f,
                    toSun * Quaternion.Euler(0f, Rnd(0f, 90f), 0f));
                go.transform.localScale = new Vector3(Rnd(1.5f, 3.5f), Rnd(18f, 30f), Rnd(1.5f, 3.5f));
            }

            // ---- Limites invisíveis do mapa ----
            var bounds = Group("MapBounds");
            foreach (var (c, size) in new[] { (new Vector3(0f, 5f, 61f), new Vector3(130f, 14f, 1f)), (new Vector3(0f, 5f, -61f), new Vector3(130f, 14f, 1f)),
                                              (new Vector3(61f, 5f, 0f), new Vector3(1f, 14f, 130f)), (new Vector3(-61f, 5f, 0f), new Vector3(1f, 14f, 130f)) })
            {
                var w = new GameObject("Bound");
                w.transform.SetParent(bounds, false);
                w.transform.position = c;
                w.AddComponent<BoxCollider>().size = size;
                w.layer = LayerEnv; w.isStatic = true;
            }

            // ---- Pontos de spawn em anel, na borda da mata ----
            var spawnRoot = Group("SpawnPoints");
            var list = new List<Transform>();
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                var sp = new GameObject($"Spawn_{i:00}").transform;
                sp.SetParent(spawnRoot, false);
                sp.position = GroundPoint(new Vector3(Mathf.Cos(a) * 44f, 0f, Mathf.Sin(a) * 44f));
                list.Add(sp);
            }
            spawnPoints = list.ToArray();

            var surface = env.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << LayerEnv;
            env.AddComponent<RuntimeNavMeshBaker>();
            return env;
        }

        // ================================================================== HUD

        static void BuildHud(WeaponSystem weaponSystem, RearViewCamera rearView)
        {
            var canvasGo = new GameObject("HUD", typeof(RectTransform)) { layer = LayerUI };
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;

            var es = new GameObject("EventSystem", typeof(EventSystem));
            AddUiInputModule(es);

            var vignette = Stretch("FocusVignette", root);
            Img(vignette, new Color(0f, 0f, 0f, 1f));
            var vignetteGroup = vignette.gameObject.AddComponent<CanvasGroup>();
            vignetteGroup.blocksRaycasts = false;
            var damageFlash = Img(Stretch("DamageFlash", root), new Color(0.8f, 0f, 0f, 0f));

            var crosshair = Rect("Crosshair", root, Center, Center, Center, Vector2.zero, new Vector2(40f, 40f));
            var crosshairGroup = crosshair.gameObject.AddComponent<CanvasGroup>();
            crosshairGroup.blocksRaycasts = false;
            BuildCrosshair(crosshair, Color.white);
            // marcador de acerto: 4 traços diagonais em volta da mira (HitMarker anima cor/escala/alpha)
            var hitRoot = Rect("HitMarker", crosshair, Center, Center, Center, Vector2.zero, new Vector2(40f, 40f));
            var strokes = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + 90f * i;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                var s = Rect("Stroke" + i, hitRoot, Center, Center, Center, dir * 13f, new Vector2(10f, 2.5f));
                s.localRotation = Quaternion.Euler(0f, 0f, a);
                strokes[i] = Img(s, new Color(1f, 1f, 1f, 0f));
                strokes[i].raycastTarget = false;
            }
            var hitMarker = canvasGo.AddComponent<HitMarker>();
            Wire(hitMarker, "root", hitRoot);
            WireArray(hitMarker, "strokes", strokes);

            // indicador de direção do dano: 4 arcos em volta da mira (DamageIndicator gira e acende)
            var arcSprite = RingSprite("UI_DamageArc", 0.8f);
            var dmgRoot = Rect("DamageIndicator", root, Center, Center, Center, Vector2.zero, new Vector2(340f, 340f));
            var arcs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var arc = Img(Stretch("Arc" + i, dmgRoot), new Color(1f, 0.1f, 0.08f, 0f));
                arc.sprite = arcSprite; arc.type = Image.Type.Filled; arc.fillMethod = Image.FillMethod.Radial360;
                arc.fillOrigin = (int)Image.Origin360.Top; arc.fillClockwise = true; arc.fillAmount = 0.12f; arc.raycastTarget = false;
                arcs[i] = arc;
            }
            WireArray(canvasGo.AddComponent<DamageIndicator>(), "arcs", arcs);

            var frame = Rect("MirrorFrame", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(520f, 220f));
            Img(frame, new Color(0.06f, 0.06f, 0.07f, 0.95f));
            Img(Rect("Accent", frame, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f)), Palette["BS_Hazard"]);
            var mirror = Stretch("MirrorImage", frame, 6f);
            var raw = mirror.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            var rearCross = Rect("RearCrosshair", mirror, Center, Center, Center, Vector2.zero, new Vector2(34f, 34f));
            var rearCrossGroup = rearCross.gameObject.AddComponent<CanvasGroup>();
            rearCrossGroup.blocksRaycasts = false;
            BuildCrosshair(rearCross, new Color(1f, 0.25f, 0.2f));
            Txt(Rect("MirrorLabel", frame, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(600f, 26f)),
                "BLINDSPOT  ·  segure SHIFT ou BOTÃO DIREITO", 16, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.7f));

            // ---- HUD v2 (referência: survival moderno) — barra de itens central + medidor em arco à direita ----
            var hudFont = new Color(1f, 1f, 1f, 0.92f);
            var okGreen = new Color(0.36f, 0.86f, 0.45f);

            // topo-esquerda: pontuação discreta
            var score = Txt(Rect("Score", root, TopLeft, TopLeft, TopLeft, new Vector2(28f, -22f), new Vector2(520f, 30f)), "PONTOS  0", 22, TextAnchor.UpperLeft, hudFont);
            var kills = Txt(Rect("Kills", root, TopLeft, TopLeft, TopLeft, new Vector2(28f, -52f), new Vector2(520f, 26f)), "KILLS  0", 18, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.7f));
            var streak = Txt(Rect("Streak", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(700f, 44f)),
                "", 28, TextAnchor.MiddleCenter, Color.white);
            var toast = Txt(Rect("Toast", root, Center, Center, Center, new Vector2(0f, 190f), new Vector2(1400f, 70f)), "", 40, TextAnchor.MiddleCenter, Color.white);

            // barra de itens: uma casa por arma do loadout (hoje 5, com a metralhadora) + barricada
            Sprite[] icons = CaptureWeaponIcons(weaponSystem);
            int slotCount = Mathf.Max(4, icons != null ? icons.Length : 0);
            const float slotSize = 78f, slotGap = 6f;
            int totalSlots = slotCount + 1;
            float barWidth = totalSlots * slotSize + (totalSlots - 1) * slotGap;
            var bar = Rect("Hotbar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(barWidth, slotSize));
            var slotBgs = new Image[slotCount];
            var slotLabels = new Text[slotCount];
            var slotIcons = new Image[slotCount];
            var slotIndicators = new Image[slotCount];
            for (int i = 0; i < totalSlots; i++)
            {
                var slot = Rect(i < slotCount ? $"Slot{i + 1}" : "SlotBarricade", bar, BottomLeft, BottomLeft, BottomLeft, new Vector2(i * (slotSize + slotGap), 0f), new Vector2(slotSize, slotSize));
                var bg = Img(slot, new Color(0.05f, 0.06f, 0.07f, 0.62f));
                var icon = Img(Stretch("Icon", slot, 8f), Color.white);
                icon.preserveAspect = true; icon.raycastTarget = false;
                var label = Txt(Rect("Num", slot, BottomLeft, BottomLeft, BottomLeft, new Vector2(7f, 3f), new Vector2(30f, 22f)), $"{i + 1}", 15, TextAnchor.LowerLeft, hudFont);
                var ind = Img(Rect("Indicator", slot, BottomLeft, new Vector2(0f, 1f), BottomLeft, Vector2.zero, new Vector2(3f, 0f)), okGreen);
                if (i < slotCount)
                {
                    slotBgs[i] = bg; slotLabels[i] = label; slotIcons[i] = icon; slotIndicators[i] = ind;
                    icon.sprite = icons != null && i < icons.Length ? icons[i] : null;
                }
                else
                {
                    label.text = "B";
                    icon.sprite = CaptureIcon(AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/Barricade.prefab"), "Icon_Barricade", new Vector3(25f, -40f, 0f));
                    ind.color = new Color(1f, 1f, 1f, 0f);
                }
                if (icon.sprite == null) icon.color = new Color(1f, 1f, 1f, 0f);
            }
            var barricadeText = Txt(Rect("BarricadeCount", bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-5f, -3f), new Vector2(60f, 20f)), "", 14, TextAnchor.UpperRight, hudFont);   // modo construção: tecla B
            var weaponName = Txt(Rect("WeaponName", bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(400f, 26f)), "PISTOLA", 18, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.75f));

            // medidor em arco (vida) com munição / modo de tiro / onda no centro
            var ringSprite = RingSprite("UI_Ring", 0.86f);
            var gauge = Rect("Gauge", root, BottomRight, BottomRight, BottomRight, new Vector2(-60f, 40f), new Vector2(260f, 260f));
            var ringBg = Img(Stretch("RingBg", gauge), new Color(1f, 1f, 1f, 0.16f));
            ringBg.sprite = ringSprite; ringBg.type = Image.Type.Filled; ringBg.fillMethod = Image.FillMethod.Radial360;
            ringBg.fillOrigin = (int)Image.Origin360.Bottom; ringBg.fillClockwise = false; ringBg.fillAmount = 0.62f;
            ringBg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -21f); ringBg.raycastTarget = false;
            var hpFill = Stretch("RingHP", gauge);
            var hpFillImg = Img(hpFill, Color.white);
            hpFillImg.sprite = ringSprite; hpFillImg.type = Image.Type.Filled; hpFillImg.fillMethod = Image.FillMethod.Radial360;
            hpFillImg.fillOrigin = (int)Image.Origin360.Bottom; hpFillImg.fillClockwise = false; hpFillImg.fillAmount = 0.62f;
            hpFill.localEulerAngles = new Vector3(0f, 0f, -21f); hpFillImg.raycastTarget = false;
            var hpText = Txt(Rect("HP", gauge, Center, Center, Center, new Vector2(-16f, 62f), new Vector2(180f, 26f)), "VIDA 100%", 17, TextAnchor.MiddleCenter, hudFont);
            var ammo = Txt(Rect("Ammo", gauge, Center, Center, Center, new Vector2(-62f, 6f), new Vector2(110f, 56f)), "15", 44, TextAnchor.MiddleRight, Color.white);
            ammo.fontStyle = FontStyle.Bold;
            var ammoMax = Txt(Rect("AmmoMax", gauge, Center, Center, Center, new Vector2(30f, 14f), new Vector2(70f, 26f)), "| 15", 18, TextAnchor.MiddleLeft, hudFont);
            Txt(Rect("AmmoMaxLabel", gauge, Center, Center, Center, new Vector2(30f, -6f), new Vector2(70f, 18f)), "máx.", 12, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f));
            Img(Rect("Sep", gauge, Center, Center, Center, new Vector2(58f, 6f), new Vector2(2f, 34f)), new Color(1f, 1f, 1f, 0.35f));
            var fireMode = Txt(Rect("FireMode", gauge, Center, Center, Center, new Vector2(88f, 6f), new Vector2(56f, 26f)), "SEMI", 16, TextAnchor.MiddleCenter, Color.white);
            fireMode.fontStyle = FontStyle.Bold;
            var wave = Txt(Rect("Wave", gauge, Center, Center, Center, new Vector2(-16f, -52f), new Vector2(180f, 22f)), "ONDA  -", 14, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f));

            // pílula de status (onda / zona limpa / recarregando)
            var pill = Rect("StatusPill", root, BottomRight, BottomRight, BottomRight, new Vector2(-60f, 318f), new Vector2(240f, 30f));
            Img(pill, new Color(0.09f, 0.33f, 0.18f, 0.85f));
            var statusText = Txt(Stretch("Text", pill, 4f), "", 13, TextAnchor.MiddleCenter, new Color(0.72f, 1f, 0.78f));

            Txt(Rect("Controls", root, TopLeft, TopLeft, TopLeft, new Vector2(28f, -84f), new Vector2(1100f, 20f)),
                "WASD · SHIFT sprint · ESPAÇO pular · C agachar · V 1ª/3ª pessoa · Botão dir. mirar · R recarregar · B barricada · ESC+M menu",
                12, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.38f));

            var gameOver = Stretch("GameOverPanel", root);
            Img(gameOver, new Color(0f, 0f, 0f, 0.82f)).raycastTarget = true;
            Txt(Rect("Title", gameOver, Center, Center, Center, new Vector2(0f, 150f), new Vector2(1400f, 110f)), "VOCÊ FOI DEVORADO", 78, TextAnchor.MiddleCenter, new Color(0.9f, 0.2f, 0.15f));
            var stats = Txt(Rect("Stats", gameOver, Center, Center, Center, new Vector2(0f, 10f), new Vector2(1000f, 150f)), "", 30, TextAnchor.MiddleCenter, Color.white);
            var menuRect = Rect("MenuButton", gameOver, Center, Center, Center, new Vector2(190f, -150f), new Vector2(300f, 74f));
            var menuImg = Img(menuRect, new Color(1f, 1f, 1f, 0.12f));
            menuImg.raycastTarget = true;
            var menuButton = menuRect.gameObject.AddComponent<Button>();
            menuButton.targetGraphic = menuImg;
            Txt(Stretch("Label", menuRect), "MENU", 32, TextAnchor.MiddleCenter, Color.white);
            var btnRect = Rect("RestartButton", gameOver, Center, Center, Center, new Vector2(-170f, -150f), new Vector2(340f, 74f));
            var btnImg = Img(btnRect, Palette["BS_Hazard"]);
            btnImg.raycastTarget = true;
            var button = btnRect.gameObject.AddComponent<Button>();
            button.targetGraphic = btnImg;
            Txt(Stretch("Label", btnRect), "REINICIAR", 32, TextAnchor.MiddleCenter, Color.black);

            Wire(rearView, "mirrorImage", raw);
            Wire(rearView, "mirrorFrame", frame);
            Wire(rearView, "focusVignette", vignetteGroup);
            Wire(rearView, "rearCrosshair", rearCrossGroup);
            Wire(rearView, "mainCrosshair", crosshairGroup);

            var ui = canvasGo.AddComponent<UIManager>();
            Wire(ui, "hpFill", hpFill); Wire(ui, "hpFillImage", hpFillImg); Wire(ui, "hpText", hpText);
            Wire(ui, "scoreText", score); Wire(ui, "killsText", kills); Wire(ui, "waveText", wave); Wire(ui, "streakText", streak);
            Wire(ui, "weaponSystem", weaponSystem); Wire(ui, "weaponText", weaponName); Wire(ui, "ammoText", ammo);
            Wire(ui, "ammoMaxText", ammoMax); Wire(ui, "fireModeText", fireMode);
            Wire(ui, "statusPill", pill.gameObject); Wire(ui, "statusText", statusText);
            WireArray(ui, "slotBackgrounds", slotBgs); WireArray(ui, "slotLabels", slotLabels);
            WireArray(ui, "slotIcons", slotIcons); WireArray(ui, "slotIndicators", slotIndicators);
            Wire(ui, "barricadeText", barricadeText); Wire(ui, "toastText", toast); Wire(ui, "damageFlash", damageFlash);
            if (!tdMode) BuildBuildBar(root, canvasGo, bar.gameObject, hudFont);
            Wire(ui, "gameOverPanel", gameOver.gameObject); Wire(ui, "gameOverStatsText", stats); Wire(ui, "restartButton", button); Wire(ui, "menuButton", menuButton);

            gameOver.gameObject.SetActive(false);
            SetLayerRecursively(canvasGo, LayerUI);
        }

        /// <summary>Barra do modo construção: 10 slots (ícone, ativos/máx., cadeado da onda) + nome/descrição do item.</summary>
        static void BuildBuildBar(Transform root, GameObject canvasGo, GameObject weaponBar, Color hudFont)
        {
            const int n = 10;
            const float size = 70f, gap = 5f;
            float width = n * size + (n - 1) * gap;
            var bar = Rect("BuildBar", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(width, size));
            var bgs = new Image[n]; var icons = new Image[n]; var counts = new Text[n]; var locks = new Text[n];
            for (int i = 0; i < n; i++)
            {
                var slot = Rect($"Item{i + 1}", bar, BottomLeft, BottomLeft, BottomLeft, new Vector2(i * (size + gap), 0f), new Vector2(size, size));
                bgs[i] = Img(slot, new Color(0.05f, 0.06f, 0.07f, 0.62f));
                icons[i] = Img(Stretch("Icon", slot, 7f), Color.white);
                icons[i].preserveAspect = true; icons[i].raycastTarget = false;
                Txt(Rect("Num", slot, BottomLeft, BottomLeft, BottomLeft, new Vector2(6f, 2f), new Vector2(26f, 20f)), $"{(i + 1) % 10}", 14, TextAnchor.LowerLeft, hudFont);
                counts[i] = Txt(Rect("Count", slot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -2f), new Vector2(50f, 18f)), "", 12, TextAnchor.UpperRight, hudFont);
                locks[i] = Txt(Stretch("Lock", slot), "", 12, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.45f));
                locks[i].fontStyle = FontStyle.Bold;
            }
            var title = Txt(Rect("Title", bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(900f, 28f)), "", 20, TextAnchor.LowerCenter, Color.white);
            title.fontStyle = FontStyle.Bold;
            var desc = Txt(Rect("Desc", bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(900f, 32f)), "", 14, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.75f));
            var ui = canvasGo.AddComponent<BuildBarUI>();
            Wire(ui, "weaponBar", weaponBar); Wire(ui, "buildBar", bar.gameObject);
            WireArray(ui, "slotBackgrounds", bgs); WireArray(ui, "slotIcons", icons); WireArray(ui, "slotCounts", counts); WireArray(ui, "slotLocks", locks);
            Wire(ui, "titleText", title); Wire(ui, "descriptionText", desc);
            bar.gameObject.SetActive(false);
        }

        /// <summary>Ícones da barra de itens: cada arma renderizada de perfil (fundo transparente) a partir do próprio modelo.</summary>
        static Sprite[] CaptureWeaponIcons(WeaponSystem weaponSystem)
        {
            var so = new SerializedObject(weaponSystem);
            var loadout = so.FindProperty("loadout");
            var sprites = new Sprite[loadout.arraySize];
            for (int i = 0; i < loadout.arraySize; i++)
            {
                var data = loadout.GetArrayElementAtIndex(i).objectReferenceValue as WeaponData;
                if (data != null && data.modelPrefab != null) sprites[i] = CaptureIcon(data.modelPrefab, "Icon_" + data.name, new Vector3(0f, -90f, data.pelletsPerShot > 1 || data.magazineSize >= 30 ? 32f : 12f));
            }
            return sprites;
        }

        /// <summary>Renderiza um prefab/modelo em câmera ortográfica (fundo transparente) e salva como sprite em UI/.</summary>
        static Sprite CaptureIcon(GameObject prefab, string name, Vector3 viewEuler)
        {
            if (prefab == null) return null;
            if (!AssetDatabase.IsValidFolder(UiDir)) AssetDatabase.CreateFolder(Root, "UI");
            var rootGo = new GameObject("__IconStage");
            rootGo.transform.position = new Vector3(0f, -400f, 0f);
            try
            {
                var model = (GameObject)Object.Instantiate(prefab, rootGo.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                foreach (var b in model.GetComponentsInChildren<Behaviour>()) b.enabled = false;
                // só malhas definem o enquadramento (LineRenderer/partículas ficam na origem e "encolheriam" o ícone)
                var rends = model.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                foreach (var r in model.GetComponentsInChildren<Renderer>()) if (!rends.Contains(r)) r.enabled = false;
                if (rends.Length == 0) return null;
                Bounds bounds = rends[0].bounds;
                foreach (var r in rends) bounds.Encapsulate(r.bounds);

                var light = new GameObject("IconLight").AddComponent<Light>();
                light.transform.SetParent(rootGo.transform, false);
                light.type = LightType.Directional; light.intensity = 3.2f; light.color = new Color(1f, 0.97f, 0.92f);
                light.transform.rotation = Quaternion.Euler(35f, -60f, 0f);
                var fill = new GameObject("IconFill").AddComponent<Light>();
                fill.transform.SetParent(rootGo.transform, false);
                fill.type = LightType.Directional; fill.intensity = 1.6f; fill.color = new Color(0.75f, 0.85f, 1f);
                fill.transform.rotation = Quaternion.Euler(-20f, 120f, 0f);
                var cam = new GameObject("IconCam").AddComponent<Camera>();
                cam.transform.SetParent(rootGo.transform, false);
                var camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = false;
                cam.orthographic = true; cam.allowHDR = false; cam.allowMSAA = true;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.transform.rotation = Quaternion.Euler(viewEuler);
                cam.transform.position = bounds.center - cam.transform.forward * (bounds.extents.magnitude + 2f);
                cam.nearClipPlane = 0.05f; cam.farClipPlane = bounds.extents.magnitude * 2f + 4f;
                // enquadra pelo maior lado projetado
                Vector3 e = bounds.extents;
                float w = 0f, h = 0f;
                foreach (var c in new[] { new Vector3(e.x, e.y, e.z), new Vector3(-e.x, e.y, e.z), new Vector3(e.x, -e.y, e.z), new Vector3(e.x, e.y, -e.z),
                                          new Vector3(-e.x, -e.y, e.z), new Vector3(-e.x, e.y, -e.z), new Vector3(e.x, -e.y, -e.z), new Vector3(-e.x, -e.y, -e.z) })
                {
                    Vector3 l = cam.transform.InverseTransformVector(c);
                    w = Mathf.Max(w, Mathf.Abs(l.x)); h = Mathf.Max(h, Mathf.Abs(l.y));
                }
                cam.orthographicSize = Mathf.Max(w, h) * 1.12f;
                const int size = 256;
                var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null; Object.DestroyImmediate(rt);
                string path = $"{UiDir}/{name}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                return ImportSprite(path);
            }
            catch (Exception ex) { Debug.LogWarning("[Blindspot] Ícone não gerado (" + name + "): " + ex.Message); return null; }
            finally { Object.DestroyImmediate(rootGo); }
        }

        static Sprite ImportSprite(string path)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Anel suave (borda anti-serrilhada) para o medidor em arco preenchido por Image.Filled/Radial360.</summary>
        static Sprite RingSprite(string name, float inner)
        {
            if (!AssetDatabase.IsValidFolder(UiDir)) AssetDatabase.CreateFolder(Root, "UI");
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 2f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((1f - r) / aa) * Mathf.Clamp01((r - inner) / aa);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            string path = $"{UiDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return ImportSprite(path);
        }

        static void BuildCrosshair(RectTransform parent, Color color)
        {
            Img(Rect("Dot", parent, Center, Center, Center, Vector2.zero, new Vector2(4f, 4f)), color);
            Img(Rect("Up", parent, Center, Center, Center, new Vector2(0f, 12f), new Vector2(2f, 9f)), color);
            Img(Rect("Down", parent, Center, Center, Center, new Vector2(0f, -12f), new Vector2(2f, 9f)), color);
            Img(Rect("Left", parent, Center, Center, Center, new Vector2(-12f, 0f), new Vector2(9f, 2f)), color);
            Img(Rect("Right", parent, Center, Center, Center, new Vector2(12f, 0f), new Vector2(9f, 2f)), color);
        }

        // ================================================================== NAVMESH / BUILD

        static void BakeNavMesh(GameObject arena, string path)
        {
            var surface = arena.GetComponent<NavMeshSurface>();
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(path);
            if (surface.navMeshData != null)
            {
                AssetDatabase.CreateAsset(surface.navMeshData, path);
                EditorUtility.SetDirty(surface);
            }
        }

        static void AddSceneToBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ================================================================== HELPERS

        static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatsDir}/{name}.mat");

        static GameObject InstantiateModel(string model, Transform parent)
        {
            var asset = LoadModel(model);
            if (asset == null) throw new Exception($"[Blindspot] Modelo não encontrado: {ModelsDir}/{model}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        static GameObject PlaceModel(string model, Transform parent, Vector3 position, float yaw)
        {
            var holder = new GameObject(model);
            holder.transform.SetParent(parent, false);
            InstantiateModel(model, holder.transform);
            Bounds b = LocalBounds(holder);
            var box = holder.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
            holder.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return holder;
        }

        static GameObject Primitive(Transform parent, Vector3 localPos, Vector3 scale, string material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = Mat(material);
            return go;
        }

        static void Decal(Transform parent, Vector3 position, Vector3 size)
        {
            var go = Primitive(parent, position, size, "BS_FloorPaint");
            go.name = "FloorPaint";
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Bounds LocalBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(Vector3.up * 0.5f, Vector3.one);
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            b.center -= root.transform.position;
            return b;
        }

        static void SavePrefab(GameObject root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/{name}.prefab");
            Object.DestroyImmediate(root);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursively(child.gameObject, layer);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerUI };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = position; rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent, float inset = 0f)
        {
            var rt = Rect(name, parent, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        static Image Img(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Text Txt(RectTransform rt, string text, int size, TextAnchor anchor, Color color)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = uiFont; t.text = text; t.fontSize = size; t.fontStyle = FontStyle.Bold;
            t.alignment = anchor; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var shadow = rt.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        static SerializedProperty Prop(Object target, string field, out SerializedObject so)
        {
            so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) Debug.LogError($"[Blindspot] Campo '{field}' não encontrado em {target.GetType().Name}.");
            return p;
        }

        static void Wire(Object target, string field, Object value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireArray(Object target, string field, Object[] values)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(Object target, string field, float value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.floatValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetInt(Object target, string field, int value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.intValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetEnum(Object target, string field, int value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.enumValueIndex = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBool(Object target, string field, bool value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.boolValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetString(Object target, string field, string value)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.stringValue = value; so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetMask(Object target, string field, int mask)
        {
            var p = Prop(target, field, out var so); if (p == null) return;
            p.intValue = mask; so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
