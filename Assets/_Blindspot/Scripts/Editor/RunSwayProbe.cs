using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Depuração sem Play: o Player da cena aberta corre (jog) um ciclo inteiro com cada arma, passando pela cadeia completa
    /// (clipe → PlayerAnimator → PlayerWeaponRig). Mede o "gingado": quanto o tronco (quadril→pescoço) varre de lado e
    /// para frente/trás no referencial da mira, em cm, e a torção do peito.
    /// </summary>
    public static class RunSwayProbe
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static string Measure(string clipName, float speed)
        {
            var source = Object.FindAnyObjectByType<PlayerController>();
            if (source == null) return "Abra uma cena com o Player.";
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx")
                .OfType<AnimationClip>().First(c => c.name == clipName);
            PlayerWeaponRig.DebugDeltaTime = 1f / 60f;
            PlayerAnimator.DebugDeltaTime = 1f / 60f;
            bool started = !AnimationMode.InAnimationMode();
            if (started) AnimationMode.StartAnimationMode();
            var root = new GameObject("__RunSway");
            root.transform.position = new Vector3(0f, 800f, 0f);
            PlayableGraph graph = default;
            var log = new System.Collections.Generic.List<string>();
            try
            {
                var player = Object.Instantiate(source.gameObject, root.transform);
                player.transform.localPosition = Vector3.zero; player.transform.localRotation = Quaternion.identity;
                var controller = player.GetComponent<PlayerController>();
                var weapons = player.GetComponent<WeaponSystem>();
                var rig = player.GetComponent<PlayerWeaponRig>();
                var pa = player.GetComponent<PlayerAnimator>();
                var animator = player.GetComponentInChildren<Animator>();
                Call(weapons, "Awake"); Call(rig, "Awake"); Call(pa, "Awake");
                Set(controller, "<AimPoint>k__BackingField", player.transform.position + player.transform.forward * 15f + Vector3.up * 1.4f);
                Set(controller, "planarVelocity", player.transform.forward * speed);
                graph = PlayableGraph.Create("RunSway");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "o", animator).SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                graph.Play();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                var headFwdField = typeof(PlayerWeaponRig).GetField("headFwdLocal", Any);

                foreach (int slot in new[] { 0, 3 })
                {
                    Call(weapons, "Equip", slot);
                    const float dt = 1f / 60f;
                    int frames = Mathf.CeilToInt(clip.length * 3f / dt);
                    float xMin = 9, xMax = -9, zMin = 9, zMax = -9, hMin = 999, hMax = -999, hSum = 0; int hN = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SamplePlayableGraph(graph, 0, (f * dt) % clip.length);
                        AnimationMode.EndSampling();
                        Call(pa, "Update"); Call(pa, "LateUpdate"); Call(rig, "LateUpdate");
                        if (f * dt < clip.length) continue;                     // aquece filtros/molas
                        Vector3 torso = player.transform.InverseTransformVector(neck.position - hips.position);
                        xMin = Mathf.Min(xMin, torso.x); xMax = Mathf.Max(xMax, torso.x);
                        zMin = Mathf.Min(zMin, torso.z); zMax = Mathf.Max(zMax, torso.z);
                        Vector3 hf = player.transform.InverseTransformDirection(head.rotation * (Vector3)headFwdField.GetValue(rig));
                        float hy = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg;                 // + = cabeça olhando para a direita
                        hMin = Mathf.Min(hMin, hy); hMax = Mathf.Max(hMax, hy); hSum += hy; hN++;
                    }
                    log.Add($"{weapons.Current.displayName}: tronco de lado {(xMax - xMin) * 100f:0} cm ({xMin * 100f:0}..{xMax * 100f:0}) · frente/trás {(zMax - zMin) * 100f:0} cm ({zMin * 100f:0}..{zMax * 100f:0}) · cabeça yaw média {hSum / Mathf.Max(1, hN):0}° ({hMin:0}..{hMax:0})");
                }
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
                Object.DestroyImmediate(root);
                if (started) AnimationMode.StopAnimationMode();
                PlayerWeaponRig.DebugDeltaTime = -1f;
                PlayerAnimator.DebugDeltaTime = -1f;
            }
            return clipName + " → " + string.Join(" | ", log);
        }

        static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Any).First(x => x.Name == method && x.GetParameters().Length == args.Length).Invoke(target, args);

        static void Set(object target, string field, object value) => target.GetType().GetField(field, Any)?.SetValue(target, value);
    }
}
