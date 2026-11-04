using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Depuração sem Play: amostra um ciclo inteiro de um clipe no player (retarget real) e mede quanto o tronco balança
    /// — inclinação frente/trás (pitch) e torção (yaw) do Spine e do Chest em relação à raiz — sem e com a estabilização
    /// do PlayerAnimator (mesmo filtro, quadro a quadro a 60 fps).
    /// </summary>
    public static class TorsoMotionProbe
    {
        public static string Measure(string clipName, float stabilize, float sharpness) => Measure(clipName, stabilize, sharpness, 999f, 0f);

        /// <param name="maxLean">Inclinação máxima (graus) — o excesso é corrigido por 'upright' (mesma lógica do PlayerAnimator).</param>
        public static string Measure(string clipName, float stabilize, float sharpness, float maxLean, float upright) =>
            Measure(clipName, stabilize, sharpness, maxLean, upright, 0f);

        /// <param name="rollStabilize">Filtro do balanço LATERAL do tronco (mesma lógica do PlayerAnimator).</param>
        public static string Measure(string clipName, float stabilize, float sharpness, float maxLean, float upright, float rollStabilize)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Blindspot/Models/BS_Player.fbx");
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/_Blindspot/ThirdParty/Quaternius_UAL/UAL1_Standard.fbx")
                .OfType<AnimationClip>().First(c => c.name == clipName);
            bool started = !AnimationMode.InAnimationMode();
            if (started) AnimationMode.StartAnimationMode();
            var go = (GameObject)Object.Instantiate(model);
            go.transform.position = new Vector3(0f, 700f, 0f);
            var graph = PlayableGraph.Create("TorsoProbe");
            try
            {
                var animator = go.GetComponent<Animator>();
                animator.applyRootMotion = false;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "o", animator).SetSourcePlayable(AnimationClipPlayable.Create(graph, clip));
                graph.Play();
                Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);

                const float dt = 1f / 60f;
                int frames = Mathf.CeilToInt(clip.length * 3f / dt);       // 3 ciclos (o 1º aquece o filtro)
                Quaternion stabS = Quaternion.identity, stabC = Quaternion.identity;
                bool init = false;
                float pMin = 999, pMax = -999, yMin = 999, yMax = -999, hMin = 999, hMax = -999;
                float rMin = 999, rMax = -999, sMin = 999, sMax = -999, xMin = 999, xMax = -999, tMin = 999, tMax = -999;
                float filteredRoll = 0f;
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 hipsFwdBind = Quaternion.Inverse(hips.rotation) * go.transform.forward;
                for (int f = 0; f < frames; f++)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SamplePlayableGraph(graph, 0, (f * dt) % clip.length);
                    AnimationMode.EndSampling();

                    // mesma lógica do PlayerAnimator.StabilizeTorso: filtra só o PITCH do tronco e limita a inclinação
                    float k = 1f - Mathf.Exp(-sharpness * dt);
                    Vector3 upNow = go.transform.InverseTransformDirection((head.position - spine.position).normalized);
                    float pitchNow = Mathf.Atan2(upNow.z, upNow.y) * Mathf.Rad2Deg;
                    if (!init) { stabS = Quaternion.Euler(pitchNow, 0f, 0f); init = true; }
                    float filtered = Mathf.LerpAngle(stabS.eulerAngles.x, pitchNow, k);
                    stabS = Quaternion.Euler(filtered, 0f, 0f);
                    float wantPitch = Mathf.Lerp(pitchNow, filtered, stabilize);
                    if (wantPitch > maxLean) wantPitch -= (wantPitch - maxLean) * upright;
                    spine.rotation = Quaternion.AngleAxis(wantPitch - pitchNow, go.transform.right) * spine.rotation;
                    // balanço lateral (roll) do tronco: filtra em direção à média
                    Vector3 upR = go.transform.InverseTransformDirection((head.position - spine.position).normalized);
                    float rollNow = Mathf.Atan2(upR.x, upR.y) * Mathf.Rad2Deg;
                    if (f == 0) filteredRoll = rollNow;
                    filteredRoll = Mathf.LerpAngle(filteredRoll, rollNow, k);
                    float wantRoll = Mathf.Lerp(rollNow, filteredRoll, rollStabilize);
                    spine.rotation = Quaternion.AngleAxis(rollNow - wantRoll, go.transform.forward) * spine.rotation;

                    if (f * dt < clip.length) continue;                       // descarta o 1º ciclo
                    Vector3 up = go.transform.InverseTransformDirection((head.position - spine.position).normalized);
                    float pitch = Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg;   // + = inclinado para a frente
                    Vector3 shoulders = go.transform.InverseTransformDirection(
                        animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position - animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position);
                    float yaw = Mathf.Atan2(-shoulders.z, shoulders.x) * Mathf.Rad2Deg;
                    float hy = head.position.y - go.transform.position.y;
                    pMin = Mathf.Min(pMin, pitch); pMax = Mathf.Max(pMax, pitch);
                    yMin = Mathf.Min(yMin, yaw); yMax = Mathf.Max(yMax, yaw);
                    hMin = Mathf.Min(hMin, hy); hMax = Mathf.Max(hMax, hy);
                    float roll = Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg;                       // tronco tombando de lado
                    float sRoll = Mathf.Atan2(shoulders.y, shoulders.x) * Mathf.Rad2Deg;       // linha dos ombros inclinada
                    float hx = go.transform.InverseTransformPoint(head.position).x;             // cabeça indo de um lado ao outro
                    Vector3 hf = go.transform.InverseTransformDirection(hips.rotation * hipsFwdBind);
                    float twist = Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg;                       // quadril girando
                    rMin = Mathf.Min(rMin, roll); rMax = Mathf.Max(rMax, roll);
                    sMin = Mathf.Min(sMin, sRoll); sMax = Mathf.Max(sMax, sRoll);
                    xMin = Mathf.Min(xMin, hx); xMax = Mathf.Max(xMax, hx);
                    tMin = Mathf.Min(tMin, twist); tMax = Mathf.Max(tMax, twist);
                }
                return $"{clipName} (estab {stabilize:0.0}/lat {rollStabilize:0.0}): pitch amp {pMax - pMin:0}° | torção ombros amp {yMax - yMin:0}° | "
                     + $"TOMBO lateral tronco {rMin:0}..{rMax:0}° (amp {rMax - rMin:0}°) | ombros inclinados amp {sMax - sMin:0}° | "
                     + $"cabeça de lado {(xMax - xMin) * 100f:0} cm | quadril gira amp {tMax - tMin:0}° | sobe/desce {(hMax - hMin) * 100f:0} cm";
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(go);
                if (started) AnimationMode.StopAnimationMode();
            }
        }
    }
}
