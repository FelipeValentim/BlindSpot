using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// "Upper Body Aim Rig" procedural: depois do Animator (LateUpdate), inclina coluna e pescoço
    /// no pitch da mira em 3ª pessoa. Como a arma está presa na mão (filha da coluna), o cano
    /// acompanha o raycast central sem precisar de clipes de mira por ângulo.
    ///
    /// Importante: ossos que nenhum clipe anima (ex.: Neck — a Unity remove curvas constantes) NÃO são
    /// reescritos pelo Animator a cada frame. Por isso desfazemos o offset do frame anterior antes de
    /// aplicar o novo; sem isso a rotação acumula e a cabeça "gira sem parar".
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PlayerAimRig : MonoBehaviour
    {
        [SerializeField] PlayerController controller;
        [SerializeField] Transform spine;
        [SerializeField] Transform head;
        [SerializeField, Range(0f, 1f)] float spineWeight = 0.75f;
        [SerializeField, Range(0f, 1f)] float headWeight = 0.25f;
        [SerializeField] float smoothing = 18f;
        [SerializeField] Vector2 pitchLimits = new Vector2(-35f, 50f);

        struct BoneState
        {
            public Quaternion basePose;     // pose antes do nosso offset
            public Quaternion appliedPose;  // pose depois do nosso offset
            public bool valid;
        }

        BoneState spineState, headState;
        float currentPitch;

        void LateUpdate()
        {
            if (controller == null || spine == null) return;
            float target = controller.IsAimingBehind ? 0f : Mathf.Clamp(controller.AimPitch, pitchLimits.x, pitchLimits.y);
            currentPitch = Mathf.Lerp(currentPitch, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

            Vector3 axis = controller.transform.right;
            Apply(spine, ref spineState, currentPitch * spineWeight, axis);
            if (head != null) Apply(head, ref headState, currentPitch * headWeight, axis);
        }

        static void Apply(Transform bone, ref BoneState state, float angle, Vector3 worldAxis)
        {
            // Se o Animator não reescreveu o osso neste frame, ele ainda está com o nosso offset: remove.
            if (state.valid && Quaternion.Angle(bone.localRotation, state.appliedPose) < 0.01f)
                bone.localRotation = state.basePose;

            state.basePose = bone.localRotation;
            bone.rotation = Quaternion.AngleAxis(angle, worldAxis) * bone.rotation;
            state.appliedPose = bone.localRotation;
            state.valid = true;
        }

        void OnDisable() => spineState.valid = headState.valid = false;
    }
}
