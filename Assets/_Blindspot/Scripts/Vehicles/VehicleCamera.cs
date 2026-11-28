using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>
    /// Câmera de perseguição do carro (CinemachineCamera própria, sem corpo procedural: este script posiciona).
    /// Fica atrás do carro seguindo a direção do movimento, afasta e abre o FOV com a velocidade, desvia de paredes e
    /// deixa o mouse orbitar (volta para trás do carro depois de um tempo sem mexer). Ganha prioridade só dirigindo.
    /// </summary>
    [RequireComponent(typeof(CinemachineCamera))]
    [DefaultExecutionOrder(-100)]      // antes do CinemachineBrain: a câmera interna não pode atrasar um quadro em relação ao carro
    public class VehicleCamera : MonoBehaviour
    {
        [SerializeField] float distance = 6.2f;
        [SerializeField] float height = 1.9f;
        [SerializeField] float lookHeight = 0.95f;
        [SerializeField] float speedDistance = 0.025f;
        [SerializeField] float baseFov = 60f;
        [SerializeField] float speedFov = 14f;
        [SerializeField] float followSharpness = 6f;
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float recenterDelay = 1.4f;
        [SerializeField] LayerMask obstacleMask;
        [SerializeField] int activePriority = 30;

        [Header("Primeira pessoa (V)")]
        [SerializeField] float fpFov = 70f;
        [SerializeField] float fpSpeedFov = 6f;
        [SerializeField] float fpNearClip = 0.03f;
        [SerializeField] float thirdNearClip = 0.1f;
        [SerializeField] float fpYawLimit = 125f;
        [SerializeField] float fpPitchMin = -45f, fpPitchMax = 30f;
        [Tooltip("Inclina o olhar para dentro da curva (graus com o volante todo virado).")]
        [SerializeField] float fpLookIntoTurn = 7f;
        [Tooltip("Quanto a cabeça é jogada pelas acelerações (m por m/s²) e o limite.")]
        [SerializeField] float fpHeadSway = 0.0035f, fpHeadSwayMax = 0.045f;

        CinemachineCamera cam;
        VehicleController target;
        float yaw, orbit, pitchOffset, lastMouse;
        Vector3 smoothedPos;
        float fpYaw, fpPitch, fpLastMouse;
        Vector3 headOffset, lastVel;

        public bool FirstPerson { get; private set; }

        /// <summary>Alterna entre a câmera de perseguição e a câmera nos olhos do motorista (se o carro tiver DriverEye).</summary>
        public void SetFirstPerson(bool on)
        {
            FirstPerson = on && target != null && target.DriverEye != null;
            if (target != null && target.TryGetComponent(out VehicleCockpit cockpit)) cockpit.SetInteriorView(FirstPerson);
            fpYaw = fpPitch = 0f; headOffset = Vector3.zero;
            if (target != null) lastVel = target.Body.linearVelocity;
            if (cam != null) cam.Lens.NearClipPlane = FirstPerson ? fpNearClip : thirdNearClip;
            if (!FirstPerson && target != null) { smoothedPos = Desired(1f); transform.position = smoothedPos; }
        }

        void Awake()
        {
            cam = GetComponent<CinemachineCamera>();
            cam.Priority.Value = -10;                 // inativa: abaixo da câmera do jogador
        }

        public void Follow(VehicleController v)
        {
            target = v;
            yaw = v.transform.eulerAngles.y;
            orbit = 0f; pitchOffset = 0f;
            smoothedPos = Desired(1f);
            transform.position = smoothedPos;
            transform.LookAt(v.transform.position + Vector3.up * lookHeight);
            cam.Priority.Value = activePriority;
        }

        public void Release()
        {
            if (target != null && target.TryGetComponent(out VehicleCockpit cockpit)) cockpit.SetInteriorView(false);
            target = null;
            FirstPerson = false;
            if (cam != null) cam.Lens.NearClipPlane = thirdNearClip;
            cam.Priority.Value = -10;                 // inativa: abaixo da câmera do jogador
        }

        Vector3 Desired(float extra)
        {
            float speed = target.Body.linearVelocity.magnitude;
            float d = (distance + speed * speedDistance) * extra;
            Quaternion rot = Quaternion.Euler(12f + pitchOffset, yaw + orbit, 0f);
            return target.transform.position + Vector3.up * height + rot * Vector3.back * d;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;
            if (FirstPerson) { FirstPersonUpdate(dt); return; }
            // segue a direção do movimento (de ré, olha para a frente do carro mesmo assim)
            Vector3 v = target.Body.linearVelocity; v.y = 0f;
            Vector3 dir = v.sqrMagnitude > 4f && target.ForwardSpeed > 0f ? v.normalized : target.transform.forward;
            float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw, wantYaw, 1f - Mathf.Exp(-3.5f * dt));

            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 m = mouse.delta.ReadValue() * mouseSensitivity;
                if (m.sqrMagnitude > 0.01f) lastMouse = Time.time;
                orbit = Mathf.Repeat(orbit + m.x + 180f, 360f) - 180f;
                pitchOffset = Mathf.Clamp(pitchOffset - m.y, -8f, 35f);
            }
            if (Time.time - lastMouse > recenterDelay)
            {
                orbit = Mathf.LerpAngle(orbit, 0f, 1f - Mathf.Exp(-2.5f * dt));
                pitchOffset = Mathf.Lerp(pitchOffset, 0f, 1f - Mathf.Exp(-2.5f * dt));
            }

            Vector3 pivot = target.transform.position + Vector3.up * lookHeight;
            Vector3 want = Desired(1f);
            // não atravessa paredes/árvores
            Vector3 toCam = want - pivot;
            if (Physics.SphereCast(pivot, 0.3f, toCam.normalized, out RaycastHit hit, toCam.magnitude, obstacleMask, QueryTriggerInteraction.Ignore))
                want = pivot + toCam.normalized * Mathf.Max(1.2f, hit.distance - 0.1f);
            smoothedPos = Vector3.Lerp(smoothedPos, want, 1f - Mathf.Exp(-followSharpness * dt));
            transform.position = smoothedPos;
            transform.rotation = Quaternion.LookRotation(pivot - smoothedPos);
            float speed = target.Body.linearVelocity.magnitude;
            cam.Lens.FieldOfView = Mathf.Lerp(cam.Lens.FieldOfView, baseFov + speedFov * Mathf.Clamp01(speed / 45f), 1f - Mathf.Exp(-4f * dt));
        }

        /// <summary>
        /// Olhos do motorista: presa ao carro (sem atraso), mouse olha em volta (volta ao centro sozinho), o olhar entra
        /// um pouco na curva e a cabeça é empurrada pelas acelerações (freada joga para frente, curva para fora).
        /// </summary>
        void FirstPersonUpdate(float dt)
        {
            Transform car = target.transform, eye = target.DriverEye;
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 m = mouse.delta.ReadValue() * mouseSensitivity;
                if (m.sqrMagnitude > 0.01f) fpLastMouse = Time.time;
                fpYaw = Mathf.Clamp(fpYaw + m.x, -fpYawLimit, fpYawLimit);
                fpPitch = Mathf.Clamp(fpPitch - m.y, fpPitchMin, fpPitchMax);
            }
            if (Time.time - fpLastMouse > recenterDelay)
            {
                float k = 1f - Mathf.Exp(-3f * dt);
                fpYaw = Mathf.Lerp(fpYaw, 0f, k); fpPitch = Mathf.Lerp(fpPitch, 0f, k);
            }
            Vector3 vel = target.Body.linearVelocity;
            Vector3 acc = dt > 1e-5f ? car.InverseTransformDirection(vel - lastVel) / dt : Vector3.zero;
            lastVel = vel;
            Vector3 want = Vector3.ClampMagnitude(new Vector3(-acc.x, -acc.y * 0.3f, -acc.z) * fpHeadSway, fpHeadSwayMax);
            headOffset = Vector3.Lerp(headOffset, want, 1f - Mathf.Exp(-6f * dt));
            float speed = vel.magnitude;
            float into = target.Steer * fpLookIntoTurn * Mathf.Clamp01(speed / 8f);
            transform.position = eye.position + car.rotation * headOffset;
            transform.rotation = car.rotation * Quaternion.Euler(fpPitch + 3f, fpYaw + into, 0f);
            cam.Lens.FieldOfView = Mathf.Lerp(cam.Lens.FieldOfView, fpFov + fpSpeedFov * Mathf.Clamp01(speed / 45f), 1f - Mathf.Exp(-6f * dt));
        }
    }
}
