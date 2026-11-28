"""
Blindspot - Veiculos dirigiveis. Low poly FACETADO esculpido (padrao de qualidade: referencias em Tools/Reference e a
imagem do esportivo laranja facetado — casca unica da carroceria com vincos, para-lamas saltados, cabine integrada,
farois/grade embutidos). Nada de "caixa sobre caixa".
Uso (Blender > Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_vehicles.py", encoding="utf-8").read()); generate_vehicles()
Exporta para Assets/_Blindspot/Models/Vehicles:
  BS_CarGT     - GT cupe esportivo laranja (proprio; 4,70 x 1,90 x 1,37 m, entre-eixos 2,78 m, rodas 20"), com interior
                 completo. Empties: Wheel_FL/FR/RL/RR (centro de cada roda), Seat, DriverEye, Exit_L/Exit_R, Exhaust_L/R,
                 HeadlightL/R, RearMirror(_N) e os *_Axis das pecas moveis (SteeringWheel, Needle_Speed, Needle_Rpm).
  BS_CarWheel  - roda 20" (pneu de perfil baixo + aro de 6 raios duplos concavos, borda usinada, disco de freio),
                 pivo no centro, eixo = X (lado de fora = +X).
Tecnica da carroceria: secoes transversais (s = coordenada para a frente) com 13 pontos por meia-secao, unidas em quads
(sombreamento flat = facetas). Tabelas W/TOP/ZB/GW definem a silhueta; os arcos das rodas saem do fundo das secoes, os
para-lamas saltados de um alargamento perto dos eixos (traseiro mais musculoso) e a crista dos para-lamas dianteiros de um
ressalto nos pontos do capo. Material por face (pintura, saia, vidros). Detalhes que seguem a superficie (farois, frisos,
saidas de ar) sao "remendos" copiados da casca e deslocados pela normal. Coluna A = tira diagonal separada sobre o vidro.
Convencao: frente = -Y (vira +Z na Unity), +Z para cima, +X = esquerda.
Material novo => adicionar a cor tambem no Palette do BlindspotSceneBuilder.
"""
import math
from mathutils import Vector, Matrix
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))

PALETTE.update({
    "BS_CarYellow": (0.98, 0.70, 0.05), "BS_CarStripe": (0.05, 0.05, 0.055), "BS_CarTrim": (0.07, 0.07, 0.075),
    "BS_CarGlass": (0.10, 0.12, 0.14), "BS_CarLight": (1.0, 0.95, 0.85), "BS_CarTail": (0.85, 0.06, 0.05),
    "BS_CarCaliper": (0.80, 0.08, 0.06), "BS_CarRim": (0.08, 0.08, 0.09), "BS_CarInterior": (0.10, 0.09, 0.09),
    "BS_Tire": (0.08, 0.08, 0.08), "BS_GunMetal": (0.18, 0.18, 0.20), "BS_Hazard": (0.95, 0.75, 0.10),
    "BS_CarSpoke": (0.34, 0.34, 0.37), "BS_CarLining": (0.20, 0.19, 0.18), "BS_CarOrange": (0.96, 0.40, 0.05),
    # interior (primeira pessoa)
    "BS_CarDash": (0.19, 0.18, 0.17), "BS_CarSeat": (0.15, 0.14, 0.14), "BS_CarSeatInsert": (0.30, 0.28, 0.26),
    "BS_CarCarpet": (0.08, 0.08, 0.085), "BS_CarGaugeFace": (0.04, 0.04, 0.05), "BS_CarNeedle": (1.0, 0.30, 0.05),
    "BS_CarScreen": (1.0, 0.55, 0.12), "BS_CarMirror": (0.55, 0.62, 0.70), "BS_CarGrip": (0.05, 0.05, 0.05),
    "BS_CarDome": (0.90, 0.88, 0.80),
})
SUB = "Vehicles"
PAINT = "BS_CarOrange"
WHEEL_R = 0.355                  # roda 20" (pneu 255/40)
ARCH_R = 0.405                   # raio do arco: a roda quase o preenche
AXLE_F, AXLE_R = 1.42, -1.36     # s dos eixos (s = para a frente; Blender y = -s) -> entre-eixos 2,78 m
TRACK_X = 0.80                   # meio da bitola (centro da roda)
S0, S1, STEP = -2.35, 2.35, 0.1175

# ------------------------------------------------------------------------------------------- silhueta (s -> valor)
W = [(-2.35, 0.78), (-2.27, 0.89), (-2.05, 0.94), (-1.36, 0.95), (-0.80, 0.93), (-0.20, 0.915), (0.50, 0.918),
     (1.00, 0.93), (1.42, 0.94), (1.95, 0.925), (2.22, 0.87), (2.35, 0.72)]
ZB = [(-2.35, 0.80), (-2.26, 0.95), (-1.90, 0.975), (-1.40, 0.965), (-0.70, 0.935), (0.0, 0.915), (0.90, 0.90),
      (1.42, 0.865), (1.90, 0.79), (2.20, 0.64), (2.35, 0.46)]
TOP = [(-2.35, 0.84), (-2.29, 0.985), (-2.15, 1.005), (-1.85, 1.025), (-1.55, 1.075), (-1.10, 1.23), (-0.60, 1.335),
       (-0.15, 1.365), (0.15, 1.355), (0.45, 1.24), (0.92, 0.955), (1.20, 0.905), (1.60, 0.86), (2.00, 0.79),
       (2.22, 0.68), (2.35, 0.52)]
GW = [(-1.65, 0.70), (-1.30, 0.66), (-0.80, 0.625), (0.0, 0.62), (0.50, 0.665), (0.95, 0.77)]

def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)

def interp(table, s):
    if s <= table[0][0]: return table[0][1]
    for (a, va), (b, vb) in zip(table, table[1:]):
        if s <= b: return va + (vb - va) * smooth((s - a) / (b - a))
    return table[-1][1]

def bump(s, c, r):
    t = (s - c) / r
    return max(0.0, 1.0 - t * t) ** 1.5

def arch_z(s, R=ARCH_R):
    z = 0.27
    for ax in (AXLE_F, AXLE_R):
        d = abs(s - ax)
        if d < R: z = max(z, WHEEL_R + math.sqrt(R * R - d * d) * 0.98)
    return z

def near_arch(s, pad=0.0):
    return min(abs(s - AXLE_F), abs(s - AXLE_R)) < ARCH_R + pad

def flare(s):
    """Para-lamas saltados: dianteiro discreto, traseiro musculoso (ombro largo sobre a roda motriz)."""
    return 0.035 * bump(s, AXLE_F, 0.62) + 0.05 * bump(s, AXLE_R, 0.72)

def cabin(s):
    return smooth((s + 1.66) / 0.18) * smooth((0.97 - s) / 0.10)

DOOR_S = (-0.62, 0.895)          # porta do GT: da coluna B (s traseiro) ate a dobradica atras da roda dianteira

def in_door(k, n, s):
    """Face da casca que pertence a porta (lado = sinal de x): chapa do vinco de baixo ate a cintura + janela da porta.
    A saia (seg 2), a coluna A/quebra-vento (vidro da frente) e a coluna B ficam na carroceria."""
    if not (DOOR_S[0] < s < DOOR_S[1]): return 0
    seg = k if k < n // 2 else n - 1 - k
    if 3 <= seg <= 6 or (seg in (7, 8) and -0.55 < s < 0.20):
        return 1 if k < n // 2 else -1
    return 0

