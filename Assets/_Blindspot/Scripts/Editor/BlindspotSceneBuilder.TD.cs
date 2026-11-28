using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Modo DEFESA (tower defense estilo Sanctum + Bloons TD): sistema independente do mapa — trilha (TDPath), gerenciador,
    /// prefabs de inimigos/torres, dados de equilíbrio (Data/TD) e HUD. O mapa é o Vale da Mina (BlindspotSceneBuilder.Quarry.cs).
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        const string TDDataDir = DataDir + "/TD";
        const string TowersModels = "Towers/";
        const float TDTrailHalfWidth = 1.9f;

        static bool tdMode;

        static readonly Vector2 TDTop = new Vector2(0.5f, 1f), TDBottom = new Vector2(0.5f, 0f), TDRight = new Vector2(1f, 0.5f);

        /// <summary>Cantos arredondados (Chaikin ×3).</summary>
        static Vector2[] TDTrailSmooth()
        {
            if (tdTrailSmooth != null) return tdTrailSmooth;
            var pts = TDTrail.ToList();
            for (int it = 0; it < 3; it++)
            {
                var next = new List<Vector2> { pts[0] };
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    next.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.25f));
                    next.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.75f));
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
            }
            return tdTrailSmooth = pts.ToArray();
        }


        static float PolylineDistance(Vector2[] line, float x, float z)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, z);
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 a = line[i], ab = line[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        // ================================================================================== cena

        static void BuildTowerDefense(Transform env, GameObject player, PlayerController controller)
        {
            var towers = PrepareTDAssets(out TDWaveSet waves);

            // ---- trilha: pontos densos (1 m) na altura do terreno + malha de terra ----
            var smooth = TDTrailSmooth();
            var dense = new List<Vector3>();
            for (int i = 0; i < smooth.Length - 1; i++)
            {
                float len = Vector2.Distance(smooth[i], smooth[i + 1]);
                int n = Mathf.Max(1, Mathf.CeilToInt(len));
                for (int k = 0; k < n; k++)
                {
                    Vector2 q = Vector2.Lerp(smooth[i], smooth[i + 1], k / (float)n);
                    dense.Add(GroundPoint(new Vector3(q.x, 0f, q.y)) + Vector3.up * 0.02f);
                }
            }
            Vector2 last = smooth[smooth.Length - 1];
            dense.Add(GroundPoint(new Vector3(last.x, 0f, last.y)) + Vector3.up * 0.02f);

            var pathGo = new GameObject("TDPath");
            pathGo.transform.SetParent(env, false);
            var path = pathGo.AddComponent<TDPath>();
            path.EditorSetPoints(dense.ToArray(), TDTrailHalfWidth);
            EditorUtility.SetDirty(path);

            // ---- gerenciador, efeitos ----
            var mgr = new GameObject("_TowerDefense");
            var gm = mgr.AddComponent<TDGameManager>();
            Wire(gm, "path", path);
            Wire(gm, "waveSet", waves);
            Wire(gm, "camoMaterial", Mat("BS_TD_Camo"));
            var fx = mgr.AddComponent<TDEffects>();
            Wire(fx, "tracerMaterial", matTrail);
            Wire(fx, "lightningMaterial", matTrail);
            Wire(fx, "shellMaterial", Mat("BS_GunDark"));

            // ---- construção no player ----
            var build = player.AddComponent<TDBuildSystem>();
            WireArray(build, "towers", towers);
            Wire(build, "controller", controller);
            SetMask(build, "groundMask", 1 << LayerEnv);
            SetMask(build, "blockMask", envMask | (1 << LayerBarricade));
            SetMask(build, "towerMask", 1 << LayerBarricade);
            Wire(build, "ghostValid", Mat("BS_GhostValid"));
            Wire(build, "ghostInvalid", Mat("BS_GhostInvalid"));
            Wire(build, "rangeMaterial", matTrail);

            BuildTDHud(towers);
        }

        // ================================================================================== assets

        static TowerData[] PrepareTDAssets(out TDWaveSet waves)
        {
            if (!AssetDatabase.IsValidFolder(TDDataDir)) AssetDatabase.CreateFolder(DataDir, "TD");
            // materiais do modo
            GhostMaterial("BS_TD_Camo", new Color(0.62f, 0.7f, 0.66f, 0.26f));
            var armor = GetOrCreateMaterial("BS_TD_Armor", new Color(0.52f, 0.55f, 0.58f));
            armor.SetFloat("_Metallic", 0.65f); armor.SetFloat("_Smoothness", 0.5f); EditorUtility.SetDirty(armor);
            GetOrCreateMaterial("BS_TD_ColossusSuit", new Color(0.26f, 0.3f, 0.2f));
            GetOrCreateMaterial("BS_TD_BehemothSuit", new Color(0.2f, 0.07f, 0.07f));
            GetOrCreateMaterial("BS_TD_BehemothSkin", new Color(0.36f, 0.4f, 0.32f));
            GetOrCreateMaterial("BS_TD_PipOff", new Color(0.1f, 0.1f, 0.11f));
            var pipOn = new[]
            {
                GetOrCreateMaterial("BS_TD_PipA", new Color(1f, 0.55f, 0.15f), 3f),
                GetOrCreateMaterial("BS_TD_PipB", new Color(0.3f, 0.8f, 1f), 3f),
                GetOrCreateMaterial("BS_TD_PipC", new Color(0.65f, 1f, 0.35f), 3f),
            };

            // ---- inimigos ----
            var suitSwap = new Func<string, Dictionary<string, string>>(suit => new Dictionary<string, string> { { "BS_ZTankSuit", suit } });
            var pZombie = CreateTDEnemyPrefab("TD_Zumbi", "BS_Zombie", 0.38f, 1.8f, 1f, 1f, null);
            var pRunner = CreateTDEnemyPrefab("TD_Corredor", "BS_ZombieRunner", 0.3f, 1.75f, 0.85f, 0.7f, null);
            var pBrute = CreateTDEnemyPrefab("TD_Brutamontes", "BS_ZombieTank", 0.55f, 2.05f, 1.6f, 2.5f, null);
            var pArmored = CreateTDEnemyPrefab("TD_Couracado", "BS_ZombieTank", 0.55f, 2.05f, 1.6f, 2.5f, suitSwap("BS_TD_Armor"));
            var pBloater = CreateTDEnemyPrefab("TD_Inchado", "BS_ZombieBloater", 0.5f, 1.75f, 1.35f, 1.8f, null);
            var pColossus = CreateTDEnemyPrefab("TD_Colosso", "BS_ZombieTank", 0.55f, 2.05f, 1.6f, 2.5f, suitSwap("BS_TD_ColossusSuit"));
            var pBehemoth = CreateTDEnemyPrefab("TD_Behemoth", "BS_ZombieTank", 0.55f, 2.05f, 1.6f, 2.5f, new Dictionary<string, string>
                { { "BS_ZTankSuit", "BS_TD_BehemothSuit" }, { "BS_ZSkin", "BS_TD_BehemothSkin" }, { "BS_ZSkin2", "BS_TD_BehemothSkin" }, { "BS_ZSkin3", "BS_TD_BehemothSkin" } });

            TDEnemyData E(string file, string name, TDEnemy prefab, float hp, float speed, float animRef, float scale, int reward, int lives, bool armored = false, bool boss = false) =>
                MakeAsset<TDEnemyData>($"{TDDataDir}/{file}.asset", d =>
                {
                    d.displayName = name; d.prefab = prefab; d.health = hp; d.speed = speed; d.animationReference = animRef; d.scale = scale;
                    d.reward = reward; d.livesCost = lives; d.armored = armored; d.boss = boss; d.child = null; d.childCount = 0;
                });
            var zumbi = E("TDEnemy_Zumbi", "Zumbi", pZombie, 32f, 3.0f, 2.6f, 1f, 3, 1);
            var corredor = E("TDEnemy_Corredor", "Corredor", pRunner, 22f, 5.4f, 5.5f, 1f, 3, 1);
            var bruto = E("TDEnemy_Brutamontes", "Brutamontes", pBrute, 180f, 2.2f, 1.6f, 1f, 9, 2);
            var coura = E("TDEnemy_Couracado", "Couraçado", pArmored, 150f, 2.0f, 1.6f, 1.05f, 12, 2, armored: true);
            var inchado = E("TDEnemy_Inchado", "Inchado", pBloater, 85f, 2.6f, 1.9f, 1f, 8, 1);
            var colosso = E("TDEnemy_Colosso", "Colosso", pColossus, 1600f, 1.35f, 1.6f, 2.3f, 75, 10, boss: true);
            var behemoth = E("TDEnemy_Behemoth", "Behemoth", pBehemoth, 6500f, 0.95f, 1.6f, 3.2f, 200, 20, armored: true, boss: true);
            void Child(TDEnemyData parent, TDEnemyData child, int n) { parent.child = child; parent.childCount = n; EditorUtility.SetDirty(parent); }
            Child(bruto, zumbi, 2);
            Child(coura, zumbi, 2);
            Child(inchado, corredor, 4);
            Child(colosso, bruto, 4);
            Child(behemoth, colosso, 2);

            waves = CreateTDWaves(zumbi, corredor, bruto, coura, inchado, colosso, behemoth);

            // ---- torres ----
            CreateFlamePrefab();
            var towers = CreateTowerData(pipOn);
            AssetDatabase.SaveAssets();
            return towers;
        }

        static T MakeAsset<T>(string path, Action<T> configure) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
            configure(a);
            EditorUtility.SetDirty(a);
            return a;
        }

        /// <summary>Mesmo corpo dos zumbis das ondas (animator, ragdoll, cápsula), mas com TDEnemy no lugar do ZombieAI/NavMesh.</summary>
        static TDEnemy CreateTDEnemyPrefab(string name, string model, float radius, float height, float ragdollScale, float massScale, Dictionary<string, string> swap)
        {
            var root = new GameObject(name);
            var visual = InstantiateModel(model, root.transform);
            visual.name = "Visual";
            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ZombieControllerPath(model));
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, height * 0.5f, 0f); capsule.radius = radius; capsule.height = height;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            root.AddComponent<Health>();

            var ragdoll = root.AddComponent<Ragdoll>();
            BuildRagdoll(visual.transform, ragdollScale, massScale, out Rigidbody[] bodies, out Collider[] cols, out Rigidbody pelvis);
            Wire(ragdoll, "animator", animator);
            WireArray(ragdoll, "bodies", bodies);
            WireArray(ragdoll, "colliders", cols);
            Wire(ragdoll, "pelvis", pelvis);

            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (swap != null)
                foreach (var r in renderers)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && swap.TryGetValue(mats[i].name, out string to) && Mat(to) != null) mats[i] = Mat(to);
                    r.sharedMaterials = mats;
                }

            var e = root.AddComponent<TDEnemy>();
            Wire(e, "animator", animator);
            Wire(e, "ragdoll", ragdoll);
            Wire(e, "mainCollider", capsule);
            Wire(e, "visualRoot", visual.transform);
            WireArray(e, "renderers", renderers);
            SetLayerRecursively(root, LayerEnemy);
            SavePrefab(root, name);
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{name}.prefab").GetComponent<TDEnemy>();
        }

        static void CreateFlamePrefab()
        {
            var flame = NewPS("VFX_TDFlame", null, matAdd, 1f);
            var m = flame.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(8f, 12f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(4f, 2.2f, 0.6f, 1f), new Color(3f, 1.2f, 0.3f, 1f));
            m.gravityModifier = -0.25f;
            var em = flame.emission; em.rateOverTime = 70f;
            Cone(flame, 13f, 0.04f);
            ShrinkOverLife(flame, grow: true);
            FadeOverLife(flame, new Color(4f, 2.2f, 0.6f, 1f), new Color(1.2f, 0.25f, 0.05f, 0f));
            var smoke = NewPS("Smoke", flame.transform, matSmoke, 1f);
            var sm = smoke.main;
            sm.loop = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            sm.startColor = new Color(0.25f, 0.24f, 0.24f, 0.35f);
            var sem = smoke.emission; sem.rateOverTime = 14f;
            Cone(smoke, 16f, 0.05f);
            ShrinkOverLife(smoke, grow: true);
            FadeOverLife(smoke, new Color(0.25f, 0.24f, 0.24f, 0.35f), new Color(0.2f, 0.2f, 0.2f, 0f));
            SavePs(flame, "VFX_TDFlame");
        }

        static GameObject CreateTowerPrefab(string name, string model, TowerKind kind, Material[] pipOn)
        {
            var root = new GameObject(name);
            var visual = InstantiateModel(TowersModels + model, root.transform);
            visual.name = "Visual";
            Transform head = FindDeep(visual.transform, "Head");
            Transform muzzle = FindDeep(visual.transform, "Muzzle");
            Transform coil = FindDeep(visual.transform, "Coil");
            float h = kind == TowerKind.Sniper ? 2.6f : kind == TowerKind.Tesla ? 2.4f : 1.6f;
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, h * 0.5f, 0f); col.radius = 0.8f; col.height = h;

            // indicadores de nível: 3 colunas (uma por caminho) de 4 blocos atrás da base
            var pips = new List<Renderer>();
            for (int p = 0; p < TowerData.Paths; p++)
                for (int t = 0; t < TowerData.MaxTier; t++)
                {
                    var pip = Primitive(root.transform, new Vector3((p - 1) * 0.16f, 0.32f + t * 0.085f, -0.66f), new Vector3(0.11f, 0.06f, 0.06f), "BS_TD_PipOff");
                    pip.name = $"Pip_{p}_{t}";
                    pip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    pips.Add(pip.GetComponent<MeshRenderer>());
                }
            var post = Primitive(root.transform, new Vector3(0f, 0.45f, -0.7f), new Vector3(0.52f, 0.46f, 0.04f), "BS_GunDark");
            post.name = "PipPanel";

            var tower = root.AddComponent<Tower>();
            Wire(tower, "head", head);
            Wire(tower, "muzzle", muzzle);
            if (coil != null) Wire(tower, "coil", coil);
            WireArray(tower, "pips", pips.ToArray());
            Wire(tower, "pipOff", Mat("BS_TD_PipOff"));
            WireArray(tower, "pipOn", pipOn);
            if (kind == TowerKind.Flamethrower && muzzle != null)
            {
                var flame = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{VfxDir}/VFX_TDFlame.prefab"), muzzle);
                flame.transform.localPosition = Vector3.zero;
                flame.transform.localRotation = Quaternion.identity;
                PrefabUtility.UnpackPrefabInstance(flame, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Wire(tower, "flame", flame.GetComponent<ParticleSystem>());
            }
            SetLayerRecursively(root, LayerBarricade);
            SavePrefab(root, name);
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{name}.prefab");
        }

        // ----------------------------------------------------------------------------- equilíbrio

        static StatMod M(float dmg = 1f, float rate = 1f, float range = 0f, int targets = 0, float splash = 0f, float burn = 0f, float burnTime = 0f,
                         float slow = 0f, float slowTime = 0f, float stun = 0f, float stunTime = 0f, float boss = 1f, bool camo = false, bool ap = false,
                         TDDamageType? type = null) => new StatMod
        {
            damageMul = dmg, fireRateMul = rate, rangeAdd = range, targetsAdd = targets, splashAdd = splash, burnDpsAdd = burn, burnTimeAdd = burnTime,
            slow = slow, slowTimeAdd = slowTime, stunChanceAdd = stun, stunTimeAdd = stunTime, bossMul = boss, camo = camo, armorPiercing = ap,
            changeType = type.HasValue, damageType = type ?? TDDamageType.Bullet,
        };

        static UpgradeTier T(string name, int cost, string desc, StatMod mod) => new UpgradeTier { name = name, cost = cost, description = desc, mod = mod };
        static UpgradePath P(string name, params UpgradeTier[] tiers) => new UpgradePath { name = name, tiers = tiers };

        static TowerData[] CreateTowerData(Material[] pipOn)
        {
            TowerData D(string file, string name, string model, TowerKind kind, int cost, string desc, TowerStats s, SoundId sound, float inacc, params UpgradePath[] paths)
            {
                var prefab = CreateTowerPrefab("Tower_" + file, model, kind, pipOn);
                return MakeAsset<TowerData>($"{TDDataDir}/Tower_{file}.asset", d =>
                {
                    d.displayName = name; d.kind = kind; d.cost = cost; d.description = desc; d.prefab = prefab; d.baseStats = s;
                    d.fireSound = sound; d.inaccuracy = inacc; d.paths = paths;
                    d.icon = CaptureIcon(prefab, "Icon_TD_" + file, new Vector3(18f, -150f, 0f));
                });
            }
            TowerStats S(float dmg, float rate, float range, int targets, TDDamageType type, float splash = 0f, bool camo = false, bool ap = false,
                         float burn = 0f, float burnTime = 0f, float stun = 0f, float stunTime = 0f, float speed = 0f) => new TowerStats
            {
                damage = dmg, fireRate = rate, range = range, targets = targets, damageType = type, splash = splash, camoDetection = camo, armorPiercing = ap,
                burnDps = burn, burnTime = burnTime, slow = 1f, slowTime = 0f, stunChance = stun, stunTime = stunTime, bossMultiplier = 1f, projectileSpeed = speed,
            };

            return new[]
            {
                D("MachineGun", "Metralhadora", "BS_TowerMG", TowerKind.MachineGun, 250,
                  "Rajadas rápidas num alvo. Barata e versátil; não fura blindagem nem vê camuflados sem upgrade.",
                  S(4f, 6f, 12f, 1, TDDamageType.Bullet), SoundId.ShootSMG, 0f,
                  P("Calibre",
                    T("Munição .50", 220, "Dano ×1,6.", M(dmg: 1.6f)),
                    T("Ponta perfurante", 450, "Fura blindagem.", M(ap: true)),
                    T("Projéteis explosivos", 1900, "Dano ×1,8 e explode em área pequena.", M(dmg: 1.8f, splash: 0f, type: TDDamageType.Explosive)),
                    T("Rompe-Colosso", 7500, "Dano ×2,5 e ×2 contra chefes.", M(dmg: 2.5f, boss: 2f))),
                  P("Cadência",
                    T("Ferrolho leve", 180, "Atira 35% mais rápido.", M(rate: 1.35f)),
                    T("Cano refrigerado", 400, "Atira 40% mais rápido.", M(rate: 1.4f)),
                    T("Minigun", 2300, "Cadência ×2,2.", M(rate: 2.2f, dmg: 1.1f)),
                    T("Tempestade de aço", 9000, "Cadência ×2 e acerta 3 alvos por rajada.", M(rate: 2f, targets: 2))),
                  P("Sensores",
                    T("Mira ótica", 150, "+3 m de alcance.", M(range: 3f)),
                    T("Radar térmico", 400, "Enxerga camuflados.", M(camo: true, range: 1f)),
                    T("Torre dupla", 1300, "Acerta 2 alvos; dano ×1,2.", M(targets: 1, dmg: 1.2f)),
                    T("Central de fogo", 5200, "+2 alvos, +4 m e cadência ×1,3.", M(targets: 2, range: 4f, rate: 1.3f)))),

                D("Cannon", "Canhão", "BS_TowerCannon", TowerKind.Cannon, 420,
                  "Granadas que explodem em área. Fere blindados; lento contra alvos isolados.",
                  S(22f, 0.9f, 13f, 10, TDDamageType.Explosive, splash: 2.2f, speed: 30f), SoundId.ShootShotgun, 0f,
                  P("Carga",
                    T("Pólvora extra", 300, "Dano ×1,5.", M(dmg: 1.5f)),
                    T("Granada grande", 650, "+1 m de área e +6 alvos.", M(splash: 1f, targets: 6)),
                    T("Obus pesado", 2700, "Dano ×2,2 e +0,8 m de área.", M(dmg: 2.2f, splash: 0.8f)),
                    T("Bombardeiro", 11000, "Dano ×3 e ×3 contra chefes.", M(dmg: 3f, boss: 3f))),
                  P("Fragmentação",
                    T("Estilhaços", 250, "+6 alvos por explosão.", M(targets: 6)),
                    T("Concussão", 600, "25% de chance de atordoar (0,6 s).", M(stun: 0.25f, stunTime: 0.6f)),
                    T("Bombas de fragmentação", 2400, "+1,2 m, dano ×1,4, +10 alvos.", M(splash: 1.2f, dmg: 1.4f, targets: 10)),
                    T("Chuva de ferro", 8500, "Cadência ×2 e +20% de atordoar.", M(rate: 2f, stun: 0.2f))),
                  P("Recarga",
                    T("Recarga rápida", 300, "Atira 40% mais rápido.", M(rate: 1.4f)),
                    T("Tubo longo", 500, "+4 m de alcance.", M(range: 4f)),
                    T("Canhão duplo", 2000, "Cadência ×1,8.", M(rate: 1.8f)),
                    T("Bateria automática", 7800, "Cadência ×2,2 e +3 m.", M(rate: 2.2f, range: 3f)))),

                D("Sniper", "Sniper", "BS_TowerSniper", TowerKind.Sniper, 350,
                  "Alcance do mapa inteiro, dano alto, perfura blindagem. Lento. Não vê camuflados sem upgrade.",
                  S(42f, 0.6f, 70f, 1, TDDamageType.Pierce, ap: true), SoundId.ShootRifle, 0f,
                  P("Calibre",
                    T("Bala pesada", 350, "Dano ×1,5.", M(dmg: 1.5f)),
                    T("Calibre .338", 900, "Dano ×1,8.", M(dmg: 1.8f)),
                    T("Antimaterial", 3300, "Dano ×2,5 e ×2 contra chefes.", M(dmg: 2.5f, boss: 2f)),
                    T("Canhão de trilho", 12500, "Dano ×3 e atravessa 4 alvos.", M(dmg: 3f, targets: 3))),
                  P("Tática",
                    T("Luneta noturna", 300, "Enxerga camuflados.", M(camo: true)),
                    T("Tiro no ombro", 650, "30% de chance de atordoar (0,5 s).", M(stun: 0.3f, stunTime: 0.5f)),
                    T("Ferida aberta", 2000, "Sangramento: 30 de dano/s por 3 s.", M(burn: 30f, burnTime: 3f)),
                    T("Marcador de alvo", 6000, "×1,5 contra chefes e +40% de atordoar.", M(boss: 1.5f, stun: 0.4f, stunTime: 0.6f))),
                  P("Semiautomático",
                    T("Ferrolho rápido", 400, "Atira 40% mais rápido.", M(rate: 1.4f)),
                    T("Semiautomático", 850, "Atira 60% mais rápido.", M(rate: 1.6f)),
                    T("Rajada", 3500, "Cadência ×2.", M(rate: 2f)),
                    T("Atirador de elite", 10000, "Cadência ×2 e dano ×1,3.", M(rate: 2f, dmg: 1.3f)))),

                D("Flamethrower", "Lança-chamas", "BS_TowerFlame", TowerKind.Flamethrower, 450,
                  "Cone de fogo de curto alcance em vários alvos + queimadura. Fogo fere blindados.",
                  S(5f, 8f, 7f, 8, TDDamageType.Fire, burn: 6f, burnTime: 2f), SoundId.FlameBurst, 0f,
                  P("Combustível",
                    T("Napalm", 350, "Queimadura +6/s e +1 s.", M(burn: 6f, burnTime: 1f)),
                    T("Gel inflamável", 750, "Queimadura +10/s.", M(burn: 10f)),
                    T("Fósforo branco", 3000, "Dano ×2 e queimadura +25/s.", M(dmg: 2f, burn: 25f)),
                    T("Inferno", 11000, "Dano ×2,5, queimadura +60/s, ×1,5 contra chefes.", M(dmg: 2.5f, burn: 60f, boss: 1.5f))),
                  P("Bocal",
                    T("Bocal longo", 300, "+2 m de alcance.", M(range: 2f)),
                    T("Jato largo", 600, "+6 alvos.", M(targets: 6)),
                    T("Alta pressão", 2200, "+3 m e cadência ×1,5.", M(range: 3f, rate: 1.5f)),
                    T("Dragão", 8000, "+4 m, +10 alvos, dano ×1,5.", M(range: 4f, targets: 10, dmg: 1.5f))),
                  P("Criogenia",
                    T("Fumaça densa", 250, "Deixa 25% mais lento por 1 s.", M(slow: 0.75f, slowTime: 1f)),
                    T("Visão térmica", 500, "Enxerga camuflados.", M(camo: true)),
                    T("Crio-lança", 2500, "Lentidão de 55% por 1,5 s.", M(slow: 0.45f, slowTime: 0.5f)),
                    T("Zero absoluto", 9000, "Lentidão de 65% e 8% de congelar (1,5 s).", M(slow: 0.35f, stun: 0.08f, stunTime: 1.5f)))),

                D("Tesla", "Tesla", "BS_TowerTesla", TowerKind.Tesla, 550,
                  "Raio que salta entre 4 inimigos; energia fere blindados e pode atordoar.",
                  S(14f, 1.2f, 10f, 4, TDDamageType.Energy, stun: 0.1f, stunTime: 0.3f), SoundId.TeslaZap, 0f,
                  P("Corrente",
                    T("Bobina extra", 400, "+2 saltos.", M(targets: 2)),
                    T("Arco duplo", 900, "+3 saltos e +1 m.", M(targets: 3, range: 1f)),
                    T("Tempestade", 3500, "+6 saltos e dano ×1,5.", M(targets: 6, dmg: 1.5f)),
                    T("Rede elétrica", 12000, "+12 saltos e dano ×2.", M(targets: 12, dmg: 2f))),
                  P("Voltagem",
                    T("Alta tensão", 450, "Dano ×1,6.", M(dmg: 1.6f)),
                    T("Sobrecarga", 1000, "Dano ×1,7.", M(dmg: 1.7f)),
                    T("Raio concentrado", 4000, "Dano ×2,5 e ×2 contra chefes.", M(dmg: 2.5f, boss: 2f)),
                    T("Fúria de Zeus", 13000, "Dano ×3 e cadência ×1,5.", M(dmg: 3f, rate: 1.5f))),
                  P("Pulso",
                    T("Choque", 350, "+15% de atordoar.", M(stun: 0.15f)),
                    T("Detector EM", 700, "Enxerga camuflados e atordoa +0,4 s.", M(camo: true, stunTime: 0.4f)),
                    T("Pulso EMP", 3000, "+25% de atordoar e cadência ×1,5.", M(stun: 0.25f, rate: 1.5f)),
                    T("Campo tesla", 10000, "Cadência ×2,5 e atordoa +0,5 s.", M(rate: 2.5f, stunTime: 0.5f)))),

                D("Mortar", "Morteiro", "BS_TowerMortar", TowerKind.Mortar, 600,
                  "Alcance enorme, granada lenta em arco com área grande. A explosão acerta camuflados.",
                  S(30f, 0.45f, 45f, 14, TDDamageType.Explosive, splash: 3f, speed: 18f), SoundId.MortarLaunch, 1.2f,
                  P("Ogiva",
                    T("Carga HE", 450, "Dano ×1,5.", M(dmg: 1.5f)),
                    T("Ogiva pesada", 1000, "+1 m de área e +10 alvos.", M(splash: 1f, targets: 10)),
                    T("Termobárica", 4000, "Dano ×2,2 e queima 20/s por 3 s.", M(dmg: 2.2f, burn: 20f, burnTime: 3f)),
                    T("Apocalipse", 14000, "Dano ×3, +2 m e ×2 contra chefes.", M(dmg: 3f, splash: 2f, boss: 2f))),
                  P("Cadência",
                    T("Equipe treinada", 400, "Atira 40% mais rápido.", M(rate: 1.4f)),
                    T("Carga dupla", 900, "Atira 50% mais rápido.", M(rate: 1.5f)),
                    T("Bateria de morteiros", 3500, "Cadência ×2,2.", M(rate: 2.2f)),
                    T("Barragem", 10000, "Cadência ×2,5.", M(rate: 2.5f))),
                  P("Especiais",
                    T("Granada de fumaça", 350, "Deixa 30% mais lento por 2 s.", M(slow: 0.7f, slowTime: 2f)),
                    T("Observador avançado", 700, "Mira em camuflados.", M(camo: true)),
                    T("Fragmentação", 2800, "+15 alvos e 20% de atordoar.", M(targets: 15, stun: 0.2f, stunTime: 0.5f)),
                    T("Arraso", 9000, "Dano ×1,8, +1,5 m e +20% de atordoar.", M(dmg: 1.8f, splash: 1.5f, stun: 0.2f)))),
            };
        }

        static TDWaveSet CreateTDWaves(TDEnemyData z, TDEnemyData c, TDEnemyData b, TDEnemyData a, TDEnemyData i, TDEnemyData col, TDEnemyData beh)
        {
            TDWaveGroup G(TDEnemyData e, int n, float interval, float delay = 0f, TDModifiers mods = TDModifiers.None) =>
                new TDWaveGroup { enemy = e, count = n, interval = interval, delay = delay, modifiers = mods };
            TDWave W(params TDWaveGroup[] g) => new TDWave { groups = g };
            const TDModifiers Camo = TDModifiers.Camo, Regen = TDModifiers.Regen, Fort = TDModifiers.Fortified;
            return MakeAsset<TDWaveSet>($"{TDDataDir}/TDWaves.asset", w =>
            {
                w.startMoney = 750; w.startLives = 100; w.waveBonusBase = 140; w.waveBonusPerWave = 30;
                w.waves = new[]
                {
                    W(G(z, 14, 1.1f)),                                                              // 1
                    W(G(z, 24, 0.75f)),                                                             // 2
                    W(G(z, 18, 0.7f), G(c, 10, 0.8f, 8f)),                                          // 3: corredores
                    W(G(z, 20, 0.6f), G(b, 5, 2.4f, 4f)),                                           // 4: brutamontes
                    W(G(c, 30, 0.4f)),                                                              // 5
                    W(G(z, 25, 0.5f), G(z, 8, 1f, 6f, Camo)),                                       // 6: CAMUFLADOS
                    W(G(i, 8, 1.6f), G(c, 16, 0.5f, 3f)),                                           // 7: inchados
                    W(G(a, 6, 2f), G(z, 22, 0.5f, 2f)),                                             // 8: BLINDADOS
                    W(G(b, 12, 1.2f), G(c, 12, 0.6f, 4f, Camo)),                                    // 9
                    W(G(z, 30, 0.4f), G(col, 1, 1f, 10f)),                                          // 10: COLOSSO
                    W(G(i, 14, 1f), G(z, 30, 0.35f, 2f, Regen)),                                    // 11: regeneradores
                    W(G(a, 12, 1.2f), G(b, 10, 1.2f, 6f)),                                          // 12
                    W(G(c, 40, 0.25f, 0f, Camo)),                                                   // 13
                    W(G(b, 16, 0.9f, 0f, Fort), G(i, 18, 0.8f, 5f)),                                // 14: fortificados
                    W(G(col, 2, 9f), G(a, 10, 1f, 4f)),                                             // 15
                    W(G(z, 40, 0.25f, 0f, Camo | Regen), G(c, 40, 0.25f, 6f)),                      // 16
                    W(G(b, 24, 0.7f, 0f, Fort), G(a, 18, 0.9f, 4f)),                                // 17
                    W(G(i, 28, 0.6f, 0f, Regen), G(col, 2, 8f, 6f)),                                // 18
                    W(G(col, 3, 6f, 0f), G(c, 50, 0.2f, 4f, Camo), G(a, 10, 1f, 10f, Fort)),        // 19
                    W(G(beh, 1, 1f, 8f), G(col, 2, 10f), G(a, 20, 0.7f, 4f, Fort)),                 // 20: BEHEMOTH
                };
            });
        }

        // ================================================================================== HUD

        static void BuildTDHud(TowerData[] towers)
        {
            var canvasGo = new GameObject("TD_HUD", typeof(RectTransform)) { layer = LayerUI };
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;
            var hud = canvasGo.AddComponent<TDHud>();
            Color dim = new Color(0f, 0f, 0f, 0.55f);

            // barras de vida (embaixo de tudo)
            var barRoot = Stretch("EnemyBars", root);
            var template = Rect("Bar", barRoot, Center, Center, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(46f, 6f));
            Img(template, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = false;
            var fill = Img(Stretch("Fill", template, 1f), new Color(1f, 0.25f, 0.2f));
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.raycastTarget = false;
            fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Wire(hud, "barRoot", barRoot); Wire(hud, "barTemplate", template);

            // topo
            var top = Rect("TopBar", root, TDTop, TDTop, TDTop, new Vector2(0f, -10f), new Vector2(860f, 50f));
            Img(top, dim).raycastTarget = false;
            Wire(hud, "moneyText", Txt(Rect("Money", top, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(260f, 40f)), "$ 650", 30, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f)));
            Wire(hud, "livesText", Txt(Rect("Lives", top, Center, Center, Center, new Vector2(-40f, 0f), new Vector2(240f, 40f)), "VIDAS 100", 26, TextAnchor.MiddleCenter, new Color(1f, 0.45f, 0.4f)));
            Wire(hud, "waveText", Txt(Rect("Wave", top, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(260f, 40f)), "ONDA 0 / 20", 26, TextAnchor.MiddleRight, Color.white));
            Wire(hud, "statusText", Txt(Rect("Status", root, TDTop, TDTop, TDTop, new Vector2(0f, -66f), new Vector2(1200f, 26f)), "", 17, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f)));

            // chefe
            var boss = Rect("BossBar", root, TDTop, TDTop, TDTop, new Vector2(0f, -108f), new Vector2(640f, 20f));
            Img(boss, new Color(0f, 0f, 0f, 0.75f)).raycastTarget = false;
            var bossFill = Img(Stretch("Fill", boss, 2f), new Color(0.85f, 0.15f, 0.12f));
            bossFill.type = Image.Type.Filled; bossFill.fillMethod = Image.FillMethod.Horizontal;
            bossFill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Wire(hud, "bossName", Txt(Rect("Name", boss, TDTop, TDTop, TDBottom, new Vector2(0f, 4f), new Vector2(640f, 26f)), "COLOSSO", 20, TextAnchor.LowerCenter, Color.white));
            Wire(hud, "bossBar", boss.gameObject); Wire(hud, "bossFill", bossFill);

            // barra de torres (canto inferior esquerdo)
            const float slot = 86f, gap = 8f;
            var barRect = Rect("TowerBar", root, BottomLeft, BottomLeft, BottomLeft, new Vector2(28f, 28f), new Vector2(towers.Length * (slot + gap) - gap, slot));
            var group = barRect.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false;
            var frames = new Image[towers.Length]; var icons = new Image[towers.Length]; var costs = new Text[towers.Length];
            for (int i = 0; i < towers.Length; i++)
            {
                var s = Rect("Slot" + i, barRect, BottomLeft, BottomLeft, BottomLeft, new Vector2(i * (slot + gap), 0f), new Vector2(slot, slot));
                frames[i] = Img(s, new Color(1f, 1f, 1f, 0.12f));
                Img(Stretch("Bg", s, 3f), new Color(0.05f, 0.06f, 0.07f, 0.85f));
                icons[i] = Img(Stretch("Icon", s, 8f), Color.white); icons[i].sprite = towers[i].icon; icons[i].preserveAspect = true;
                Txt(Rect("Key", s, TopLeft, TopLeft, TopLeft, new Vector2(6f, -4f), new Vector2(30f, 22f)), (i + 1).ToString(), 16, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.8f));
                costs[i] = Txt(Rect("Cost", s, TDBottom, TDBottom, TDBottom, new Vector2(0f, 4f), new Vector2(slot, 20f)), "$" + towers[i].cost, 15, TextAnchor.LowerCenter, Color.white);
            }
            Wire(hud, "towerBar", group);
            WireArray(hud, "slotFrames", frames); WireArray(hud, "slotIcons", icons); WireArray(hud, "slotCosts", costs);
            var info = Txt(Rect("TowerInfo", root, BottomLeft, BottomLeft, BottomLeft, new Vector2(30f, 150f), new Vector2(700f, 60f)), "", 18, TextAnchor.LowerLeft, Color.white);
            info.horizontalOverflow = HorizontalWrapMode.Wrap; info.fontStyle = FontStyle.Normal;
            Wire(hud, "towerInfo", info);
            Wire(hud, "buildHint", Txt(Rect("BuildHint", root, BottomLeft, BottomLeft, BottomLeft, new Vector2(30f, 122f), new Vector2(800f, 24f)), "[B] CONSTRUIR TORRES", 17, TextAnchor.LowerLeft, Color.white));
            Wire(hud, "prompt", Txt(Rect("Prompt", root, Center, Center, Center, new Vector2(0f, -70f), new Vector2(700f, 30f)), "", 20, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f)));

            BuildTDPanel(root, hud);
            BuildTDEndPanel(root, hud);
            SetLayerRecursively(canvasGo, LayerUI);
        }

        static Button TDButton(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string label, out Text text, out Image bg, int fontSize = 18)
        {
            var r = Rect(name, parent, anchor, anchor, anchor, pos, size);
            bg = Img(r, new Color(0.15f, 0.16f, 0.17f, 0.95f));
            bg.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var colors = b.colors; colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f); colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.8f); b.colors = colors;
            text = Txt(Stretch("Label", r), label, fontSize, TextAnchor.MiddleCenter, Color.white);
            return b;
        }

        static void BuildTDPanel(Transform root, TDHud hud)
        {
            const float w = 620f, h = 470f, col = 196f;
            var panel = Rect("TowerPanel", root, TDRight, TDRight, TDRight, new Vector2(-30f, 20f), new Vector2(w, h));
            Img(panel, new Color(0.04f, 0.05f, 0.06f, 0.92f)).raycastTarget = true;
            Img(Rect("Accent", panel, TopLeft, new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f)), Palette["BS_Hazard"]);
            Wire(hud, "panel", panel.gameObject);
            Wire(hud, "panelTitle", Txt(Rect("Title", panel, TopLeft, TopLeft, TopLeft, new Vector2(18f, -14f), new Vector2(520f, 36f)), "TORRE", 28, TextAnchor.UpperLeft, Color.white));
            var stats = Txt(Rect("Stats", panel, TopLeft, TopLeft, TopLeft, new Vector2(18f, -54f), new Vector2(w - 36f, 72f)), "", 15, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.85f));
            stats.horizontalOverflow = HorizontalWrapMode.Wrap; stats.fontStyle = FontStyle.Normal;
            Wire(hud, "panelStats", stats);
            TDButton(panel, "Close", new Vector2(1f, 1f), new Vector2(-34f, -30f), new Vector2(44f, 36f), "X", out Text _, out Image _, 20);
            Wire(hud, "closeButton", panel.Find("Close").GetComponent<Button>());

            var names = new Text[3]; var pips = new Image[12]; var upNames = new Text[3]; var upDescs = new Text[3]; var upCosts = new Text[3];
            var buttons = new Button[3]; var bgs = new Image[3];
            for (int p = 0; p < 3; p++)
            {
                float x = 18f + p * (col + 6f);
                var c = Rect("Path" + p, panel, TopLeft, TopLeft, TopLeft, new Vector2(x, -136f), new Vector2(col, 262f));
                Img(c, new Color(1f, 1f, 1f, 0.05f)).raycastTarget = false;
                names[p] = Txt(Rect("Name", c, TopLeft, TopLeft, TopLeft, new Vector2(10f, -8f), new Vector2(col - 20f, 24f)), "CAMINHO", 17, TextAnchor.UpperLeft, Color.white);
                for (int t = 0; t < 4; t++)
                    pips[p * 4 + t] = Img(Rect("Pip" + t, c, TopLeft, TopLeft, TopLeft, new Vector2(10f + t * 44f, -38f), new Vector2(38f, 8f)), new Color(1f, 1f, 1f, 0.15f));
                var b = TDButton(c, "Buy", TopLeft, new Vector2(col * 0.5f, -158f), new Vector2(col - 12f, 196f), "", out Text _, out Image bg);
                var br = b.GetComponent<RectTransform>(); br.pivot = new Vector2(0.5f, 0.5f);
                upNames[p] = Txt(Rect("UpName", br, TopLeft, TopLeft, TopLeft, new Vector2(10f, -10f), new Vector2(col - 32f, 44f)), "", 16, TextAnchor.UpperLeft, Color.white);
                upNames[p].horizontalOverflow = HorizontalWrapMode.Wrap;
                upDescs[p] = Txt(Rect("UpDesc", br, TopLeft, TopLeft, TopLeft, new Vector2(10f, -58f), new Vector2(col - 32f, 90f)), "", 14, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.8f));
                upDescs[p].horizontalOverflow = HorizontalWrapMode.Wrap; upDescs[p].fontStyle = FontStyle.Normal;
                upCosts[p] = Txt(Rect("UpCost", br, BottomLeft, BottomLeft, BottomLeft, new Vector2(10f, 8f), new Vector2(col - 32f, 26f)), "", 20, TextAnchor.LowerLeft, Color.white);
                buttons[p] = b; bgs[p] = bg;
            }
            WireArray(hud, "pathNames", names); WireArray(hud, "pathPips", pips); WireArray(hud, "upgradeNames", upNames);
            WireArray(hud, "upgradeDescs", upDescs); WireArray(hud, "upgradeCosts", upCosts); WireArray(hud, "upgradeButtons", buttons); WireArray(hud, "upgradeBgs", bgs);

            Wire(hud, "targetButton", TDButton(panel, "Target", BottomLeft, new Vector2(18f + 150f, 34f), new Vector2(300f, 44f), "ALVO: PRIMEIRO", out Text targetText, out Image _));
            Wire(hud, "targetText", targetText);
            var sell = TDButton(panel, "Sell", BottomRight, new Vector2(-18f - 130f, 34f), new Vector2(260f, 44f), "VENDER", out Text sellText, out Image sellBg);
            sellBg.color = new Color(0.45f, 0.12f, 0.1f, 0.95f);
            Wire(hud, "sellButton", sell); Wire(hud, "sellText", sellText);
            Txt(Rect("Hint", panel, TDBottom, TDBottom, TDTop, new Vector2(0f, -6f), new Vector2(w, 22f)), "E / ESC fecha  ·  o jogo continua rodando", 14, TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.5f));
            panel.gameObject.SetActive(false);
        }

        static void BuildTDEndPanel(Transform root, TDHud hud)
        {
            var end = Rect("EndPanel", root, Center, Center, Center, new Vector2(0f, 40f), new Vector2(760f, 320f));
            Img(end, new Color(0.03f, 0.04f, 0.05f, 0.94f)).raycastTarget = true;
            Wire(hud, "endPanel", end.gameObject);
            Wire(hud, "endTitle", Txt(Rect("Title", end, TDTop, TDTop, TDTop, new Vector2(0f, -30f), new Vector2(740f, 80f)), "VITÓRIA!", 64, TextAnchor.UpperCenter, Color.white));
            Wire(hud, "endStats", Txt(Rect("Stats", end, Center, Center, Center, new Vector2(0f, 0f), new Vector2(740f, 40f)), "", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f)));
            Wire(hud, "restartButton", TDButton(end, "Restart", TDBottom, new Vector2(-150f, 60f), new Vector2(260f, 56f), "JOGAR DE NOVO", out Text _, out Image _, 22));
            Wire(hud, "menuButton", TDButton(end, "Menu", TDBottom, new Vector2(150f, 60f), new Vector2(260f, 56f), "MENU", out Text _, out Image _, 22));
            end.gameObject.SetActive(false);
        }
    }
}
