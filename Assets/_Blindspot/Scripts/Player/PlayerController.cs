using UnityEngine;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>Fonte de mira consumida pelo WeaponSystem (desacopla arma de player/câmera).</summary>
    public interface IAimProvider
    {
        Vector3 AimPoint { get; }
        bool IsAimingBehind { get; }
        Transform RearFirePoint { get; }
        /// <summary>Multiplicador de dispersão do estado atual (mirando, agachado, correndo, no ar...).</summary>
        float SpreadMultiplier { get; }
        void AddRecoil(float degrees);
        /// <summary>Chamado a cada disparo (interrompe o sprint, por exemplo).</summary>
        void NotifyFired();
    }

    /// <summary>
    /// Controle tático em 3ª pessoa:
    ///   WASD = andar/correr relativo à câmera · SHIFT = sprint · ESPAÇO = pular · C (alterna) / CTRL (segura) = agachar
    ///   BOTÃO DIREITO = mirar (mais preciso, mais lento, câmera fecha no ombro).
    /// Mira por raycast do centro da tela. Expõe estados para PlayerAnimator, TacticalCamera e WeaponSystem.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour, IAimProvider
    {
        [Header("Referências")]
        [SerializeField] Transform cameraTarget;
        [SerializeField] Camera mainCamera;
        [SerializeField] RearViewCamera rearView;
        [SerializeField] Transform rearFirePoint;

        [Header("Velocidades (m/s)")]
        [Tooltip("Velocidades casadas com os clipes de mocap (UAL): o pé assenta no chão sem patinar.")]
        [SerializeField] float walkSpeed = 2.2f;
        [SerializeField] float runSpeed = 5f;
        [SerializeField] float sprintSpeed = 7.6f;
        [SerializeField] float crouchSpeed = 1.5f;
        [SerializeField, Range(0.3f, 1f)] float mirrorFocusSpeedMultiplier = 0.75f;
        [Tooltip("Arrancada: tempo para ganhar velocidade dá peso ao início da corrida.")]
        [SerializeField] float acceleration = 14f;
        [Tooltip("Freada (um pouco mais rápida que a arrancada, para continuar responsivo).")]
        [SerializeField] float deceleration = 20f;
        [SerializeField] float bodyTurnSharpness = 20f;

        [Header("Pulo / Gravidade")]
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -25f;
        [SerializeField] float coyoteTime = 0.12f;
        [SerializeField] float airborneDelay = 0.12f;

        [Header("Agachar")]
        [SerializeField] float standHeight = 1.8f;
        [SerializeField] float crouchHeight = 1.15f;
        [SerializeField] float cameraStandHeight = 1.55f;
        [SerializeField] float cameraCrouchHeight = 1.05f;
        [SerializeField] float crouchTransitionSpeed = 10f;

        [Header("Câmera / Mouse")]
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float aimSensitivityMultiplier = 0.6f;
        [SerializeField] float minPitch = -35f;
        [SerializeField] float maxPitch = 60f;
        [SerializeField] float recoilRecovery = 12f;

        [Header("Mira (raycast do centro da tela)")]
        [SerializeField] LayerMask aimMask = ~0;
        [SerializeField] float maxAimDistance = 150f;

        [Header("Dispersão por estado")]
        [SerializeField] float aimSpread = 0.45f;
        [SerializeField] float crouchSpread = 0.7f;
        [SerializeField] float sprintSpread = 2f;
        [SerializeField] float airSpread = 2.5f;

        [Header("Passos")]
        [SerializeField] float stepDistance = 1.9f;

        CharacterController cc;
        Vector3 planarVelocity;
        float verticalVelocity;
        float yaw, pitch, recoil, stepAccumulator;
        float lastGroundedTime, sprintBlockedUntil;
        bool crouchToggled;

        public Vector3 AimPoint { get; private set; }
        public bool IsAimingBehind => rearView != null && rearView.IsFocused;
        public Transform RearFirePoint => rearFirePoint;
        public void AddRecoil(float degrees) => recoil += degrees;
        public void NotifyFired() => sprintBlockedUntil = Time.time + 0.35f;

        /// <summary>Teleporte com nova direção (ao descer de um veículo): zera a inércia e alinha câmera/corpo.</summary>
        public void Teleport(Vector3 position, float newYaw)
        {
            bool had = cc.enabled; cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, newYaw, 0f));
            cc.enabled = had;
            yaw = newYaw; pitch = 0f; recoil = 0f;
            planarVelocity = Vector3.zero; verticalVelocity = 0f;
            if (cameraTarget != null) cameraTarget.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public bool IsAiming { get; private set; }
        /// <summary>Visão em primeira pessoa (tecla V). TacticalCamera, PlayerWeaponRig e a cabeça reagem a isso.</summary>
        public bool IsFirstPerson { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsAirborne { get; private set; }
        public bool IsGrounded => cc.isGrounded;
        /// <summary>Velocidade local normalizada pela velocidade de corrida (x = strafe, y = frente/trás). Sprint ≈ 1.57.</summary>
        public Vector2 LocalMove { get; private set; }
        public float AimPitch => pitch - recoil;
        public float RunSpeed => runSpeed;
        public Vector3 PlanarVelocity => planarVelocity;
        public float SpeedNormalized => planarVelocity.magnitude / Mathf.Max(0.01f, runSpeed);

        public float SpreadMultiplier
        {
            get
            {
                if (IsAirborne) return airSpread;
                if (IsSprinting) return sprintSpread;
                float m = IsAiming ? aimSpread : 1f;
                return IsCrouching ? m * crouchSpread : m;
            }
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (mainCamera == null) mainCamera = Camera.main;
            yaw = transform.eulerAngles.y;
            AimPoint = transform.position + transform.forward * 10f;
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool active = GameManager.IsGameplayActive;
            var kb = active ? Keyboard.current : null;
            var mouse = active ? Mouse.current : null;

            // ---------- Input ----------
            Vector2 move = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                move = Vector2.ClampMagnitude(move, 1f);
                if (kb.cKey.wasPressedThisFrame) crouchToggled = !crouchToggled;
                if (kb.vKey.wasPressedThisFrame) IsFirstPerson = !IsFirstPerson;
            }

            bool wantsCrouch = crouchToggled || (kb != null && kb.leftCtrlKey.isPressed);
            IsAiming = mouse != null && mouse.rightButton.isPressed && !IsAimingBehind;

            bool grounded = cc.isGrounded;
            if (grounded) lastGroundedTime = Time.time;
            IsAirborne = Time.time - lastGroundedTime > airborneDelay;

            // Pulo (cancela o agachar)
            if (kb != null && kb.spaceKey.wasPressedThisFrame && Time.time - lastGroundedTime <= coyoteTime && verticalVelocity <= 0.1f)
            {
                if (IsCrouching) crouchToggled = false;
                else
                {
                    verticalVelocity = Mathf.Sqrt(2f * -gravity * jumpHeight);
                    lastGroundedTime = -999f;
                    IsAirborne = true;
                }
            }

            UpdateCrouch(wantsCrouch, dt);

            IsSprinting = kb != null && kb.leftShiftKey.isPressed && move.y > 0.1f && !IsCrouching && !IsAiming
                          && !IsAimingBehind && Time.time >= sprintBlockedUntil;

            // ---------- Mouse look ----------
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = mouse.delta.ReadValue() * mouseSensitivity * (IsAiming ? aimSensitivityMultiplier : 1f);
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }
            recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-recoilRecovery * dt));

            // ---------- Movimento ----------
            float speed = IsCrouching ? crouchSpeed : IsAiming ? walkSpeed : IsSprinting ? sprintSpeed : runSpeed;
            if (IsAimingBehind) speed *= mirrorFocusSpeedMultiplier;

            Quaternion yawRotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 targetVelocity = yawRotation * new Vector3(move.x, 0f, move.y) * speed;
            bool speedingUp = targetVelocity.sqrMagnitude > planarVelocity.sqrMagnitude;
            float accel = (speedingUp ? acceleration : deceleration) * (IsAirborne ? 0.3f : 1f);
            planarVelocity = Vector3.MoveTowards(planarVelocity, targetVelocity, accel * dt);

            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * dt;
            cc.Move((planarVelocity + Vector3.up * verticalVelocity) * dt);

            transform.rotation = Quaternion.Slerp(transform.rotation, yawRotation, 1f - Mathf.Exp(-bodyTurnSharpness * dt));
            if (cameraTarget != null) cameraTarget.rotation = Quaternion.Euler(pitch - recoil, yaw, 0f);

            Vector3 local = transform.InverseTransformDirection(planarVelocity) / Mathf.Max(0.01f, runSpeed);
            LocalMove = new Vector2(local.x, local.z);

            UpdateAimPoint();
            UpdateFootsteps(dt);
        }

        void UpdateCrouch(bool wantsCrouch, float dt)
        {
            if (!wantsCrouch && IsCrouching)
            {
                // Só levanta se houver espaço acima da cabeça.
                Vector3 bottom = transform.position + Vector3.up * (cc.radius + 0.05f);
                Vector3 top = transform.position + Vector3.up * (standHeight - cc.radius);
                if (Physics.CheckCapsule(bottom, top, cc.radius * 0.9f, aimMask & ~(1 << 7), QueryTriggerInteraction.Ignore))
                    wantsCrouch = true;
            }
            IsCrouching = wantsCrouch && !IsAirborne;

            float targetHeight = IsCrouching ? crouchHeight : standHeight;
            float k = 1f - Mathf.Exp(-crouchTransitionSpeed * dt);
            cc.height = Mathf.Lerp(cc.height, targetHeight, k);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

            if (cameraTarget != null)
            {
                Vector3 p = cameraTarget.localPosition;
                p.y = Mathf.Lerp(p.y, IsCrouching ? cameraCrouchHeight : cameraStandHeight, k);
                cameraTarget.localPosition = p;
            }
        }

        /// <summary>
        /// Raycast do centro da tela; a origem é avançada até a "profundidade" do player para não acertar
        /// nada entre a câmera e o personagem. No modo retrovisor, a mira vem da câmera traseira.
        /// </summary>
        void UpdateAimPoint()
        {
            Camera cam = IsAimingBehind ? rearView.Camera : mainCamera;
            if (cam == null) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 chest = transform.position + Vector3.up * (cc.height * 0.66f);
            float skip = Mathf.Max(0f, Vector3.Dot(chest - ray.origin, ray.direction));
            ray.origin += ray.direction * skip;

            AimPoint = Physics.Raycast(ray, out RaycastHit hit, maxAimDistance, aimMask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : ray.GetPoint(maxAimDistance);
        }

        void UpdateFootsteps(float dt)
        {
            if (!cc.isGrounded) return;
            stepAccumulator += planarVelocity.magnitude * dt * (IsCrouching ? 0.6f : 1f);
            if (stepAccumulator < stepDistance) return;
            stepAccumulator = 0f;
            SoundManager.PlayAt(SoundId.Footstep, transform.position);
        }
    }
}