def half_profile(s):
    """13 pontos (x, z) do centro de baixo ao centro de cima, lado esquerdo (+X)."""
    w = interp(W, s) + flare(s); zb = interp(ZB, s); zt = interp(TOP, s); c = cabin(s); za = arch_z(s)
    gw = interp(GW, s)
    p2z = max(0.30, za)
    p3z = min(max(0.46, za + 0.035), zb - 0.16)
    p4z = min(max(0.64, za + 0.075), zb - 0.085)
    pts = [(0.0, 0.18), (w - 0.13, max(0.20, za - 0.03)), (w - 0.03, p2z), (w + 0.005, max(p3z, p2z + 0.03)),
           (w + 0.02, max(p4z, p3z + 0.03)), (w - 0.002, zb - 0.04), (w - 0.045, zb)]
    crest = 0.03 * bump(s, 1.55, 0.55)                                     # crista dos para-lamas dianteiros
    deck = [(w - 0.10, zb + 0.035 + crest), (w - 0.27, zt + 0.012 + crest * 0.5), (w - 0.45, zt - 0.012)]
    cab = [(w - 0.13, zb + 0.04), (gw + 0.075, (zb + zt) * 0.5 + 0.03), (gw, zt - 0.03)]
    for (dx, dz), (cx, cz) in zip(deck, cab):
        pts.append((dx + (cx - dx) * c, dz + (cz - dz) * c))
    dome = 0.018 * bump(s, 1.35, 0.6)                                      # bossa central do capo
    # no para-brisa o ponto 10 abre para fora (coluna A fina, vidro largo)
    ws = smooth((s - 0.10) / 0.12) * smooth((0.92 - s) / 0.08)
    x10 = 0.40 + (max(0.40, gw - 0.09) - 0.40) * ws
    pts += [(x10, zt - 0.006 - 0.02 * ws), (0.10, zt + dome), (0.0, zt + dome)]
    return pts

def ring(s):
    h = half_profile(s)
    full = h + [(-x, z) for (x, z) in reversed(h[1:-1])]
    return [Vector((x, -s, z)) for (x, z) in full]

def seg_material(k, n, s):
    seg = k if k < n // 2 else n - 1 - k                      # segmento espelhado (0..11)
    c = cabin(s)
    if seg in (0, 1): return "BS_CarTrim"
    if seg == 2 and not near_arch(s, 0.03) and -2.12 < s < 2.08: return "BS_CarTrim"      # saia lateral preta
    # para-brisa largo + ponta da janela: vidro; a coluna A e uma tira diagonal a parte
    if 0.20 < s < 0.90 and c > 0.6 and seg >= 7: return "BS_CarGlass"
    # janela da porta e janela traseira pequena (coluna B pintada entre elas)
    if seg in (7, 8) and c > 0.6 and (-0.55 < s < 0.20 or -1.14 < s < -0.66): return "BS_CarGlass"
    if seg >= 10 and -1.50 < s < -0.66: return "BS_CarGlass"                               # vigia fastback
    return PAINT

