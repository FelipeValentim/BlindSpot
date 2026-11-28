"""
Esboco de conceito (vista lateral em escala + paleta) da metralhadora "Martelo", gerado das COTAS.
Rodar com qualquer Python (sem bpy):  python -I bs_lmg_sketch.py  -> Captures/LMG/E0_conceito.svg
"""
import math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bs_lmg_cotas import LMG, EMPTIES, PALETA, BORE_Z

HEX = {"BS_GunDark": "#17171a", "BS_GunMetal": "#2e2e33", "BS_Wood": "#8c5a2b", "BS_Camo1": "#545c38",
       "BS_Brass": "#c9a326"}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Captures", "LMG", "E0_conceito.svg")
S, OX, OZ = 820.0, 700.0, 330.0          # 1 m = 820 px; origem da arma em (OX, OZ)

def P(y, z): return f"{OX + y * S:.1f},{OZ - z * S:.1f}"
def poly(pts, fill, stroke="#61666e"):
    return f'<polygon points="{" ".join(P(*p) for p in pts)}" fill="{fill}" stroke="{stroke}" stroke-width="1.5"/>'
def rect(y0, y1, z0, z1, fill, stroke="#61666e"):
    return poly([(y0, z0), (y1, z0), (y1, z1), (y0, z1)], fill, stroke)

