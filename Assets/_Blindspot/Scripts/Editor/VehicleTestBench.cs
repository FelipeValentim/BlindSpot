using System.Text;
using UnityEditor;
using UnityEngine;

namespace Blindspot.EditorTools
{
    /// <summary>
    /// Banco de provas do carro sem ninguém dirigindo: no Play (pausado), põe o primeiro VehicleController numa pista plana
    /// fora do mapa e roda testes com EditorApplication.Step, medindo como um teste de revista:
    /// Setup() · Accel() (0-100, máxima) · Brake() (100-0) · Corner() (curva a 60 km/h) · Handbrake() · Park().
    /// </summary>
    public static class VehicleTestBench
    {
        static VehicleController car;
        static GameObject pad;
        const float PadY = 400f;

        /// <summary>Setup("F599") escolhe o carro pelo nome (Car_GT / Car_F599 / Car_Panamera); vazio = o primeiro.</summary>
        public static string Setup(string name = "")
        {
            if (!EditorApplication.isPlaying) return "Entre no Play primeiro.";
            car = null;
            foreach (var v in Object.FindObjectsByType<VehicleController>())
                if (string.IsNullOrEmpty(name) || v.name.Contains(name)) { car = v; break; }
            if (car == null) return "Sem carro na cena.";
            if (pad == null)
            {
                pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "__TestPad"; pad.layer = 8;
                pad.transform.position = new Vector3(0f, PadY, 0f);
                pad.transform.localScale = new Vector3(600f, 1f, 2400f);
            }
            Place(new Vector3(0f, PadY + 1.2f, -1100f), 0f);
            Step(120, () => { });
            return $"carro na pista: rodas no chão {car.GroundedWheels}/4  y={car.transform.position.y - PadY - 0.5f:0.00} m  vel={car.SpeedKmh:0.0} km/h";
        }

        static void Place(Vector3 pos, float yaw)
        {
            car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            car.Body.position = pos; car.Body.rotation = Quaternion.Euler(0f, yaw, 0f);
            Physics.SyncTransforms();
            car.SetDriver(true);
            car.Throttle = car.Brake = car.Steer = 0f; car.Handbrake = false;
        }

        static float Step(int frames, System.Action each)
        {
            EditorApplication.isPaused = true;
            Time.timeScale = 1f;
            float t0 = Time.time;
            for (int i = 0; i < frames; i++) { each(); EditorApplication.Step(); }
            return Time.time - t0;
        }

        public static string Accel()
        {
            Place(new Vector3(0f, PadY + 1.2f, -1150f), 0f);
            Step(60, () => { });
            float start = Time.time, t60 = -1f, t100 = -1f, top = 0f;
            var gears = new StringBuilder();
            int lastGear = car.Gear;
            Step(1300, () =>
            {
                car.Throttle = 1f;
                float kmh = car.ForwardSpeed * 3.6f;
                if (t60 < 0f && kmh >= 60f) t60 = Time.time - start;
                if (t100 < 0f && kmh >= 100f) t100 = Time.time - start;
                top = Mathf.Max(top, kmh);
                if (car.Gear != lastGear) { gears.Append($" {lastGear}->{car.Gear}@{kmh:0}"); lastGear = car.Gear; }
            });
            float upright = Vector3.Dot(car.transform.up, Vector3.up);
            return $"0-60: {t60:0.00}s  0-100: {t100:0.00}s  máx em {Time.time - start:0}s: {top:0} km/h  marcha {car.Gear}  rpm {car.Rpm:0}  trocas:{gears}  em pé {upright:0.00}  deriva lateral {car.transform.position.x:0.00} m";
        }