# ------------------------------------------------------------------------------------------- carroceria
def car_gt():
    a = Asset("BS_CarGT")
    hx = interp(W, DOOR_S[1]) + flare(DOOR_S[1])
    doors = {sx: part(a, "Door_L" if sx > 0 else "Door_R", (sx * hx, -DOOR_S[1], 0.62)) for sx in (1, -1)}
    stations = []
    s = S0
    while s < S1 - 1e-6: stations.append(round(s, 4)); s += STEP
    stations.append(S1)
    rings = [ring(s) for s in stations]
    vrings = [[a.bm.verts.new(p) for p in r] for r in rings]
    n = len(vrings[0])
    for i in range(len(vrings) - 1):
        sc = (stations[i] + stations[i + 1]) * 0.5
        for k in range(n):
            d = in_door(k, n, sc)
            if d:
                dp = doors[d]
                q = [rings[i][k], rings[i][(k + 1) % n], rings[i + 1][(k + 1) % n], rings[i + 1][k]]
                f = dp.bm.faces.new([dp.bm.verts.new(p) for p in q]); dp._paint([f], seg_material(k, n, sc))
                continue
            f = a.bm.faces.new((vrings[i][k], vrings[i][(k + 1) % n], vrings[i + 1][(k + 1) % n], vrings[i + 1][k]))
            a._paint([f], seg_material(k, n, sc))
    # tampas: leque ao centro (facetas em vez de um n-gono chapado)
    for vr, s in ((vrings[0], stations[0]), (vrings[-1], stations[-1])):
        ctr = sum((v.co for v in vr), Vector()) / len(vr)
        cv = a.bm.verts.new(ctr + Vector((0, -0.04 if s > 0 else 0.04, 0)))
        for k in range(n):
            f = a.bm.faces.new((vr[k], vr[(k + 1) % n], cv)); a._paint([f], PAINT)
    bmesh.ops.recalc_face_normals(a.bm, faces=a.bm.faces)

    # ---- revestimento interno da cabine (teto, colunas, portas): visto em primeira pessoa; janelas ficam abertas
    cab_idx = [i for i, s in enumerate(stations) if cabin(s) > 0.02]
    if cab_idx:
        i0, i1 = max(0, cab_idx[0] - 1), min(len(stations) - 1, cab_idx[-1] + 1)
        def inner(p): return Vector((p.x * 0.955, p.y, p.z - 0.035))
        irings = [[a.bm.verts.new(inner(p)) for p in rings[i]] for i in range(i0, i1 + 1)]
        for j in range(len(irings) - 1):
            sc = (stations[i0 + j] + stations[i0 + j + 1]) * 0.5
            for k in range(n):
                seg = k if k < n // 2 else n - 1 - k
                if seg < 2 or seg_material(k, n, sc) == "BS_CarGlass": continue
                d = in_door(k, n, sc)
                if d:                                                     # forro da porta vai junto com ela
                    dp = doors[d]
                    q = [inner(p) for p in (rings[i0 + j][k], rings[i0 + j][(k + 1) % n], rings[i0 + j + 1][(k + 1) % n], rings[i0 + j + 1][k])]
                    f = dp.bm.faces.new([dp.bm.verts.new(p) for p in q]); dp._paint([f], "BS_CarLining")
                    continue
                f = a.bm.faces.new((irings[j][k], irings[j][(k + 1) % n], irings[j + 1][(k + 1) % n], irings[j + 1][k]))
                a._paint([f], "BS_CarLining")

    def patch(s_a, s_b, k_a, k_b, off, m, both=True, ds=None):
        """Remendo que segue a casca: copia os pontos das secoes s_a..s_b e ks k_a..k_b, deslocados pela normal."""
        ss = []; s = s_a
        step = ds or (s_b - s_a) / max(1, round((s_b - s_a) / 0.06))
        while s <= s_b + 1e-6: ss.append(s); s += step
        for side in ((1, -1) if both else (1,)):
            grid = []
            for s in ss:
                h = half_profile(s); row = []
                for k in range(k_a, k_b + 1):
                    x, z = h[k]
                    x0, z0 = h[max(0, k - 1)]; x1, z1 = h[min(len(h) - 1, k + 1)]
                    nx, nz = (z1 - z0), -(x1 - x0); L = math.hypot(nx, nz) or 1.0
                    row.append(a.bm.verts.new(((x + nx / L * off) * side, -s, z + nz / L * off)))
                grid.append(row)
            faces = []
            for i in range(len(grid) - 1):
                for j in range(len(grid[0]) - 1):
                    q = (grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j])
                    faces.append(a.bm.faces.new(q if side > 0 else tuple(reversed(q))))
            a._paint(faces, m)

    # farois longos varrendo a quina (moldura escura + lente) e luz diurna fina por cima
    patch(1.94, 2.30, 5, 8, 0.006, "BS_CarTrim")
    patch(2.00, 2.27, 6, 7, 0.012, "BS_CarLight")
    patch(1.96, 2.12, 8, 9, 0.010, "BS_CarLight")
    # frisos das portas, saida de ar atras da roda dianteira (fenda + friso), saidas de ar no capo
    patch(0.885, 0.905, 2, 6, 0.004, "BS_CarTrim")
    patch(-0.64, -0.62, 2, 6, 0.004, "BS_CarTrim")
    patch(0.93, 1.00, 3, 5, 0.006, "BS_CarTrim")
    patch(0.95, 0.98, 4, 5, 0.010, "BS_CarSpoke")
    patch(1.05, 1.32, 8, 9, 0.006, "BS_CarTrim")
    # coluna A: tira diagonal sobre o vidro (pe no canto do capo -> canto do teto); pintada por fora, forro por dentro
    def shell_pt(s, kf, off):
        h = half_profile(s); i = min(int(kf), len(h) - 2); f = kf - i
        x = h[i][0] * (1 - f) + h[i + 1][0] * f; z = h[i][1] * (1 - f) + h[i + 1][1] * f
        nx, nz = h[i + 1][1] - h[i][1], -(h[i + 1][0] - h[i][0]); L = math.hypot(nx, nz) or 1.0
        return x + nx / L * off, z + nz / L * off
    for side in (1, -1):
        rows = []
        for j in range(9):
            t = j / 8; s = 0.895 + (0.215 - 0.895) * t; kf = 7.2 + (9.35 - 7.2) * t
            h = half_profile(s); i = min(int(kf), len(h) - 2)
            dk = min(0.5, 0.045 / max(0.02, math.hypot(h[i + 1][0] - h[i][0], h[i + 1][1] - h[i][1])))   # ~9 cm (no máx. meio segmento)
            rows.append([a.bm.verts.new((x * side, -s, z)) for (x, z) in
                         (shell_pt(s, kf + d, off) for d, off in ((-dk, 0.010), (dk, 0.010), (dk, -0.035), (-dk, -0.035)))])
        for j in range(8):
            for q, mq in enumerate((PAINT, "BS_CarTrim", "BS_CarLining", "BS_CarTrim")):
                f = a.bm.faces.new((rows[j][q], rows[j][(q + 1) % 4], rows[j + 1][(q + 1) % 4], rows[j + 1][q])); a._paint([f], mq)
        for r in (rows[0], rows[-1]):
            f = a.bm.faces.new(r); a._paint([f], "BS_CarTrim")

    # ---- caixas de roda: casca fina escura por dentro do arco (nao se ve o vazio nem o interior)
    for ax in (AXLE_F, AXLE_R):
        for sx in (-1, 1):
            arcs = []
            for k in range(13):
                ang = math.radians(-12 + 204 * k / 12)
                arcs.append((ax + math.cos(ang), math.sin(ang)))
            for x0, x1 in ((0.55, 0.72), (0.72, 0.90)):
                for kk in range(12):
                    c0, s0 = arcs[kk]; c1, s1 = arcs[kk + 1]
                    def P(cv, sv, x, r): return (sx * x, -(ax + (cv - ax) * r), WHEEL_R + sv * r)
                    for r0, r1 in ((ARCH_R - 0.005, ARCH_R + 0.005),):
                        q = [P(c0, s0, x0, r0), P(c1, s1, x0, r0), P(c1, s1, x1, r0), P(c0, s0, x1, r0)]
                        o = [P(c0, s0, x0, r1), P(c1, s1, x0, r1), P(c1, s1, x1, r1), P(c0, s0, x1, r1)]
                        vq = [a.bm.verts.new(p) for p in q]; vo = [a.bm.verts.new(p) for p in o]
                        fs = [a.bm.faces.new(vq), a.bm.faces.new(list(reversed(vo)))]
                        for e in range(4):
                            fs.append(a.bm.faces.new((vq[e], vo[e], vo[(e + 1) % 4], vq[(e + 1) % 4])))
                        a._paint(fs, "BS_CarTrim")

    # ---- frente: grade grande com friso, entrada baixa com luzes diurnas, dutos laterais, splitter preso ao para-choque
    yf = -S1 - 0.045
    def front_plate(pts, y, m):
        vs = [a.bm.verts.new((x, y, z)) for (x, z) in pts]
        f = a.bm.faces.new(vs); a._paint([f], m)
    front_plate([(-0.50, 0.29), (-0.59, 0.47), (0.59, 0.47), (0.50, 0.29)], yf, "BS_CarTrim")             # grade grande
    a.box((1.06, 0.014, 0.020), (0, yf - 0.008, 0.452), "BS_CarSpoke")                                    # friso cromado
    for z in (0.33, 0.37, 0.41): a.box((0.98, 0.012, 0.012), (0, yf - 0.006, z), "BS_GunMetal")          # barras da tela
    front_plate([(-0.70, 0.205), (0.70, 0.205), (0.66, 0.275), (-0.66, 0.275)], yf + 0.012, "BS_CarTrim")  # entrada baixa
    for sx in (-1, 1):
        front_plate([(sx * 0.58, 0.30), (sx * 0.70, 0.32), (sx * 0.66, 0.41), (sx * 0.58, 0.40)][:: sx], yf + 0.02, "BS_CarTrim")
        a.box((0.13, 0.012, 0.022), (sx * 0.58, yf + 0.004, 0.255), "BS_CarLight")                          # luz diurna
    a.box((0.34, 0.012, 0.09), (0, yf - 0.012, 0.24), "BS_Hazard")                                         # placa
    a.box((1.50, 0.13, 0.026), (0, yf + 0.11, 0.195), "BS_CarTrim", bevel=0.006)                           # splitter
    # ---- traseira: 4 lanternas redondas, faixa escura, difusor com aletas, 4 escapes, asa sobre pedestais
    yr = S1 + 0.035
    a.box((1.30, 0.016, 0.13), (0, yr - 0.012, 0.715), "BS_CarTrim")
    for sx in (-1, 1):
        for xo in (0.40, 0.63):
            Ml = Matrix.Translation(Vector((sx * xo, yr, 0.715)))
            a.loft([(Ml @ Vector((0, -0.03, 0)), 0.088, 0.088), (Ml @ Vector((0, 0.008, 0)), 0.088, 0.088)], "BS_CarTrim", sides=14)
            a.loft([(Ml @ Vector((0, 0.008, 0)), 0.068, 0.068), (Ml @ Vector((0, 0.014, 0)), 0.064, 0.064)], "BS_CarTail", sides=14)
            a.loft([(Ml @ Vector((0, 0.014, 0)), 0.026, 0.026), (Ml @ Vector((0, 0.018, 0)), 0.022, 0.022)], "BS_CarTrim", sides=10)
        for xo in (0.40, 0.52):
            a.tube((sx * xo, yr - 0.14, 0.27), (sx * xo, yr + 0.05, 0.27), 0.046, "BS_GunMetal", sides=10)
            a.loft([((sx * xo, yr + 0.05, 0.27), 0.034, 0.034), ((sx * xo, yr + 0.052, 0.27), 0.034, 0.034)], "BS_CarTrim", sides=10)
        a.box((0.035, 0.12, 0.13), (sx * 0.55, 2.13, interp(TOP, -2.13) + 0.055), "BS_CarTrim")             # pedestais da asa
        a.box((0.02, 0.27, 0.10), (sx * 0.76, 2.15, interp(TOP, -2.15) + 0.12), "BS_CarTrim")              # placas laterais
    a.box((1.30, 0.24, 0.11), (0, yr - 0.10, 0.25), "BS_CarTrim")                                          # difusor
    for xo in (-0.24, -0.08, 0.08, 0.24): a.box((0.02, 0.22, 0.10), (xo, yr - 0.08, 0.20), "BS_GunMetal")
    a.box((1.52, 0.26, 0.03), (0, 2.15, interp(TOP, -2.15) + 0.12), "BS_CarTrim", rot=(-6, 0, 0), bevel=0.008)   # asa

    # ---- retrovisores na porta, macanetas embutidas, antena, pincas de freio
    for sx in (-1, 1):
        zm = interp(ZB, 0.80) + 0.085; xm = interp(W, 0.80) + 0.075; dp = doors[sx]
        dp.box((0.11, 0.17, 0.095), (sx * xm, -0.80, zm), PAINT, rot=(0, 0, sx * -10), bevel=0.025)
        dp.box((0.018, 0.13, 0.07), (sx * (xm + 0.058), -0.78, zm), "BS_CarGlass")
        dp.box((0.09, 0.05, 0.025), (sx * (xm - 0.065), -0.79, zm - 0.04), "BS_CarTrim")
        dp.box((0.02, 0.14, 0.022), (sx * (interp(W, -0.40) + 0.004), 0.40, interp(ZB, -0.40) - 0.07), "BS_GunMetal")
        a.box((0.10, 0.18, 0.09), (sx * (TRACK_X - 0.12), -AXLE_F - 0.12, WHEEL_R + 0.10), "BS_CarCaliper")
        a.box((0.10, 0.18, 0.09), (sx * (TRACK_X - 0.12), -AXLE_R - 0.12, WHEEL_R + 0.10), "BS_CarCaliper")
    a.box((0.035, 0.13, 0.045), (0, 0.80, interp(TOP, -0.80) + 0.02), "BS_CarTrim", rot=(12, 0, 0), bevel=0.01)   # antena
    # ---- interior completo (primeira pessoa): painel, instrumentos, console, bancos, portas, pedais...
    GT_CABIN["door_parts"] = doors                                      # forro da porta dianteira vai na peca da porta
    interior(a, GT_CABIN)
    # ---- pontos de referencia para o jogo
    for name, (sx, ax) in (("Wheel_FL", (1, AXLE_F)), ("Wheel_FR", (-1, AXLE_F)), ("Wheel_RL", (1, AXLE_R)), ("Wheel_RR", (-1, AXLE_R))):
        a.empty(name, (sx * TRACK_X, -ax, WHEEL_R))
    # quadril do motorista (o DriverRig encaixa o osso Hips aqui); cabeca fica ~0,58 m acima -> olho = Seat + 0,60
    a.empty("Seat", (GT_CABIN["dx"], GT_CABIN["seat_y"] + 0.08, GT_CABIN["floor"] + GT_CABIN.get("seat_h", 0.22)))
    a.empty("DriverEye", GT_CABIN["eye"])                                     # câmera em primeira pessoa
    a.empty("Exit_L", (1.65, 0.15, 0.1)); a.empty("Exit_R", (-1.65, 0.15, 0.1))
    for sx, dn in ((1, "L"), (-1, "R")):                                  # dobradica (eixo vertical) e onde o jogador para
        a.empty("Door_%s_Axis" % dn, (sx * hx, -DOOR_S[1], 0.72))
        a.empty("DoorPoint_%s" % dn, (sx * 1.42, -DOOR_S[0] + 0.12, 0.0))
    a.empty("Exhaust_L", (0.46, yr + 0.06, 0.27)); a.empty("Exhaust_R", (-0.46, yr + 0.06, 0.27))
    a.empty("HeadlightL", (0.66, -2.28, 0.68)); a.empty("HeadlightR", (-0.66, -2.28, 0.68))
    return a

