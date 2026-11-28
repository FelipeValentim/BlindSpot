"""
Blindspot - Armas v3 (escala real) com pontos de empunhadura para o IK da Unity e pecas moveis para a recarga.
Empties exportados: Muzzle, Grip_R (palma da mao direita), Grip_L (palma da mao de apoio),
                    Bolt (alavanca/ferrolho que a mao de apoio puxa), Port (janela de carga da shotgun).
Sub-objetos (filhos do corpo da arma, animados pelo PlayerWeaponRig): Mag (carregador), Slide (ferrolho da pistola),
Pump (telha da shotgun). O pivo de cada peca fica na origem da arma; a Unity usa o centro dos bounds.
Convencao: cano para -Y (vira +Z na Unity), +Z para cima, +X = esquerda.
"""
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))

def part(a, name):
    """Peca movel exportada como objeto separado (filho do corpo)."""
    p = Asset(name)
    if not hasattr(a, "parts"): a.parts = []
    a.parts.append(p)
    return p

def pistol():                     # ~19 cm (Glock 17)
    a = Asset("BS_Pistol")
    s = part(a, "Slide")
    s.profile([(-0.175,0.045),(0.03,0.045),(0.03,0.088),(-0.155,0.088),(-0.175,0.074)], 0.027, "BS_GunMetal")
    for i in range(4): s.box((0.029,0.004,0.03),(0,0.0+i*0.008,0.068),"BS_GunDark")       # serrilhado
    s.box((0.029,0.03,0.012),(0,-0.06,0.088),"BS_GunDark")                                # janela de ejecao
    s.box((0.006,0.012,0.012),(0,-0.16,0.094),"BS_Brass"); s.box((0.02,0.01,0.012),(0,0.02,0.094),"BS_GunDark")
    a.profile([(-0.15,0.014),(0.025,0.014),(0.025,0.046),(-0.15,0.046)], 0.025, "BS_GunDark")
    a.profile([(-0.15,0.014),(-0.1,0.014),(-0.1,0.0),(-0.15,0.0)], 0.02, "BS_GunDark", bevel=0.002)
    a.profile([(-0.004,0.016),(0.032,0.016),(0.058,-0.092),(0.016,-0.1),(0.002,-0.06)], 0.03, "BS_GunDark")
    for i in range(3): a.box((0.031,0.012,0.004),(0,0.03+i*0.007,-0.02-i*0.022),"BS_GunMetal")  # textura da empunhadura
    a.profile([(-0.052,0.016),(-0.004,0.016),(-0.004,-0.004),(-0.016,-0.018),(-0.052,-0.018),(-0.058,0.0)], 0.012, "BS_GunDark", bevel=0.002)
    m = part(a, "Mag")
    m.profile([(0.006,0.0),(0.026,0.0),(0.05,-0.095),(0.018,-0.1)], 0.022, "BS_GunMetal", bevel=0.002)
    m.profile([(0.014,-0.1),(0.06,-0.092),(0.062,-0.104),(0.012,-0.112)], 0.032, "BS_GunMetal", bevel=0.002)
    m.box((0.01,0.012,0.006),(0,0.016,0.004),"BS_Brass")                                   # cartucho no topo
    a.empty("Muzzle", (0,-0.18,0.066))
    a.empty("Grip_R", (0,0.03,-0.035))
    a.empty("Grip_L", (0.026,0.042,-0.05))       # mao de apoio envolve a do gatilho por baixo/esquerda (nao sobreposta)
    a.empty("Bolt", (0,0.01,0.075))
    return a