def main():
    L = LMG; g = []
    # ordem de desenho: tras -> frente
    g.append(poly(L["stock"]["pts"], HEX["BS_Wood"])); g.append(poly(L["butt"]["pts"], HEX["BS_GunDark"]))
    b = L["bipod"]; g.append(rect(b["y"][0], b["y"][1], b["z"] - 0.006, b["z"] + 0.006, HEX["BS_GunMetal"]))
    sh = L["shroud"]; r = sh["r"]
    g.append(rect(sh["y"][1], sh["y"][0], BORE_Z - r, BORE_Z + r, HEX["BS_GunMetal"]))
    g.append(rect(sh["y"][1], sh["y"][0], BORE_Z + r * 0.5, BORE_Z + r, "#3a3a40"))   # faceta de cima (sextavado)
    s = L["slots"]
    for i in range(s["n"]):
        y = s["y0"] - i * s["step"]
        g.append(rect(y - s["len"], y, BORE_Z - s["h"] / 2 + 0.004, BORE_Z + s["h"] / 2 + 0.004, "#08080a", "#08080a"))
    g.append(poly(L["handguard"]["pts"], HEX["BS_Wood"]))
    br = L["barrel"]; g.append(rect(br["y"][1], br["y"][0], BORE_Z - br["r"], BORE_Z + br["r"], HEX["BS_GunDark"]))
    h = L["hider"]; g.append(rect(h["y"][1], h["y"][0], BORE_Z - h["r"], BORE_Z + h["r"], HEX["BS_GunMetal"]))
    for k in range(3): g.append(rect(h["y"][1] + 0.008 + k * 0.018, h["y"][1] + 0.016 + k * 0.018, BORE_Z - 0.004, BORE_Z + 0.004, "#08080a", "#08080a"))
    fs = L["front_sight"]; g.append(poly([(fs["y"] - 0.012, BORE_Z + 0.01), (fs["y"] + 0.012, BORE_Z + 0.01), (fs["y"] + 0.004, fs["top"]), (fs["y"] - 0.004, fs["top"])], HEX["BS_GunDark"]))
    ha = L["handle"]; y0, y1 = ha["y"]; t = ha["top"]
    g.append(poly([(y0, BORE_Z + r), (y0 + 0.012, BORE_Z + r), (y0 - 0.008, t - 0.012), (y1 + 0.008, t - 0.012), (y1 - 0.012, BORE_Z + r), (y1, BORE_Z + r), (y1 + 0.01, t), (y0 - 0.01, t)], HEX["BS_GunDark"]))
    g.append(rect(y1 + 0.02, y0 - 0.02, t - 0.012, t + 0.008, HEX["BS_Wood"]))
    g.append(poly(L["receiver"]["pts"], HEX["BS_GunDark"]))
    g.append(poly(L["cover"]["pts"], HEX["BS_GunMetal"])); g.append(poly(L["rear_sight"]["pts"], HEX["BS_GunDark"]))
    g.append(poly(L["grip"]["pts"], HEX["BS_GunDark"])); g.append(poly(L["guard"]["pts"], HEX["BS_GunDark"]))
    bx = L["box"]; g.append(rect(bx["y"][0], bx["y"][1], bx["z"][0], bx["z"][1], HEX["BS_Camo1"]))
    for k in range(3): g.append(rect(bx["y"][0] + 0.01, bx["y"][1] - 0.01, bx["z"][0] + 0.03 + k * 0.035, bx["z"][0] + 0.036 + k * 0.035, "#383d26", "#383d26"))
    for k in range(L["belt"]["n"]):          # fita subindo da caixa para a janela (vista do lado esquerdo)
        u = k / (L["belt"]["n"] - 1); y = -0.095 + 0.045 * u; z = 0.0 + 0.1 * u
        g.append(rect(y - 0.006, y + 0.006, z, z + 0.012, HEX["BS_Brass"], "#6b5510"))
    c = L["charger"]["pos"]; g.append(rect(c[1] - 0.02, c[1] + 0.02, c[2] - 0.008, c[2] + 0.008, "#c9a326" if False else HEX["BS_GunMetal"], "#9aa3ab"))
    # empties
    for n, (x, y, z) in EMPTIES.items():
        g.append(f'<circle cx="{OX + y * S:.1f}" cy="{OZ - z * S:.1f}" r="5" fill="none" stroke="#e05050" stroke-width="2"/>')
        g.append(f'<text x="{OX + y * S + 7:.1f}" y="{OZ - z * S - 6:.1f}" fill="#e07070" font-size="12">{n}</text>')
    # regua 10 cm
    ruler = [f'<line x1="{OX + (-0.7 + i * 0.1) * S:.1f}" y1="470" x2="{OX + (-0.7 + i * 0.1) * S:.1f}" y2="478" stroke="#9aa3ab"/>' for i in range(13)]
    ruler.append(f'<line x1="{OX - 0.7 * S:.1f}" y1="474" x2="{OX + 0.5 * S:.1f}" y2="474" stroke="#9aa3ab"/>')
    ruler.append(f'<text x="{OX - 0.7 * S:.1f}" y="496" fill="#9aa3ab" font-size="12">régua: 10 cm por marca · comprimento total 1,195 m</text>')
    # paleta
    pal = []
    for i, (m, uso) in enumerate(PALETA):
        x = 40 + i * 250
        pal.append(f'<rect x="{x}" y="540" width="70" height="46" rx="5" fill="{HEX[m]}" stroke="#3a3f45"/>')
        pal.append(f'<text x="{x + 80}" y="558" fill="#e8e8e8" font-size="14">{m}</text>')
        pal.append(f'<text x="{x + 80}" y="576" fill="#9aa3ab" font-size="11">{uso[:34]}</text>')
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="1300" height="620" viewBox="0 0 1300 620" font-family="Segoe UI, Arial, sans-serif">'
           f'<rect width="1300" height="620" fill="#1b1e22"/>'
           f'<text x="30" y="40" fill="#f2f2f2" font-size="22" font-weight="700">Conceito — metralhadora leve "Martelo" (desenho próprio) · vista do lado ESQUERDO</text>'
           f'<text x="30" y="64" fill="#9aa3ab" font-size="13">Camisa sextavada com janelas · tampa em cunha que abre para cima · caixa de 100 tiros oliva embaixo · alça de transporte · coronha de madeira reta</text>'
           + "".join(g) + "".join(ruler) + "".join(pal) +
           f'<text x="30" y="612" fill="#6f7880" font-size="11">Gerado por Tools/Blender/bs_lmg_sketch.py a partir de bs_lmg_cotas.py. Círculos vermelhos = empties exportados.</text></svg>')
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    open(OUT, "w", encoding="utf-8").write(svg)
    print(os.path.abspath(OUT))

if __name__ == "__main__":
    main()