def revolve(a, prof, m, sides=20):
    """Superficie de revolucao em torno do eixo X: prof = [(x, raio), ...]. Orientacao fixa (o loft calcula a base de
    cada anel pela direcao do percurso; um perfil que vai e volta em X espelha os aneis e cruza faces pelo centro)."""
    rings = []
    for (x, r) in prof:
        rings.append([a.bm.verts.new((x, math.cos(2 * math.pi * k / sides) * r, math.sin(2 * math.pi * k / sides) * r)) for k in range(sides)])
    fs = []
    for A, B in zip(rings, rings[1:]):
        for k in range(sides):
            fs.append(a.bm.faces.new((A[k], A[(k + 1) % sides], B[(k + 1) % sides], B[k])))
    a._paint(fs, m)
    return fs

def car_wheel():
    """Roda 20": pneu de perfil baixo (flancos chanfrados), borda usinada, 6 raios duplos concavos, cubo com porcas e
    disco de freio atras; eixo X, lado de fora = +X."""
    a = Asset("BS_CarWheel"); R = WHEEL_R; w = 0.27; sides = 20
    rs = R * 0.80                                                               # onde o pneu encontra o aro
    a.loft([((-w/2, 0, 0), rs, rs), ((-w/2 + 0.03, 0, 0), R * 0.985, R * 0.985), ((-w/2 + 0.065, 0, 0), R, R),
            ((w/2 - 0.065, 0, 0), R, R), ((w/2 - 0.03, 0, 0), R * 0.985, R * 0.985), ((w/2, 0, 0), rs, rs)], "BS_Tire", sides=sides, cap=False)
    revolve(a, [(w/2 - 0.004, rs), (w/2 + 0.006, rs - 0.012), (w/2 + 0.004, 0.252), (w/2 - 0.03, 0.246)], "BS_CarSpoke", sides)  # borda usinada
    # fundo do aro bem recuado (escuro) -> disco de freio na frente dele -> raios na face (nada tampa os raios)
    revolve(a, [(-w/2, rs), (-w/2 + 0.03, 0.246), (w/2 - 0.03, 0.246)], "BS_CarTrim", sides)                  # barril (tubo)
    revolve(a, [(0.0, 0.246), (0.0, 0.0)], "BS_CarTrim", sides)                                                # fundo
    a.loft([((0.012, 0, 0), 0.20, 0.20), ((0.032, 0, 0), 0.20, 0.20)], "BS_GunMetal", sides=18)                # disco
    a.loft([((0.032, 0, 0), 0.12, 0.12), ((0.036, 0, 0), 0.10, 0.10)], "BS_CarTrim", sides=12)                 # campana
    xf = w/2 - 0.015
    for k in range(6):
        for d in (-5.0, 5.0):
            ang = math.radians(k * 60 + d)
            M = (Matrix.Translation(Vector((xf, 0, 0))) @ Matrix.Rotation(ang, 4, 'X') @ Matrix.Translation(Vector((-0.012, 0, 0.155)))
                 @ Matrix.Rotation(math.radians(14), 4, 'Y'))
            mbox(a, (0.028, 0.034, 0.19), M, "BS_GunMetal")
    revolve(a, [(xf - 0.03, 0.075), (xf - 0.005, 0.07), (xf, 0.05), (xf, 0.0)], "BS_GunMetal", 12)        # cubo
    a.loft([((xf - 0.002, 0, 0), 0.035, 0.035), ((xf + 0.006, 0, 0), 0.03, 0.03)], "BS_CarRim", sides=10)          # tampa central
    for k in range(5):
        ang = k * 2 * math.pi / 5
        a.box((0.016, 0.014, 0.014), (xf + 0.002, math.cos(ang) * 0.052, math.sin(ang) * 0.052), "BS_CarSpoke")
    return a

