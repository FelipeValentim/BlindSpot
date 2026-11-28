using System.Collections.Generic;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Carro dirigível com física de verdade sobre WheelColliders:
    /// · motor com curva de torque (rpm), embreagem patinando na largada, limitador de giro e freio-motor;
    /// · câmbio automático de 6 marchas + ré (troca com corte de torque), diferencial e tração traseira;
    /// · freios com divisão dianteira/traseira, ABS, controle de tração e freio de mão (solta a traseira para derrapar);
    /// · direção com Ackermann e ângulo que diminui com a velocidade;
    /// · barras estabilizadoras, downforce, arrasto aerodinâmico e resistência de rolagem;
    /// · atropela zumbis (dano pela velocidade de impacto) e perde um pouco de velocidade a cada um.
    /// Quem dirige (VehicleDriver) só escreve Throttle/Brake/Steer/Handbrake.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        public static readonly List<VehicleController> All = new List<VehicleController>();

        [System.Serializable]
        public class Wheel
        {
            public WheelCollider collider;
            public Transform visual;
            public bool front, left;
        }

        [SerializeField] Wheel[] wheels = System.Array.Empty<Wheel>();
        [SerializeField] Transform seat;
        [SerializeField] Transform exitLeft;
        [SerializeField] Transform exitRight;
        [Tooltip("Olhos do motorista (câmera em primeira pessoa).")]
        [SerializeField] Transform driverEye;

        [Header("Motor (V8 aspirado ~450 cv)")]
        [SerializeField] AnimationCurve torqueCurve = new AnimationCurve(
            new Keyframe(800f, 330f), new Keyframe(2500f, 480f), new Keyframe(4500f, 560f), new Keyframe(6000f, 530f), new Keyframe(7200f, 440f));
        [SerializeField] float idleRpm = 850f;
        [SerializeField] float revLimit = 7200f;
        [SerializeField] float[] gearRatios = { 3.66f, 2.43f, 1.69f, 1.32f, 1.0f, 0.74f };
        [SerializeField] float reverseRatio = 3.2f;
        [SerializeField] float finalDrive = 3.55f;
        [SerializeField, Range(0.5f, 1f)] float drivetrainEfficiency = 0.85f;
        [SerializeField] float shiftUpRpm = 6500f;
        [SerializeField] float shiftDownRpm = 2700f;
        [SerializeField] float shiftTime = 0.2f;
        [Tooltip("Torque de freio-motor sem acelerador (Nm no motor).")]
        [SerializeField] float engineBrakeTorque = 55f;

        [Header("Freios")]
        [SerializeField] float brakeTorque = 2500f;
        [SerializeField, Range(0f, 1f)] float frontBrakeBias = 0.64f;
        [SerializeField] float handbrakeTorque = 4500f;
        [SerializeField] bool abs = true;
        [SerializeField] bool tractionControl = true;
        [SerializeField] float tcsSlipLimit = 0.32f;

        [Header("Direção")]
        [SerializeField] float maxSteerLowSpeed = 33f;
        [SerializeField] float maxSteerHighSpeed = 7f;
        [Tooltip("Velocidade (m/s) em que o ângulo máximo chega ao valor de alta.")]
        [SerializeField] float steerFadeSpeed = 42f;
        [SerializeField] float steerRate = 130f;
        [Tooltip("Limita o volante ao que os pneus aguentam: ângulo para ~esta aceleração lateral (g) + margem. O teclado é tudo-ou-nada; sem isso, virar a 80 km/h roda o carro.")]
        [SerializeField] float steerGripG = 0.95f;
        [SerializeField] float steerMargin = 2.5f;

        [Header("Controle de estabilidade (ESC)")]
        [SerializeField] bool stabilityControl = true;
        [Tooltip("Ângulo de deriva (graus) a partir do qual o ESC corta potência.")]
        [SerializeField] float escSlipAngle = 9f;
        [Tooltip("Quanto do giro excedente (rad/s acima do pedido pelo volante) o ESC corrige por segundo.")]
        [SerializeField] float escYawGain = 3.5f;
        [Tooltip("Segurando S parado, espera isto (s) antes de engatar a ré.")]
        [SerializeField] float reverseDelay = 0.45f;

        [Header("Estabilidade / aerodinâmica")]
        [SerializeField] Vector3 centerOfMass = new Vector3(0f, 0.36f, 0.05f);
        [SerializeField] float antiRollFront = 5200f;
        [SerializeField] float antiRollRear = 3600f;
        [Tooltip("Downforce (N por (m/s)²).")]
        [SerializeField] float downforce = 1.1f;
        [Tooltip("Arrasto = 0,5·ρ·Cd·A (N por (m/s)²).")]
        [SerializeField] float aeroDrag = 0.42f;
        [SerializeField] float rollingResistance = 14f;
        [Tooltip("Freio de mão: rigidez lateral da traseira multiplicada por este fator (derrapagem).")]
        [SerializeField] float handbrakeRearGrip = 0.55f;

        [Header("Atropelamento")]
        [SerializeField] LayerMask ramMask;
        [SerializeField] float ramMinSpeed = 2.5f;
        [Tooltip("Dano = fator × (velocidade de impacto em m/s)^1,5.")]
        [SerializeField] float ramDamage = 4.2f;
        [SerializeField] Vector3 ramHalfExtents = new Vector3(1.15f, 0.8f, 2.55f);

        [Header("Áudio")]
        [SerializeField] AudioSource engineAudio;
        [SerializeField] AudioSource skidAudio;

        // ---- entradas (escritas pelo VehicleDriver) ----
        [HideInInspector] public float Throttle, Brake, Steer;
        [HideInInspector] public bool Handbrake = true;

        public Rigidbody Body { get; private set; }
        public Transform Seat => seat;
        public Transform ExitLeft => exitLeft;
        public Transform ExitRight => exitRight;
        public Transform DriverEye => driverEye;
        public float RevLimit => revLimit;
        /// <summary>Meia-largura/meia-altura/meio-comprimento do carro (área de atropelamento ≈ carroceria).</summary>
        public Vector3 HalfExtents => ramHalfExtents;
        public bool HasDriver { get; private set; }
        public float ForwardSpeed { get; private set; }
        public float SpeedKmh => Body.linearVelocity.magnitude * 3.6f;
        public float Rpm { get; private set; }
        /// <summary>-1 ré, 1..n marchas.</summary>
        public int Gear { get; private set; } = 1;
        public float MaxSlip { get; private set; }
        public int GroundedWheels { get; private set; }

        static readonly Collider[] RamBuffer = new Collider[16];
        readonly Dictionary<Collider, float> ramCooldown = new Dictionary<Collider, float>();
        float steerAngle, shiftTimer, tcsFactor = 1f, escFactor = 1f, rearSideStiffness, wheelbase, track, reverseHold;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.centerOfMass = centerOfMass;
            if (wheels.Length > 0 && wheels[0].collider != null)
            {
                wheels[0].collider.ConfigureVehicleSubsteps(6f, 14, 18);   // estável em alta velocidade
                Vector3 fl = Pos(true, true), fr = Pos(true, false), rl = Pos(false, true);
                wheelbase = Mathf.Abs(fl.z - rl.z);
                track = Mathf.Abs(fl.x - fr.x);
            }
            foreach (Wheel w in wheels) if (!w.front) rearSideStiffness = w.collider.sidewaysFriction.stiffness;
        }

        Vector3 Pos(bool front, bool left)
        {
            foreach (Wheel w in wheels) if (w.front == front && w.left == left) return transform.InverseTransformPoint(w.collider.transform.position);
            return Vector3.zero;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void SetDriver(bool driving)
        {
            HasDriver = driving;
            if (!driving) { Throttle = Brake = Steer = 0f; Handbrake = true; }
            Body.WakeUp();
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            // WheelCollider não acorda o corpo: parado um tempo, o Rigidbody dormia e o acelerador não fazia nada
            if (HasDriver && Body.IsSleeping() && (Throttle > 0.01f || Brake > 0.01f || Mathf.Abs(Steer) > 0.01f)) Body.WakeUp();
            Vector3 v = Body.linearVelocity;
            float speed = v.magnitude;
            ForwardSpeed = Vector3.Dot(v, transform.forward);

            // ---------- câmbio automático com ré ("S" parado engata ré; "W" parado volta à 1ª) ----------
            float throttle = Throttle, brake = Brake;
            // parado segurando S: espera um instante antes da ré (freou até parar ≠ quer dar ré)
            reverseHold = Gear > 0 && ForwardSpeed < 0.8f && Brake > 0.1f && Throttle < 0.05f ? reverseHold + dt : 0f;
            if (reverseHold >= reverseDelay) { Gear = -1; reverseHold = 0f; }
            else if (Gear < 0 && ForwardSpeed > -0.8f && Throttle > 0.1f && Brake < 0.05f) Gear = 1;
            if (Gear < 0) { throttle = Brake; brake = Throttle; }

            // ---------- rpm do motor pela rotação das rodas motrizes (embreagem patina abaixo do giro de largada) ----------
            float wheelRpm = 0f; int driven = 0;
            foreach (Wheel w in wheels) if (!w.front) { wheelRpm += w.collider.rpm; driven++; }
            wheelRpm = driven > 0 ? Mathf.Abs(wheelRpm / driven) : 0f;
            float ratio = (Gear < 0 ? reverseRatio : gearRatios[Gear - 1]) * finalDrive;
            float driveRpm = wheelRpm * ratio;
            float launchRpm = idleRpm + throttle * 2600f;
            float targetRpm = Mathf.Max(driveRpm, Mathf.Lerp(idleRpm, launchRpm, Mathf.Clamp01(1f - driveRpm / 2400f)));
            Rpm = Mathf.Lerp(Rpm <= 0f ? idleRpm : Rpm, Mathf.Clamp(targetRpm, idleRpm, revLimit + 200f), 1f - Mathf.Exp(-14f * dt));

            // Reduções decididas pelo giro das RODAS (não pelo do motor: com a embreagem patinando, segurar W parado mantinha
            // ~3.400 rpm e o carro ficava preso em 3ª/4ª depois de bater/parar — demorava muito para sair do lugar).
            // Quase parado: 1ª na hora. Andando: pula direto para a maior marcha que deixa o giro acima do de redução.
            if (Gear > 1 && Mathf.Abs(ForwardSpeed) < 2f) { Gear = 1; shiftTimer = 0f; }
            if (shiftTimer > 0f) shiftTimer -= dt;
            else if (Gear > 0)
            {
                if (Rpm > shiftUpRpm && Gear < gearRatios.Length && GroundedWheels > 2) { Gear++; shiftTimer = shiftTime; }
                else if (Gear > 1)
                {
                    int g = Gear;
                    while (g > 1 && wheelRpm * gearRatios[g - 1] * finalDrive < shiftDownRpm) g--;
                    if (g != Gear) { Gear = g; shiftTimer = shiftTime * 0.7f; }
                }
            }

            // ---------- torque nas rodas ----------
            float engineTorque = torqueCurve.Evaluate(Rpm) * throttle;
            if (Rpm >= revLimit || shiftTimer > 0f) engineTorque = 0f;                     // limitador / corte na troca
            float coast = throttle < 0.05f && Rpm > idleRpm + 200f ? -engineBrakeTorque * (Rpm / revLimit) : 0f;
            float wheelTorque = (engineTorque + coast) * ratio * drivetrainEfficiency * (Gear < 0 ? -1f : 1f);

            // controle de tração: corta torque se a traseira patina
            float rearSlip = 0f;
            foreach (Wheel w in wheels)
                if (!w.front && w.collider.GetGroundHit(out WheelHit h)) rearSlip = Mathf.Max(rearSlip, Mathf.Abs(h.forwardSlip));
            // dosa (não zera): com piso de 35% o carro sempre empurra — zerado, um tranco no terreno ou encostar num obstáculo
            // deixava o acelerador morto e ele demorava para sair do lugar
            float tcsTarget = tractionControl && rearSlip > tcsSlipLimit && !Handbrake ? Mathf.Clamp(1f - (rearSlip - tcsSlipLimit) * 2.5f, 0.35f, 1f) : 1f;
            tcsFactor = Mathf.MoveTowards(tcsFactor, tcsTarget, dt * (tcsTarget < tcsFactor ? 12f : 6f));
            wheelTorque *= tcsFactor;

            // ---------- ESC: traseira escapando além do que o volante pede -> corta potência e corrige o giro ----------
            Vector3 localV = transform.InverseTransformDirection(v);
            float slipAngle = speed > 3f ? Mathf.Atan2(localV.x, Mathf.Abs(localV.z)) * Mathf.Rad2Deg : 0f;
            float yawRate = Body.angularVelocity.y;
            float wantedYaw = wheelbase > 0f ? ForwardSpeed * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / wheelbase : 0f;
            bool escActive = stabilityControl && !Handbrake && speed > 6f && GroundedWheels >= 3;
            float excess = Mathf.Abs(yawRate) - Mathf.Abs(wantedYaw) - 0.15f;
            float escTarget = escActive && Mathf.Abs(slipAngle) > escSlipAngle ? Mathf.Clamp01(1f - (Mathf.Abs(slipAngle) - escSlipAngle) / 10f) : 1f;
            escFactor = Mathf.MoveTowards(escFactor, escTarget, dt * (escTarget < escFactor ? 10f : 2f));
            wheelTorque *= escFactor;
            if (escActive && excess > 0f && Mathf.Sign(yawRate) == Mathf.Sign(slipAngle) * -1f || escActive && excess > 0.6f)
            {
                float inertia = Body.inertiaTensor.y;
                Body.AddTorque(Vector3.up * -Mathf.Sign(yawRate) * excess * escYawGain * inertia, ForceMode.Force);
            }

            // ---------- direção (Ackermann) ----------
            float maxSteer = Mathf.Lerp(maxSteerLowSpeed, maxSteerHighSpeed, Mathf.Clamp01(speed / steerFadeSpeed));
            if (speed > 1f && wheelbase > 0f)                                   // ângulo que gera ~steerGripG de lateral nesta velocidade
                maxSteer = Mathf.Min(maxSteer, Mathf.Atan(wheelbase * 9.81f * steerGripG / (speed * speed)) * Mathf.Rad2Deg + steerMargin);
            steerAngle = Mathf.MoveTowards(steerAngle, Steer * maxSteer, steerRate * dt);
            float inner = steerAngle, outer = steerAngle;
            if (Mathf.Abs(steerAngle) > 0.1f && wheelbase > 0f)
            {
                float r = wheelbase / Mathf.Tan(Mathf.Abs(steerAngle) * Mathf.Deg2Rad);
                inner = Mathf.Sign(steerAngle) * Mathf.Atan(wheelbase / Mathf.Max(0.1f, r - track * 0.5f)) * Mathf.Rad2Deg;
                outer = Mathf.Sign(steerAngle) * Mathf.Atan(wheelbase / (r + track * 0.5f)) * Mathf.Rad2Deg;
            }

            // ---------- aplica em cada roda ----------
            GroundedWheels = 0; MaxSlip = 0f;
            foreach (Wheel w in wheels)
            {
                WheelCollider c = w.collider;
                bool grounded = c.GetGroundHit(out WheelHit hit);
                if (grounded) { GroundedWheels++; MaxSlip = Mathf.Max(MaxSlip, Mathf.Abs(hit.sidewaysSlip), Mathf.Abs(hit.forwardSlip) * 0.7f); }

                if (w.front) c.steerAngle = (steerAngle > 0f) == !w.left ? inner : outer;   // roda de dentro esterça mais
                c.motorTorque = w.front ? 0f : wheelTorque * 0.5f;                         // diferencial aberto 50/50

                float b = brake * brakeTorque * (w.front ? frontBrakeBias : 1f - frontBrakeBias) * 2f;
                if (abs && grounded && brake > 0.1f && hit.forwardSlip < -0.25f) b *= 0.35f;  // ABS: alivia a roda travando
                if (!w.front && Handbrake) b = Mathf.Max(b, handbrakeTorque);
                if (!HasDriver) b = Mathf.Max(b, handbrakeTorque * 0.6f);
                if (speed < 0.3f && throttle < 0.05f && !HasDriver) b = handbrakeTorque;
                c.brakeTorque = b;

                if (!w.front)
                {
                    WheelFrictionCurve side = c.sidewaysFriction;
                    side.stiffness = Mathf.MoveTowards(side.stiffness, Handbrake && HasDriver ? rearSideStiffness * handbrakeRearGrip : rearSideStiffness, dt * 3f);
                    c.sidewaysFriction = side;
                }
            }

            // ---------- barras estabilizadoras ----------
            AntiRoll(true, antiRollFront);
            AntiRoll(false, antiRollRear);

            // ---------- aerodinâmica e rolagem ----------
            if (speed > 0.1f)
            {
                Body.AddForce(-v.normalized * (aeroDrag * speed * speed + (GroundedWheels > 0 ? rollingResistance * Mathf.Min(speed, 1f) * 10f : 0f)));
                if (GroundedWheels > 0) Body.AddForce(-transform.up * downforce * speed * speed);
            }

            Ram(speed);
        }

        void AntiRoll(bool front, float stiffness)
        {
            WheelCollider left = null, right = null;
            foreach (Wheel w in wheels) if (w.front == front) { if (w.left) left = w.collider; else right = w.collider; }
            if (left == null || right == null) return;
            float travelL = 1f, travelR = 1f;
            bool gl = left.GetGroundHit(out WheelHit hl), gr = right.GetGroundHit(out WheelHit hr);
            if (gl) travelL = (-left.transform.InverseTransformPoint(hl.point).y - left.radius) / left.suspensionDistance;
            if (gr) travelR = (-right.transform.InverseTransformPoint(hr.point).y - right.radius) / right.suspensionDistance;
            float force = (travelL - travelR) * stiffness;
            if (gl) Body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (gr) Body.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        /// <summary>Atropelamento: inimigos na caixa em volta do carro levam dano pela velocidade com que o carro vai na direção deles.</summary>
        void Ram(float speed)
        {
            if (speed < ramMinSpeed || ramMask.value == 0) return;
            Vector3 center = transform.TransformPoint(new Vector3(0f, 0.8f, 0f));
            int n = Physics.OverlapBoxNonAlloc(center, ramHalfExtents, RamBuffer, transform.rotation, ramMask, QueryTriggerInteraction.Ignore);
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                Collider col = RamBuffer[i];
                if (ramCooldown.TryGetValue(col, out float until) && now < until) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive) continue;
                Vector3 to = col.bounds.center - transform.position; to.y = 0f;
                float impact = Vector3.Dot(Body.linearVelocity, to.normalized);
                if (impact < ramMinSpeed) continue;
                ramCooldown[col] = now + 0.6f;
                float dmg = ramDamage * Mathf.Pow(impact, 1.5f);
                Vector3 push = (Body.linearVelocity * 0.9f + Vector3.up * impact * 0.35f);
                target.TakeDamage(dmg, col.bounds.center, push);
                SoundManager.PlayAt(SoundId.Impact, col.bounds.center);
                Body.linearVelocity *= 0.965f;                                              // cada corpo segura um pouco o carro
            }
            if (ramCooldown.Count > 64) ramCooldown.Clear();
        }

        void Update()
        {
            foreach (Wheel w in wheels)
            {
                if (w.visual == null) continue;
                w.collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
                w.visual.SetPositionAndRotation(pos, w.left ? rot : rot * Quaternion.Euler(0f, 180f, 0f));
            }
            if (engineAudio != null)
            {
                engineAudio.pitch = 0.55f + Rpm / revLimit * 1.45f;
                engineAudio.volume = Mathf.Lerp(engineAudio.volume, (HasDriver ? 0.35f : 0.12f) + Throttle * 0.35f, 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            if (skidAudio != null)
            {
                float skid = GroundedWheels > 0 ? Mathf.Clamp01((MaxSlip - 0.3f) * 2f) : 0f;
                skidAudio.volume = Mathf.Lerp(skidAudio.volume, skid * 0.55f, 1f - Mathf.Exp(-12f * Time.deltaTime));
                skidAudio.pitch = 0.9f + skid * 0.2f;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(new Vector3(0f, 0.8f, 0f)), transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, ramHalfExtents * 2f);
        }
    }
}