        public static string Brake()
        {
            Place(new Vector3(0f, PadY + 1.2f, -1150f), 0f);
            Step(30, () => { });
            car.Body.linearVelocity = car.transform.forward * (100f / 3.6f);
            Vector3 p0 = car.transform.position;
            float start = Time.time;
            float stopT = -1f; Vector3 stopP = p0;
            Step(260, () =>
            {
                car.Throttle = 0f; car.Brake = stopT < 0f ? 1f : 0f;          // parou: solta o freio (não engata ré)
                if (stopT < 0f && car.ForwardSpeed < 0.3f) { stopT = Time.time - start; stopP = car.transform.position; }
            });
            float dist = Vector3.Distance(new Vector3(p0.x, 0f, p0.z), new Vector3(stopP.x, 0f, stopP.z));
            return $"100-0: {dist:0.0} m em {stopT:0.00}s  (real ~35-38 m)  desvio lateral {car.transform.position.x - p0.x:0.00} m  yaw {car.transform.eulerAngles.y:0.0}°  marcha {car.Gear}";
        }

        public static string Corner(float kmh, float steer)
        {
            Place(new Vector3(0f, PadY + 1.2f, -900f), 0f);
            Step(30, () => { });
            car.Body.linearVelocity = car.transform.forward * (kmh / 3.6f);
            float minUp = 1f, maxLat = 0f, maxSlip = 0f, yawRate = 0f;
            float t = Step(180, () =>
            {
                car.Steer = steer;
                // segura a velocidade (piloto ajusta o acelerador)
                car.Throttle = car.ForwardSpeed * 3.6f < kmh ? 0.6f : 0f;
                minUp = Mathf.Min(minUp, Vector3.Dot(car.transform.up, Vector3.up));
                Vector3 vel = car.Body.linearVelocity;
                maxLat = Mathf.Max(maxLat, Mathf.Abs(car.Body.angularVelocity.y) * vel.magnitude / 9.81f);
                maxSlip = Mathf.Max(maxSlip, car.MaxSlip);
                yawRate = car.Body.angularVelocity.y * Mathf.Rad2Deg;
            });
            Vector3 l = car.transform.InverseTransformDirection(car.Body.linearVelocity);
            float drift = Mathf.Atan2(l.x, Mathf.Max(0.1f, Mathf.Abs(l.z))) * Mathf.Rad2Deg;
            return $"curva {kmh:0} km/h volante {steer:0.0}: aceleração lateral máx {maxLat:0.00} g  giro {yawRate:0} °/s  ângulo de deriva {drift:0}°  inclinação mín {Mathf.Acos(Mathf.Clamp01(minUp)) * Mathf.Rad2Deg:0}°  slip máx {maxSlip:0.00}  vel final {car.SpeedKmh:0} km/h";
        }

        public static string Handbrake()
        {
            Place(new Vector3(0f, PadY + 1.2f, -700f), 0f);
            Step(30, () => { });
            car.Body.linearVelocity = car.transform.forward * (55f / 3.6f);
            float yaw0 = car.transform.eulerAngles.y, minUp = 1f;
            Step(90, () =>
            {
                car.Steer = 1f; car.Handbrake = true; car.Throttle = 0f;
                minUp = Mathf.Min(minUp, Vector3.Dot(car.transform.up, Vector3.up));
            });
            float turned = Mathf.DeltaAngle(yaw0, car.transform.eulerAngles.y);
            car.Handbrake = false;
            return $"freio de mão a 55 km/h com volante cheio: girou {turned:0}° em 1,8 s  vel {car.SpeedKmh:0} km/h  inclinação máx {Mathf.Acos(Mathf.Clamp01(minUp)) * Mathf.Rad2Deg:0}°";
        }

        public static string Park()
        {
            Place(new Vector3(0f, PadY + 1.2f, -500f), 0f);
            car.SetDriver(false);
            Vector3 p0 = Vector3.zero; float maxV = 0f;
            Step(150, () => { });
            p0 = car.transform.position;
            Step(250, () => { maxV = Mathf.Max(maxV, car.Body.linearVelocity.magnitude); });
            return $"estacionado: deslocou {(car.transform.position - p0).magnitude * 100f:0.0} cm em 5 s  vel máx {maxV:0.000} m/s  rodas no chão {car.GroundedWheels}";
        }
    }
}