# ------------------------------------------------------------------------------------------- interior (primeira pessoa)
# Generico: cada carro passa um dicionario com as medidas da cabine (o Ferrari/Panamera convertidos usam o mesmo).
# Pecas moveis (sub-objetos com pivo no centro de giro): SteeringWheel, Needle_Speed, Needle_Rpm. Para cada uma ha um
# empty "<nome>_Axis" (pivo + eixo * 0.1) que diz a Unity em torno de que eixo girar (positivo = horario para o motorista).
GT_CABIN = dict(
    dx=0.37,              # x do motorista (+X = esquerda: volante a esquerda)
    floor=0.24,           # carpete
    dash_y=-0.55, dash_top=0.86, dash_w=0.80,
    door_x=0.84, doors=[(-0.88, 0.62)],   # forros de porta (y inicial, y final) — sedan tem 2
    seat_y=0.12,          # centro do assento
    wheel=(0.37, -0.30, 0.77), wheel_tilt=20, wheel_r=0.165,
    gauge=(-0.68, 0.91),  # (y, z) dos instrumentos
    eye=(0.37, 0.24, 1.06),   # = quadril (floor + seat_h) + 0,60: o capacete do jogador sentado nao fura o teto
    roof=lambda y: interp(TOP, -y) - 0.035,   # altura do forro do teto em y
    ws_top=-0.18,         # y da borda de cima do para-brisa
    belt=0.88,            # topo do forro da porta (linha da cintura por dentro)
    rear=dict(y=0.98, w=1.00, shelf_z=0.99),  # 2+2: banco traseiro baixo, tampao na base da vigia fastback
    accent="BS_CarOrange",
)

def part(a, name, pivot):
    """Peca movel exportada como objeto separado (filho da carroceria) com origem no pivo."""
    p = Asset(name); p.pivot = Vector(pivot)
    if not hasattr(a, "parts"): a.parts = []
    a.parts.append(p); return p

def mbox(a, size, M, m):
    r = bmesh.ops.create_cube(a.bm, size=1.0); vs = r["verts"]
    bmesh.ops.transform(a.bm, matrix=M @ Matrix.Diagonal((*size, 1)), verts=vs)
    faces = list({f for v in vs for f in v.link_faces}); a._paint(faces, m); return faces

def frame(center, rx=0.0, ry=0.0, rz=0.0):
    return (Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.radians(rz), 4, 'Z')
            @ Matrix.Rotation(math.radians(ry), 4, 'Y') @ Matrix.Rotation(math.radians(rx), 4, 'X'))

def T(x, y=0.0, z=0.0): return Matrix.Translation(Vector((x, y, z)))

def disc(a, M, r, d0, d1, m, sides=12, r1=None):
    """Cilindro curto no plano XZ local de M, de y=d0 a y=d1 (eixo = Y local)."""
    a.loft([(M @ Vector((0, d0, 0)), r, r), (M @ Vector((0, d1, 0)), r1 or r, r1 or r)], m, sides=sides)

def torus(a, M, R, r, seg, sides, mat_of):
    rings = []
    for i in range(seg):
        t = 2 * math.pi * (i + 0.5) / seg
        d = Vector((math.sin(t), 0, math.cos(t))); c = d * R
        rings.append([a.bm.verts.new(M @ (c + d * math.cos(2 * math.pi * k / sides) * r
                                            + Vector((0, 1, 0)) * math.sin(2 * math.pi * k / sides) * r)) for k in range(sides)])
    for i in range(seg):
        A, B = rings[i], rings[(i + 1) % seg]
        fs = [a.bm.faces.new((A[k], A[(k + 1) % sides], B[(k + 1) % sides], B[k])) for k in range(sides)]
        a._paint(fs, mat_of(i))

def strap(a, p0, p1, w, t, m):
    p0, p1 = Vector(p0), Vector(p1); z = (p1 - p0).normalized()
    side = Vector((0, 1, 0)).cross(z).normalized(); fwd = z.cross(side)
    R = Matrix((side, fwd, z)).transposed().to_4x4(); R.translation = (p0 + p1) / 2
    mbox(a, (t, w, (p1 - p0).length), R, m)

def gauge(a, M, r, ticks, red=0, m_face="BS_CarGaugeFace"):
    """Mostrador no plano XZ de M (face para +Y local): aro, fundo e marcacoes acesas num arco de 270 graus."""
    disc(a, M, r * 1.13, -0.01, 0.012, "BS_GunMetal", sides=16)
    disc(a, M, r, 0.012, 0.014, m_face, sides=16)
    for j in range(ticks):
        phi = 135 - 270 * j / (ticks - 1)
        L = r * (0.26 if j % 2 == 0 else 0.15)
        mbox(a, (r * 0.07, 0.003, L), M @ Matrix.Rotation(math.radians(phi), 4, 'Y') @ T(0, 0.016, r * 0.86 - L / 2),
             "BS_CarTail" if j >= ticks - red else "BS_CarLight")

def needle(a, name, M, r):
    """Ponteiro movel: em repouso no zero (embaixo a esquerda, 135 graus); gira em torno do Y local de M."""
    piv = M @ Vector((0, 0.02, 0)); n = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    p = part(a, name, piv)
    Mn = M @ Matrix.Rotation(math.radians(135), 4, 'Y')
    mbox(p, (r * 0.07, 0.004, r * 0.82), Mn @ T(0, 0.02, r * 0.33), "BS_CarNeedle")
    disc(p, M, r * 0.16, 0.018, 0.028, "BS_CarTrim", sides=8)
    a.empty(name + "_Axis", tuple(piv + n * 0.1))

