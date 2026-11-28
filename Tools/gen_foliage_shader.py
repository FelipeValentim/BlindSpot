# gen_foliage_shader.py — gera Assets/_Blindspot/Shaders/Foliage.shader ("Blindspot/Foliage") a partir do Lit.shader do
# URP instalado: mesmas passadas, propriedades e keywords, com
#   - vento e passagem (BSWind.hlsl) no VÉRTICE de ForwardLit, ShadowCaster, GBuffer, DepthOnly e DepthNormals (pesos na UV0);
#   - translucidez da folhagem contra o sol (BSTranslucency.hlsl, keyword _BS_TRANSLUCENT) no fragmento ForwardLit.
# Mesma ideia do Technical Driver (Tools/gen_vegetation_shader.py). Rodar da raiz do projeto quando o URP mudar de versão:
#   "D:/GameDev/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe" -I Tools/gen_foliage_shader.py
import glob, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
cands = glob.glob(os.path.join(ROOT, "Library/PackageCache/com.unity.render-pipelines.universal@*/Shaders/Lit.shader"))
if not cands:
    sys.exit("URP Lit.shader nao encontrado (abra o projeto no Unity uma vez)")
s = open(cands[0], encoding="utf-8").read()
head = 'Shader "Universal Render Pipeline/Lit"'
assert s.count(head) == 1
s = s.replace(head, 'Shader "Blindspot/Foliage"', 1)
s = ("// Foliage.shader — GERADO a partir do URP Lit por Tools/gen_foliage_shader.py. Nao editar a mao: regerar.\n"
     "// Igual ao Lit + vento/passagem (BSWind.hlsl, vertice de todas as passadas) + translucidez (BSTranslucency.hlsl).\n") + s
PASSES = [("LitPassVertex", "LitForwardPass.hlsl", "positionOS"),
          ("ShadowPassVertex", "ShadowCasterPass.hlsl", "positionOS"),
          ("LitGBufferPassVertex", "LitGBufferPass.hlsl", "positionOS"),
          ("DepthOnlyVertex", "DepthOnlyPass.hlsl", "position"),
          ("DepthNormalsVertex", "LitDepthNormalsPass.hlsl", "positionOS")]
for fn, inc, field in PASSES:
    a = f"#pragma vertex {fn}"
    assert s.count(a) == 1, f"passada mudou no URP: {a}"
    s = s.replace(a, f"#pragma vertex BS_{fn}")
    line = f'#include "Packages/com.unity.render-pipelines.universal/Shaders/{inc}"'
    assert s.count(line) == 1, f"include mudou no URP: {line}"
    s = s.replace(line, line + f'\n            #include "BSWind.hlsl"\n            BS_WIND_WRAP(BS_{fn}, {fn}, {field})')
fr = "#pragma fragment LitPassFragment"
assert s.count(fr) == 1, "fragmento ForwardLit mudou no URP"
s = s.replace(fr, "#pragma fragment BS_LitPassFragment\n            #pragma shader_feature_local_fragment _BS_TRANSLUCENT")
wrap = "BS_WIND_WRAP(BS_LitPassVertex, LitPassVertex, positionOS)"
assert s.count(wrap) == 1
s = s.replace(wrap, wrap + '\n            #include "BSTranslucency.hlsl"')
out = os.path.join(ROOT, "Assets/_Blindspot/Shaders/Foliage.shader")
os.makedirs(os.path.dirname(out), exist_ok=True)
open(out, "w", encoding="utf-8").write(s)
print("ok:", out)
