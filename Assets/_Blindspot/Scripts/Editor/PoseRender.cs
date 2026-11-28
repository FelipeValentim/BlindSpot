using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Depuração sem Play: roda a cadeia completa do player (clipe UAL → PlayerAnimator → PlayerAimRig → PlayerWeaponRig)
    /// num clipe/arma/velocidade e renderiza a pose final em 3 vistas (câmera do jogo atrás-acima, lado, frente).
    /// Também mede a postura do tronco: inclinação para a frente, tombo lateral e torção do peito vs. mira.
    /// </summary>
    public static class PoseRender
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>Personagem usado pelas prévias (PoseRender e Weapon Hold Preview): -1 = o da cena; 0 = padrão; 1 = Sargento Lobo...</summary>
        public static int Skin = -1;

        /// <summary>true = as 3 vistas fecham na mão de apoio (de baixo, esquerda e frente), para conferir se ela atravessa a arma.</summary>
        public static bool CloseUpSupportHand = false;

        /// <summary>Aplica <see cref="Skin"/> na cópia do player (PlayerSkin funciona fora do Play).</summary>
        public static void ApplySkin(GameObject player)
        {
            if (Skin < 0) return;
            var skin = player.GetComponent<PlayerSkin>();
            if (skin != null) skin.Apply(Skin);
        }

        public static string Render(string clipName, float speed, int slot, bool crouching, float normalizedTime, string outPath) =>
            Render(clipName, speed, slot, crouching, false, normalizedTime, outPath);

        public static string Render(string clipName, float speed, int slot, bool crouching, bool aiming, float normalizedTime, string outPath)
        {
            var source = Object.FindAnyObjectByType<PlayerController>();
            if (source == null) return "Abra uma cena com o Player.";
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx")
                .OfType<AnimationClip>().First(c => c.name == clipName);
            PlayerWeaponRig.DebugDeltaTime = 1f / 60f;
            PlayerAnimator.DebugDeltaTime = 1f / 60f;
            bool started = !AnimationMode.InAnimationMode();
            if (started) AnimationMode.StartAnimationMode();
            var root = new GameObject("__PoseRender");
            root.transform.position = new Vector3(0f, 800f, 0f);
            PlayableGraph graph = default;
            string log;
            try
            {
                var player = Object.Instantiate(source.gameObject, root.transform);
                player.transform.localPosition = Vector3.zero; player.transform.localRotation = Quaternion.identity;
                ApplySkin(player);
                var controller = player.GetComponent<PlayerController>();
                var weapons = player.GetComponent<WeaponSystem>();
                var rig = player.GetComponent<PlayerWeaponRig>();
                var aimRig = player.GetComponent<PlayerAimRig>();
                var pa = player.GetComponent<PlayerAnimator>();
                var animator = player.GetComponentInChildren<Animator>();
                Call(weapons, "Awake"); Call(rig, "Awake"); Call(pa, "Awake");
                Set(controller, "<AimPoint>k__BackingField", player.transform.position + player.transform.forward * 15f + Vector3.up * 1.0f);
                Set(controller, "<IsCrouching>k__BackingField", crouching);
                Set(controller, "<IsAiming>k__BackingField", aiming);
                Set(controller, "planarVelocity", player.transform.forward * speed);
                Call(weapons, "Equip", slot);

                // eixos da cabeça na bind pose (como o PlayerWeaponRig calibra): frente e cima do personagem
                Transform headT = animator.GetBoneTransform(HumanBodyBones.Head);
                Vector3 headFwdL = Quaternion.Inverse(headT.rotation) * player.transform.forward;
                Vector3 headUpL = Quaternion.Inverse(headT.rotation) * player.transform.up;

                graph = PlayableGraph.Create("PoseRender");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "o", animator).SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                graph.Play();

                const float dt = 1f / 60f;
                float end = clip.length * (1f + normalizedTime);
                for (float t = 0f; t <= end; t += dt)                       // 1 ciclo de aquecimento (filtros/molas)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SamplePlayableGraph(graph, 0, t % clip.length);
                    AnimationMode.EndSampling();
                    Call(pa, "Update"); Call(pa, "LateUpdate");
                    if (aimRig != null) Call(aimRig, "LateUpdate");
                    Call(rig, "LateUpdate");
                }

                Transform B(HumanBodyBones b) => animator.GetBoneTransform(b);
                Vector3 up = player.transform.InverseTransformDirection((B(HumanBodyBones.Neck).position - B(HumanBodyBones.Hips).position).normalized);
                float lean = Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg, roll = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;
                Vector3 sh = player.transform.InverseTransformDirection(B(HumanBodyBones.RightUpperArm).position - B(HumanBodyBones.LeftUpperArm).position);
                float shoulderTilt = Mathf.Atan2(sh.y, new Vector2(sh.x, sh.z).magnitude) * Mathf.Rad2Deg;
                float hipsH = B(HumanBodyBones.Hips).position.y - player.transform.position.y;
                float headH = B(HumanBodyBones.Head).position.y - player.transform.position.y;
                Vector3 hf = headT.rotation * headFwdL, hu = headT.rotation * headUpL;
                float headPitch = Mathf.Asin(Mathf.Clamp(hf.y, -1f, 1f)) * Mathf.Rad2Deg;                       // + = olhando para cima
                Vector3 toAim = controller.AimPoint - headT.position;
                float aimPitch = Mathf.Asin(Mathf.Clamp(toAim.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                float headRoll = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, hf), Vector3.ProjectOnPlane(hu, hf), hf);   // tombo da cabeça
                Vector3 hfFlat = player.transform.InverseTransformDirection(hf); hfFlat.y = 0f;
                float headYaw = Mathf.Atan2(hfFlat.x, hfFlat.z) * Mathf.Rad2Deg;
                log = $"{clipName} {weapons.Current.displayName}{(crouching ? " agachado" : "")}{(aiming ? " mirando" : "")}: tronco p/ frente {lean:0}° · tombo lateral {roll:0}° · ombros inclinados {shoulderTilt:0}° · quadril {hipsH:0.00} m · cabeça {headH:0.00} m"
                    + $" | CABEÇA olha {headPitch:0}° (mira {aimPitch:0}°) · tombada {headRoll:0}° · yaw {headYaw:0}°"
                    + " | COLUNA por segmento (° p/ frente): " + SpineSegments(player.transform, B)
                    + $" | dentro da arma: mãoD {HandPenetration.Measure(B(HumanBodyBones.RightHand), weapons.CurrentModel)}"
                    + $" · mãoE {HandPenetration.Measure(B(HumanBodyBones.LeftHand), weapons.CurrentModel)}";

                // 3 vistas lado a lado
                const int W = 1500, H = 600;
                var rt = new RenderTexture(W, H, 24);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
                cam.targetTexture = rt;
                Vector3 c = player.transform.position + Vector3.up * (crouching ? 0.7f : 1f);
                var views = new[]
                {
                    (c + new Vector3(0.7f, 1.3f, -3.0f), 0),                  // câmera do jogo (atrás, ombro, de cima)
                    (c + new Vector3(-3.2f, 0.1f, 0f), 1),                     // lado
                    (c + new Vector3(0.3f, 0.2f, 3.2f), 2),                    // frente
                };
                if (CloseUpSupportHand)
                {
                    c = B(HumanBodyBones.LeftHand).position;
                    views = new[]
                    {
                        (c + new Vector3(-0.25f, -0.45f, 0.2f), 0),            // de baixo/esquerda
                        (c + new Vector3(-0.55f, 0.05f, 0f), 1),               // lado esquerdo
                        (c + new Vector3(0.1f, 0.15f, 0.55f), 2),              // frente
                    };
                }
                foreach (var (pos, i) in views)
                {
                    cam.rect = new Rect(i / 3f, 0f, 1f / 3f, 1f);
                    cam.fieldOfView = CloseUpSupportHand ? 45f : 40f;
                    cam.transform.position = pos;
                    cam.transform.LookAt(c);
                    cam.Render();
                }
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
                Object.DestroyImmediate(root);
                if (started) AnimationMode.StopAnimationMode();
                PlayerWeaponRig.DebugDeltaTime = -1f;
                PlayerAnimator.DebugDeltaTime = -1f;
            }
            return log;
        }

        /// <summary>Inclinação para a frente de cada trecho da coluna (quadril→...→pescoço). Trechos muito diferentes entre si
        /// = "quebra" no meio do tronco (barriga reta e peito curvado, por exemplo).</summary>
        static string SpineSegments(Transform root, System.Func<HumanBodyBones, Transform> B)
        {
            var chain = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
            var pts = chain.Select(B).Where(t => t != null).ToArray();
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Vector3 d = root.InverseTransformDirection(pts[i + 1].position - pts[i].position);
                parts.Add($"{pts[i].name}→{pts[i + 1].name} {Mathf.Atan2(d.z, d.y) * Mathf.Rad2Deg:0}");
            }
            return string.Join(" · ", parts);
        }

        static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Any).First(x => x.Name == method && x.GetParameters().Length == args.Length).Invoke(target, args);

        static void Set(object target, string field, object value) => target.GetType().GetField(field, Any)?.SetValue(target, value);
    }
}
