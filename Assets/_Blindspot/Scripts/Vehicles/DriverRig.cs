using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Corpo do motorista dentro do carro (no mesmo GameObject do Animator do jogador, para receber OnAnimatorIK):
    ///  · prende o quadril no empty "Seat" do carro (o clipe de dirigir senta numa altura própria — corrige a raiz);
    ///  · mãos no volante por IK (às 10h10, pontos presos ao volante: giram junto com o esterço), cotovelos para fora;
    ///  · pés nos pedais por IK (o clipe de dirigir senta "em cadeira", com os pés no chão — no carro o assoalho é mais alto
    ///    e as pernas atravessariam o fundo): acelerador à direita, descanso à esquerda, joelhos para cima;
    ///  · esconde a cabeça na câmera interna (o resto do corpo e os braços aparecem).
    /// A camada base do Animator do jogador tem "IK Pass" ligado (builder).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DriverRig : MonoBehaviour
    {
        [Tooltip("Raiz do jogador (é ela que se move para encaixar o quadril no banco).")]
        [SerializeField] Transform root;
        [SerializeField] float handReach = 0.06f;
        [Tooltip("O IK posiciona o PUNHO: ele fica este tanto para fora do aro para o punho fechado cair sobre o aro.")]
        [SerializeField] float wristOut = 0.075f;
        [SerializeField] float ikFadeSpeed = 4f;

        Animator anim;
        Transform hips, head;
        Vector3 headScale = Vector3.one;
        Transform seat;
        Transform wheel;
        Vector3 gripL, gripR, hintL, hintR;              // no espaço do volante / do carro
        Vector3 footL, footR, kneeL, kneeR;              // no espaço do carro
        Transform car;
        float ikWeight, ikTarget;

        void Awake()
        {
            anim = GetComponent<Animator>();
            if (root == null) root = transform.parent != null ? transform.parent : transform;
            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) headScale = head.localScale;
        }

        /// <summary>Encaixa (ou solta, com null) o quadril no banco.</summary>
        public void SetSeat(Transform seatPoint) => seat = seatPoint;

        /// <summary>Mãos no volante do carro (ou soltas, com null). O peso do IK entra/sai suave.</summary>
        public void SetHands(VehicleCockpit cockpit)
        {
            if (cockpit == null || cockpit.SteeringWheel == null) { ikTarget = 0f; return; }
            wheel = cockpit.SteeringWheel;
            car = cockpit.transform;
            Vector3 a = cockpit.SteerAxisWorld;                                          // aponta para o motorista
            Vector3 u = Vector3.ProjectOnPlane(car.right, a).normalized;
            Vector3 v = Vector3.Cross(a, u).normalized;
            if (Vector3.Dot(v, car.up) < 0f) v = -v;
            float r = cockpit.WheelRadius, s60 = Mathf.Sin(60f * Mathf.Deg2Rad), c60 = Mathf.Cos(60f * Mathf.Deg2Rad);
            Vector3 c = wheel.position + a * handReach - v * 0.015f;                   // punho um pouco atrás do aro
            gripL = wheel.InverseTransformPoint(c + (-u * s60 + v * c60) * (r + wristOut));
            gripR = wheel.InverseTransformPoint(c + (u * s60 + v * c60) * (r + wristOut));
            hintL = car.InverseTransformPoint(wheel.position - u * 0.42f + a * 0.32f - v * 0.28f);
            hintR = car.InverseTransformPoint(wheel.position + u * 0.42f + a * 0.32f - v * 0.28f);
            // pedais: ~0,62 m à frente do volante, na altura do assoalho (quadril - 0,06)
            Vector3 w = car.InverseTransformPoint(wheel.position);
            Vector3 hipL = seat != null ? car.InverseTransformPoint(seat.position) : w + new Vector3(0f, -0.3f, -0.5f);
            Vector3 pedal = new Vector3(w.x, hipL.y - 0.06f, w.z + 0.62f);
            footL = pedal + new Vector3(-0.17f, 0f, -0.04f);
            footR = pedal + new Vector3(0.10f, 0f, 0f);
            Vector3 mid = Vector3.Lerp(hipL, pedal, 0.5f) + new Vector3(0f, 0.32f, 0f);
            kneeL = mid + new Vector3(-0.16f, 0f, 0f);
            kneeR = mid + new Vector3(0.08f, 0f, 0f);
            ikTarget = 1f;
        }

        public void SetHeadHidden(bool hidden)
        {
            if (head != null) head.localScale = hidden ? headScale * 0.001f : headScale;
        }

        void LateUpdate()
        {
            ikWeight = Mathf.MoveTowards(ikWeight, ikTarget, ikFadeSpeed * Time.deltaTime);
            if (seat == null || hips == null) return;
            // quadril no banco: move a raiz pela diferença (filtrada: o clipe respira e a raiz não deve tremer)
            Vector3 delta = seat.position - hips.position;
            root.position += delta * (1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || ikWeight <= 0.001f || wheel == null) return;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, ikWeight);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, ikWeight);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, wheel.TransformPoint(gripL));
            anim.SetIKPosition(AvatarIKGoal.RightHand, wheel.TransformPoint(gripR));
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, ikWeight * 0.7f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, ikWeight * 0.7f);
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, car.TransformPoint(hintL));
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, car.TransformPoint(hintR));
            // palmas viradas para o aro (polegar para cima): rotação parcial para não torcer o punho
            Quaternion grip = Quaternion.LookRotation(wheel.position - wheel.TransformPoint(gripL), car.up);
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, ikWeight * 0.35f);
            anim.SetIKRotation(AvatarIKGoal.LeftHand, grip);
            grip = Quaternion.LookRotation(wheel.position - wheel.TransformPoint(gripR), car.up);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, ikWeight * 0.35f);
            anim.SetIKRotation(AvatarIKGoal.RightHand, grip);
            // pés nos pedais, ponta levemente para cima
            Quaternion foot = car.rotation * Quaternion.Euler(-25f, 0f, 0f);
            foreach (var (goal, hint, p, k) in new[] { (AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, footL, kneeL), (AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, footR, kneeR) })
            {
                anim.SetIKPositionWeight(goal, ikWeight);
                anim.SetIKPosition(goal, car.TransformPoint(p));
                anim.SetIKRotationWeight(goal, ikWeight * 0.6f);
                anim.SetIKRotation(goal, foot);
                anim.SetIKHintPositionWeight(hint, ikWeight * 0.8f);
                anim.SetIKHintPosition(hint, car.TransformPoint(k));
            }
        }
    }
}