def interior(a, C):
    dx, fl, Y0, T0, DW = C["dx"], C["floor"], C["dash_y"], C["dash_top"], C["dash_w"]
    acc = C["accent"]; roof = C["roof"]
    # ---------------- assoalho, tunel, parede corta-fogo, tapetes
    yb = C["doors"][-1][1] + 0.3
    mbox(a, (2 * C["door_x"], yb - (Y0 - 0.55), 0.04), T(0, (yb + Y0 - 0.55) / 2, fl - 0.01), "BS_CarCarpet")
    mbox(a, (0.30, 1.75, 0.18), T(0, Y0 + 0.40, fl + 0.07), "BS_CarCarpet")
    mbox(a, (2 * DW, 0.03, 0.44), frame((0, Y0 - 0.53, fl + 0.24), rx=-20), "BS_CarCarpet")
    for sx in (-1, 1):
        mbox(a, (0.40, 0.55, 0.008), T(sx * dx, Y0 - 0.12, fl + 0.015), "BS_CarTrim")
        mbox(a, (0.40, 0.02, 0.009), T(sx * dx, Y0 + 0.155, fl + 0.016), acc)
    # ---------------- painel (secoes ao longo de X: topo escuro, face mais clara, rebaixo dos joelhos, pontas chanfradas)
    rel = [(-0.55, -0.39), (-0.55, 0.025), (-0.39, 0.022), (-0.23, 0.012), (-0.11, -0.002), (-0.03, -0.035), (0.0, -0.09),
           (-0.005, -0.19), (-0.04, -0.29), (-0.12, -0.37), (-0.27, -0.39)]
    def prof(x):
        e = smooth((abs(x) - DW + 0.26) / 0.26)                       # pontas: descem e recuam (encontram a porta)
        knee = 0.06 * smooth(1 - abs(abs(x) - dx) / 0.28)            # rebaixo para os joelhos (motorista e passageiro)
        out = []
        for k, (dy, dz) in enumerate(rel):
            y = Y0 + dy + (0.16 * e if k <= 2 else 0.05 * e) - (knee if k >= 8 else 0.0)
            z = T0 + dz - (0.08 * e if 1 <= k <= 4 else 0.0)
            out.append((y, z))
        return out
    xs = [-DW + i * (2 * DW) / 14 for i in range(15)]
    rows = [[a.bm.verts.new((x, y, z)) for (y, z) in prof(x)] for x in xs]
    m = len(rel)
    def dmat(k): return "BS_CarInterior" if k <= 4 or k == m - 1 else "BS_CarDash"
    for i in range(len(rows) - 1):
        for k in range(m):
            f = a.bm.faces.new((rows[i][k], rows[i][(k + 1) % m], rows[i + 1][(k + 1) % m], rows[i + 1][k])); a._paint([f], dmat(k))
    for r in (rows[0], rows[-1]):
        f = a.bm.faces.new(r); a._paint([f], "BS_CarDash")
    mbox(a, (2 * DW - 0.30, 0.006, 0.014), T(0, Y0 + 0.003, T0 - 0.11), acc)                          # friso do painel
    # porta-luvas (passageiro): tampa saltada com puxador
    mbox(a, (0.40, 0.012, 0.13), frame((-dx, Y0 - 0.02, T0 - 0.22), rx=-14), "BS_CarDash")
    mbox(a, (0.08, 0.02, 0.014), T(-dx, Y0 - 0.01, T0 - 0.16), "BS_GunMetal")
    # saidas de ar redondas nas pontas
    for sx in (-1, 1):
        Mv = frame((sx * (DW - 0.13), Y0 - 0.01, T0 - 0.05))
        disc(a, Mv, 0.045, -0.02, 0.012, "BS_CarTrim", sides=10)
        disc(a, Mv, 0.032, 0.012, 0.022, "BS_GunMetal", sides=8)
        for z in (-0.012, 0.012): mbox(a, (0.06, 0.006, 0.005), Mv @ T(0, 0.026, z), "BS_CarTrim")
    # ---------------- binoculo de instrumentos (velocimetro + conta-giros) sobre a coluna
    gy, gz = C["gauge"]
    Mg = frame((dx, gy, gz), rx=13)
    mbox(a, (0.42, 0.05, 0.17), Mg @ T(0, -0.03, 0), "BS_CarInterior")
    mbox(a, (0.47, 0.17, 0.03), Mg @ T(0, 0.05, 0.10) @ Matrix.Rotation(math.radians(-6), 4, 'X'), "BS_CarInterior")
    for sx in (-1, 1): mbox(a, (0.025, 0.15, 0.20), Mg @ T(sx * 0.225, 0.045, 0.0), "BS_CarInterior")
    for name, ox, ticks, red in (("Needle_Speed", -0.092, 13, 0), ("Needle_Rpm", 0.092, 9, 2)):
        M = Mg @ T(ox, 0, 0)                          # +X = esquerda: conta-giros a esquerda, velocimetro a direita
        gauge(a, M, 0.064, ticks, red); needle(a, name, M, 0.064)
    mbox(a, (0.035, 0.004, 0.03), Mg @ T(0, 0.012, -0.02), "BS_CarScreen")                             # marcha
    for k, mm in enumerate(("BS_CarLight", "BS_CarTail", "BS_CarScreen")):
        mbox(a, (0.008, 0.004, 0.008), Mg @ T(-0.02 + k * 0.02, 0.012, 0.035), mm)                     # luzes-espia
    # ---------------- coluna de direcao, alavancas e volante (peca movel)
    W = Vector(C["wheel"]); tilt = C["wheel_tilt"]; R = C["wheel_r"]
    Mw = frame(W, rx=-tilt); n = (Mw.to_3x3() @ Vector((0, 1, 0))).normalized()
    a.loft([(W - n * 0.05, 0.034, 0.034), (W - n * 0.30, 0.05, 0.05)], "BS_CarInterior", sides=8)
    for sx in (-1, 1): mbox(a, (0.11, 0.012, 0.014), Mw @ T(sx * 0.085, -0.10, 0.012) @ Matrix.Rotation(math.radians(sx * 8), 4, 'Y'), "BS_GunMetal")
    sw = part(a, "SteeringWheel", W)
    torus(sw, Mw, R, 0.021, 20, 6, lambda i: acc if i in (0, 19) else "BS_CarGrip")
    for ang, L in ((90, R - 0.06), (-90, R - 0.06), (180, R - 0.06)):
        mbox(sw, (0.045, 0.018, L), Mw @ Matrix.Rotation(math.radians(ang), 4, 'Y') @ T(0, -0.004, 0.06 + L / 2 - 0.01), "BS_GunMetal")
    disc(sw, Mw, 0.062, -0.035, 0.02, "BS_CarInterior", sides=8)
    disc(sw, Mw, 0.046, 0.02, 0.03, "BS_CarTrim", sides=8)
    mbox(sw, (0.03, 0.004, 0.018), Mw @ T(0, 0.032, 0), acc)
    a.empty("SteeringWheel_Axis", tuple(W + n * 0.1))
    # ---------------- console central: torre do radio + relogios auxiliares + clima, tunel com cambio e freio de mao
    Ms = frame((0, Y0 - 0.02, T0 - 0.24), rx=-8)
    mbox(a, (0.30, 0.10, 0.38), Ms, "BS_CarDash")
    mbox(a, (0.24, 0.006, 0.10), Ms @ T(0, 0.051, 0.06), "BS_CarTrim")
    mbox(a, (0.19, 0.004, 0.065), Ms @ T(0, 0.055, 0.06), "BS_CarScreen")                               # radio
    for sx in (-1, 1):                                                                                  # saidas de ar
        mbox(a, (0.10, 0.008, 0.05), Ms @ T(sx * 0.07, 0.052, 0.15), "BS_CarTrim")
        for z in (-0.012, 0.0, 0.012): mbox(a, (0.09, 0.012, 0.004), Ms @ T(sx * 0.07, 0.056, 0.15 + z), "BS_GunMetal")
    mbox(a, (0.025, 0.012, 0.025), Ms @ T(0, 0.056, 0.15), "BS_CarTail")                                # pisca-alerta
    for k in (-1, 0, 1):
        disc(a, Ms @ T(k * 0.075, 0.05, -0.05), 0.021, 0.0, 0.025, "BS_GunMetal", sides=8)             # clima
        mbox(a, (0.004, 0.004, 0.012), Ms @ T(k * 0.075, 0.077, -0.04), "BS_CarLight")
        gauge(a, Ms @ T(k * 0.085, 0.04, -0.14), 0.03, 5)                                              # oleo/temp/volts
        mbox(a, (0.003, 0.004, 0.022), Ms @ T(k * 0.085, 0.058, -0.14) @ Matrix.Rotation(math.radians(40 - k * 35), 4, 'Y') @ T(0, 0, 0.009), "BS_CarNeedle")
    mbox(a, (0.26, 0.12, 0.30), T(0, Y0 - 0.07, fl + 0.20), "BS_CarDash")
    mbox(a, (0.24, 0.80, 0.08), T(0, Y0 + 0.50, fl + 0.20), "BS_CarDash")
    mbox(a, (0.10, 0.16, 0.006), T(0, Y0 + 0.30, fl + 0.243), "BS_GunMetal")                            # trilho do cambio
    a.loft([((0, Y0 + 0.30, fl + 0.24), 0.05, 0.05), ((0, Y0 + 0.30, fl + 0.32), 0.016, 0.016)], "BS_CarTrim", sides=6)
    a.loft([((0, Y0 + 0.30, fl + 0.30), 0.009, 0.009), ((0, Y0 + 0.33, fl + 0.43), 0.009, 0.009)], "BS_GunMetal", sides=6)
    a.ico(0.032, (0, Y0 + 0.335, fl + 0.45), "BS_CarTrim", scale=(1, 1, 0.9))
    mbox(a, (0.02, 0.02, 0.006), T(0, Y0 + 0.335, fl + 0.48), acc)
    for sx in (-1, 1): disc(a, frame((sx * 0.055, Y0 + 0.14, fl + 0.24), rx=-90), 0.034, -0.002, 0.004, "BS_CarGrip", sides=10)
    a.loft([((0, Y0 + 0.62, fl + 0.24), 0.016, 0.016), ((0, Y0 + 0.80, fl + 0.32), 0.016, 0.016)], "BS_GunMetal", sides=6)
    a.loft([((0, Y0 + 0.73, fl + 0.28), 0.023, 0.023), ((0, Y0 + 0.83, fl + 0.335), 0.021, 0.021)], "BS_CarGrip", sides=6)
    mbox(a, (0.22, 0.30, 0.07), T(0, Y0 + 1.06, fl + 0.32), "BS_CarSeat")                               # apoio de braco
    mbox(a, (0.20, 0.30, 0.17), T(0, Y0 + 1.06, fl + 0.20), "BS_CarDash")
    # ---------------- pedais (pedal morto a esquerda, freio, acelerador a direita)
    py = Y0 - 0.42
    mbox(a, (0.11, 0.025, 0.075), frame((dx - 0.02, py, fl + 0.14), rx=35), "BS_GunMetal")
    mbox(a, (0.06, 0.02, 0.15), frame((dx - 0.15, py - 0.03, fl + 0.12), rx=40), "BS_GunMetal")
    mbox(a, (0.08, 0.03, 0.18), frame((dx + 0.25, py + 0.02, fl + 0.10), rx=45), "BS_CarTrim")
    a.loft([((dx - 0.02, py - 0.01, fl + 0.17), 0.009, 0.009), ((dx - 0.02, py - 0.07, fl + 0.36), 0.009, 0.009)], "BS_GunMetal", sides=5)
    # ---------------- bancos concha (motorista e passageiro)
    for sx in (-1, 1): bucket_seat(a, sx * dx, C["seat_y"], fl, acc, sx)
    # ---------------- forro das portas
    for sx in (-1, 1):
        for k, dy in enumerate(C["doors"]):
            tgt = C.get("door_parts", {}).get(sx, a) if k == 0 else a
            door_card(tgt, sx, C, dy, acc, rear=k > 0)
    # ---------------- teto: retrovisor, quebra-sois, luz de cortesia
    wt = C["ws_top"]; rz = roof(wt - 0.04)
    a.loft([((0, wt - 0.01, rz + 0.02), 0.008, 0.008), ((0, wt - 0.045, rz - 0.05), 0.008, 0.008)], "BS_GunMetal", sides=5)
    Mm = frame((0, wt - 0.05, rz - 0.075), rx=-10)                  # retrovisor: face inclinada para os olhos do motorista
    mbox(a, (0.25, 0.035, 0.075), Mm, "BS_CarTrim")
    mbox(a, (0.225, 0.004, 0.056), Mm @ T(0, 0.018, 0), "BS_CarMirror")
    mc = Mm @ Vector((0, 0.021, 0)); mn = (Mm.to_3x3() @ Vector((0, 1, 0))).normalized()
    a.empty("RearMirror", tuple(mc)); a.empty("RearMirror_N", tuple(mc + mn * 0.1))   # a Unity poe ali a imagem da camera de re
    for sx in (-1, 1):
        mbox(a, (0.38, 0.17, 0.018), frame((sx * (dx + 0.04), wt + 0.08, roof(wt + 0.08) - 0.025), rx=-6), "BS_CarDash")
        mbox(a, (0.03, 0.02, 0.02), T(sx * (dx + 0.22), wt + 0.01, roof(wt + 0.01) - 0.01), "BS_GunMetal")
    mbox(a, (0.15, 0.07, 0.014), T(0, wt + 0.5, roof(wt + 0.5) - 0.004), "BS_CarDome")
    mbox(a, (0.19, 0.10, 0.012), T(0, wt + 0.5, roof(wt + 0.5) + 0.002), "BS_CarTrim")
    # ---------------- cintos (presos na coluna B, descem ate o assoalho) e fivelas
    for sx in (-1, 1):
        bx, bz = C["door_x"] - 0.17, C["eye"][2] + 0.01
        strap(a, (sx * bx, C["seat_y"] + 0.05, bz), (sx * (C["door_x"] - 0.035), C["seat_y"] + 0.12, fl + 0.24), 0.05, 0.006, "BS_CarGrip")
        mbox(a, (0.03, 0.04, 0.03), T(sx * bx, C["seat_y"] + 0.05, bz + 0.01), "BS_GunMetal")
        mbox(a, (0.03, 0.05, 0.10), frame((sx * 0.17, C["seat_y"] + 0.18, fl + 0.24), rx=-25), "BS_CarTrim")
    # ---------------- banco traseiro e tampao
    if C.get("rear"):
        ry, rw = C["rear"]["y"], C["rear"]["w"]
        mbox(a, (rw, 0.44, 0.12), frame((0, ry, fl + 0.15), rx=-6), "BS_CarSeat")
        for sx in (-1, 1): mbox(a, (rw / 2 - 0.12, 0.38, 0.01), frame((sx * rw / 4, ry - 0.01, fl + 0.215), rx=-6), "BS_CarSeatInsert")
        Mb = frame((0, ry + 0.30, fl + 0.44), rx=-22)
        mbox(a, (rw, 0.11, 0.48), Mb, "BS_CarSeat")
        for sx in (-1, 1): mbox(a, (rw / 2 - 0.12, 0.01, 0.40), Mb @ T(sx * rw / 4, -0.058, 0), "BS_CarSeatInsert")
        sy = ry + 0.52; sz = C["rear"].get("shelf_z", roof(sy) - 0.32)
        mbox(a, (rw + 0.2, 0.32, 0.025), T(0, sy, sz), "BS_CarInterior")
        for sx in (-1, 1): disc(a, frame((sx * 0.42, sy, sz + 0.013), rx=-90), 0.06, -0.003, 0.004, "BS_CarTrim", sides=10)

