using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Veículos dirigíveis (mapas de ondas): 3 carros com interior completo para a primeira pessoa —
    /// GT cupê próprio (Tools/Blender/bs_vehicles.py) e os low poly de referência Ferrari F599 / Porsche Panamera
    /// (CC-BY 4.0, kulonee; convertidos por Tools/Blender/bs_refcars.py). Cada um vira um prefab com Rigidbody, colisores,
    /// WheelColliders calibrados, rodas visuais, painel vivo (VehicleCockpit) e áudio; mais câmera, HUD e VehicleDriver.
    /// </summary>
    public static partial class BlindspotSceneBuilder
    {
        const int LayerVehicle = 11;
        const string VehiclesModels = "Vehicles/";

        /// <summary>Tudo que muda de um carro para outro (o resto usa os padrões do VehicleController).</summary>
        sealed class CarSpec
        {
            public string prefab, model, wheelF, wheelR;
            public float mass = 1600f, radiusF = 0.35f, radiusR = 0.35f, springF = 52000f, springR = 48000f, damper = 5200f;
            public Vector3 lowerCenter, lowerSize, cabinCenter, cabinSize, ramHalf, com = new Vector3(0f, 0.36f, 0.05f);
            public Keyframe[] torque;                 // null = curva padrão do controller (V8 ~450 cv)
            public float[] gears;
            public float revLimit, shiftUp, shiftDown, finalDrive, brakeTorque;
            public float speedMax = 240f, rpmMax = 8000f, wheelRadius = 0.165f;
        }

        static readonly CarSpec[] Cars =
        {
            // GT cupê próprio (bs_vehicles.py): V6 biturbo ~600 cv, 1.740 kg, rodas 20"
            new CarSpec
            {
                prefab = "Car_GT", model = "BS_CarGT", wheelF = "BS_CarWheel", wheelR = "BS_CarWheel",
                mass = 1740f, radiusF = 0.355f, radiusR = 0.355f, springF = 56000f, springR = 52000f, damper = 5500f,
                lowerCenter = new Vector3(0f, 0.60f, 0f), lowerSize = new Vector3(1.88f, 0.62f, 4.66f),
                cabinCenter = new Vector3(0f, 1.13f, -0.35f), cabinSize = new Vector3(1.40f, 0.42f, 2.2f),
                ramHalf = new Vector3(1.12f, 0.8f, 2.45f), com = new Vector3(0f, 0.34f, 0.08f),
                torque = new[] { new Keyframe(1000f, 380f), new Keyframe(2500f, 560f), new Keyframe(3300f, 650f), new Keyframe(5800f, 650f), new Keyframe(7100f, 560f) },
                gears = new[] { 4.06f, 2.30f, 1.59f, 1.25f, 1.00f, 0.80f }, revLimit = 7100f, shiftUp = 6800f, shiftDown = 2800f, finalDrive = 3.70f,
                brakeTorque = 2900f, speedMax = 320f, rpmMax = 8000f,
            },
            // Ferrari F599: V12 ~620 cv, motor dianteiro-central, roda traseira maior
            new CarSpec
            {
                prefab = "Car_F599", model = "BS_F599", wheelF = "BS_F599WheelF", wheelR = "BS_F599WheelR",
                mass = 1690f, radiusF = 0.339f, radiusR = 0.364f, springF = 54000f, springR = 52000f, damper = 5400f,
                lowerCenter = new Vector3(0f, 0.60f, 0.0f), lowerSize = new Vector3(1.92f, 0.62f, 4.56f),
                cabinCenter = new Vector3(0f, 1.10f, -0.35f), cabinSize = new Vector3(1.40f, 0.40f, 2.0f),
                ramHalf = new Vector3(1.10f, 0.8f, 2.40f), com = new Vector3(0f, 0.34f, 0.10f),
                torque = new[] { new Keyframe(1000f, 420f), new Keyframe(3000f, 520f), new Keyframe(5600f, 608f), new Keyframe(7000f, 590f), new Keyframe(8400f, 520f) },
                gears = new[] { 3.15f, 2.18f, 1.57f, 1.19f, 0.94f, 0.76f }, revLimit = 8400f, shiftUp = 8000f, shiftDown = 3200f, finalDrive = 3.9f,
                brakeTorque = 2900f, speedMax = 360f, rpmMax = 9000f,
            },
            // Porsche Panamera: V8 biturbo ~500 cv, sedã mais pesado e mais alto
            new CarSpec
            {
                prefab = "Car_Panamera", model = "BS_Panamera", wheelF = "BS_PanameraWheelF", wheelR = "BS_PanameraWheelR",
                mass = 1880f, radiusF = 0.373f, radiusR = 0.373f, springF = 60000f, springR = 56000f, damper = 5800f,
                lowerCenter = new Vector3(0f, 0.66f, 0.06f), lowerSize = new Vector3(1.98f, 0.66f, 4.92f),
                cabinCenter = new Vector3(0f, 1.18f, -0.55f), cabinSize = new Vector3(1.50f, 0.42f, 2.6f),
                ramHalf = new Vector3(1.15f, 0.85f, 2.60f), com = new Vector3(0f, 0.40f, 0.05f),
                torque = new[] { new Keyframe(1000f, 420f), new Keyframe(2000f, 700f), new Keyframe(5000f, 700f), new Keyframe(6000f, 620f), new Keyframe(6800f, 520f) },
                gears = new[] { 4.16f, 2.37f, 1.56f, 1.16f, 0.86f, 0.69f }, revLimit = 6800f, shiftUp = 6300f, shiftDown = 2400f, finalDrive = 3.2f,
                brakeTorque = 3000f, speedMax = 300f, rpmMax = 8000f, wheelRadius = 0.17f,
            },
        };

        static WheelFrictionCurve Friction(float exSlip, float exValue, float asSlip, float asValue, float stiffness) => new WheelFrictionCurve
        {
            extremumSlip = exSlip, extremumValue = exValue, asymptoteSlip = asSlip, asymptoteValue = asValue, stiffness = stiffness,
        };

        static AudioClip VehicleClip(string name)
        {
            string path = $"{Root}/Audio/Vehicles/{name}.wav";
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) return null;
            var st = imp.defaultSampleSettings;
            st.loadType = AudioClipLoadType.DecompressOnLoad; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = 0.6f;
            imp.defaultSampleSettings = st; imp.forceToMono = true; imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static AudioSource LoopSource(GameObject go, AudioClip clip, float minD, float maxD)
        {
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.playOnAwake = true; a.volume = 0f;
            a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = minD; a.maxDistance = maxD;
            a.dopplerLevel = 0.3f; a.bypassReverbZones = true;
            return a;
        }

        // ------------------------------------------------------------------ materiais dos carros

        /// <summary>URP Lit transparente, dos dois lados (vidro visto de dentro e de fora) e sem projetar sombra.</summary>
        static void MakeGlass(Material m, float alpha)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            Color c = m.GetColor("_BaseColor"); c.a = alpha; m.SetColor("_BaseColor", c);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
        }

        static Texture2D CarTexture(string path)
        {
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                // textura-paleta 64x64: cada face aponta para o centro de uma célula — sem filtro nem mipmap (senão as cores vazam)
                ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Chamado no fim de CreateMaterials: vidro/lentes transparentes, forro e espelho, carrocerias texturizadas.</summary>
        static void CreateCarMaterials()
        {
            MakeGlass(Mat("BS_CarGlass"), 0.38f);
            MakeGlass(Mat("BS_CarLens"), 0.3f);
            Mat("BS_CarLens").SetFloat("_Smoothness", 0.95f);
            var lining = Mat("BS_CarLining"); lining.SetFloat("_Cull", 0f); lining.doubleSidedGI = true; EditorUtility.SetDirty(lining);
            Mat("BS_CarMirror").SetFloat("_Metallic", 0.8f); Mat("BS_CarMirror").SetFloat("_Smoothness", 0.95f);
            Mat("BS_CarGaugeFace").SetFloat("_Smoothness", 0.2f);   // fosco: com a luz de cabine perto, brilho deixava o fundo branco
            Mat("BS_CarGrip").SetFloat("_Smoothness", 0.35f);
            Mat("BS_CarSeat").SetFloat("_Smoothness", 0.3f);
            foreach (string id in new[] { "F599", "Panamera" })
            {
                var baseTex = CarTexture($"{ModelsDir}/Vehicles/Textures/{id}_Base.png");
                if (baseTex == null) { Debug.LogWarning($"[Blindspot] Textura do {id} não encontrada (rode bs_refcars.py)."); continue; }
                var m = GetOrCreateMaterial($"BS_{id}Body", Color.white);
                m.SetTexture("_BaseMap", baseTex);
                m.SetFloat("_Smoothness", 0.55f);
                var emit = CarTexture($"{ModelsDir}/Vehicles/Textures/{id}_Emit.png");
                if (emit != null)
                {
                    m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", emit); m.SetColor("_EmissionColor", Color.white * 1.6f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(m);
            }
        }

        // ------------------------------------------------------------------ prefab

        static GameObject CreateCarPrefab(CarSpec s)
        {
            var root = new GameObject(s.prefab);
            var visual = InstantiateModel(VehiclesModels + s.model, root.transform);
            visual.name = "Visual";

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = s.mass;
            rb.linearDamping = 0f; rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // casco: carroceria baixa + cabine (o chão é tocado só pelas rodas)
            var lower = root.AddComponent<BoxCollider>(); lower.center = s.lowerCenter; lower.size = s.lowerSize;
            var cabin = root.AddComponent<BoxCollider>(); cabin.center = s.cabinCenter; cabin.size = s.cabinSize;

            var vc = root.AddComponent<VehicleController>();
            var so = new SerializedObject(vc);
            var list = so.FindProperty("wheels");
            var names = new[] { ("Wheel_FL", true, true), ("Wheel_FR", true, false), ("Wheel_RL", false, true), ("Wheel_RR", false, false) };
            list.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var (n, front, left) = names[i];
                Transform anchor = FindDeep(visual.transform, n);
                const float travel = 0.2f, target = 0.5f;
                var wcGo = new GameObject("WC_" + n.Substring(6));
                wcGo.transform.SetParent(root.transform, false);
                wcGo.transform.localPosition = root.transform.InverseTransformPoint(anchor.position) + Vector3.up * travel * target;
                var wc = wcGo.AddComponent<WheelCollider>();
                wc.radius = front ? s.radiusF : s.radiusR; wc.mass = 22f; wc.wheelDampingRate = 0.3f;
                wc.suspensionDistance = travel; wc.forceAppPointDistance = 0.12f;
                wc.suspensionSpring = new JointSpring { spring = front ? s.springF : s.springR, damper = s.damper, targetPosition = target };
                // pneu esportivo: pico de aderência com pouco deslizamento, queda suave depois (dá para controlar a derrapagem)
                wc.forwardFriction = Friction(0.32f, 1f, 0.9f, 0.78f, 1.3f);
                // traseira com um pouco MAIS aderência lateral que a frente: o carro sai de frente no limite (estável), como um carro de rua
                wc.sidewaysFriction = Friction(0.22f, 1f, 0.6f, 0.85f, front ? 1.18f : 1.38f);

                var wheel = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(VehiclesModels + (front ? s.wheelF : s.wheelR)), root.transform);
                wheel.name = n + "_Visual";
                wheel.transform.position = anchor.position;
                if (!left) wheel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // aro para fora já no editor (em jogo o controller faz o mesmo)

                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("collider").objectReferenceValue = wc;
                el.FindPropertyRelative("visual").objectReferenceValue = wheel.transform;
                el.FindPropertyRelative("front").boolValue = front;
                el.FindPropertyRelative("left").boolValue = left;
            }
            so.FindProperty("seat").objectReferenceValue = FindDeep(visual.transform, "Seat");
            so.FindProperty("exitLeft").objectReferenceValue = FindDeep(visual.transform, "Exit_L");
            so.FindProperty("exitRight").objectReferenceValue = FindDeep(visual.transform, "Exit_R");
            so.FindProperty("driverEye").objectReferenceValue = FindDeep(visual.transform, "DriverEye");
            so.FindProperty("ramMask").intValue = 1 << LayerEnemy;
            so.FindProperty("ramHalfExtents").vector3Value = s.ramHalf;
            so.FindProperty("centerOfMass").vector3Value = s.com;
            if (s.torque != null) so.FindProperty("torqueCurve").animationCurveValue = new AnimationCurve(s.torque);
            if (s.gears != null)
            {
                var g = so.FindProperty("gearRatios"); g.arraySize = s.gears.Length;
                for (int i = 0; i < s.gears.Length; i++) g.GetArrayElementAtIndex(i).floatValue = s.gears[i];
            }
            if (s.revLimit > 0f) so.FindProperty("revLimit").floatValue = s.revLimit;
            if (s.shiftUp > 0f) so.FindProperty("shiftUpRpm").floatValue = s.shiftUp;
            if (s.shiftDown > 0f) so.FindProperty("shiftDownRpm").floatValue = s.shiftDown;
            if (s.finalDrive > 0f) so.FindProperty("finalDrive").floatValue = s.finalDrive;
            if (s.brakeTorque > 0f) so.FindProperty("brakeTorque").floatValue = s.brakeTorque;
            var audio = new GameObject("EngineAudio"); audio.transform.SetParent(root.transform, false); audio.transform.localPosition = new Vector3(0f, 0.6f, 1.6f);
            so.FindProperty("engineAudio").objectReferenceValue = LoopSource(audio, VehicleClip("EngineLoop"), 4f, 70f);
            var skid = new GameObject("SkidAudio"); skid.transform.SetParent(root.transform, false); skid.transform.localPosition = new Vector3(0f, 0.2f, -0.5f);
            so.FindProperty("skidAudio").objectReferenceValue = LoopSource(skid, VehicleClip("TireSkid"), 3f, 50f);
            so.ApplyModifiedPropertiesWithoutUndo();

            // painel vivo: volante e ponteiros giram em torno do eixo peça -> empty "<peça>_Axis" (no espaço do pai)
            var cockpit = root.AddComponent<VehicleCockpit>();
            var co = new SerializedObject(cockpit);
            co.FindProperty("car").objectReferenceValue = vc;
            foreach (var (part, field, axisField) in new[] { ("SteeringWheel", "steeringWheel", "steerAxis"), ("Needle_Speed", "needleSpeed", "speedAxis"), ("Needle_Rpm", "needleRpm", "rpmAxis") })
            {
                Transform p = FindDeep(visual.transform, part), ax = FindDeep(visual.transform, part + "_Axis");
                if (p == null || ax == null) { Debug.LogWarning($"[Blindspot] {s.model}: peça {part} sem eixo"); continue; }
                co.FindProperty(field).objectReferenceValue = p;
                co.FindProperty(axisField).vector3Value = p.parent.InverseTransformDirection(ax.position - p.position).normalized;
            }
            co.FindProperty("rearMirror").objectReferenceValue = FindDeep(visual.transform, "RearMirror");
            co.FindProperty("rearMirrorNormal").objectReferenceValue = FindDeep(visual.transform, "RearMirror_N");
            co.FindProperty("mirrorMaterial").objectReferenceValue = GetOrCreateMaterial("BS_CarMirrorView", Color.white, 0f, "Universal Render Pipeline/Unlit");
            co.FindProperty("speedMax").floatValue = s.speedMax;
            co.FindProperty("wheelRadius").floatValue = s.wheelRadius;
            co.FindProperty("rpmMax").floatValue = s.rpmMax;
            co.ApplyModifiedPropertiesWithoutUndo();

            // portas dianteiras (peças Door_L/Door_R): eixo dobradiça -> empty, sinal que abre para FORA, ponto do jogador
            var doors = root.AddComponent<VehicleDoors>();
            var dso = new SerializedObject(doors);
            foreach (var (side, field) in new[] { ("L", "left"), ("R", "right") })
            {
                Transform door = FindDeep(visual.transform, "Door_" + side), ax = FindDeep(visual.transform, "Door_" + side + "_Axis");
                Transform point = FindDeep(visual.transform, "DoorPoint_" + side);
                if (door == null || ax == null || point == null) { Debug.LogWarning($"[Blindspot] {s.model}: porta {side} incompleta"); continue; }
                Vector3 axisParent = door.parent.InverseTransformDirection(ax.position - door.position).normalized;
                // testa o sentido: girar +20° deve afastar o centro da porta da linha de centro do carro
                var rend = door.GetComponentInChildren<Renderer>();
                Vector3 c = rend != null ? rend.bounds.center : door.position;
                Vector3 axisWorld = door.parent.TransformDirection(axisParent);
                Vector3 turned = door.position + Quaternion.AngleAxis(20f, axisWorld) * (c - door.position);
                float before = Mathf.Abs(root.transform.InverseTransformPoint(c).x), after = Mathf.Abs(root.transform.InverseTransformPoint(turned).x);
                var el = dso.FindProperty(field);
                el.FindPropertyRelative("door").objectReferenceValue = door;
                el.FindPropertyRelative("axis").vector3Value = axisParent;
                el.FindPropertyRelative("sign").floatValue = after > before ? 1f : -1f;
                el.FindPropertyRelative("approach").objectReferenceValue = point;
            }
            dso.ApplyModifiedPropertiesWithoutUndo();

            // parado vira obstáculo da NavMesh (zumbis contornam o carro estacionado)
            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box; obs.center = new Vector3(0f, 0.8f, s.lowerCenter.z);
            obs.size = new Vector3(s.lowerSize.x + 0.04f, 1.4f, s.lowerSize.z + 0.02f);
            obs.carving = true; obs.carveOnlyStationary = true;

            SetLayerRecursively(root, LayerVehicle);
            SavePrefab(root, s.prefab);
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/{s.prefab}.prefab");
        }

        /// <summary>Carros na estrada, câmera de perseguição, HUD e o VehicleDriver no player.</summary>
        static void BuildVehicles(GameObject player, Camera mainCam)
        {
            var prefabs = new Dictionary<string, GameObject>();
            foreach (CarSpec s in Cars)
            {
                if (LoadModel(VehiclesModels + s.model) == null) { Debug.LogWarning($"[Blindspot] Modelo {s.model} ausente: carro ignorado."); continue; }
                prefabs[s.prefab] = CreateCarPrefab(s);
            }
            var holder = new GameObject("Vehicles").transform;
            foreach (var (name, seg, t, side) in new[] { ("Car_GT", 2, 0.75f, 1.7f), ("Car_F599", 3, 0.55f, -1.7f), ("Car_Panamera", 1, 0.55f, 1.7f) })
            {
                if (!prefabs.TryGetValue(name, out GameObject prefab)) continue;
                Vector2 a = Road[seg], b = Road[seg + 1];
                Vector2 dir = (b - a).normalized, n = new Vector2(-dir.y, dir.x);
                Quaternion rot = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + (side < 0f ? 180f : 0f), 0f);
                // procura ao longo do trecho um lugar sem carcaças/barris/árvores (senão o carro nasce em cima e capota)
                Physics.SyncTransforms();
                Vector3 pos = Vector3.zero; bool found = false;
                foreach (float dt in new[] { 0f, 0.08f, -0.08f, 0.16f, -0.16f, 0.24f, -0.24f, 0.32f, -0.32f })
                {
                    float tt = Mathf.Clamp(t + dt, 0.08f, 0.92f);
                    Vector2 p = Vector2.Lerp(a, b, tt) + n * side;
                    pos = GroundPoint(new Vector3(p.x, 0f, p.y)) + Vector3.up * 0.08f;
                    bool blocked = false;
                    foreach (Collider c in Physics.OverlapBox(pos + Vector3.up * 1.0f, new Vector3(1.3f, 0.55f, 2.9f), rot, ~0, QueryTriggerInteraction.Ignore))
                        if (c.GetComponent<Terrain>() == null && !c.name.StartsWith("Terrain") && !c.name.StartsWith("BS_RoadStrip")) { blocked = true; break; }
                    if (!blocked) { found = true; break; }
                }
                if (!found) Debug.LogWarning($"[Blindspot] {name}: sem trecho livre no segmento {seg}; usando o último candidato.");
                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
                car.transform.SetPositionAndRotation(pos, rot);
            }

            // câmera de perseguição (CinemachineCamera própria) + transição curta entre a do jogador e a do carro
            var brain = mainCam.GetComponent<CinemachineBrain>();
            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);
            var camGo = new GameObject("VehicleCam");
            var vcam = camGo.AddComponent<CinemachineCamera>();
            vcam.Lens = LensSettings.Default; vcam.Lens.FieldOfView = 60f; vcam.Lens.NearClipPlane = 0.1f; vcam.Lens.FarClipPlane = 260f;
            var follow = camGo.AddComponent<VehicleCamera>();
            SetMask(follow, "obstacleMask", envMask);

            var driver = player.AddComponent<VehicleDriver>();
            Wire(driver, "vehicleCamera", follow);
            // corpo do motorista: quadril no banco, mãos no volante (IK), cabeça escondida na câmera interna
            var anim = player.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                var rig = anim.gameObject.AddComponent<DriverRig>();
                Wire(rig, "root", player.transform);
                Wire(driver, "animator", anim);
                Wire(driver, "rig", rig);
            }
            var carried = player.transform.Find("WeaponPivot");
            if (carried != null) Wire(driver, "carried", carried.gameObject);
            SetMask(driver, "exitBlockMask", envMask | (1 << LayerVehicle) | (1 << LayerBarricade));
            var disable = new List<Object>();
            foreach (var type in new[] { typeof(PlayerController), typeof(WeaponSystem), typeof(PlayerWeaponRig), typeof(PlayerAimRig), typeof(PlayerAnimator), typeof(PlacementSystem) })
            {
                var c = player.GetComponent(type);
                if (c != null) disable.Add(c);
            }
            WireArray(driver, "disableWhileDriving", disable.ToArray());

            // HUD: aviso de entrar + velocímetro (km/h, marcha, giro)
            var canvasGo = new GameObject("VehicleHUD", typeof(RectTransform)) { layer = LayerUI };
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 4;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasGo.transform;
            var hud = canvasGo.AddComponent<VehicleHud>();
            Wire(hud, "prompt", Txt(Rect("Prompt", root, Center, Center, Center, new Vector2(0f, -110f), new Vector2(600f, 34f)), "", 24, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f)));
            // no centro de baixo, no lugar da barra de armas (que some dirigindo); o anel de vida do jogador fica à direita
            var bottomCenter = new Vector2(0.5f, 0f);
            var gauge = Rect("Speedo", root, bottomCenter, bottomCenter, bottomCenter, new Vector2(0f, 20f), new Vector2(240f, 240f));
            var ring = RingSprite("UI_Ring", 0.86f);
            var bg = Img(Stretch("RingBg", gauge), new Color(1f, 1f, 1f, 0.16f));
            bg.sprite = ring; bg.type = Image.Type.Filled; bg.fillMethod = Image.FillMethod.Radial360; bg.fillOrigin = (int)Image.Origin360.Bottom; bg.fillClockwise = true; bg.fillAmount = 0.75f;
            bg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f); bg.raycastTarget = false;
            var fill = Img(Stretch("RingRpm", gauge), new Color(1f, 0.82f, 0.3f));
            fill.sprite = ring; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Radial360; fill.fillOrigin = (int)Image.Origin360.Bottom; fill.fillClockwise = true;
            fill.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f); fill.raycastTarget = false;
            Wire(hud, "rpmFill", fill);
            Wire(hud, "speedText", Txt(Rect("Speed", gauge, Center, Center, Center, new Vector2(0f, 14f), new Vector2(220f, 70f)), "0", 64, TextAnchor.MiddleCenter, Color.white));
            Txt(Rect("Unit", gauge, Center, Center, Center, new Vector2(0f, -30f), new Vector2(200f, 24f)), "KM/H", 18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            Wire(hud, "gearText", Txt(Rect("Gear", gauge, Center, Center, Center, new Vector2(0f, -66f), new Vector2(120f, 40f)), "1", 32, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f)));
            Wire(hud, "gauge", gauge.gameObject);
            var controls = Txt(Rect("Controls", root, BottomLeft, BottomLeft, BottomLeft, new Vector2(30f, 30f), new Vector2(560f, 52f)),
                "W acelera  ·  S freia / ré  ·  A D esterça  ·  ESPAÇO freio de mão\nmouse olha  ·  V câmera interna  ·  F sai (devagar)", 17, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.7f));
            Wire(hud, "controlsText", controls);
            // HUD de a pé que não vale dirigindo: barra de armas e a linha de teclas do topo (o HUD do jogador é montado antes)
            var hide = new List<Object>();
            foreach (Transform t in Object.FindObjectsByType<Transform>())
                if ((t.name == "Hotbar" || t.name == "Controls") && t.root.name == "HUD") hide.Add(t.gameObject);
            if (hide.Count == 0) Debug.LogWarning("[Blindspot] HUD do jogador não encontrado: barra de armas não some ao dirigir.");
            WireArray(hud, "hideWhileDriving", hide.ToArray());
            SetLayerRecursively(canvasGo, LayerUI);
        }
    }
}