def smg():                        # ~47 cm com coronha dobrada (Uzi)
    a = Asset("BS_SMG")
    a.profile([(-0.2,0.02),(0.12,0.02),(0.12,0.1),(-0.18,0.1),(-0.2,0.085)], 0.054, "BS_GunMetal", bevel=0.005)
    for i in range(5): a.box((0.056,0.008,0.006),(0,-0.14+i*0.05,0.1),"BS_GunDark")
    a.profile([(-0.2,0.0),(-0.12,0.0),(-0.12,0.02),(-0.2,0.02)], 0.05, "BS_GunDark")
    a.tube((0,-0.2,0.062),(0,-0.29,0.062), 0.013, "BS_GunDark", sides=8)
    a.tube((0,-0.27,0.062),(0,-0.3,0.062), 0.018, "BS_GunMetal", sides=8)
    a.profile([(-0.02,0.02),(0.028,0.02),(0.038,-0.175),(-0.012,-0.175)], 0.037, "BS_GunDark", bevel=0.004)
    m = part(a, "Mag")
    m.profile([(-0.004,0.0),(0.02,0.0),(0.03,-0.175),(-0.006,-0.175)], 0.026, "BS_GunMetal", bevel=0.002)
    m.profile([(-0.012,-0.175),(0.038,-0.175),(0.04,-0.19),(-0.014,-0.19)], 0.041, "BS_GunMetal", bevel=0.002)
    a.profile([(-0.07,0.02),(-0.02,0.02),(-0.02,0.0),(-0.035,-0.025),(-0.07,-0.025)], 0.012, "BS_GunDark", bevel=0.002)
    a.profile([(0.12,0.08),(0.33,0.065),(0.33,0.05),(0.12,0.064)], 0.05, "BS_GunDark", bevel=0.002)
    a.profile([(0.3,-0.01),(0.335,-0.01),(0.335,0.075),(0.3,0.075)], 0.056, "BS_GunDark", bevel=0.003)
    a.tube((-0.03,0.12,0.07),(0.03,0.12,0.07), 0.014, "BS_GunMetal", sides=6)
    a.profile([(-0.2,-0.03),(-0.1,-0.03),(-0.1,0.0),(-0.2,0.0)], 0.046, "BS_GunDark", bevel=0.004)    # guarda-mao inferior
    a.box((0.012,0.03,0.018),(0,-0.04,0.108),"BS_Brass",bevel=0.003)                                  # manivela de armar
    a.box((0.008,0.012,0.022),(0,-0.17,0.11),"BS_GunDark")
    a.box((0.058,0.02,0.01),(0,0.06,0.1),"BS_GunDark")                                               # alca de mira
    a.box((0.004,0.05,0.004),(0.028,-0.08,0.06),"BS_GunDark")                                        # ponto de sling
    a.empty("Muzzle", (0,-0.31,0.062))
    a.empty("Grip_R", (0,0.008,-0.06))
    a.empty("Grip_L", (0,-0.155,-0.02))
    a.empty("Bolt", (0,-0.04,0.118))
    return a

