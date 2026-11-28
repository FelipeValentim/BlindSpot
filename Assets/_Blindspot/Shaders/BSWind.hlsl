// BSWind.hlsl — vento e passagem na vegetação (cenário v2). Deslocamento igual em TODAS as passadas (cor, sombra,
// profundidade, normais) para a sombra acompanhar a planta. Escrito à mão (ideia do Technical Driver, TDWind.hlsl).
// Pesos gravados na UV0 pelo bs_vegetation.py (os materiais da paleta não usam textura, a UV0 está livre):
//   árvore:  uv.x = dobra pela altura (0 na base .. 1 no topo), uv.y = tremor de galho (longe do eixo, 0..1)
//   planta:  uv.x = dobra pela altura, uv.y = 2 + dobra     (y >= 1,5 marca "planta": grama, samambaia, arbusto)
//   rígido:  uv = 0 (pedra, tronco caído, toco, modelos antigos sem UV) -> não mexe.
// O mesmo material serve árvore e arbusto (BS_Pine), por isso o perfil vem da malha e não de keyword.
// Globais (sem quebrar o SRP Batcher), escritos pelo componente FoliageWind (Scripts/VFX/FoliageWind.cs):
//   _BSWind        xy = direção no plano XZ do mundo, z = força, w = velocidade
//   _BSWindGust    x = rajada atual 0..1
//   _BSInteractors[8] xyz = posição no mundo (pés), w = raio (m); 0 = vazio. Player, zumbis e carros afastam as plantas.
#ifndef BS_WIND_INCLUDED
#define BS_WIND_INCLUDED

float4 _BSWind;
float4 _BSWindGust;
float4 _BSInteractors[8];

float3 BSWind(float3 p, float2 w)
{
    if (w.x <= 0.0 && w.y <= 0.0) return p;                                   // rígido
    // fase pela posição NO MUNDO do vértice (baixa frequência): o cenário é estático e o Unity junta as malhas
    // (static batching) — aí o pivô vira a origem e todas as árvores balançariam juntas. Assim a onda percorre a floresta.
    float3 pivot = mul(UNITY_MATRIX_M, float4(p, 1.0)).xyz;
    float phase = dot(pivot.xz, float2(0.071, 0.113));
    float t = _Time.y * max(_BSWind.w, 0.01);
    float strength = _BSWind.z * (0.7 + 0.6 * _BSWindGust.x);
    float3 dirOS = mul((float3x3)UNITY_MATRIX_I_M, float3(_BSWind.x, 0.0, _BSWind.y));
    dirOS.y = 0.0;
    dirOS /= max(length(dirOS), 1e-4);
    bool plant = w.y >= 1.5;
    float bend = saturate(w.x);
    float3 off = 0;
    if (plant)
    {
        // grama/samambaia/arbusto: base presa, ponta varre; onda percorre o campo
        float wave = sin(t * 2.4 + phase * 5.0 + dot(pivot.xz, float2(0.35, 0.21)));
        float gust = 0.6 + 0.4 * sin(t * 0.9 + phase * 2.0);
        off.xz += dirOS.xz * bend * strength * (0.07 + 0.05 * wave) * gust;
        off.y -= bend * strength * 0.02;
    }
    else
    {
        // árvore: o tronco inclina com a altura (inclinação média + balanço lento) e os galhos tremulam
        float sway = 0.55 + 0.30 * sin(t * 0.8 + phase) + 0.15 * sin(t * 1.9 + phase * 1.7);
        off += dirOS * (bend * strength * 0.32 * sway);
        float r = saturate(w.y);
        float f = sin(t * 3.3 + phase * 6.0 + dot(p, float3(1.7, 0.9, 1.3)));
        off.y += f * r * strength * 0.05;
        off.xz += dirOS.xz * (f * r * strength * 0.035);
    }
    p += off;
    if (plant)
    {
        // passagem: afasta e amassa a planta em volta de cada "interator" (até 8), no espaço do mundo
        float3 pw = mul(UNITY_MATRIX_M, float4(p, 1.0)).xyz;
        float3 push = 0;
        [unroll] for (int i = 0; i < 8; i++)
        {
            float4 it = _BSInteractors[i];
            if (it.w <= 0.0) continue;
            float2 d = pw.xz - it.xz;
            float dist = length(d);
            float k = saturate(1.0 - dist / it.w);
            k *= k * step(abs(pw.y - it.y), 2.2);
            push.xz += (d / max(dist, 1e-3)) * k * 0.32;
            push.y -= k * 0.14;
        }
        p += mul((float3x3)UNITY_MATRIX_I_M, push) * bend;
    }
    return p;
}

// Envolve a função de vértice original da passada: aplica vento/passagem e chama a original.
#define BS_WIND_WRAP(NAME, ORIG, FIELD) \
    Varyings NAME(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); input.FIELD.xyz = BSWind(input.FIELD.xyz, input.texcoord); return ORIG(input); }

#endif
