using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Rig procedural de arma em 3ª pessoa (roda depois do Animator e do PlayerAimRig):
    ///  1. Tronco alinhado à mira: o osso Chest gira em yaw até o peito encarar a direção da mira (+ "stance" da arma),
    ///     independente do clipe de locomoção. A cabeça compensa para olhar a mira e, mirando, encosta na coronha.
    ///  2. Pivô da arma ancorado na base do pescoço e orientado para o AimPoint. Três posturas misturadas:
    ///     low ready (andando sem atirar), mira (arma sobe à linha dos olhos) e sprint (arma baixa de lado).
    ///  3. Recuo com mola amortecida: coice para trás, empinada do cano, desvio lateral aleatório e tranco do tronco.
    ///  4. IK de 2 ossos: mão direita no Grip_R e mão de apoio no Grip_L do modelo da arma, com cotovelos guiados.
    ///  5. Recarga coreografada pelo WeaponSystem.ReloadProgress, com sons sincronizados:
    ///     Magazine — mão no pente, puxa (o pente vazio cai com física), pega outro no colete, encaixa, puxa o ferrolho/slide.
    ///     Shells   — arma de lado, cartucho a cartucho do porta-cartuchos à janela de carga, depois bombeia a telha.
    /// Peças móveis vêm do FBX (bs_weapons.py): Mag, Slide, Pump e os empties Bolt/Port.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class PlayerWeaponRig : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] PlayerController controller;
        [SerializeField] WeaponSystem weapons;
        [SerializeField] Transform weaponPivot;
        [SerializeField] Transform chest, neck, head;
        [SerializeField] Transform upperArmR, lowerArmR, handR;
        [SerializeField] Transform upperArmL, lowerArmL, handL;
        [Tooltip("Material do cartucho que aparece na mão durante a recarga da shotgun.")]
        [SerializeField] Material shellMaterial;

        [Header("Postura")]
        [SerializeField] float pivotSmoothing = 28f;
        [SerializeField] float maxChestYaw = 75f;
        [SerializeField, Range(0f, 1f)] float headCounterYaw = 1f;          // cabeça sempre olhando para a mira (0,85 deixava ~10° de desvio com arma longa)
        [SerializeField] Vector3 sprintLowerEuler = new Vector3(38f, -28f, 12f);
        [SerializeField] Vector3 sprintOffset = new Vector3(-0.06f, -0.1f, -0.12f);
        [Tooltip("Recarga: cano para cima/esquerda e base do pente virada para a câmera (que fica atrás do ombro direito).")]
        [SerializeField] Vector3 reloadEuler = new Vector3(-24f, -30f, 42f);
        [SerializeField] Vector3 shellReloadEuler = new Vector3(-12f, -22f, 64f);
        [SerializeField] Vector3 reloadOffset = new Vector3(0.05f, 0.03f, -0.07f);
        [Tooltip("Recarga de fita (metralhadora): a tampa fica em cima da culatra; com a pose do pente ela subia até a cabeça e a mão esquerda passava por trás. Aqui a arma desce à altura do peito, cano quase nivelado, tampa virada para a mão de apoio.")]
        [SerializeField] Vector3 beltReloadEuler = new Vector3(6f, -14f, 14f);
        [SerializeField] Vector3 beltReloadOffset = new Vector3(-0.03f, -0.17f, 0.05f);

        [Header("Corrida / pulo")]
        [Tooltip("Correndo sem mirar: arma atravessada no peito (port arms).")]
        [SerializeField] Vector3 runCarryEuler = new Vector3(10f, -26f, 14f);
        [SerializeField] Vector3 runCarryOffset = new Vector3(-0.04f, -0.05f, -0.06f);
        [Tooltip("Amplitude do balanço por passo (m) em andar / correr / sprint.")]
        [SerializeField] Vector3 bobAmplitude = new Vector3(0.008f, 0.018f, 0.03f);
        [SerializeField] float bobRollDegrees = 3.5f;
        [SerializeField] float strideLength = 1.35f;
        [SerializeField] float airLiftDegrees = 7f;

        [Header("Primeira pessoa")]
        [Tooltip("FP sem mirar: arma baixa à direita do campo de visão.")]
        [SerializeField] Vector3 firstPersonOffset = new Vector3(-0.02f, 0.04f, 0.04f);
        [Tooltip("FP mirando: quanto a arma sobe para alinhar a mira com o olho (m).")]
        [SerializeField] float firstPersonAimLift = 0.11f;
        [SerializeField] float palmOffset = 0.055f;

        [Header("Mira / low ready")]
        [Tooltip("Mirando: a arma sobe até a linha dos olhos e vem para perto do rosto.")]
        [SerializeField] Vector3 aimRaise = new Vector3(-0.01f, 0.04f, -0.03f);
        [SerializeField] float aimHeadTilt = 9f;
        [Tooltip("Cabeça nivelada: olhos na horizontal e olhando na altura da mira (0 = pose do clipe, 1 = travada).")]
        [SerializeField, Range(0f, 1f)] float headLevel = 0.9f;
        [Tooltip("Quanto do pitch da mira a cabeça acompanha (o resto fica com a coluna — PlayerAimRig).")]
        [SerializeField, Range(0f, 1f)] float headAimPitch = 0.6f;
        [Tooltip("Recarregando, a cabeça baixa para olhar a arma (graus).")]
        [SerializeField] float reloadLookDown = 20f;
        [SerializeField] float aimChestLean = 4f;
        [Tooltip("Sem mirar e sem atirar há um tempo: cano levemente baixo, pronto para reagir.")]
        [SerializeField] Vector3 readyLowerEuler = new Vector3(11f, -7f, 5f);
        [SerializeField] Vector3 readyOffset = new Vector3(0.0f, -0.045f, 0.02f);
        [SerializeField] float readyDelay = 0.9f;

        [Header("Recuo (mola)")]
        [SerializeField] float springStiffness = 380f;
        [SerializeField] float springDamping = 24f;
        [SerializeField] float torsoKickScale = 0.35f;

        // ---- estado ----
        struct Spring { public float x, v; public void Step(float k, float c, float dt) { v += (-k * x - c * v) * dt; x += v * dt; } }
        Spring kickBack, kickPitch, kickYaw, torso, air;
        float sprintBlend, reloadBlend, aimBlend, readyBlend, runBlend, airBlend, stanceYaw, lastFireTime = -99f;
        float stepPhase, bobWeight, fpBlend;
        bool wasAirborne;
        Quaternion pivotRot = Quaternion.identity;
        bool hasPivotRot;

        // rest pose dos braços (o Animator não anima os braços — o IK é a fonte da verdade)
        Quaternion restUR, restLR, restHR, restUL, restLL, restHL;
        Vector3 handLenLocalR, handBackLocalR, handLenLocalL, handBackLocalL;
        Vector3 chestFwdLocal, headFwdLocal;
        Quaternion headBasisInv = Quaternion.identity;     // bind pose da cabeça: frente/cima do personagem → eixos locais

        ProceduralBone chestBone, headBone;

        /// <summary>Ferramentas de depuração do editor (Weapon Hold Preview) forçam um passo fixo fora do Play.</summary>
        public static float DebugDeltaTime = -1f;

        /// <summary>Peças de uma arma, resolvidas uma vez por modelo.</summary>
        class Parts
        {
            public Transform gripR, gripL, bolt, port, mag, slide, pump, cover;
            public Vector3 magRestPos, slideRestPos, pumpRestPos, magCenter;   // local ao pai da peça
            public Quaternion magRestRot;
            // tampa da metralhadora de fita: gira no eixo lateral que passa pelo empty Cover_Hinge (espaço do pai da tampa)
            public Vector3 coverRestPos, coverHinge, coverAxis, coverLatch;     // coverLatch: trava traseira, local à tampa
            public Quaternion coverRestRot;
        }
        readonly Dictionary<Transform, Parts> partsCache = new Dictionary<Transform, Parts>();

        // ---- recarga ----
        struct ReloadEvent { public float at; public SoundId sound; public bool silent; public float kick; public bool dropMag; }
        readonly List<ReloadEvent> events = new List<ReloadEvent>();
        int nextEvent;
        bool wasReloading;
        Parts reloadParts;
        Transform reloadModel;
        GameObject shell;

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (weapons == null) weapons = GetComponent<WeaponSystem>();
            Transform root = transform;
            restUR = upperArmR.localRotation; restLR = lowerArmR.localRotation; restHR = handR.localRotation;
            restUL = upperArmL.localRotation; restLL = lowerArmL.localRotation; restHL = handL.localRotation;
            // Calibração na bind pose (braços em "A", palmas para dentro): eixo do comprimento da mão e dorso (para fora).
            handLenLocalR = Quaternion.Inverse(handR.rotation) * (handR.position - lowerArmR.position).normalized;
            handBackLocalR = Quaternion.Inverse(handR.rotation) * root.right;
            handLenLocalL = Quaternion.Inverse(handL.rotation) * (handL.position - lowerArmL.position).normalized;
            handBackLocalL = Quaternion.Inverse(handL.rotation) * -root.right;
            chestFwdLocal = Quaternion.Inverse(chest.rotation) * root.forward;
            headFwdLocal = Quaternion.Inverse(head.rotation) * root.forward;
            headBasisInv = Quaternion.Inverse(Quaternion.LookRotation(headFwdLocal, Quaternion.Inverse(head.rotation) * root.up));
        }

        void OnEnable() => GameEvents.WeaponFired += OnWeaponFired;
        void OnDisable()
        {
            GameEvents.WeaponFired -= OnWeaponFired;
            chestBone.Invalidate(); headBone.Invalidate();
            EndReload();
        }

        void OnWeaponFired(WeaponData data, Transform model, Vector3 origin)
        {
            lastFireTime = Time.time;
            if (controller != null && controller.IsAimingBehind) return;
            float w = Mathf.Sqrt(springStiffness);          // impulso que gera um pico ≈ amplitude configurada
            kickBack.v += data.kickBack * w * 1.6f;
            kickPitch.v += data.kickAngle * w * 1.6f;
            kickYaw.v += Random.Range(-1f, 1f) * data.recoilYaw * w;
            torso.v += data.kickAngle * torsoKickScale * w;
        }

        void LateUpdate()
        {
            if (controller == null || chest == null) return;
            float dt = DebugDeltaTime > 0f ? DebugDeltaTime : Time.deltaTime;
            WeaponData data = weapons != null ? weapons.Current : null;
            Transform model = weapons != null ? weapons.CurrentModel : null;
            bool reloading = weapons != null && weapons.IsReloading && data != null;

            kickBack.Step(springStiffness, springDamping, dt);
            kickPitch.Step(springStiffness, springDamping, dt);
            kickYaw.Step(springStiffness, springDamping, dt);
            torso.Step(springStiffness * 0.6f, springDamping * 0.8f, dt);

            bool aiming = controller.IsAiming && !controller.IsSprinting && !reloading;
            bool ready = !aiming && !reloading && !controller.IsSprinting && Time.time - lastFireTime > readyDelay;

            // ---- locomoção: passo (balanço), corrida (arma no peito) e pulo (mola) ----
            float speed = controller.SpeedNormalized;                       // 1 = correr (4,6 m/s)
            bool grounded = !controller.IsAirborne;
            stepPhase += dt * speed * controller.RunSpeed / Mathf.Max(0.3f, strideLength) * Mathf.PI * (grounded ? 1f : 0f);
            bobWeight = Mathf.MoveTowards(bobWeight, grounded ? Mathf.Clamp01(speed * 1.6f) : 0f, dt * 4f);
            bool running = speed > 0.75f && !aiming && !reloading && !controller.IsSprinting && Time.time - lastFireTime > 0.45f;
            runBlend = Mathf.MoveTowards(runBlend, running ? 1f : 0f, dt * (running ? 3f : 8f));
            if (controller.IsAirborne && !wasAirborne) air.v += 9f;          // decolagem: arma sobe
            if (!controller.IsAirborne && wasAirborne) air.v -= 16f;         // aterrissagem: afunda e volta
            wasAirborne = controller.IsAirborne;
            air.Step(140f, 11f, dt);
            airBlend = Mathf.MoveTowards(airBlend, controller.IsAirborne ? 1f : 0f, dt * 5f);

            sprintBlend = Mathf.MoveTowards(sprintBlend, controller.IsSprinting ? 1f : 0f, dt * 5f);
            reloadBlend = Mathf.MoveTowards(reloadBlend, reloading ? 1f : 0f, dt * 5f);
            aimBlend = Mathf.MoveTowards(aimBlend, aiming ? 1f : 0f, dt * 7f);
            readyBlend = Mathf.MoveTowards(readyBlend, ready ? 1f : 0f, dt * (ready ? 2.5f : 9f));   // sobe rápido para atirar
            stanceYaw = Mathf.Lerp(stanceYaw, data != null ? data.stanceYaw : 0f, 1f - Mathf.Exp(-10f * dt));

            // ---------- 1) Tronco alinhado à mira ----------
            Vector3 aimDir = controller.AimPoint - neck.position;
            if (controller.IsAimingBehind || aimDir.sqrMagnitude < 0.25f) aimDir = transform.forward;
            aimDir.Normalize();
            Vector3 aimFlat = Vector3.ProjectOnPlane(aimDir, Vector3.up);
            if (aimFlat.sqrMagnitude < 1e-4f) aimFlat = transform.forward;
            aimFlat.Normalize();
            Vector3 chestRight = Vector3.Cross(Vector3.up, aimFlat);
            float aimS = Mathf.SmoothStep(0f, 1f, aimBlend);
            fpBlend = Mathf.MoveTowards(fpBlend, controller.IsFirstPerson ? 1f : 0f, dt * 8f);
            // primeira pessoa: a cabeça (e o cabelo pesado nela) some para a câmera não ver o interior do crânio
            head.localScale = controller.IsFirstPerson ? Vector3.one * 0.001f : Vector3.one;

            chestBone.Begin(chest);
            // Gira o peito em torno do PRÓPRIO eixo (peito→pescoço), não do vertical do mundo: com o tronco inclinado na
            // corrida, girar no vertical fazia a inclinação varrer de lado (pistola) ou frente/trás (fuzil) a cada passada.
            Vector3 torsoAxis = neck.position - chest.position;
            torsoAxis = torsoAxis.sqrMagnitude > 1e-6f ? torsoAxis.normalized : Vector3.up;
            Vector3 chestFwd = Vector3.ProjectOnPlane(chest.rotation * chestFwdLocal, torsoAxis).normalized;
            Vector3 wantChest = Vector3.ProjectOnPlane(
                Quaternion.AngleAxis(stanceYaw * (1f - sprintBlend * 0.6f) * (1f - fpBlend * aimS), Vector3.up) * aimFlat, torsoAxis).normalized;
            float yawFix = Mathf.Clamp(Vector3.SignedAngle(chestFwd, wantChest, torsoAxis), -maxChestYaw, maxChestYaw);
            chest.rotation = Quaternion.AngleAxis(yawFix, torsoAxis) * chest.rotation;
            // mirando: tronco inclina para a frente (peso no pé da frente); tranco do tiro empina e torce
            chest.rotation = Quaternion.AngleAxis(aimChestLean * aimS - torso.x, chestRight)
                           * Quaternion.AngleAxis(torso.x * 0.25f, Vector3.up) * chest.rotation;
            chestBone.End();

            headBone.Begin(head);
            Vector3 headFwd = Vector3.ProjectOnPlane(head.rotation * headFwdLocal, Vector3.up).normalized;
            float headFix = Vector3.SignedAngle(headFwd, aimFlat, Vector3.up) * headCounterYaw;
            head.rotation = Quaternion.AngleAxis(Mathf.Clamp(headFix, -100f, 100f), Vector3.up) * head.rotation;
            // nivela: olhos na horizontal, olhando na altura da mira. Com arma longa o peito gira (stanceYaw) em torno do
            // tronco inclinado e a cabeça tombava ~28° de lado (jog/sprint/agachado); agachado, a coluna endireitada pelo
            // PlayerAnimator ainda deixava a cabeça olhando para cima. Recarregando, baixa o olhar para a arma.
            Vector3 lookDir = Vector3.Slerp(aimFlat, aimDir, headAimPitch);
            lookDir = Quaternion.AngleAxis(reloadLookDown * Mathf.SmoothStep(0f, 1f, reloadBlend), chestRight) * lookDir;
            Quaternion levelHead = Quaternion.LookRotation(lookDir, Vector3.up) * headBasisInv;
            head.rotation = Quaternion.Slerp(head.rotation, levelHead, headLevel);
            // mirando: cabeça inclina para a coronha (cheek weld) e baixa um pouco o queixo
            head.rotation = Quaternion.AngleAxis(-aimHeadTilt * aimS, aimFlat) * Quaternion.AngleAxis(aimHeadTilt * 0.4f * aimS, chestRight) * head.rotation;
            headBone.End();

            // ---------- 2) Pivô da arma ----------
            bool shells = data != null && data.reloadStyle == ReloadStyle.Shells;
            bool beltPose = data != null && data.reloadStyle == ReloadStyle.Belt;
            float reloadS = Mathf.SmoothStep(0f, 1f, reloadBlend);
            Quaternion aimRot = Quaternion.LookRotation(aimDir, Vector3.up);
            float runS = Mathf.SmoothStep(0f, 1f, runBlend);
            // balanço do passo: mergulho a cada pisada (|sen|), deriva lateral e rolagem por passada; reduzido mirando
            float bobScale = bobWeight * (1f - 0.7f * aimS) * (1f - reloadS * 0.5f);
            float bobAmp = speed < 0.75f ? Mathf.Lerp(bobAmplitude.x, bobAmplitude.y, speed / 0.75f)
                                         : Mathf.Lerp(bobAmplitude.y, bobAmplitude.z, Mathf.InverseLerp(1f, 1.57f, speed));
            Vector3 bob = new Vector3(Mathf.Sin(stepPhase) * bobAmp * 0.6f, -Mathf.Abs(Mathf.Sin(stepPhase)) * bobAmp + bobAmp * 0.5f, 0f) * bobScale;
            float bobRoll = Mathf.Sin(stepPhase) * bobRollDegrees * bobScale;

            Quaternion lowered = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(sprintLowerEuler), sprintBlend)
                               * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(runCarryEuler), runS * (1f - sprintBlend))
                               * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(readyLowerEuler), Mathf.SmoothStep(0f, 1f, readyBlend) * (1f - runS))
                               * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(shells ? shellReloadEuler : beltPose ? beltReloadEuler : reloadEuler), reloadS)
                               * Quaternion.Euler(-airLiftDegrees * airBlend - air.x * 1.5f, 0f, bobRoll);
            Quaternion recoilRot = Quaternion.Euler(-kickPitch.x, kickYaw.x, 0f);
            Quaternion target = aimRot * lowered * recoilRot;
            pivotRot = hasPivotRot ? Quaternion.Slerp(pivotRot, target, 1f - Mathf.Exp(-pivotSmoothing * dt)) : target;
            hasPivotRot = true;

            Vector3 hold = data != null ? data.holdOffset : new Vector3(0.12f, -0.12f, 0.35f);
            hold += sprintOffset * sprintBlend + aimRaise * aimS + readyOffset * Mathf.SmoothStep(0f, 1f, readyBlend) * (1f - runS)
                  + runCarryOffset * runS * (1f - sprintBlend) + (beltPose ? beltReloadOffset : reloadOffset) * reloadS + bob + new Vector3(0f, air.x * 0.012f + 0.03f * airBlend, 0f);
            // FP: arma visível embaixo à direita; mirando, centraliza e sobe até o olho (mira alinhada)
            hold += firstPersonOffset * fpBlend * (1f - aimS);
            hold.x = Mathf.Lerp(hold.x, 0f, fpBlend * aimS * 0.92f);
            hold.y += firstPersonAimLift * fpBlend * aimS;
            Quaternion holdFrame = Quaternion.LookRotation(aimFlat, Vector3.up) * Quaternion.Euler(Mathf.Clamp(Vector3.SignedAngle(aimFlat, aimDir, Vector3.Cross(Vector3.up, aimFlat)), -60f, 60f), 0f, 0f);
            weaponPivot.position = neck.position + holdFrame * hold + pivotRot * new Vector3(0f, 0f, -kickBack.x);
            weaponPivot.rotation = pivotRot;

            // ---------- 3) IK dos braços ----------
            upperArmR.localRotation = restUR; lowerArmR.localRotation = restLR; handR.localRotation = restHR;
            upperArmL.localRotation = restUL; lowerArmL.localRotation = restLL; handL.localRotation = restHL;

            if (!reloading || model != reloadModel) EndReload();
            if (model == null || !model.gameObject.activeInHierarchy) return;
            Parts parts = GetParts(model);
            if (reloading && !wasReloading) BeginReload(data, model, parts);
            wasReloading = reloading;

            Vector3 F = weaponPivot.forward, U = weaponPivot.up, R = weaponPivot.right;

            if (parts.gripR != null)
            {
                Vector3 len = (F * 0.9f - U * 0.32f + -R * 0.12f).normalized;
                Vector3 back = (R * 0.9f + U * 0.35f).normalized;
                Vector3 wrist = parts.gripR.position - len * palmOffset;
                Vector3 hint = upperArmR.position + chestRight * 0.35f - Vector3.up * 0.4f - aimFlat * 0.15f;
                SolveTwoBone(upperArmR, lowerArmR, handR, wrist, hint);
                handR.rotation = HandRotation(len, back, handLenLocalR, handBackLocalR);
            }

            bool twoHanded = data == null || data.twoHanded;
            if (parts.gripL == null || !twoHanded) return;

            bool longGun = data != null && data.supportUnderBarrel;
            Vector3 lenL = longGun ? (F * 0.65f + R * 0.7f + U * 0.1f).normalized : (F * 0.6f + R * 0.55f - U * 0.45f).normalized;
            Vector3 backL = longGun ? (-U * 0.8f - R * 0.5f).normalized : (-R * 0.85f - U * 0.3f).normalized;
            Vector3 palm = parts.gripL.position;

            if (reloading)
            {
                Vector3 pouch = chest.position - Vector3.up * 0.16f + aimFlat * 0.22f + chestRight * 0.03f;  // porta-carregadores do colete
                bool belt = data.reloadStyle == ReloadStyle.Belt && parts.cover != null && parts.mag != null;
                // caixa de munição não cabe no colete: a mão busca a nova na cintura, do lado esquerdo
                if (belt) pouch = chest.position - Vector3.up * 0.42f - chestRight * 0.16f + aimFlat * 0.1f;
                float p = weapons.ReloadProgress;
                palm = shells ? ShellChoreo(p, parts, pouch, U, F) : belt ? BeltChoreo(p, parts, pouch, U, F) : MagChoreo(p, parts, pouch, U, F);
                // a mão vira a palma para cima/para a peça enquanto manipula
                float handling = Mathf.Clamp01(reloadBlend * 2f);
                lenL = Vector3.Slerp(lenL, (F * 0.3f + R * 0.6f - U * 0.5f).normalized, handling * 0.6f);
                FireReloadEvents(p, data);
            }

            Vector3 wristL = palm - lenL * palmOffset;
            Vector3 hintL = upperArmL.position - chestRight * 0.2f - Vector3.up * 0.5f - aimFlat * 0.05f;
            SolveTwoBone(upperArmL, lowerArmL, handL, wristL, hintL);
            handL.rotation = HandRotation(lenL, backL, handLenLocalL, handBackLocalL);
            if (shell != null && shell.activeSelf) shell.transform.SetPositionAndRotation(palm, Quaternion.LookRotation(F, U));
        }

        // ================================================================== RECARGA

        static float Seg(float p, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, p));

        /// <summary>Recarga por pente. Devolve o ponto da palma da mão de apoio e posiciona Mag/Slide.</summary>
        Vector3 MagChoreo(float p, Parts parts, Vector3 pouch, Vector3 U, Vector3 F)
        {
            Vector3 grip = parts.gripL.position;
            if (parts.mag == null) return Vector3.Lerp(grip, pouch, Mathf.Sin(p * Mathf.PI));

            Transform magParent = parts.mag.parent;
            Vector3 magHome = magParent.TransformPoint(parts.magRestPos + parts.magRestRot * parts.magCenter);   // centro do pente encaixado
            Vector3 down = -U;
            bool hasBolt = parts.bolt != null;
            float boltStart = hasBolt ? 0.7f : 1f;
            Vector3 hand;
            Vector3? magAt = null;           // null = pente encaixado
            bool magVisible = true;

            if (p < 0.12f) hand = Vector3.Lerp(grip, magHome, Seg(p, 0f, 0.12f));
            else if (p < 0.3f) { hand = magHome + down * 0.15f * Seg(p, 0.12f, 0.3f); magAt = hand; }
            else if (p < 0.46f) { hand = Vector3.Lerp(magHome + down * 0.15f, pouch, Seg(p, 0.3f, 0.46f)); magVisible = false; }
            else if (p < 0.6f) { hand = Vector3.Lerp(pouch, magHome + down * 0.11f, Seg(p, 0.46f, 0.6f)); magAt = hand; }
            else if (p < 0.68f) { hand = magHome + down * 0.11f * (1f - Seg(p, 0.6f, 0.68f)); magAt = hand; }
            else if (p < boltStart) hand = Vector3.Lerp(magHome, grip, Seg(p, 0.68f, boltStart));
            else if (p < 0.78f) hand = Vector3.Lerp(magHome, parts.bolt.position, Seg(p, 0.7f, 0.78f));
            else if (p < 0.86f)
            {
                float k = Seg(p, 0.78f, 0.86f);
                hand = parts.bolt.position - F * 0.07f * k;
                if (parts.slide != null) parts.slide.localPosition = parts.slideRestPos + magParent.InverseTransformVector(-F * 0.035f * k);
            }
            else
            {
                if (parts.slide != null) parts.slide.localPosition = parts.slideRestPos;
                hand = Vector3.Lerp(parts.bolt.position, grip, Seg(p, 0.86f, 1f));
            }

            parts.mag.gameObject.SetActive(magVisible);
            if (magAt.HasValue)
            {
                parts.mag.localRotation = parts.magRestRot;
                parts.mag.position = magAt.Value - parts.mag.rotation * Vector3.Scale(parts.magCenter, parts.mag.lossyScale);
            }
            else { parts.mag.localPosition = parts.magRestPos; parts.mag.localRotation = parts.magRestRot; }
            return hand;
        }

        const float CoverOpenDegrees = 65f;   // 80° levava a mão acima da cabeça (parecia continência)

        /// <summary>Gira a tampa (Cover) em torno da dobradiça: 0 = fechada, 1 = aberta (CoverOpenDegrees).</summary>
        static void SetCover(Parts parts, float open)
        {
            Quaternion q = Quaternion.AngleAxis(CoverOpenDegrees * open, parts.coverAxis);
            parts.cover.localRotation = q * parts.coverRestRot;
            parts.cover.localPosition = parts.coverHinge + q * (parts.coverRestPos - parts.coverHinge);
        }

        /// <summary>
        /// Recarga da metralhadora de fita (ReloadStyle.Belt). Linha do tempo (p = progresso 0..1):
        /// 0-0,07 mão na trava, dá o tranco na tampa (até ~20°) e solta: ela termina de abrir sozinha ·
        /// 0,1-0,16 vai à caixa · 0,16-0,32 puxa a caixa (cai em 0,32) · 0,32-0,5 busca outra na cintura · 0,5-0,69 encaixa ·
        /// 0,69-0,79 empurra a tampa pelo MEIO até fechar · 0,8-0,9 arma o ferrolho · volta à telha.
        /// A mão nunca acompanha a trava até a abertura total: com a arma inclinada na recarga isso levava o braço
        /// para cima/atrás da cabeça.
        /// </summary>
        Vector3 BeltChoreo(float p, Parts parts, Vector3 pouch, Vector3 U, Vector3 F)
        {
            Vector3 grip = parts.gripL.position;
            Transform par = parts.mag.parent;
            Vector3 magHome = par.TransformPoint(parts.magRestPos + parts.magRestRot * parts.magCenter);
            Vector3 down = -U;
            const float Flick = 0.3f;                                            // fração aberta pela mão (~20° de 65°)
            float open;
            if (p < 0.07f) open = Flick * Seg(p, 0.03f, 0.07f);                  // mão levanta a trava
            else if (p < 0.72f) open = Flick + (1f - Flick) * Seg(p, 0.07f, 0.12f);   // solta: a tampa sobe sozinha
            else open = 1f - Seg(p, 0.72f, 0.79f);                               // mão empurra a tampa para baixo
            SetCover(parts, Flick);
            Vector3 released = parts.cover.TransformPoint(parts.coverLatch);   // onde a mão soltou a trava (não sobe com a tampa)
            SetCover(parts, open);
            Vector3 latch = parts.cover.TransformPoint(parts.coverLatch);       // segue a tampa enquanto ela gira
            Vector3 hingeW = parts.cover.parent.TransformPoint(parts.coverHinge);
            Vector3 push = Vector3.Lerp(hingeW, latch, 0.5f);                    // meio da tampa: sobe metade do que a trava sobe
            Vector3 hand;
            Vector3? magAt = null;
            bool magVisible = true;

            if (p < 0.03f) hand = Vector3.Lerp(grip, latch, Seg(p, 0f, 0.03f));
            else if (p < 0.07f) hand = latch;                                                     // tranco na tampa
            else if (p < 0.16f) hand = Vector3.Lerp(released, magHome, Seg(p, 0.07f, 0.16f));         // solta e desce à caixa
            else if (p < 0.32f) { hand = magHome + down * 0.15f * Seg(p, 0.16f, 0.32f); magAt = hand; }
            else if (p < 0.5f) { hand = Vector3.Lerp(magHome + down * 0.15f, pouch, Seg(p, 0.32f, 0.5f)); magVisible = false; }
            else if (p < 0.63f) { hand = Vector3.Lerp(pouch, magHome + down * 0.11f, Seg(p, 0.5f, 0.63f)); magAt = hand; }
            else if (p < 0.69f) { hand = magHome + down * 0.11f * (1f - Seg(p, 0.63f, 0.69f)); magAt = hand; }
            else if (p < 0.72f) hand = Vector3.Lerp(magHome, push, Seg(p, 0.69f, 0.72f));
            else if (p < 0.8f) hand = push;                                                       // empurra e bate a tampa
            else if (p < 0.84f) hand = Vector3.Lerp(push, parts.bolt != null ? parts.bolt.position : grip, Seg(p, 0.8f, 0.84f));
            else if (p < 0.9f && parts.bolt != null) hand = parts.bolt.position - F * 0.08f * Seg(p, 0.84f, 0.9f);
            else hand = Vector3.Lerp(parts.bolt != null ? parts.bolt.position : grip, grip, Seg(p, 0.9f, 1f));

            parts.mag.gameObject.SetActive(magVisible);
            if (magAt.HasValue)
            {
                parts.mag.localRotation = parts.magRestRot;
                parts.mag.position = magAt.Value - parts.mag.rotation * Vector3.Scale(parts.magCenter, parts.mag.lossyScale);
            }
            else { parts.mag.localPosition = parts.magRestPos; parts.mag.localRotation = parts.magRestRot; }
            return hand;
        }

        /// <summary>Recarga cartucho a cartucho + bombear. Devolve o ponto da palma e posiciona a telha.</summary>
        Vector3 ShellChoreo(float p, Parts parts, Vector3 pouch, Vector3 U, Vector3 F)
        {
            Vector3 grip = parts.gripL.position;
            Vector3 port = parts.port != null ? parts.port.position - U * 0.02f : grip;
            float insEnd = ShellInsertEnd();
            int n = Mathf.Max(1, weapons.ReloadRounds);
            bool showShell = false;
            Vector3 hand;

            if (p < insEnd)
            {
                float u = Mathf.Clamp01(p / insEnd) * n;
                float f = u - Mathf.Floor(u);
                if (Mathf.Floor(u) == 0f && f < 0.3f) hand = Vector3.Lerp(grip, pouch, Seg(f, 0f, 0.3f));                // 1ª ida ao porta-cartuchos
                else if (f < 0.45f) { hand = Vector3.Lerp(pouch, port - U * 0.05f, Seg(f, 0.05f, 0.45f)); showShell = true; }
                else if (f < 0.6f) { hand = Vector3.Lerp(port - U * 0.05f, port, Seg(f, 0.45f, 0.58f)); showShell = f < 0.55f; }
                else hand = Vector3.Lerp(port, pouch, Seg(f, 0.6f, 1f));
            }
            else
            {
                float q = Mathf.InverseLerp(insEnd, 1f, p);
                float back = Seg(q, 0.3f, 0.5f) * (1f - Seg(q, 0.55f, 0.75f));
                if (parts.pump != null) parts.pump.localPosition = parts.pumpRestPos + parts.pump.parent.InverseTransformVector(-F * 0.09f * back);
                hand = q < 0.3f ? Vector3.Lerp(port, grip, Seg(q, 0f, 0.3f)) : grip - F * 0.09f * back;
            }

            if (showShell) EnsureShell().SetActive(true);
            else if (shell != null) shell.SetActive(false);
            return hand;
        }

        float ShellInsertEnd()
        {
            WeaponData d = weapons.Current;
            float inserts = d.reloadTime * Mathf.Max(1, weapons.ReloadRounds);
            return inserts / (inserts + 0.45f);
        }

        void BeginReload(WeaponData data, Transform model, Parts parts)
        {
            reloadModel = model;
            reloadParts = parts;
            events.Clear();
            nextEvent = 0;
            if (data.reloadStyle == ReloadStyle.Shells)
            {
                int n = Mathf.Max(1, weapons.ReloadRounds);
                float end = ShellInsertEnd();
                for (int i = 0; i < n; i++) events.Add(new ReloadEvent { at = end * (i + 0.55f) / n, sound = SoundId.ShellInsert, kick = 0.25f });
                events.Add(new ReloadEvent { at = end + (1f - end) * 0.32f, sound = SoundId.PumpAction, kick = 0.6f });
                events.Add(new ReloadEvent { at = end + (1f - end) * 0.7f, silent = true, kick = 0.9f });   // trava da telha: só o tranco
            }
            else if (data.reloadStyle == ReloadStyle.Belt && parts.cover != null && parts.mag != null)
            {
                events.Add(new ReloadEvent { at = 0.06f, sound = SoundId.MagOut });                    // trava da tampa solta
                events.Add(new ReloadEvent { at = 0.17f, sound = SoundId.MagOut });                    // caixa saindo
                events.Add(new ReloadEvent { at = 0.32f, sound = SoundId.EmptyClick, dropMag = true });
                events.Add(new ReloadEvent { at = 0.68f, sound = SoundId.MagIn, kick = 0.8f });        // caixa encaixa
                events.Add(new ReloadEvent { at = 0.78f, sound = SoundId.MagIn, kick = 1f });          // tampa bate
                if (parts.bolt != null) events.Add(new ReloadEvent { at = 0.84f, sound = SoundId.BoltRack });
                if (parts.bolt != null) events.Add(new ReloadEvent { at = 0.9f, silent = true, kick = 0.7f });
            }
            else
            {
                events.Add(new ReloadEvent { at = 0.12f, sound = SoundId.MagOut });
                events.Add(new ReloadEvent { at = 0.3f, sound = SoundId.EmptyClick, dropMag = true });
                events.Add(new ReloadEvent { at = 0.67f, sound = SoundId.MagIn, kick = 1f });
                // o clip de ferrolho (gravação real) contém puxar + soltar: começa junto com o puxão da mão (0.78)
                if (parts.bolt != null) events.Add(new ReloadEvent { at = 0.78f, sound = SoundId.BoltRack });
                if (parts.bolt != null) events.Add(new ReloadEvent { at = 0.86f, silent = true, kick = 0.7f });   // tranco ao soltar
            }
        }

        void FireReloadEvents(float p, WeaponData data)
        {
            while (nextEvent < events.Count && p >= events[nextEvent].at)
            {
                ReloadEvent e = events[nextEvent++];
                if (e.dropMag) DropMagazine();
                else if (!e.silent) SoundManager.PlayAt(e.sound, weaponPivot.position);
                if (e.kick > 0f)
                {
                    float w = Mathf.Sqrt(springStiffness);
                    kickPitch.v += e.kick * 4f * w;     // tranco do encaixe / do ferrolho
                    torso.v += e.kick * 1.2f * w;
                }
            }
        }

        /// <summary>O pente vazio sai da mão e cai no chão com física (some depois de alguns segundos).</summary>
        void DropMagazine()
        {
            if (reloadParts == null || reloadParts.mag == null) return;
            GameObject drop = Instantiate(reloadParts.mag.gameObject, reloadParts.mag.position, reloadParts.mag.rotation);
            drop.name = "DroppedMag";
            drop.SetActive(true);                                      // o original já está escondido neste frame
            drop.transform.localScale = reloadParts.mag.lossyScale;
            drop.layer = 2;                                            // Ignore Raycast: não atrapalha mira nem tiros
            var mf = drop.GetComponent<MeshFilter>();
            var box = drop.AddComponent<BoxCollider>();
            if (mf != null) { box.center = mf.sharedMesh.bounds.center; box.size = mf.sharedMesh.bounds.size; }
            var rb = drop.AddComponent<Rigidbody>();
            rb.mass = 0.3f;
            rb.linearVelocity = -weaponPivot.up * 1.2f + transform.right * Random.Range(-0.4f, 0.4f);
            rb.angularVelocity = Random.insideUnitSphere * 6f;
            Destroy(drop, 8f);
        }

        void EndReload()
        {
            wasReloading = false;
            if (reloadParts != null)
            {
                if (reloadParts.mag != null)
                {
                    reloadParts.mag.gameObject.SetActive(true);
                    reloadParts.mag.localPosition = reloadParts.magRestPos;
                    reloadParts.mag.localRotation = reloadParts.magRestRot;
                }
                if (reloadParts.slide != null) reloadParts.slide.localPosition = reloadParts.slideRestPos;
                if (reloadParts.pump != null) reloadParts.pump.localPosition = reloadParts.pumpRestPos;
                if (reloadParts.cover != null) SetCover(reloadParts, 0f);
            }
            reloadParts = null;
            reloadModel = null;
            if (shell != null) shell.SetActive(false);
        }

        GameObject EnsureShell()
        {
            if (shell != null) return shell;
            shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "ShellInHand";
            shell.transform.SetParent(transform, false);
            Destroy(shell.GetComponent<Collider>());
            shell.transform.localScale = new Vector3(0.022f, 0.034f, 0.022f);   // cilindro de 2 m em Y -> ~7 cm
            var mr = shell.GetComponent<MeshRenderer>();
            if (shellMaterial != null) mr.sharedMaterial = shellMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shell.SetActive(false);
            return shell;
        }

        Parts GetParts(Transform model)
        {
            if (partsCache.TryGetValue(model, out Parts p)) return p;
            p = new Parts
            {
                gripR = FindChild(model, "Grip_R"), gripL = FindChild(model, "Grip_L"),
                bolt = FindChild(model, "Bolt"), port = FindChild(model, "Port"),
                mag = FindChild(model, "Mag"), slide = FindChild(model, "Slide"), pump = FindChild(model, "Pump"),
            };
            if (p.mag != null)
            {
                p.magRestPos = p.mag.localPosition; p.magRestRot = p.mag.localRotation;
                var mf = p.mag.GetComponent<MeshFilter>();
                p.magCenter = mf != null ? mf.sharedMesh.bounds.center : Vector3.zero;
            }
            if (p.slide != null) p.slideRestPos = p.slide.localPosition;
            if (p.pump != null) p.pumpRestPos = p.pump.localPosition;
            p.cover = FindChild(model, "Cover");
            Transform hinge = FindChild(model, "Cover_Hinge");
            if (p.cover != null && hinge != null)
            {
                Transform par = p.cover.parent;
                p.coverRestPos = p.cover.localPosition; p.coverRestRot = p.cover.localRotation;
                p.coverHinge = par.InverseTransformPoint(hinge.position);
                var mf = p.cover.GetComponent<MeshFilter>();
                Bounds b = mf != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.1f);
                // eixo da dobradiça = eixo lateral da arma (perpendicular ao cano e ao "para cima"), no espaço do pai
                Transform muzzle = FindChild(model, "Muzzle");
                Vector3 fwd = muzzle != null ? (par.InverseTransformPoint(muzzle.position) - p.coverHinge) : Vector3.forward;
                Vector3 up = par.InverseTransformDirection(model.up);
                Vector3 axis = Vector3.Cross(up, fwd).normalized;
                // trava = ponto de trás e de cima da tampa (o mais longe da dobradiça ao longo do cano)
                Vector3 c = b.center, e = b.extents;
                Vector3 cand1 = c + Vector3.Scale(e, new Vector3(0f, 1f, 1f)), cand2 = c + Vector3.Scale(e, new Vector3(0f, 1f, -1f));
                Vector3 back = -fwd.normalized;
                Vector3 l1 = p.coverRestPos + p.coverRestRot * cand1, l2 = p.coverRestPos + p.coverRestRot * cand2;
                p.coverLatch = Vector3.Dot(l1 - p.coverHinge, back) > Vector3.Dot(l2 - p.coverHinge, back) ? cand1 : cand2;
                // sentido que ABRE: girar +30° tem de levantar a trava (para "cima" da arma)
                Vector3 latch = p.coverRestPos + p.coverRestRot * p.coverLatch;
                Vector3 test = p.coverHinge + Quaternion.AngleAxis(30f, axis) * (latch - p.coverHinge);
                p.coverAxis = Vector3.Dot(test - latch, up) > 0f ? axis : -axis;
            }
            else p.cover = null;
            partsCache[model] = p;
            return p;
        }

        // ================================================================== IK

        static Quaternion HandRotation(Vector3 lenWorld, Vector3 backWorld, Vector3 lenLocal, Vector3 backLocal)
        {
            return Quaternion.LookRotation(lenWorld, backWorld) * Quaternion.Inverse(Quaternion.LookRotation(lenLocal, backLocal));
        }

        /// <summary>IK analítico de 2 ossos: ângulo do cotovelo pela lei dos cossenos, depois alinha e gira o plano para o hint.</summary>
        static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float lab = Vector3.Distance(pa, pb), lbc = Vector3.Distance(pb, pc);
            float lat = Mathf.Clamp(Vector3.Distance(pa, target), 0.01f, (lab + lbc) * 0.9995f);

            // 1) cotovelo
            Vector3 u = pa - pb, w = pc - pb;
            Vector3 n = Vector3.Cross(u, w);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(u, hint - pb);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(u, Vector3.up);
            n.Normalize();
            float cur = Vector3.Angle(u, w);
            float want = Mathf.Acos(Mathf.Clamp((lab * lab + lbc * lbc - lat * lat) / (2f * lab * lbc), -1f, 1f)) * Mathf.Rad2Deg;
            b.rotation = Quaternion.AngleAxis(want - cur, n) * b.rotation;

            // 2) aponta a cadeia para o alvo
            a.rotation = Quaternion.FromToRotation(c.position - pa, target - pa) * a.rotation;

            // 3) gira em torno do eixo ombro→alvo para o cotovelo apontar ao hint
            Vector3 axis = (target - pa).normalized;
            Vector3 bProj = Vector3.ProjectOnPlane(b.position - pa, axis);
            Vector3 hProj = Vector3.ProjectOnPlane(hint - pa, axis);
            if (bProj.sqrMagnitude > 1e-8f && hProj.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(bProj, hProj, axis), axis) * a.rotation;
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindChild(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }

    /// <summary>
    /// Offset procedural seguro em um osso: se o Animator não reescreveu o osso neste frame
    /// (curvas constantes são removidas na importação), desfaz o offset anterior antes de aplicar o novo.
    /// </summary>
    public struct ProceduralBone
    {
        Transform bone;
        Quaternion basePose, appliedPose;
        bool valid;

        public void Begin(Transform t)
        {
            bone = t;
            if (valid && Quaternion.Angle(t.localRotation, appliedPose) < 0.01f) t.localRotation = basePose;
            basePose = t.localRotation;
        }

        public void End()
        {
            appliedPose = bone.localRotation;
            valid = true;
        }

        public void Invalidate() => valid = false;
    }
}