def bucket_seat(a, cx, cy, fl, acc, sx):
    for ox in (-0.16, 0.16): mbox(a, (0.03, 0.52, 0.03), T(cx + ox, cy, fl + 0.03), "BS_GunMetal")    # trilhos
    mbox(a, (0.40, 0.42, 0.08), T(cx, cy, fl + 0.07), "BS_CarTrim")
    Mc = frame((cx, cy, fl + 0.15), rx=-6)                                                            # assento
    mbox(a, (0.30, 0.46, 0.08), Mc, "BS_CarSeatInsert")
    mbox(a, (0.46, 0.08, 0.10), Mc @ T(0, -0.24, 0.0), "BS_CarSeat")
    for s2 in (-1, 1): mbox(a, (0.09, 0.50, 0.12), Mc @ T(s2 * 0.195, 0, 0.02) @ Matrix.Rotation(math.radians(-12 * s2), 4, 'Y'), "BS_CarSeat")
    Mb = frame((cx, cy + 0.27, fl + 0.47), rx=-14)                                                   # encosto
    mbox(a, (0.30, 0.10, 0.54), Mb @ T(0, 0.0, 0), "BS_CarSeatInsert")
    mbox(a, (0.30, 0.06, 0.56), Mb @ T(0, 0.06, 0), "BS_CarSeat")
    for s2 in (-1, 1):
        mbox(a, (0.10, 0.15, 0.56), Mb @ T(s2 * 0.19, -0.01, 0) @ Matrix.Rotation(math.radians(-15 * s2), 4, 'Z'), "BS_CarSeat")
        mbox(a, (0.03, 0.004, 0.50), Mb @ T(s2 * 0.07, -0.052, 0), acc)                                # faixas
    mbox(a, (0.44, 0.13, 0.08), Mb @ T(0, 0.0, 0.30), "BS_CarSeat")                                  # ombros
    for s2 in (-1, 1): mbox(a, (0.02, 0.02, 0.08), Mb @ T(s2 * 0.07, 0.01, 0.37), "BS_GunMetal")
    mbox(a, (0.26, 0.10, 0.15), Mb @ T(0, 0.01, 0.47), "BS_CarSeat")                                 # encosto de cabeca
    mbox(a, (0.16, 0.004, 0.09), Mb @ T(0, -0.04, 0.47), "BS_CarSeatInsert")
    mbox(a, (0.10, 0.05, 0.02), Mb @ T(0, 0.05, -0.22), "BS_GunMetal")                                # alavanca do encosto

