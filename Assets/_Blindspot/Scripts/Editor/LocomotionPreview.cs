using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Depuração sem Play: avalia clipes de locomoção no Animator real do player (PlayableGraph, mesmo caminho do jogo:
    /// retarget Humanoid + root motion descartado) e salva Captures/locomotion_preview.png visto de trás.
    /// Também loga para onde o corpo está virado (deve ser +Z local ≈ (0,0,1)).
    /// </summary>
    public static class LocomotionPreview
    {
        const string PlayerModel = "Assets/_Blindspot/Models/BS_Player.fbx";
        const string UalPath = "Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx";

        [MenuItem("Blindspot/Debug/Locomotion Preview", priority = 100)]
        public static void Render() => Render(new[] { "UAL_Idle_Loop", "UAL_Walk_Loop", "UAL_Jog_Fwd_Loop", "UAL_Sprint_Loop" }, 0.3f, "Captures/locomotion_preview.png");

        /// <param name="clipNames">Clipes da UAL ("UAL_Jog_Fwd_Loop") ou do próprio player com prefixo "BS:" ("BS:JumpAir").</param>
        /// <param name="view">0 = de trás (câmera do jogo), 1 = de frente, 2 = de lado.</param>
        /// <summary>Aplica a correção de joelhos do PlayerAnimator no preview.</summary>
        public static bool AlignKnees = true;

        public static string Render(string[] clipNames, float normalizedTime, string outPath) => Render(clipNames, normalizedTime, outPath, 0);

        public static string Render(string[] clipNames, float normalizedTime, string outPath, int view)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModel);
            var clips = AssetDatabase.LoadAllAssetsAtPath(UalPath).OfType<AnimationClip>()
                .Concat(AssetDatabase.LoadAllAssetsAtPath(PlayerModel).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__"))
                        .Select(c => { var copy = c; return copy; })).ToArray();
            var root = new GameObject("__LocomotionPreview");
            root.transform.position = new Vector3(0f, 500f, 0f);
            var graphs = new List<PlayableGraph>();
            var log = new List<string>();
            // fora do Play o Animator só escreve os ossos dentro do AnimationMode (mesmo mecanismo do preview do Timeline)
            bool startedMode = !AnimationMode.InAnimationMode();
            if (startedMode) AnimationMode.StartAnimationMode();
            try
            {
                for (int i = 0; i < clipNames.Length; i++)
                {
                    string wanted = clipNames[i].StartsWith("BS:") ? clipNames[i].Substring(3) : clipNames[i];
                    var clip = clips.FirstOrDefault(c => c.name == wanted);
                    if (clip == null) { log.Add(clipNames[i] + ": não encontrado"); continue; }
                    var go = (GameObject)Object.Instantiate(model, root.transform);
                    go.transform.localPosition = view == 2 ? new Vector3(0f, 0f, i * 1.5f) : new Vector3(i * 1.3f, 0f, 0f);
                    go.transform.localRotation = Quaternion.identity;
                    var animator = go.GetComponent<Animator>();
                    animator.applyRootMotion = false;
                    var graph = PlayableGraph.Create("LocomotionPreview" + i);
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(graph, "out", animator);
                    output.SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                    graph.Play();
                    AnimationMode.BeginSampling();
                    AnimationMode.SamplePlayableGraph(graph, 0, clip.length * normalizedTime);
                    AnimationMode.EndSampling();
                    graphs.Add(graph);

                    Transform B(string n) => go.GetComponentsInChildren<Transform>().First(t => t.name == n);
                    if (AlignKnees)                                       // mesma correção do PlayerAnimator (joelho para a frente)
                    {
                        void Align(string u, string l, string f, float outward)
                        {
                            Transform up = B(u), lo = B(l), ft = B(f);
                            Vector3 axis = (ft.position - up.position).normalized;
                            Vector3 kd = Vector3.ProjectOnPlane(lo.position - up.position, axis);
                            Vector3 want = Vector3.ProjectOnPlane(Quaternion.AngleAxis(outward, Vector3.up) * go.transform.forward, axis);
                            if (kd.sqrMagnitude < 4e-4f || want.sqrMagnitude < 1e-4f) return;
                            up.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(kd, want, axis) * 0.9f, axis) * up.rotation;
                        }
                        void Clamp(string u, string f, float side)
                        {
                            Transform up = B(u), ft = B(f);
                            Vector3 fwd = go.transform.forward, right = Vector3.Cross(Vector3.up, fwd).normalized;
                            Vector3 h = ft.position - up.position;
                            float lat = Vector3.Dot(h, right) * side;
                            float ex = lat > 0.06f ? lat - 0.06f : lat < -0.03f ? lat + 0.03f : 0f;
                            if (Mathf.Abs(ex) < 0.002f) return;
                            float ang = Mathf.Asin(Mathf.Clamp(ex / Mathf.Max(0.3f, h.magnitude), -0.5f, 0.5f)) * Mathf.Rad2Deg;
                            up.rotation = Quaternion.AngleAxis(-ang * side, fwd) * up.rotation;
                        }
                        Clamp("UpperLeg_L", "Foot_L", -1f);
                        Clamp("UpperLeg_R", "Foot_R", 1f);
                        Align("UpperLeg_L", "LowerLeg_L", "Foot_L", -6f);
                        Align("UpperLeg_R", "LowerLeg_R", "Foot_R", 6f);
                    }
                    Vector3 f = Vector3.Cross(B("UpperLeg_R").position - B("UpperLeg_L").position, Vector3.up);
                    f.y = 0f;
                    Vector3 local = go.transform.InverseTransformDirection(f.normalized);
                    float knees = Vector3.Distance(B("LowerLeg_L").position, B("LowerLeg_R").position);
                    float feet = Vector3.Distance(B("Foot_L").position, B("Foot_R").position);
                    float hips = Vector3.Distance(B("UpperLeg_L").position, B("UpperLeg_R").position);
                    // afastamento LATERAL (eixo x do personagem): joelhos/pés "para dentro" = menor que o quadril
                    float Lat(string l, string r) => Mathf.Abs(go.transform.InverseTransformPoint(B(l).position).x - go.transform.InverseTransformPoint(B(r).position).x);
                    log.Add($"{clip.name}: corpo={local:F2} quadril={hips:0.00} joelhos={knees:0.00} pés={feet:0.00} latJoelhos={Lat("LowerLeg_L", "LowerLeg_R"):0.00} latPés={Lat("Foot_L", "Foot_R"):0.00} altQuadril={B("Hips").position.y - go.transform.position.y:0.00}");
                }

                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.65f);
                cam.fieldOfView = 35f;
                float cx = (clipNames.Length - 1) * 0.65f;
                if (view == 1) { cam.transform.localPosition = new Vector3(cx, 1.3f, 6.5f); cam.transform.localRotation = Quaternion.Euler(4f, 180f, 0f); }
                else if (view == 2) { cam.orthographic = true; cam.orthographicSize = 1.3f + clipNames.Length * 0.35f; cam.transform.localPosition = new Vector3(-6f, 1.0f, (clipNames.Length - 1) * 0.75f); cam.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); }
                else { cam.transform.localPosition = new Vector3(cx, 1.6f, -6.5f); cam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f); }   // atrás
                var rt = new RenderTexture(1200, 650, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1200, 650, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1200, 650), 0, 0); tex.Apply();
                RenderTexture.active = null;
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            finally
            {
                foreach (var g in graphs) g.Destroy();
                Object.DestroyImmediate(root);
                if (startedMode) AnimationMode.StopAnimationMode();
            }
            string result = string.Join(" | ", log);
            Debug.Log("[Blindspot] Locomotion Preview: " + result);
            return result;
        }
    }
}
