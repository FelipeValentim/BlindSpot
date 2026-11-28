using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Blindspot
{
    /// <summary>
    /// No player: F perto de um carro entra e dirige; F de novo (parado) desce.
    /// Entrar é animado (clipes da Universal Animation Library): o jogador anda até o lado da porta (DoorPoint), puxa a
    /// maçaneta e a porta abre na dobradiça (VehicleDoors), senta no banco (Sitting_Enter → Driving_Loop), a porta bate e
    /// a câmera do carro assume. Sair faz o caminho inverso. O motorista fica VISÍVEL no banco (DriverRig: quadril preso
    /// no banco, mãos no volante por IK, cabeça escondida só na câmera interna).
    /// Dirigindo: W acelera · S freia / ré · A/D esterça · Espaço freio de mão · mouse gira a câmera · V câmera interna.
    /// Carro sem porta animada, lado bloqueado ou descida acima de `animatedExitSpeed`: entra/sai instantâneo (pula fora).
    /// </summary>
    public class VehicleDriver : MonoBehaviour
    {
        public static VehicleDriver Instance { get; private set; }

        [SerializeField] VehicleCamera vehicleCamera;
        [SerializeField] float enterDistance = 2.6f;
        [Tooltip("Só desce abaixo desta velocidade (km/h).")]
        [SerializeField] float maxExitSpeed = 16f;
        [Tooltip("Abaixo disto (km/h) a descida é animada pela porta; acima, o jogador pula fora na hora.")]
        [SerializeField] float animatedExitSpeed = 4f;
        [SerializeField] LayerMask exitBlockMask;
        [Tooltip("Componentes do player desligados enquanto dirige (controle, armas, rigs, construção).")]
        [SerializeField] Behaviour[] disableWhileDriving = System.Array.Empty<Behaviour>();
        [Header("Animação de entrar/sair")]
        [SerializeField] Animator animator;
        [SerializeField] DriverRig rig;
        [Tooltip("Arma/lanterna na mão: some dentro do carro.")]
        [SerializeField] GameObject carried;
        [SerializeField] float walkSpeed = 1.45f;

        static bool preferFirstPerson;     // lembra a última câmera escolhida (V) entre um carro e outro
        PlayerController controller;
        CharacterController cc;
        float steerInput;
        bool busy;

        public VehicleController Current { get; private set; }
        public VehicleController Nearby { get; private set; }
        /// <summary>Dentro do carro (ou entrando/saindo).</summary>
        public bool IsDriving => Current != null;
        public bool IsTransitioning => busy;

        void Awake()
        {
            Instance = this;
            controller = GetComponent<PlayerController>();
            cc = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (rig == null && animator != null) rig = animator.GetComponent<DriverRig>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            var kb = Keyboard.current;
            if (!GameManager.IsGameplayActive)
            {
                if (Current != null) { Current.Throttle = Current.Brake = 0f; Current.Handbrake = true; }
                return;
            }
            if (busy) return;
            if (Current == null)
            {
                Nearby = FindNearby();
                if (kb != null && kb.fKey.wasPressedThisFrame && Nearby != null) StartCoroutine(EnterRoutine(Nearby));
                return;
            }

            // ---- dirigindo ----
            float throttle = kb != null && (kb.wKey.isPressed || kb.upArrowKey.isPressed) ? 1f : 0f;
            float brake = kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed) ? 1f : 0f;
            float steerTarget = 0f;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerTarget -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerTarget += 1f;
            }
            // teclado é digital: rampa suave (volta ao centro mais rápido que vira) para não "chicotear" a traseira
            float rate = Mathf.Abs(steerTarget) < 0.01f || Mathf.Sign(steerTarget) != Mathf.Sign(steerInput) ? 4.5f : 2.6f;
            steerInput = Mathf.MoveTowards(steerInput, steerTarget, rate * Time.deltaTime);
            Current.Throttle = throttle;
            Current.Brake = brake;
            Current.Steer = steerInput;
            Current.Handbrake = kb != null && kb.spaceKey.isPressed;
            if (kb != null && kb.vKey.wasPressedThisFrame && vehicleCamera != null)
            {
                preferFirstPerson = !vehicleCamera.FirstPerson;
                vehicleCamera.SetFirstPerson(preferFirstPerson);
                if (rig != null) rig.SetHeadHidden(vehicleCamera.FirstPerson);
            }

            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                if (Current.SpeedKmh <= maxExitSpeed) StartCoroutine(ExitRoutine());
                else SoundManager.Play(SoundId.EmptyClick);
            }
        }

        VehicleController FindNearby()
        {
            VehicleController best = null;
            float bestD = enterDistance;
            foreach (VehicleController v in VehicleController.All)
            {
                if (v.HasDriver) continue;
                // distância até a lateral do carro (não até o centro: o carro tem 4,7 m)
                Vector3 local = v.transform.InverseTransformPoint(transform.position);
                Vector3 h = v.HalfExtents - new Vector3(0.2f, 0f, 0.25f);
                Vector3 clamped = new Vector3(Mathf.Clamp(local.x, -h.x, h.x), 0f, Mathf.Clamp(local.z, -h.z, h.z));
                float d = Vector3.Distance(new Vector3(local.x, 0f, local.z), clamped);
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        // ------------------------------------------------------------------ entrar

        void Play(string state, float fade)
        {
            if (animator != null) animator.CrossFadeInFixedTime(state, fade, 0);
        }

        /// <summary>Lado da porta: o do jogador (L = esquerda do carro = motorista), se ela existir e o ponto estiver livre.</summary>
        bool PickSide(VehicleController v, VehicleDoors doors, bool preferLeft, out bool left)
        {
            left = preferLeft;
            if (doors == null) return false;
            foreach (bool side in new[] { preferLeft, !preferLeft })
            {
                if (!doors.Has(side)) continue;
                Vector3 p = Ground(doors.Get(side).approach.position);
                if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.3f, exitBlockMask, QueryTriggerInteraction.Ignore)) continue;
                left = side;
                return true;
            }
            return false;
        }

        Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f, exitBlockMask & ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                return hit.point;
            return p;
        }

        void BeginRide()
        {
            foreach (Behaviour b in disableWhileDriving) if (b != null) b.enabled = false;
            cc.enabled = false;
            if (carried != null) carried.SetActive(false);
        }

        IEnumerator EnterRoutine(VehicleController v)
        {
            busy = true;
            Current = v;
            Nearby = null;
            steerInput = 0f;
            BeginRide();
            var doors = v.GetComponent<VehicleDoors>();
            var cockpit = v.GetComponent<VehicleCockpit>();
            bool nearLeft = v.transform.InverseTransformPoint(transform.position).x < 0f;
            if (animator != null && PickSide(v, doors, nearLeft, out bool left))
            {
                VehicleDoors.Door door = doors.Get(left);
                // 1) anda até o lado da porta
                Vector3 target = Ground(door.approach.position);
                Play("Car_Walk", 0.2f);
                for (float t = 0f; t < 4f; t += Time.deltaTime)
                {
                    Vector3 to = target - transform.position; to.y = 0f;
                    if (to.magnitude < 0.06f) break;
                    Vector3 step = Vector3.ClampMagnitude(to, walkSpeed * Time.deltaTime);
                    Vector3 pos = transform.position + step;
                    pos.y = Mathf.Lerp(pos.y, target.y, 10f * Time.deltaTime);
                    transform.SetPositionAndRotation(pos, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 12f * Time.deltaTime));
                    yield return null;
                }
                // 2) vira para a porta, puxa a maçaneta, a porta abre
                Quaternion faceDoor = Quaternion.LookRotation(left ? v.transform.right : -v.transform.right, Vector3.up);
                Play("Car_Open", 0.15f);
                for (float t = 0f; t < 0.3f; t += Time.deltaTime)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, faceDoor, 14f * Time.deltaTime);
                    yield return null;
                }
                doors.Swing(left, 1f, 0.55f);
                yield return new WaitForSeconds(0.5f);
                // 3) entra e senta (a câmera do carro já começa a assumir)
                Play("Car_SitEnter", 0.2f);
                if (vehicleCamera != null) { vehicleCamera.Follow(v); vehicleCamera.SetFirstPerson(false); }
                Transform seat = v.Seat != null ? v.Seat : v.transform;
                transform.SetParent(seat, true);
                Vector3 p0 = transform.localPosition; Quaternion r0 = transform.localRotation;
                Vector3 p1 = new Vector3(0f, -0.45f, -0.05f);                     // estimativa; o DriverRig acerta o quadril
                const float sitTime = 1.05f;
                for (float t = 0f; t < sitTime; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / sitTime);
                    transform.localPosition = Vector3.Lerp(p0, p1, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.06f;
                    transform.localRotation = Quaternion.Slerp(r0, Quaternion.identity, Mathf.Clamp01(k * 1.4f));
                    yield return null;
                }
                // 4) posição de dirigir: quadril no banco, mãos no volante, porta bate
                Play("Car_Drive", 0.3f);
                if (rig != null) { rig.SetSeat(v.Seat); rig.SetHands(cockpit); }
                doors.Swing(left, 0f, 0.45f);
                yield return new WaitForSeconds(0.35f);
            }
            else
            {
                // sem porta animada / lado bloqueado: senta direto
                transform.SetParent(v.Seat != null ? v.Seat : v.transform, false);
                transform.localPosition = new Vector3(0f, -0.45f, -0.05f);
                transform.localRotation = Quaternion.identity;
                Play("Car_Drive", 0.1f);
                if (rig != null) { rig.SetSeat(v.Seat); rig.SetHands(cockpit); }
                if (vehicleCamera != null) vehicleCamera.Follow(v);
                SoundManager.Play(SoundId.BoltRack);
            }
            v.SetDriver(true);
            if (vehicleCamera != null) vehicleCamera.SetFirstPerson(preferFirstPerson);
            if (rig != null) rig.SetHeadHidden(vehicleCamera != null && vehicleCamera.FirstPerson);
            busy = false;
        }

        // ------------------------------------------------------------------ sair

        IEnumerator ExitRoutine()
        {
            if (Current == null) yield break;
            busy = true;
            VehicleController v = Current;
            var doors = v.GetComponent<VehicleDoors>();
            v.SetDriver(false);                                                    // puxa o freio de mão
            if (vehicleCamera != null) vehicleCamera.Release();
            if (rig != null) { rig.SetHeadHidden(false); rig.SetHands(null); }
            Vector3 end; float yaw = v.transform.eulerAngles.y;
            if (animator != null && v.SpeedKmh <= animatedExitSpeed && PickSide(v, doors, true, out bool left))
            {
                VehicleDoors.Door door = doors.Get(left);
                doors.Swing(left, 1f, 0.5f);
                yield return new WaitForSeconds(0.4f);
                if (rig != null) rig.SetSeat(null);
                Play("Car_SitExit", 0.2f);
                transform.SetParent(null, true);
                end = Ground(door.approach.position);
                Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
                Quaternion r1 = Quaternion.LookRotation(Vector3.ProjectOnPlane(v.transform.forward, Vector3.up).normalized, Vector3.up);
                const float outTime = 1.0f;
                for (float t = 0f; t < outTime; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / outTime);
                    transform.SetPositionAndRotation(Vector3.Lerp(p0, end, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.06f, Quaternion.Slerp(r0, r1, k));
                    yield return null;
                }
                Play("Stand", 0.25f);
                doors.Swing(left, 0f, 0.45f);
            }
            else
            {
                if (rig != null) rig.SetSeat(null);
                transform.SetParent(null, true);
                end = FreeExit(v);
                Play("Stand", 0.1f);
                SoundManager.Play(SoundId.BoltRack);
            }
            Current = null;
            foreach (Behaviour b in disableWhileDriving) if (b != null) b.enabled = true;
            if (carried != null) carried.SetActive(true);
            if (controller != null) controller.Teleport(end + Vector3.up * 0.02f, yaw);
            else transform.position = end;
            cc.enabled = true;
            busy = false;
        }

        /// <summary>Atalho para scripts/testes: desce na hora (sem animação).</summary>
        public void Exit()
        {
            if (Current == null || busy) return;
            StartCoroutine(ExitRoutine());
        }

        /// <summary>Desce pela porta do motorista; se bloqueada, pela outra; em último caso, por cima do carro.</summary>
        Vector3 FreeExit(VehicleController v)
        {
            foreach (Transform t in new[] { v.ExitLeft, v.ExitRight })
            {
                if (t == null) continue;
                Vector3 p = t.position;
                if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 6f, exitBlockMask, QueryTriggerInteraction.Ignore)) p = hit.point;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.35f, exitBlockMask, QueryTriggerInteraction.Ignore))
                    return p + Vector3.up * 0.05f;
            }
            return v.transform.position + Vector3.up * 2.2f;
        }
    }
}
