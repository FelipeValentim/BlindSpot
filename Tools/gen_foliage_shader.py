# gen_foliage_shader.py — gera Assets/_Blindspot/Shaders/Foliage.shader ("Blindspot/Foliage") a partir do Lit.shader do
# URP instalado: mesmas passadas, propriedades e keywords; so o fragmento ForwardLit e envolvido pela translucidez da
# folhagem (BSTranslucency.hlsl, keyword _BS_TRANSLUCENT). Mesma ideia do Technical Driver (Tools/gen_vegetation_shader.py).
# Rodar da raiz do projeto quando o URP mudar de versao (qualquer Python, ex. o do Blender com -I):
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
     "// Igual ao Lit, com a translucidez da folhagem contra o sol (BSTranslucency.hlsl) no fragmento ForwardLit.\n") + s
fr = "#pragma fragment LitPassFragment"
assert s.count(fr) == 1, "fragmento ForwardLit mudou no URP"
s = s.replace(fr, "#pragma fragment BS_LitPassFragment\n            #pragma shader_feature_local_fragment _BS_TRANSLUCENT")
inc = '#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"'
assert s.count(inc) == 1, "include do ForwardLit mudou no URP"
s = s.replace(inc, inc + '\n            #include "BSTranslucency.hlsl"')
out = os.path.join(ROOT, "Assets/_Blindspot/Shaders/Foliage.shader")
os.makedirs(os.path.dirname(out), exist_ok=True)
open(out, "w", encoding="utf-8").write(s)
print("ok:", out)
