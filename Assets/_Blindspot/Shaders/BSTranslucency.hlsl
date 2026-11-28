// BSTranslucency.hlsl — translucidez da folhagem (agulhas, arbustos, grama, trepadeiras): luz do sol atravessando a
// folha quando a câmera olha CONTRA o sol. Envolve o fragmento ForwardLit do URP Lit (Foliage.shader, GERADO por
// Tools/gen_foliage_shader.py). Escrito à mão (adaptado do Technical Driver, TDTranslucency.hlsl).
// Global (não quebra o SRP Batcher), escrito pelo componente Atmosphere (Scripts/VFX/Atmosphere.cs):
//   _BSTranslucency  x = força, y = expoente (abertura do cone atrás da folha), z = quanto respeita a própria sombra
// Material: keyword _BS_TRANSLUCENT (folhagem; casca e pedra não).
#ifndef BS_TRANSLUCENCY_INCLUDED
#define BS_TRANSLUCENCY_INCLUDED

float4 _BSTranslucency;

void BS_LitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    LitPassFragment(input, outColor
#ifdef _WRITE_RENDERING_LAYERS
        , outRenderingLayers
#endif
    );
#if defined(_BS_TRANSLUCENT)
    if (_BSTranslucency.x > 0.0)
    {
        float3 posWS = input.positionWS;
        half3 V = GetWorldSpaceNormalizeViewDir(posWS);
        half back = pow(saturate(dot(-V, _MainLightPosition.xyz)), _BSTranslucency.y);   // sol atrás da folha
        [branch] if (back > 0.02h)                                                         // só no contraluz
        {
            Light L = GetMainLight(TransformWorldToShadowCoord(posWS), posWS, half4(1, 1, 1, 1));
            half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            half sombra = lerp(1.0h, L.shadowAttenuation, _BSTranslucency.z);             // parte passa mesmo na sombra da copa
            // cor chapada e escura do low poly (pinheiro ~0,06 linear): albedo² (Technical Driver, texturas claras) somava ~0,03,
            // invisível. Aqui: MATIZ da folha em brilho fixo (cor / maior canal), ao quadrado para saturar = luz filtrada pela folha.
            half3 hue = albedo.rgb / max(max(albedo.r, max(albedo.g, albedo.b)), 0.02h);
            half3 trans = hue * hue * 0.12h * L.color * (back * _BSTranslucency.x * sombra * L.distanceAttenuation);
            // a cor já saiu com a névoa: atenua a soma pela mesma névoa
            half fogI = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(posWS).z));
            outColor.rgb += trans * fogI;
        }
    }
#endif
}

#endif