def shotgun():                    # ~96 cm (pump-action)
    a = Asset("BS_Shotgun")
    a.profile([(-0.1,0.02),(0.1,0.02),(0.1,0.085),(-0.08,0.085),(-0.1,0.075)], 0.05, "BS_GunMetal", bevel=0.005)
    a.box((0.052,0.06,0.025),(0,-0.0,0.06),"BS_GunDark")
    a.box((0.054,0.08,0.012),(0,0.0,0.02),"BS_GunDark")                                         # janela de carga
    a.tube((0,-0.1,0.066),(0,-0.6,0.066), 0.017, "BS_GunDark", sides=8)                    # cano
    a.tube((0,-0.1,0.032),(0,-0.5,0.032), 0.015, "BS_GunDark", sides=8)                    # tubo do carregador
    a.tube((0,-0.49,0.032),(0,-0.52,0.032), 0.019, "BS_GunMetal", sides=8)
    for y in (-0.45, -0.18): a.loft([((0,y-0.008,0.05),.024,.04),((0,y+0.008,0.05),.024,.04)], "BS_GunMetal", sides=8)  # bracadeiras
    p = part(a, "Pump")
    p.profile([(-0.37,0.004),(-0.21,0.004),(-0.2,0.052),(-0.38,0.052)], 0.058, "BS_Wood", bevel=0.006)   # telha (pump)
    for i in range(4): p.box((0.061,0.006,0.03),(0,-0.345+i*0.04,0.028),"BS_CrateFrame")
    a.profile([(0.09,0.083),(0.33,0.056),(0.35,0.045),(0.35,-0.06),(0.3,-0.064),(0.15,-0.01),(0.09,0.02)], 0.044, "BS_Wood", bevel=0.006)
    a.profile([(0.33,0.05),(0.36,0.05),(0.36,-0.066),(0.33,-0.066)], 0.048, "BS_GunDark", bevel=0.003)   # soleira
    a.profile([(-0.04,0.02),(0.02,0.02),(0.02,0.0),(0.0,-0.025),(-0.04,-0.025)], 0.012, "BS_GunDark", bevel=0.002)
    for i in range(4): a.box((0.012,0.03,0.014),(0.03,0.02+i*0.035,0.05),"BS_BarrelRed",bevel=0.002)   # porta-cartuchos
    a.box((0.008,0.01,0.01),(0,-0.59,0.088),"BS_Brass")
    a.empty("Muzzle", (0,-0.61,0.066))
    a.empty("Grip_R", (0,0.12,0.005))
    a.empty("Grip_L", (0,-0.22,0.0))          # parte de tras da telha (alcance do braco)
    a.empty("Port", (0,-0.01,0.0))
    return a

def rifle():                      # ~92 cm (fuzil de assalto, carregador curvo)
    a = Asset("BS_Rifle")
    a.profile([(-0.12,0.02),(0.14,0.02),(0.14,0.092),(-0.1,0.092),(-0.12,0.08)], 0.05, "BS_GunMetal", bevel=0.005)  # caixa da culatra
    a.box((0.032,0.22,0.012),(0,0.0,0.098),"BS_GunDark")                                                   # trilho
    for i in range(6): a.box((0.034,0.008,0.006),(0,-0.09+i*0.036,0.106),"BS_GunDark")
    a.box((0.02,0.03,0.03),(0,0.1,0.118),"BS_GunDark",bevel=0.003)                                        # alça de mira
    a.profile([(-0.43,0.028),(-0.12,0.028),(-0.12,0.09),(-0.41,0.086),(-0.43,0.076)], 0.058, "BS_Wood", bevel=0.006)  # guarda-mão
    for i in range(3): a.box((0.06,0.05,0.006),(0,-0.36+i*0.08,0.058),"BS_CrateFrame")
    a.tube((0,-0.43,0.062),(0,-0.6,0.062), 0.012, "BS_GunDark", sides=8)                                  # cano
    a.tube((0,-0.12,0.098),(0,-0.36,0.098), 0.009, "BS_GunMetal", sides=6)                                # tubo de gás
    a.tube((0,-0.58,0.062),(0,-0.64,0.062), 0.017, "BS_GunMetal", sides=8)                                # quebra-chamas
    a.box((0.01,0.014,0.05),(0,-0.55,0.1),"BS_GunDark")                                                   # massa de mira
    m = part(a, "Mag")
    m.profile([(-0.095,0.02),(-0.035,0.02),(-0.015,-0.1),(-0.05,-0.18),(-0.11,-0.16),(-0.1,-0.06)], 0.034, "BS_GunDark", bevel=0.004)  # carregador curvo
    for i in range(3): m.box((0.036,0.006,0.012),(0,-0.06-i*0.025,-0.03-i*0.04),"BS_GunMetal")          # nervuras
    a.box((0.04,0.07,0.02),(0,-0.065,0.028),"BS_GunMetal",bevel=0.003)                                   # boca do carregador
    a.profile([(0.045,0.02),(0.095,0.02),(0.125,-0.1),(0.08,-0.112),(0.058,-0.04)], 0.032, "BS_GunDark", bevel=0.004)  # empunhadura
    a.profile([(-0.01,0.02),(0.05,0.02),(0.05,0.0),(0.035,-0.022),(-0.01,-0.022)], 0.012, "BS_GunDark", bevel=0.002)  # guarda-mato
    a.profile([(0.14,0.086),(0.42,0.07),(0.44,0.06),(0.44,-0.075),(0.4,-0.08),(0.24,-0.005),(0.14,0.03)], 0.044, "BS_Wood", bevel=0.006)  # coronha
    a.profile([(0.43,0.064),(0.46,0.064),(0.46,-0.082),(0.43,-0.082)], 0.048, "BS_GunDark", bevel=0.003)  # soleira
    a.box((0.012,0.04,0.014),(0.03,-0.02,0.07),"BS_Brass",bevel=0.002)                                    # alavanca de manejo
    a.box((0.004,0.05,0.004),(-0.03,0.3,0.03),"BS_GunDark")                                               # ponto de sling
    a.empty("Muzzle", (0,-0.65,0.062))
    a.empty("Grip_R", (0,0.085,-0.04))
    a.empty("Grip_L", (0,-0.17,0.012))        # inicio do guarda-mao (alcance do braco)
    a.empty("Bolt", (0.04,-0.02,0.07))
    return a

