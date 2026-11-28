using System.Collections.Generic;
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
    /// Depuração sem Play: duplica o Player da cena aberta, equipa cada arma, aplica o Idle e roda o PlayerWeaponRig real
    /// (IK das mãos). Mede quantos cm cada mão ficou da empunhadura (Grip_R/Grip_L) e salva
    /// Captures/weapon_hold_*.png (vista 3/4 de trás e lateral). Ideal: ~5 cm (= palmOffset); > 8 cm = mão não alcança.
    /// </summary>
    public static class WeaponHoldPreview
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        [MenuItem("Blindspot/Debug/Weapon Hold Preview", priority = 101)]
        public static void RunMenu() => Debug.Log("[Blindspot] Weapon Hold: " + Run(false));

        /// <param name="aiming">Mede com o player mirando (botão direito) em vez de low ready.</param>
        /// <summary>Teste de encaixe: desloca o Grip_L da arma (x = direita, y = cima, z = frente da arma, em metros) antes de medir.
        /// Achou o valor que zera a mão "dentro da arma"? Leve-o para o empty no Blender (cotas) e volte a zero.</summary>
        public static Vector3 GripLNudge = Vector3.zero;

        public static string Run(bool aiming)
        {
            var source = Object.FindAnyObjectByType<PlayerController>();
            if (source == null) return "Abra uma cena com o Player (ex.: Scene_ApocalypticForest).";
            var log = new List<string>();
            PlayerWeaponRig.DebugDeltaTime = 0.05f;                 // fora do Play o deltaTime é ~0: molas/blends não assentariam
            bool startedMode = !AnimationMode.InAnimationMode();
            if (startedMode) AnimationMode.StartAnimationMode();
            var root = new GameObject("__WeaponHoldPreview");
            root.transform.position = new Vector3(0f, 600f, 0f);
            PlayableGraph graph = default;
            try
            {
                var player = Object.Instantiate(source.gameObject, root.transform);
                player.transform.localPosition = Vector3.zero;
                player.transform.localRotation = Quaternion.identity;
                PoseRender.ApplySkin(player);                        // PoseRender.Skin: medir também com o Sargento Lobo
                var controller = player.GetComponent<PlayerController>();
                var weapons = player.GetComponent<WeaponSystem>();
                var rig = player.GetComponent<PlayerWeaponRig>();
                var animator = player.GetComponentInChildren<Animator>();

                Call(weapons, "Awake");
                Call(rig, "Awake");                                   // pose de descanso dos braços = bind

                var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx")
                    .OfType<AnimationClip>().First(c => c.name == "UAL_Idle_Loop");
                graph = PlayableGraph.Create("WeaponHoldPreview");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "out", animator).SetSourcePlayable(AnimationClipPlayable.Create(graph, idle));
                graph.Play();

                Transform B(string n) => player.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
                Set(controller, "<AimPoint>k__BackingField", player.transform.position + player.transform.forward * 12f + Vector3.up * 1.4f);
                Set(controller, "<IsAiming>k__BackingField", aiming);

                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
                cam.fieldOfView = 30f;
                var rt = new RenderTexture(900, 700, 24);
                cam.targetTexture = rt;

                for (int i = 0; i < weapons.SlotCount; i++)
                {
                    Call(weapons, "Equip", i);
                    Transform gLn = FindDeep(weapons.CurrentModel, "Grip_L");
                    Vector3 gLRest = gLn != null ? gLn.localPosition : Vector3.zero;
                    if (gLn != null && GripLNudge != Vector3.zero)
                    {
                        Transform wm = weapons.CurrentModel;
                        gLn.position += wm.right * GripLNudge.x + wm.up * GripLNudge.y + wm.forward * GripLNudge.z;
                    }
                    AnimationMode.BeginSampling();
                    AnimationMode.SamplePlayableGraph(graph, 0, idle.length * 0.3f);
                    AnimationMode.EndSampling();
                    for (int k = 0; k < 40; k++) { Call(rig, "LateUpdate"); }   // molas/blends assentam
                    Transform model = weapons.CurrentModel;
                    Transform gR = FindDeep(model, "Grip_R"), gL = FindDeep(model, "Grip_L");
                    float dR = gR != null ? Vector3.Distance(B("Hand_R").position, gR.position) : -1f;
                    float dL = gL != null ? Vector3.Distance(B("Hand_L").position, gL.position) : -1f;
                    float reachL = Vector3.Distance(B("UpperArm_L").position, gL != null ? gL.position : Vector3.zero);
                    float armL = Vector3.Distance(B("UpperArm_L").position, B("LowerArm_L").position) + Vector3.Distance(B("LowerArm_L").position, B("Hand_L").position);
                    var inR = HandPenetration.Measure(B("Hand_R"), model);
                    var inL = HandPenetration.Measure(B("Hand_L"), model);
                    log.Add($"{weapons.Current.displayName}: mãoD={dR * 100f:0}cm mãoE={dL * 100f:0}cm (ombroE→grip {reachL:0.00} m / braço {armL:0.00} m)"
                        + $" · dentro da arma: D {inR} · E {inL}");

                    if (gLn != null) gLn.localPosition = gLRest;              // o modelo é compartilhado entre os slots: desfaz o teste

                    foreach (var (name, pos, rot) in new[] {
                        ("back", new Vector3(1.1f, 1.75f, -1.6f), Quaternion.Euler(14f, -32f, 0f)),
                        ("side", new Vector3(-1.9f, 1.4f, 0.35f), Quaternion.Euler(5f, 90f, 0f)) })
                    {
                        cam.transform.localPosition = pos; cam.transform.localRotation = rot;
                        cam.Render();
                        RenderTexture.active = rt;
                        var tex = new Texture2D(900, 700, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, 900, 700), 0, 0); tex.Apply();
                        RenderTexture.active = null;
                        Directory.CreateDirectory("Captures");
                        string skinTag = PoseRender.Skin > 0 ? $"_skin{PoseRender.Skin}" : "";
                        File.WriteAllBytes($"Captures/weapon_hold_{i + 1}_{name}{(aiming ? "_aim" : "")}{skinTag}.png", tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                }
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
                Object.DestroyImmediate(root);
                if (startedMode) AnimationMode.StopAnimationMode();
                PlayerWeaponRig.DebugDeltaTime = -1f;
            }
            return string.Join(" | ", log);
        }

        static void Call(object target, string method, params object[] args)
        {
            var m = target.GetType().GetMethods(Any).First(x => x.Name == method && x.GetParameters().Length == args.Length);
            m.Invoke(target, args);
        }

        static void Set(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, Any);
            if (f != null) f.SetValue(target, value);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform c in root) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }
    }
}