def door_card(a, sx, C, dy, acc, rear=False):
    x, (y0, y1) = C["door_x"], dy; fl = C["floor"]
    L = y1 - y0; yc = (y0 + y1) / 2; belt = C["belt"]; k = L / 1.53     # detalhes proporcionais ao comprimento
    mbox(a, (0.03, L, belt - 0.04 - fl - 0.10), T(sx * x, yc, (belt - 0.04 + fl + 0.10) / 2), "BS_CarDash")
    mbox(a, (0.07, L, 0.05), T(sx * (x - 0.01), yc, belt - 0.025), "BS_CarInterior")
    mbox(a, (0.004, L - 0.06, 0.012), T(sx * (x - 0.017), yc, belt - 0.09), acc)
    mbox(a, (0.09, 0.50 * k, 0.05), T(sx * (x - 0.045), yc + 0.06 * k, fl + 0.34), "BS_CarSeat")              # apoio de braco
    mbox(a, (0.05, 0.40 * k, 0.08), T(sx * (x - 0.025), yc + 0.06 * k, fl + 0.30), "BS_CarDash")
    mbox(a, (0.05, 0.08, 0.012), T(sx * (x - 0.05), yc - 0.16 * k, fl + 0.37), "BS_CarTrim")             # botoes do vidro
    for k in (-1, 1): mbox(a, (0.014, 0.02, 0.008), T(sx * (x - 0.05 + 0.012 * k), yc - 0.16 * k, fl + 0.378), "BS_GunMetal")
    mbox(a, (0.025, 0.16, 0.035), T(sx * (x - 0.035), yc - 0.32 * k, fl + 0.44), "BS_GunMetal")         # puxador
    mbox(a, (0.02, 0.07, 0.025), T(sx * (x - 0.018), yc - 0.52 * k, fl + 0.46), "BS_GunMetal")          # abertura
    Ms = frame((sx * (x - 0.016), yc - 0.48 * k, fl + 0.17), rz=90)
    disc(a, Ms, 0.075 * min(1.0, k * 1.4), -0.006, 0.006, "BS_CarTrim", sides=12)                                        # alto-falante
    disc(a, Ms, 0.03, 0.006, 0.016, "BS_GunMetal", sides=8)
    mbox(a, (0.04, 0.55 * k, 0.10), T(sx * (x - 0.03), yc + 0.15 * k, fl + 0.14), "BS_CarInterior")         # porta-mapas

def face_lining_inward(ob, center_z=0.8):
    """Depois do build (que recalcula normais para fora), vira o revestimento interno para dentro da cabine."""
    me = ob.data
    idx = next((i for i, m in enumerate(me.materials) if m and m.name.startswith("BS_CarLining")), None)
    if idx is None: return
    bm = bmesh.new(); bm.from_mesh(me)
    flip = []
    for f in bm.faces:
        if f.material_index != idx: continue
        c = f.calc_center_median()
        if f.normal.dot(Vector((c.x, 0.0, c.z - center_z))) > 0: flip.append(f)
    bmesh.ops.reverse_faces(bm, faces=flip)
    bm.to_mesh(me); bm.free()

def generate_vehicles():
    sc = export_scene(); out = {}
    for fn in (car_gt, car_wheel):
        clear_scene(sc)
        a = fn(); kids = a.build(sc); tris = a.tris
        if a.name == "BS_CarGT": face_lining_inward(kids[0])
        for p in getattr(a, "parts", []):
            pk = p.build(sc); ob = pk[0]
            if p.name.startswith("Door_"): face_lining_inward(ob)
            ob.data.transform(Matrix.Translation(-p.pivot)); ob.location = p.pivot
            ob.parent = kids[0]; kids += pk; tris += p.tris
        export(kids, a.name + ".fbx", sc, subdir=SUB); out[a.name] = tris
    return out