# ================================================================================ metralhadora leve "Martelo"
# Desenho proprio (nenhuma arma real nem de filme). Todas as medidas em bs_lmg_cotas.py; etapas do super prompt low poly
# (E1 blockout, E2 facetas, E3 detalhes...) ligadas pelo parametro stage. Verificacao/renders: bs_lmg_checks.py.
_cotas = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lmg_cotas.py"
exec(compile(open(_cotas, encoding="utf-8").read(), _cotas, "exec"))
PALETTE.update({"BS_Camo1": (0.33, 0.36, 0.22), "BS_Camo2": (0.22, 0.24, 0.15),   # oliva do Lobo (ja no Palette do builder)
                "BS_Lips": (0.55, 0.32, 0.28)})                                       # ponta de cobre dos cartuchos (= cartucheira do Lobo)

# ---- pecas com RECESSOS de verdade: montadas num bmesh temporario, cortadas (bisect), afundadas e coladas no Asset ----
def _tmp_closed(L, R, bevel):
    bm = bmesh.new(); Lv = [bm.verts.new(p) for p in L]; Rv = [bm.verts.new(p) for p in R]; n = len(L)
    bm.faces.new(Lv); bm.faces.new(list(reversed(Rv)))
    for i in range(n):
        j = (i + 1) % n; bm.faces.new((Lv[i], Rv[i], Rv[j], Lv[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm

def tmp_profile(pts, w, bevel=0.0):
    h = w / 2
    return _tmp_closed([(-h, y, z) for y, z in pts], [(h, y, z) for y, z in pts], bevel)

def tmp_prism(sec, y0, y1, bevel=0.0):
    return _tmp_closed([(x, y0, z) for x, z in sec], [(x, y1, z) for x, z in sec], bevel)

def recess(bm, regions, depth, margin=0.001):
    """Afunda regioes de faces: regiao = (normal, (y0, y1), (z0, z1) ou None). Corta a malha nos limites (bisect),
    escolhe as faces com essa normal e centro dentro da regiao, insete a borda (margin) e empurra o miolo para dentro
    (depth). Devolve as faces do FUNDO (para pintar de escuro)."""
    for idx in (1, 2):
        cuts = sorted({c for r in regions if r[idx] for c in r[idx]})
        for c in cuts:
            co = [0, 0, 0]; co[idx] = c; no = [0, 0, 0]; no[idx] = 1
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    bm.normal_update()
    sel = []
    for f in bm.faces:
        c = f.calc_center_median()
        for n, yr, zr in regions:
            if f.normal.dot(Vector(n).normalized()) < 0.97: continue
            if not (min(yr) < c.y < max(yr)): continue
            if zr and not (min(zr) < c.z < max(zr)): continue
            sel.append(f); break
    norms = {f: f.normal.copy() for f in sel}
    bmesh.ops.inset_individual(bm, faces=sel, thickness=margin, depth=0.0, use_even_offset=True)
    for f in sel:
        for v in f.verts: v.co -= norms[f] * depth
    return set(sel)

def merge(a, bm, m, dark=(), dark_m="BS_GunDark"):
    vm = {v: a.bm.verts.new(v.co) for v in bm.verts}; main, low = [], []
    for f in bm.faces:
        nf = a.bm.faces.new([vm[v] for v in f.verts]); (low if f in dark else main).append(nf)
    a._paint(main, m)
    if low: a._paint(low, dark_m)
    bm.free(); return main + low

def bezier2(p0, c, p2, t):
    u = 1 - t
    return tuple(u * u * p0[i] + 2 * u * t * c[i] + t * t * p2[i] for i in range(2))

def lmg_belt(m, d):
    """Fita de cartuchos: sai da caixa, sobe pelo lado esquerdo e entra na boca da fita. Cada cartucho: estojo de latao
    sextavado + ponta de cobre conica + elo escuro (presilha) girado na tangente da curva."""
    n = d["n"]; r = d["r"]; pts = [bezier2(d["p0"], d["c"], d["p2"], i / (n - 1)) for i in range(n)]
    for i, (x, z) in enumerate(pts):
        a_, b_ = pts[max(i - 1, 0)], pts[min(i + 1, n - 1)]
        ang = math.degrees(math.atan2(-(b_[1] - a_[1]), b_[0] - a_[0]))
        # estojo + ponta numa casca so (E5: dois tubos encostados deixavam tampas internas nao-manifold)
        fs = m.loft([((x, d["case_y"][0], z), r, r), ((x, d["case_y"][1], z), r, r), ((x, d["tip_y"], z), r * 0.35, r * 0.35)],
                    "BS_Brass", sides=6)
        m._paint([f for f in fs if f.calc_center_median().y < d["case_y"][1] - 1e-4], d["tip_mat"])
        m.box((0.0125, 0.012, 0.0125), (x, d["clip_y"], z), "BS_GunDark", rot=(0, ang, 0))

def prism(a, sec, y0, y1, m, bevel=0.0):
    """Extruda uma secao (lista de (x, z), sentido anti-horario visto de -Y) de y0 a y1. Corpo fechado."""
    F = [a.bm.verts.new((x, y0, z)) for x, z in sec]; B = [a.bm.verts.new((x, y1, z)) for x, z in sec]
    n = len(sec); faces = [a.bm.faces.new(F), a.bm.faces.new(list(reversed(B)))]
    for i in range(n):
        j = (i + 1) % n; faces.append(a.bm.faces.new((F[i], F[j], B[j], B[i])))
    bmesh.ops.recalc_face_normals(a.bm, faces=faces)
    if bevel > 0:
        edges = list({e for f in faces for e in f.edges})
        res = bmesh.ops.bevel(a.bm, geom=edges, offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
        faces = [f for f in set(faces) | set(res.get("faces", [])) if f.is_valid]
    a._paint(faces, m); return faces

def oct_sec(ztop, zbot, hw, c, cb=None):
    """Secao octogonal (retangulo com as quinas chanfradas: c em cima, cb embaixo), anti-horario visto de -Y."""
    cb = c if cb is None else cb
    return [(hw, zbot + cb), (hw, ztop - c), (hw - c, ztop), (-hw + c, ztop), (-hw, ztop - c), (-hw, zbot + cb),
            (-hw + cb, zbot), (hw - cb, zbot)]

def section_loft(a, stations, m):
    """Casca por secoes ao longo de Y (lofts de pecas duras): stations = [(y, topo, base, meia-largura, chanfro)].
    Mesma contagem de pontos por secao -> facetas seguem as linhas de desenho (quinas e chanfros continuos)."""
    rings = [[a.bm.verts.new((x, st[0], z)) for x, z in oct_sec(*st[1:])] for st in stations]
    faces = []
    for A, Bv in zip(rings, rings[1:]):
        n = len(A)
        for i in range(n):
            j = (i + 1) % n; faces.append(a.bm.faces.new((A[i], A[j], Bv[j], Bv[i])))
    faces += [a.bm.faces.new(rings[0]), a.bm.faces.new(list(reversed(rings[-1])))]
    bmesh.ops.recalc_face_normals(a.bm, faces=faces)
    a._paint(faces, m); return faces

def hex_sec(r, cz, flat_top=True):
    """Sextavado de raio r (ao vertice) centrado em (0, cz); flat_top = faces planas em cima e embaixo."""
    off = 0.0 if flat_top else math.pi / 6
    return [(r * math.cos(off + k * math.pi / 3), cz + r * math.sin(off + k * math.pi / 3)) for k in range(6)]

def lmg(stage="E1"):              # ~1,2 m, alimentada por fita (caixa de 100 tiros)
    L = LMG; D = DETAIL; a = Asset("BS_LMG"); a.profile_fix = True
    e3 = stage >= "E3"
    bev = 0.0 if stage == "E1" else None          # E1 = blockout: perfis sem chanfro
    def B(v): return 0.0 if bev == 0.0 else v
    def prof(owner, key, bevel=0.004):
        d = L[key]; owner.profile(d["pts"], d["w"], d["mat"], bevel=B(bevel))
    BEV = {"receiver": 0.006, "receiver_up": 0.006, "receiver_lo": 0.005, "rear_sight": 0.002, "grip": 0.007, "guard": 0.002, "butt": 0.004, "handguard": 0.009, "stock": 0.005}
    body = ("receiver",) if stage == "E1" else ("receiver_lo",) if e3 else ("receiver_up", "receiver_lo")
    for k in body + ("grip", "butt", "handguard"):
        prof(a, k, BEV[k])
    if not e3: prof(a, "guard", BEV["guard"]); prof(a, "rear_sight", BEV["rear_sight"])
    if stage == "E1": prof(a, "stock", BEV["stock"])
    else: section_loft(a, L["stock_sec"], L["stock"]["mat"])      # E2: coronha por secoes
    sh = L["shroud"]; h = L["hider"]
    if e3:
        # caixa de cima com janela de ejecao (dir.), boca da fita (esq.) e sulco de alivio nos 2 lados
        ru = L["receiver_up"]; bm = tmp_profile(ru["pts"], ru["w"], BEV["receiver_up"])
        low = recess(bm, [(D["port"]["n"], D["port"]["y"], D["port"]["z"])], D["port"]["depth"])
        low |= recess(bm, [(D["feed"]["n"], D["feed"]["y"], D["feed"]["z"])], D["feed"]["depth"])
        g = D["groove"]; recess(bm, [((1, 0, 0), g["y"], g["z"]), ((-1, 0, 0), g["y"], g["z"])], g["depth"])
        merge(a, bm, ru["mat"], low, "BS_GunMetal")          # fundo da janela/boca: metal mais claro (corpo ja e GunDark)
        # camisa sextavada com 4 janelas de cada lado (fundo escuro)
        ss = D["shroud_slots"]; bm = tmp_prism(hex_sec(sh["r"], BORE_Z), sh["y"][0], sh["y"][1], 0.003)
        nrm = [(math.cos(math.radians(30)), 0, 0.5), (-math.cos(math.radians(30)), 0, 0.5)]
        low = recess(bm, [(n, yr, None) for n in nrm for yr in ss["y"]], ss["depth"], ss["margin"])
        merge(a, bm, sh["mat"], low)
        # quebra-chamas octogonal com 4 fendas
        hs = D["hider_slots"]; r = hs["r"]
        sec = [(r * math.cos(math.radians(22.5 + 45 * k)), BORE_Z + r * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]
        bm = tmp_prism(sec, h["y"][0], h["y"][1], 0.0015)
        diag = [(math.cos(math.radians(45 + 90 * k)), 0, math.sin(math.radians(45 + 90 * k))) for k in range(4)]
        low = recess(bm, [(n, hs["y"], None) for n in diag], hs["depth"], hs["margin"])
        merge(a, bm, h["mat"], low)
        # guarda-mato vazado (frente + barra de baixo) e gatilho
        a.box((0.012, 0.008, 0.031), (0, -0.006, -0.0155), "BS_GunDark", bevel=0.0015)   # termina DENTRO da barra (E5)
        a.box((0.012, 0.064, 0.007), (0, 0.0215, -0.0315), "BS_GunDark", bevel=0.0015)
        a.profile([(0.012, 0.0), (0.02, 0.0), (0.023, -0.012), (0.017, -0.023), (0.013, -0.021)], 0.006, "BS_GunMetal", bevel=0.001)
        # detalhes da caixa: dobradica da tampa, guia da fita, rebites
        hy, hz = EMPTIES["Cover_Hinge"][1], EMPTIES["Cover_Hinge"][2]
        a.tube((-0.034, hy, hz), (0.034, hy, hz), 0.0065, "BS_GunMetal", sides=6)        # pino passa 3 mm da tampa (E5)
        a.box((0.01, 0.075, 0.006), (0.037, -0.0725, 0.109), "BS_GunMetal", bevel=0.0015)
        for x, y, z in D["rivets"]:
            for s_ in (1, -1): a.box((0.004, 0.007, 0.007), (s_ * x, y, z), "BS_GunMetal")
        # bucha na boca da camisa, anel da massa de mira
        a.tube((0, sh["y"][1], BORE_Z), (0, sh["y"][1] - 0.012, BORE_Z), 0.019, "BS_GunDark", sides=8)
        fs0 = L["front_sight"]["y"]; a.tube((0, fs0 + 0.007, BORE_Z), (0, fs0 - 0.007, BORE_Z), 0.016, "BS_GunDark", sides=8)
    else:
        # camisa sextavada (faces planas em cima: base da alca e da massa de mira)
        prism(a, hex_sec(sh["r"], BORE_Z), sh["y"][0], sh["y"][1], sh["mat"], bevel=B(0.003))
        a.tube((0, h["y"][0], BORE_Z), (0, h["y"][1], BORE_Z), h["r"], h["mat"], sides=8)
    br = L["barrel"]; a.tube((0, br["y"][0], BORE_Z), (0, br["y"][1], BORE_Z), br["r"], br["mat"], sides=8)
    fs = L["front_sight"]
    a.profile([(fs["y"] - 0.012, BORE_Z + 0.008), (fs["y"] + 0.012, BORE_Z + 0.008), (fs["y"] + 0.004, fs["top"]),
               (fs["y"] - 0.004, fs["top"])], 0.008, fs["mat"], bevel=B(0.001))
    ha = L["handle"]; y0, y1 = ha["y"]; top = ha["top"]
    xb, xt = ha["x_base"], ha["x_top"]
    # base da perna: na face de cima-esquerda do sextavado (entre o vertice lateral x=r e a quina de cima x=r/2), 4 mm embutida
    zb = BORE_Z + sh["r"] * math.sin(math.pi / 3) * (sh["r"] - xb) / (sh["r"] / 2) - 0.004
    lean = math.degrees(math.atan2(xt - xb, top - zb)); leg = math.hypot(xt - xb, top - zb)
    for y in (y0, y1):                                                     # pernas da alca, inclinadas para fora (esquerda)
        a.box((0.012, 0.016, leg), ((xb + xt) / 2, y, (zb + top) / 2), ha["mat"], rot=(0, lean, 0), bevel=B(0.0015))
    a.box((0.022, abs(y1 - y0) + 0.026, 0.022), (xt, (y0 + y1) / 2, top + 0.006), ha["grip_mat"], bevel=B(0.003))
    bp = L["bipod"]                                                        # bipe dobrado sob a camisa
    for s in (1, -1):
        a.box((0.008, abs(bp["y"][1] - bp["y"][0]), 0.008), (s * bp["spread"], (bp["y"][0] + bp["y"][1]) / 2, bp["z"]), bp["mat"])
        if e3: a.box((0.014, 0.012, 0.012), (s * bp["spread"], bp["y"][1] + 0.006, bp["z"] - 0.002), "BS_GunDark", bevel=0.002)   # sapata
    a.box((0.06, 0.02, 0.02), (0, bp["y"][0] - 0.005, BORE_Z - sh["r"] + 0.006), bp["mat"], bevel=B(0.002))   # abracadeira
    c = L["charger"]; a.box((0.02, 0.04, 0.016), c["pos"], c["mat"], bevel=B(0.002))
    # ---- pecas moveis ----
    cv = part(a, "Cover"); cv.profile_fix = True; d = L["cover"]; cv.profile(d["pts"], d["w"], d["mat"], bevel=B(0.006))
    if e3:
        rs = L["rear_sight"]; cv.profile(rs["pts"], rs["w"], rs["mat"], bevel=0.002)             # alca de mira vai NA tampa
        cv.box((0.026, 0.008, 0.014), (0, 0.109, 0.131), "BS_GunMetal", bevel=0.0015)          # trava traseira da tampa
    m = part(a, "Mag"); m.profile_fix = True; bx = L["box"]
    bw, bl, bh = bx["w"], bx["y"][1] - bx["y"][0], bx["z"][1] - bx["z"][0]; byc = (bx["y"][0] + bx["y"][1]) / 2
    m.box((bw, bl, bh), (bx["x"], byc, (bx["z"][0] + bx["z"][1]) / 2), bx["mat"], bevel=B(0.006))
    if e3:
        m.box((bw + 0.006, bl + 0.006, 0.012), (bx["x"], byc, bx["z"][1] - 0.008), bx["mat"], bevel=0.003)      # aba da tampa
        for z in (-0.06, -0.105): m.box((bw + 0.004, bl + 0.004, 0.006), (bx["x"], byc, z), bx["mat"], bevel=0.0015)  # nervuras
        m.box((0.022, 0.008, 0.026), (bx["x"], bx["y"][0] - 0.003, bx["z"][1] - 0.03), "BS_GunMetal", bevel=0.0015)  # fecho (1 mm embutido)
        lmg_belt(m, D["belt_path"])
    else:
        # fita (E1/E2: faixa unica) saindo do topo da caixa, lado esquerdo, ate a janela de alimentacao
        m.box((0.014, 0.05, 0.11), (0.052, -0.075, 0.045), L["belt"]["mat"], rot=(-25, 0, 0))
    for n, loc in EMPTIES.items(): a.empty(n, loc)
    return a

def export_lmg(stage="E5"):
    """Exporta so a Martelo (Models/BS_LMG.fbx): corpo + Cover + Mag como filhos DIRETOS da raiz, mais os empties."""
    sc = export_scene(); clear_scene(sc)
    a = lmg(stage); kids = a.build(sc); tris = a.tris
    for p in a.parts:
        pk = p.build(sc); pk[0].parent = kids[0]; kids += pk; tris += p.tris
    export(kids, "BS_LMG.fbx", sc)
    return {"BS_LMG": tris}

def generate_weapons():
    sc = export_scene(); out = {}
    for fn, file in ((pistol, "BS_Pistol.fbx"), (smg, "BS_SMG.fbx"), (shotgun, "BS_Shotgun.fbx"), (rifle, "BS_Rifle.fbx")):
        clear_scene(sc)
        a = fn(); kids = a.build(sc); tris = a.tris
        for p in getattr(a, "parts", []):
            pk = p.build(sc); pk[0].parent = kids[0]; kids += pk; tris += p.tris
        export(kids, file, sc); out[a.name] = tris
    out.update(export_lmg())
    return out
