using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Painel vivo para a primeira pessoa: gira o volante com o esterço e move os ponteiros do velocímetro e do
    /// conta-giros. As peças vêm do FBX (SteeringWheel, Needle_Speed, Needle_Rpm, pivô no centro de giro); o eixo de cada
    /// uma é o vetor peça → empty "&lt;nome&gt;_Axis" (apontando para o motorista), gravado pelo builder no espaço do pai.
    /// Ângulo positivo = horário visto pelo motorista. Os ponteiros repousam no zero (embaixo à esquerda) e varrem 270°.
    /// </summary>
    public class VehicleCockpit : MonoBehaviour
    {
        [SerializeField] VehicleController car;
        [SerializeField] Transform steeringWheel;
        [SerializeField] Vector3 steerAxis = Vector3.forward;
        [SerializeField] Transform needleSpeed;
        [SerializeField] Vector3 speedAxis = Vector3.forward;
        [SerializeField] Transform needleRpm;
        [SerializeField] Vector3 rpmAxis = Vector3.forward;
        [Tooltip("Giro do volante (graus) com o esterço no máximo.")]
        [SerializeField] float wheelLock = 240f;
        [Tooltip("Raio do aro do volante (m) — onde o DriverRig põe as mãos.")]
        [SerializeField] float wheelRadius = 0.165f;

        public Transform SteeringWheel => steeringWheel;
        public float WheelRadius => wheelRadius;
        /// <summary>Eixo do volante no mundo (aponta para o motorista).</summary>
        public Vector3 SteerAxisWorld => steeringWheel != null && steeringWheel.parent != null ? steeringWheel.parent.TransformDirection(steerAxis).normalized : -transform.forward;
        [Tooltip("Velocidade (km/h) no fim da escala do velocímetro.")]
        [SerializeField] float speedMax = 240f;
        [SerializeField] float rpmMax = 8000f;
        [SerializeField] float needleSweep = 270f;

        [Header("Primeira pessoa: retrovisor e luz de cabine")]
        [Tooltip("Centro do espelho do retrovisor interno; RearMirror_N = centro + normal (aponta para o motorista).")]
        [SerializeField] Transform rearMirror;
        [SerializeField] Transform rearMirrorNormal;
        [SerializeField] Vector2 mirrorSize = new Vector2(0.222f, 0.054f);
        [Tooltip("Material Unlit (a textura da câmera de ré é aplicada numa cópia, espelhada na horizontal).")]
        [SerializeField] Material mirrorMaterial;
        [SerializeField] float mirrorFov = 20f;
        [SerializeField] Vector2Int mirrorResolution = new Vector2Int(512, 128);
        [Tooltip("Luz suave na cabine só na câmera interna (sem ela o painel some na sombra do teto).")]
        [SerializeField] float cabinLightIntensity = 0.55f;   // braços nus (Sargento Lobo) estouravam com 0,75
        [SerializeField] float cabinLightRange = 2.2f;
        [SerializeField] Color cabinLightColor = new Color(1f, 0.92f, 0.8f);

        Quaternion steerRest, speedRest, rpmRest;
        float steerVis, speedVis, rpmVis;
        Camera mirrorCam;
        RenderTexture mirrorRt;
        GameObject mirrorQuad;
        Light cabinLight;

        /// <summary>Liga/desliga o que só faz sentido com a câmera dentro do carro (retrovisor ao vivo, luz de cabine).</summary>
        public void SetInteriorView(bool on)
        {
            if (on && mirrorCam == null && cabinLight == null) BuildInteriorView();
            if (mirrorCam != null) mirrorCam.enabled = on;
            if (mirrorQuad != null) mirrorQuad.SetActive(on);
            if (cabinLight != null) cabinLight.enabled = on;
        }

        void BuildInteriorView()
        {
            Transform eye = car != null ? car.DriverEye : null;
            if (eye != null)
            {
                var lg = new GameObject("CabinLight");
                lg.transform.SetParent(transform, false);
                // luz à frente e um pouco acima do olho: ilumina painel e volante sem ficar no caminho dos antebraços
                // (a 30 cm do olho e 12 cm abaixo, os braços passavam a poucos cm dela e a pele estourava; colada no
                // forro, o teto virava um borrão claro no topo da tela)
                lg.transform.position = eye.position + transform.forward * 0.36f + transform.up * 0.05f;
                cabinLight = lg.AddComponent<Light>();
                cabinLight.type = LightType.Point; cabinLight.range = cabinLightRange; cabinLight.intensity = cabinLightIntensity;
                cabinLight.color = cabinLightColor; cabinLight.shadows = LightShadows.None;
                cabinLight.renderMode = LightRenderMode.ForcePixel;
            }
            if (rearMirror == null || rearMirrorNormal == null || mirrorMaterial == null) return;
            Vector3 n = (rearMirrorNormal.position - rearMirror.position).normalized;
            mirrorRt = new RenderTexture(mirrorResolution.x, mirrorResolution.y, 16) { name = "RearMirrorRT" };
            var camGo = new GameObject("RearMirrorCam");
            camGo.transform.SetParent(transform, false);
            camGo.transform.SetPositionAndRotation(rearMirror.position, Quaternion.LookRotation(-transform.forward, transform.up));
            mirrorCam = camGo.AddComponent<Camera>();
            mirrorCam.targetTexture = mirrorRt; mirrorCam.fieldOfView = mirrorFov;
            mirrorCam.nearClipPlane = 0.12f; mirrorCam.farClipPlane = 160f; mirrorCam.depth = -5f;
            mirrorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mirrorQuad.name = "RearMirrorView";
            Destroy(mirrorQuad.GetComponent<Collider>());
            mirrorQuad.layer = gameObject.layer;
            mirrorQuad.transform.SetParent(transform, false);
            mirrorQuad.transform.SetPositionAndRotation(rearMirror.position + n * 0.002f, Quaternion.LookRotation(-n, transform.up));
            mirrorQuad.transform.localScale = new Vector3(mirrorSize.x, mirrorSize.y, 1f);
            var mat = new Material(mirrorMaterial) { mainTexture = mirrorRt, mainTextureScale = new Vector2(-1f, 1f), mainTextureOffset = new Vector2(1f, 0f) };
            var mr = mirrorQuad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        void OnDestroy()
        {
            if (mirrorRt != null) mirrorRt.Release();
        }

        void Awake()
        {
            if (car == null) car = GetComponent<VehicleController>();
            if (steeringWheel != null) steerRest = steeringWheel.localRotation;
            if (needleSpeed != null) speedRest = needleSpeed.localRotation;
            if (needleRpm != null) rpmRest = needleRpm.localRotation;
        }

        void LateUpdate()
        {
            if (car == null) return;
            float dt = Time.deltaTime;
            steerVis = Mathf.Lerp(steerVis, car.Steer, 1f - Mathf.Exp(-18f * dt));
            speedVis = Mathf.Lerp(speedVis, Mathf.Abs(car.ForwardSpeed) * 3.6f, 1f - Mathf.Exp(-8f * dt));
            rpmVis = Mathf.Lerp(rpmVis, car.HasDriver ? car.Rpm : 0f, 1f - Mathf.Exp(-12f * dt));
            if (steeringWheel != null) steeringWheel.localRotation = Quaternion.AngleAxis(steerVis * wheelLock, steerAxis) * steerRest;
            if (needleSpeed != null)
                needleSpeed.localRotation = Quaternion.AngleAxis(needleSweep * Mathf.Clamp01(speedVis / speedMax), speedAxis) * speedRest;
            if (needleRpm != null)
                needleRpm.localRotation = Quaternion.AngleAxis(needleSweep * Mathf.Clamp01(rpmVis / rpmMax), rpmAxis) * rpmRest;
        }
    }
}
