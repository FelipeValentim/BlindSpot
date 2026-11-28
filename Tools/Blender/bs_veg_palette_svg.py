"""Folha da paleta do cenário v2 (vegetação/pedras) -> Captures/Vegetation/paleta_cenario_v2.svg. Rodar com qualquer Python."""
import os
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Captures", "Vegetation", "paleta_cenario_v2.svg")
# (nome, rgb sRGB 0-1, uso, nova?)
PAL = [
    ("BS_Pine", (0.17, 0.27, 0.17), "agulhas: camada escura (sombra)", False),
    ("BS_Pine2", (0.23, 0.34, 0.20), "agulhas: camada média", False),
    ("BS_PineTip", (0.33, 0.44, 0.22), "pontas/brotos claros (luz)", True),
    ("BS_Bark", (0.30, 0.22, 0.16), "tronco", False),
    ("BS_DeadWood", (0.40, 0.36, 0.31), "árvore morta, tronco caído", False),
    ("BS_Bush", (0.28, 0.36, 0.20), "arbusto (folhas)", False),
    ("BS_Fern", (0.30, 0.42, 0.18), "samambaia", True),
    ("BS_GrassA", (0.42, 0.48, 0.24), "grama verde", False),
    ("BS_GrassB", (0.56, 0.55, 0.30), "grama seca", False),
    ("BS_Flower", (0.86, 0.74, 0.30), "flor/acento (pouco)", True),
    ("BS_Moss", (0.30, 0.38, 0.20), "musgo em pedra e tronco", False),
    ("BS_Rock", (0.46, 0.46, 0.44), "pedra (face de luz)", False),
    ("BS_RockDark", (0.33, 0.33, 0.32), "pedra (face de sombra/fenda)", False),
    ("BS_Snow", (0.86, 0.89, 0.93), "neve (variante _Snow)", False),
]
def hexc(c): return "#%02x%02x%02x" % tuple(round(v * 255) for v in c)
cols, W, H = 5, 1040, 520
g = []
for i, (n, c, uso, new) in enumerate(PAL):
    x, y = 30 + (i % cols) * 200, 90 + (i // cols) * 140
    g.append(f'<rect x="{x}" y="{y}" width="120" height="70" rx="6" fill="{hexc(c)}" stroke="#3a3f45"/>')
    g.append(f'<text x="{x}" y="{y + 88}" fill="#e8e8e8" font-size="13">{"★ " if new else ""}{n}</text>')
    g.append(f'<text x="{x}" y="{y + 104}" fill="#9aa3ab" font-size="11">{uso}</text>')
    g.append(f'<text x="{x}" y="{y + 119}" fill="#6f7880" font-size="11">{hexc(c)}</text>')
svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" font-family="Segoe UI, Arial, sans-serif">'
       f'<rect width="{W}" height="{H}" fill="#1b1e22"/>'
       f'<text x="30" y="40" fill="#f2f2f2" font-size="22" font-weight="700">Paleta do cenário v2 (vegetação e pedras) — BlindSpot</text>'
       f'<text x="30" y="64" fill="#9aa3ab" font-size="13">Material por cor (paleta BS_*) · ★ = nova (entra no Palette do builder) · 3 tons de agulha = volume por camada sem textura</text>'
       + "".join(g) + '</svg>')
os.makedirs(os.path.dirname(OUT), exist_ok=True)
open(OUT, "w", encoding="utf-8").write(svg)
print(os.path.abspath(OUT))
