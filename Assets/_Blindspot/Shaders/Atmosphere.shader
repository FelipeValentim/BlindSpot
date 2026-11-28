// Atmosphere.shader — efeito de tela inteira (FullScreenPassRendererFeature "Atmosphere" no PC_Renderer, ANTES do
// pós-processamento; criado por BlindspotSceneBuilder.Atmosphere.cs). Escrito à mão (adaptado do Technical Driver).
//  1) névoa por ALTURA (integral analítica de exp(-k*(y - base)) ao longo do raio): o horizonte se funde com o céu,
//     vales e o fundo do mapa ganham profundidade; soma-se à névoa exp² global do Unity.
//  2) brilho do sol na névoa (espalhamento para a frente: mais claro olhando para o sol).
//  3) raios de sol: amostras do pixel até o sol na tela; máscara = céu visível perto do sol (troncos e copas fazem os
//     raios). Ruído de entrelaçamento no início (sem faixas).
// Globais escritos pelo componente Atmosphere (Scripts/VFX/Atmosphere.cs); tudo 0 = efeito desligado (cena sem o componente):
//   _BSHeightFog      x densidade (1/m na base), y queda com a altura (1/m), z altura base (m), w opacidade máxima
//   _BSHeightFogColor rgb cor da bruma (linear), a mistura com a cor da névoa global (RenderSettings.fogColor)
//   _BSSunFX          x brilho do sol na névoa, y expoente do brilho, z intensidade dos raios, w decaimento dos raios
// Câmeras ortográficas (ícones da barra, miniaturas) passam direto.
Shader "Blindspot/Atmosphere"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "Atmosphere"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _BSHeightFog;
            float4 _BSHeightFogColor;
            float4 _BSSunFX;

            #define BS_RAY_SAMPLES 14
            #define BS_MAX_DIST 900.0

            bool IsSky(float rawDepth)
            {
            #if UNITY_REVERSED_Z
                return rawDepth <= 1e-6;
            #else
                return rawDepth >= 1.0 - 1e-6;
            #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (unity_OrthoParams.w > 0.5) return col;                                // ícones/miniaturas
                if (_BSHeightFog.w <= 0.0 && _BSSunFX.x <= 0.0 && _BSSunFX.z <= 0.0) return col;   // cena sem atmosfera

                float raw = SampleSceneDepth(uv);
                bool sky = IsSky(raw);
            #if !UNITY_REVERSED_Z
                float zNdc = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
            #else
                float zNdc = raw;
            #endif
                float3 posWS = ComputeWorldSpacePosition(uv, zNdc, UNITY_MATRIX_I_VP);
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = posWS - ro;
                float dist = length(rd);
                rd /= max(dist, 1e-4);
                dist = sky ? BS_MAX_DIST : min(dist, BS_MAX_DIST);

                // 1) névoa por altura
                float k = max(_BSHeightFog.y, 1e-4);
                float h0 = ro.y - _BSHeightFog.z;
                float kdy = k * rd.y * dist;
                float fator = abs(kdy) > 1e-3 ? (1.0 - exp(-kdy)) / kdy : 1.0 - 0.5 * kdy;
                float integral = _BSHeightFog.x * exp(-k * h0) * dist * fator;
                float fog = saturate(1.0 - exp(-max(integral, 0.0))) * _BSHeightFog.w;

                // 2) cor da bruma + brilho do sol (espalhamento para a frente)
                float3 L = _MainLightPosition.xyz;
                float mu = saturate(dot(rd, L));
                float3 fogCol = lerp(unity_FogColor.rgb, _BSHeightFogColor.rgb, _BSHeightFogColor.a);
                float glow = _BSSunFX.x * pow(mu, _BSSunFX.y) * 0.2;
                fogCol += _MainLightColor.rgb * glow;
                col.rgb = lerp(col.rgb, fogCol, fog);
                if (!sky) col.rgb += _MainLightColor.rgb * glow * 0.12 * (1.0 - fog) * saturate(dist / 60.0);   // ar à frente do chão (0,25 lavava a tela)

                // 3) raios de sol
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float facing = saturate(dot(fwd, L));
                if (_BSSunFX.z > 0.0 && L.y > 0.02 && facing > 0.2)
                {
                    float4 sc = mul(UNITY_MATRIX_VP, float4(ro + L * 1000.0, 1.0));
                    float2 sunUV = sc.xy / sc.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    sunUV.y = 1.0 - sunUV.y;
                #endif
                    float aspect = _ScreenParams.x / _ScreenParams.y;
                    float2 delta = (sunUV - uv) / BS_RAY_SAMPLES;
                    float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                    float2 p = uv + delta * jitter;
                    float decay = 1.0, soma = 0.0;
                    [loop] for (int s = 0; s < BS_RAY_SAMPLES; s++)
                    {
                        float2 q = saturate(p);
                        float m = IsSky(SampleSceneDepth(q)) ? 1.0 : 0.0;
                        float2 dd = (q - sunUV) * float2(aspect, 1.0);
                        m *= saturate(1.0 - length(dd) * 1.4);              // só o céu perto do sol emite
                        soma += m * decay;
                        decay *= _BSSunFX.w;
                        p += delta;
                    }
                    soma /= BS_RAY_SAMPLES;
                    // no próprio céu os raios quase não somam (senão lava de branco); aparecem onde o céu passa entre
                    // troncos/copas e no ar à frente do chão
                    float ondeCai = sky ? 0.15 : 1.0;
                    col.rgb += _MainLightColor.rgb * (soma * soma * _BSSunFX.z * 0.35 * ondeCai * pow(facing, 4.0) * (1.0 - fog * 0.5));
                }
                return col;
            }
            ENDHLSL
        }
    }
}
