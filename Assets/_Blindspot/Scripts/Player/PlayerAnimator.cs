using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Ponte PlayerController -> Animator (rig Humanoid + clipes de mocap da Universal Animation Library):
    ///   Speed (m/s com sinal: + frente / − ré), Crouch, Airborne.
    /// Os clipes só andam para a frente; para strafe/diagonal o QUADRIL gira na direção do movimento (até ±75°)
    /// e o tronco volta para a mira (PlayerWeaponRig). Acima de ~105° vira ré (clipe tocado ao contrário).
    /// Peso: o corpo inclina para a frente ao arrancar, para trás ao frear e para dentro nas curvas.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public class PlayerAnimator : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] PlayerController controller;
        [Tooltip("Tempo de resposta (s) ao acelerar.")]
        [SerializeField] float accelSmoothTime = 0.12f;
        [Tooltip("Tempo de resposta (s) ao frear / inverter direção.")]
        [SerializeField] float decelSmoothTime = 0.18f;

        [Header("Pernas para a direção do movimento")]
        [SerializeField] float maxLegYaw = 75f;
        [SerializeField] float backpedalAngle = 105f;
        [SerializeField] float legYawSharpness = 8f;

        [Header("Inclinação (peso)")]
        [Tooltip("Graus por m/s² de aceleração à frente.")]
        [SerializeField] float leanPerAccel = 1.4f;
        [SerializeField] float maxForwardLean = 12f;
        [Tooltip("Graus por (graus/s) de curva × velocidade — inclina para dentro da curva.")]
        [SerializeField] float bankPerTurn = 0.025f;
        [SerializeField] float maxBank = 12f;
        [SerializeField] float leanSharpness = 6f;

        [Header("Tronco correndo")]
        [Tooltip("O jog da UAL balança o tronco para frente/trás ~8° a cada passada. Filtra esse balanço (0 = cru, 1 = travado).")]
        [SerializeField, Range(0f, 1f)] float torsoStabilize = 0.75f;
        [SerializeField] float torsoStabilizeSharpness = 2f;
        [Tooltip("Inclinação máxima do tronco correndo (graus); o mocap chega a 25° no jog e 37° no sprint — com arma fica estranho.")]
        [SerializeField] float maxRunLean = 12f;
        [SerializeField, Range(0f, 1f)] float uprightWeight = 0.6f;
        [Tooltip("Filtro do gingado LATERAL do tronco correndo (0 = cru, 1 = travado na média).")]
        [SerializeField, Range(0f, 1f)] float rollStabilize = 0.8f;
        [Tooltip("Reparte a inclinação entre barriga (Spine→Chest) e peito (Chest→Neck) para a coluna curvar por igual "
               + "(0 = como sai da correção, 1 = mesma curva da pose de repouso). Sem isso a correção ia toda no osso Spine: "
               + "no jog a barriga ficava 12° para trás e o peito 36° para a frente (\"quebra\" no meio do tronco).")]
        [SerializeField, Range(0f, 1f)] float spineEven = 0.85f;
        [Tooltip("Inclinação máxima do tronco agachado (graus) — o clipe de agachar da UAL chega a 46°.")]
        [SerializeField] float maxCrouchLean = 15f;

        [Header("Joelhos")]
        [Tooltip("O retarget da UAL fecha os joelhos para dentro (valgo). Gira cada coxa em torno do eixo quadril→tornozelo até o "
               + "joelho apontar para a frente — o pé não sai do lugar (fica sobre o eixo).")]
        [SerializeField, Range(0f, 1f)] float kneeAlignWeight = 0.9f;
        [Tooltip("Joelhos levemente abertos (graus para fora).")]
        [SerializeField] float kneeOutward = 6f;
        [Tooltip("Quanto o pé pode sair para fora da linha do quadril (m). O mocap \"chicoteia\" o pé para fora no balanço de "
               + "trás, o que lê como joelho para dentro.")]
        [SerializeField] float maxFootOutward = 0.06f;
        [Tooltip("Quanto o pé pode cruzar para dentro da linha do quadril (m).")]
        [SerializeField] float maxFootInward = 0.03f;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int Crouch = Animator.StringToHash("Crouch");
        static readonly int Airborne = Animator.StringToHash("Airborne");

        /// <summary>Ferramentas de depuração do editor forçam um passo fixo fora do Play.</summary>
        public static float DebugDeltaTime = -1f;
        static float DeltaTime => DebugDeltaTime > 0f ? DebugDeltaTime : Time.deltaTime;

        Transform hips, spine, head, chest, neck;
        float restSpineCurve;                 // (Chest→Neck) − (Spine→Chest) na pose de repouso, em graus
        float filteredPitch, filteredRoll, crouchBlend;
        bool hasFilteredPitch;
        Transform upperL, lowerL, footL, upperR, lowerR, footR;
        float speedParam, speedVel, legYaw, leanPitch, leanRoll, moveSign = 1f;
        Vector3 prevVelocity;
        float prevHeading;

        void Awake()
        {
            if (animator != null && animator.isHuman)
            {
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                if (spine != null && chest != null && neck != null)
                    restSpineCurve = SegmentPitch(chest, neck) - SegmentPitch(spine, chest);   // Awake: ainda na pose do prefab
                upperL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                lowerL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                upperR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                lowerR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
        }

        void Update()
        {
            if (animator == null || controller == null) return;
            float dt = Mathf.Max(DeltaTime, 1e-4f);

            Vector3 v = controller.PlanarVelocity;
            float speed = v.magnitude;
            Vector3 local = transform.InverseTransformDirection(v);
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;          // 0 = frente, ±90 = lado

            // Frente ou ré (com histerese para não alternar perto de 105°)
            if (speed > 0.25f)
            {
                float a = Mathf.Abs(angle);
                if (moveSign > 0f && a > backpedalAngle + 8f) moveSign = -1f;
                else if (moveSign < 0f && a < backpedalAngle - 8f) moveSign = 1f;
            }
            float legTarget = speed > 0.25f ? (moveSign > 0f ? angle : angle - 180f * Mathf.Sign(angle)) : 0f;
            legTarget = Mathf.Clamp(Mathf.DeltaAngle(0f, legTarget), -maxLegYaw, maxLegYaw);
            legYaw = Mathf.LerpAngle(legYaw, legTarget, 1f - Mathf.Exp(-legYawSharpness * dt));

            float target = speed * moveSign;
            float smooth = Mathf.Abs(target) >= Mathf.Abs(speedParam) ? accelSmoothTime : decelSmoothTime;
            speedParam = Mathf.SmoothDamp(speedParam, target, ref speedVel, smooth, Mathf.Infinity, dt);

            // Peso: aceleração ao longo do movimento -> inclina; curva da direção -> inclina para dentro
            Vector3 accel = (v - prevVelocity) / dt;
            prevVelocity = v;
            Vector3 accelLocal = transform.InverseTransformDirection(accel);
            float heading = speed > 0.5f ? Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg : prevHeading;
            float turnRate = Mathf.DeltaAngle(prevHeading, heading) / dt;
            prevHeading = heading;
            float wantPitch = controller.IsAirborne ? 0f : Mathf.Clamp(accelLocal.z * leanPerAccel * moveSign, -maxForwardLean * 0.7f, maxForwardLean);
            float wantRoll = controller.IsAirborne ? 0f : Mathf.Clamp(-turnRate * speed * bankPerTurn - accelLocal.x * leanPerAccel * 0.6f, -maxBank, maxBank);
            float k = 1f - Mathf.Exp(-leanSharpness * dt);
            leanPitch = Mathf.Lerp(leanPitch, wantPitch, k);
            leanRoll = Mathf.Lerp(leanRoll, wantRoll, k);

            animator.SetFloat(SpeedId, speedParam);
            animator.SetBool(Crouch, controller.IsCrouching);
            animator.SetBool(Airborne, controller.IsAirborne);
        }

        void LateUpdate()
        {
            if (hips == null) return;
            Vector3 up = transform.up;
            StabilizeTorso();
            // quadril aponta para onde as pernas vão; a coluna desfaz metade (o PlayerWeaponRig alinha o peito à mira)
            // a inclinação vai na coluna (no quadril giraria as pernas e tiraria os pés do chão)
            hips.rotation = Quaternion.AngleAxis(legYaw, up) * hips.rotation;
            if (spine != null)
                spine.rotation = Quaternion.AngleAxis(leanRoll, transform.forward) * Quaternion.AngleAxis(leanPitch, transform.right)
                               * Quaternion.AngleAxis(-legYaw * 0.5f, up) * spine.rotation;

            // joelhos apontam para onde as pernas vão (frente do quadril), levemente abertos
            Vector3 legForward = Quaternion.AngleAxis(legYaw, up) * transform.forward;
            ClampFoot(upperL, footL, -1f, legForward);
            ClampFoot(upperR, footR, 1f, legForward);
            AlignKnee(upperL, lowerL, footL, Quaternion.AngleAxis(-kneeOutward, up) * legForward);
            AlignKnee(upperR, lowerR, footR, Quaternion.AngleAxis(kneeOutward, up) * legForward);
        }

        /// <summary>
        /// Correndo: filtra o balanço frente/trás do tronco (só o pitch — a torção o PlayerWeaponRig já trava na mira)
        /// e limita a inclinação para a postura de quem corre segurando uma arma.
        /// </summary>
        void StabilizeTorso()
        {
            if (spine == null || head == null || controller == null) return;
            float moving = controller.IsAirborne ? 0f : Mathf.Clamp01((controller.PlanarVelocity.magnitude - 0.5f) / 2f);
            Vector3 upNow = transform.InverseTransformDirection((head.position - spine.position).normalized);
            float pitchNow = Mathf.Atan2(upNow.z, upNow.y) * Mathf.Rad2Deg;       // + = inclinado para a frente
            if (!hasFilteredPitch) { filteredPitch = pitchNow; hasFilteredPitch = true; }
            filteredPitch = Mathf.LerpAngle(filteredPitch, pitchNow, 1f - Mathf.Exp(-torsoStabilizeSharpness * DeltaTime));
            // agachado: o clipe da UAL é um "esgueirar" com o tronco a 46° — com o fuzil, o giro do peito para a mira
            // tombava o tronco de lado e afundava a cabeça na arma. Com arma, agachado = tronco quase ereto (ajoelhado pronto).
            crouchBlend = Mathf.MoveTowards(crouchBlend, controller.IsCrouching && !controller.IsAirborne ? 1f : 0f, DeltaTime * 6f);
            if (moving <= 0f && crouchBlend <= 0f) return;
            float want = Mathf.Lerp(pitchNow, filteredPitch, torsoStabilize);
            if (want > maxRunLean) want -= (want - maxRunLean) * uprightWeight;
            want = Mathf.Lerp(pitchNow, want, moving);
            if (want > maxCrouchLean) want = Mathf.Lerp(want, maxCrouchLean, crouchBlend);
            spine.rotation = Quaternion.AngleAxis(want - pitchNow, transform.right) * spine.rotation;
            EvenSpine(Mathf.Max(moving, crouchBlend));

            // gingado lateral (o tronco tomba de um lado para o outro a cada passada): puxa em direção à média
            upNow = transform.InverseTransformDirection((head.position - spine.position).normalized);
            float rollNow = Mathf.Atan2(upNow.x, upNow.y) * Mathf.Rad2Deg;          // + = tombado para a direita
            filteredRoll = Mathf.LerpAngle(filteredRoll, rollNow, 1f - Mathf.Exp(-torsoStabilizeSharpness * DeltaTime));
            float wantRoll = Mathf.Lerp(rollNow, Mathf.Lerp(rollNow, filteredRoll, rollStabilize), moving);
            wantRoll = Mathf.Lerp(wantRoll, 0f, crouchBlend);                       // agachado: ombros nivelados
            spine.rotation = Quaternion.AngleAxis(rollNow - wantRoll, transform.forward) * spine.rotation;
        }

        /// <summary>Inclinação para a frente do trecho a→b no espaço do personagem (graus; + = para a frente).</summary>
        float SegmentPitch(Transform a, Transform b)
        {
            Vector3 d = transform.InverseTransformDirection(b.position - a.position);
            return Mathf.Atan2(d.z, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Coluna curvando por igual: o peito volta (−y no Chest) e a barriga avança o proporcional (+x no Spine) para a cabeça
        /// ficar no mesmo lugar — a inclinação total do tronco não muda, só deixa de dobrar num ponto só.
        /// </summary>
        void EvenSpine(float weight)
        {
            if (chest == null || neck == null || weight <= 0f || spineEven <= 0f) return;
            float p1 = SegmentPitch(spine, chest), p2 = SegmentPitch(chest, neck);
            float l1 = Vector3.Distance(spine.position, chest.position), l2 = Vector3.Distance(chest.position, neck.position);
            float y = (p2 - p1 - restSpineCurve) * spineEven * Mathf.Clamp01(weight);
            float x = y * l2 / Mathf.Max(l1 + l2, 1e-3f);
            spine.rotation = Quaternion.AngleAxis(x, transform.right) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(-y, transform.right) * chest.rotation;
        }

        /// <summary>Traz o pé de volta para perto da linha do quadril girando a coxa em torno do eixo frente-trás.</summary>
        /// <param name="side">-1 perna esquerda, +1 direita (lado de "fora").</param>
        void ClampFoot(Transform upper, Transform foot, float side, Vector3 legForward)
        {
            if (upper == null || foot == null) return;
            Vector3 right = Vector3.Cross(Vector3.up, legForward).normalized;
            Vector3 hipToFoot = foot.position - upper.position;
            float lateral = Vector3.Dot(hipToFoot, right) * side;            // + = para fora
            float excess = lateral > maxFootOutward ? lateral - maxFootOutward : lateral < -maxFootInward ? lateral + maxFootInward : 0f;
            if (Mathf.Abs(excess) < 0.002f) return;
            float length = Mathf.Max(0.3f, hipToFoot.magnitude);
            float angle = Mathf.Asin(Mathf.Clamp(excess / length, -0.5f, 0.5f)) * Mathf.Rad2Deg;
            upper.rotation = Quaternion.AngleAxis(-angle * side, legForward) * upper.rotation;   // Unity é mão-esquerda: + leva o pé para a direita
        }

        void AlignKnee(Transform upper, Transform lower, Transform foot, Vector3 wantForward)
        {
            if (upper == null || lower == null || foot == null || kneeAlignWeight <= 0f) return;
            Vector3 hip = upper.position;
            Vector3 axis = foot.position - hip;
            if (axis.sqrMagnitude < 1e-4f) return;
            axis.Normalize();
            Vector3 kneeDir = Vector3.ProjectOnPlane(lower.position - hip, axis);
            if (kneeDir.sqrMagnitude < 4e-4f) return;                 // perna esticada: sem plano definido, deixa como está
            Vector3 want = Vector3.ProjectOnPlane(wantForward, axis);
            if (want.sqrMagnitude < 1e-4f) return;
            float angle = Vector3.SignedAngle(kneeDir, want, axis);
            upper.rotation = Quaternion.AngleAxis(angle * kneeAlignWeight, axis) * upper.rotation;
        }
    }
}
