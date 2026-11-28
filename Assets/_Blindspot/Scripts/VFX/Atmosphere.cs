using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Blindspot
{
    /// <summary>
    /// Atmosfera do mapa (só visual). Montado pelo builder (BlindspotSceneBuilder.Atmosphere.cs) com um preset por cena:
    /// - sombra de nuvem: rola o cookie do sol (VFX/Textures/T_CloudShadow) na direção do vento;
    /// - globais lidos pelos shaders: _BSTranslucency (Shaders/BSTranslucency.hlsl, folhagem contra o sol) e
    ///   _BSHeightFog/_BSHeightFogColor/_BSSunFX (Shaders/Atmosphere.shader: névoa por altura, brilho e raios de sol).
    /// Roda no editor também (capturas e inspeção mostram o efeito). Desligado = globais zerados (o efeito de tela passa direto).
    /// Adaptado do Technical Driver (Scripts/Mundo/Atmosphere.cs).
    /// </summary>
    [ExecuteAlways]
    public class Atmosphere : MonoBehaviour
    {
        public Light sun;

        [Header("Sombra de nuvem")]
        public bool cloudShadows = true;
        [Tooltip("Cookie das nuvens (VFX/Textures/T_CloudShadow); o componente liga/desliga no sol")] public Texture cloudCookie;
        [Tooltip("Metros por repetição do cookie")] public float cloudSize = 220f;
        [Tooltip("m/s")] public float cloudSpeed = 2.2f;
        public Vector2 windDirection = new Vector2(1f, 0.35f);

        [Header("Folhagem contra o sol")]
        [Range(0f, 3f)] public float translucency = 1.1f;
        [Range(1f, 16f)] public float translucencyPower = 4f;
        [Range(0f, 1f), Tooltip("0 = passa luz mesmo na sombra da copa; 1 = respeita a sombra")] public float translucencyShadow = 0.6f;

        [Header("Névoa por altura")]
        public float heightFogDensity = 0.004f;
        public float heightFogFalloff = 0.06f;
        [Tooltip("Altura (m, mundo) onde a densidade é a nominal")] public float heightFogBase = 0f;
        [Range(0f, 1f)] public float heightFogMax = 0.5f;
        public Color heightFogColor = new Color(0.66f, 0.58f, 0.48f);
        [Range(0f, 1f)] public float heightFogColorMix = 0.5f;

        [Header("Sol")]
        [Range(0f, 4f)] public float sunScatter = 1.2f;
        [Range(1f, 32f)] public float sunScatterPower = 8f;
        [Range(0f, 2f)] public float godRays = 0.6f;
        [Range(0.8f, 1f)] public float godRayDecay = 0.95f;

        static readonly int TransId = Shader.PropertyToID("_BSTranslucency");
        static readonly int FogId = Shader.PropertyToID("_BSHeightFog");
        static readonly int FogColId = Shader.PropertyToID("_BSHeightFogColor");
        static readonly int SunId = Shader.PropertyToID("_BSSunFX");

        UniversalAdditionalLightData sunData;
        Vector2 offset;

        void OnEnable() => Apply(0f);
        void OnValidate() => Apply(0f);
        void Update() => Apply(Application.isPlaying ? Time.deltaTime : 0f);

        void OnDisable() => Clear();

        /// <summary>Zera os globais: sem o componente (menu, arena) a folhagem e o efeito de tela ficam neutros.</summary>
        public static void Clear()
        {
            Shader.SetGlobalVector(TransId, Vector4.zero);
            Shader.SetGlobalVector(FogId, Vector4.zero);
            Shader.SetGlobalVector(SunId, Vector4.zero);
        }

        void Apply(float dt)
        {
            Shader.SetGlobalVector(TransId, new Vector4(translucency, translucencyPower, translucencyShadow, 0f));
            Shader.SetGlobalVector(FogId, new Vector4(heightFogDensity, heightFogFalloff, heightFogBase, heightFogMax));
            var fc = heightFogColor.linear;
            Shader.SetGlobalVector(FogColId, new Vector4(fc.r, fc.g, fc.b, heightFogColorMix));
            Shader.SetGlobalVector(SunId, new Vector4(sunScatter, sunScatterPower, godRays, godRayDecay));

            if (sun == null) return;
            if (sunData == null) sunData = sun.GetComponent<UniversalAdditionalLightData>();
            if (sunData == null) return;
            Texture want = cloudShadows ? cloudCookie : null;
            if (sun.cookie != want) sun.cookie = want;
            if (want == null) return;
            Vector2 dir = windDirection.sqrMagnitude > 1e-6f ? windDirection.normalized : Vector2.right;
            offset += dir * (cloudSpeed * dt);
            offset.x = Mathf.Repeat(offset.x, cloudSize);
            offset.y = Mathf.Repeat(offset.y, cloudSize);
            sunData.lightCookieSize = new Vector2(cloudSize, cloudSize);
            sunData.lightCookieOffset = offset;
        }
    }
}
