"""
Blindspot - CENÁRIO v2: vegetação, pedras e madeira caída (super prompt low poly; substitui os pinheiros/arbustos/grama/
pedras de bs_environment.py). Tudo paramétrico pelas cotas de bs_veg_cotas.py; cada variação = semente própria.
Uso (Blender > Scripting ou blender -b):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_vegetation.py", encoding="utf-8").read())
    generate_vegetation()            # exporta Models/Vegetation/*.fbx      (snow=True -> *_Snow.fbx)
Convenção: frente = -Y, +Z para cima, 1 un = 1 m, PIVÔ NO CHÃO (o vento do shader pesa pela altura acima do pivô).
Cor: 3 tons por elemento (sombra/médio/luz), escolhidos pela NORMAL da face (paint_by_normal) ou pela camada.
"""
import os, math, random
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))
_cot = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_veg_cotas.py"
exec(compile(open(_cot, encoding="utf-8").read(), _cot, "exec"))
import bmesh
from mathutils import Vector, Matrix

SUB = "Vegetation"
STAGE = "E2"          # E1 = blockout (sem detalhes); E2+ = facetas e detalhes (raízes, musgo, estrato, frutos)
SNOW = False
PALETTE.update(NEW_COLORS)
PALETTE.update({"BS_Snow": (0.86, 0.89, 0.93), "BS_Snow2": (0.80, 0.84, 0.89), "BS_PineFrost": (0.15, 0.23, 0.21),
                "BS_PineFrost2": (0.20, 0.28, 0.26), "BS_BushFrost": (0.31, 0.35, 0.32), "BS_GrassDry": (0.58, 0.52, 0.38),
                "BS_GrassDry2": (0.67, 0.61, 0.46), "BS_Ice": (0.68, 0.80, 0.88)})

def det(): return STAGE >= "E2"

# ------------------------------------------------------------------------------------------------ helpers de malha
def faces_of(a, verts):
    return list({f for v in verts for f in v.link_faces})

def paint_by_normal(a, faces, dark, mid, light, lo=-0.15, hi=0.55):
    """3 tons pela inclinação da face: virada para baixo = sombra, de lado = médio, para cima = luz."""
    for f in faces:
        f.normal_update()
    lo_f = [f for f in faces if f.normal.z < lo]; hi_f = [f for f in faces if f.normal.z > hi]
    mid_f = [f for f in faces if lo <= f.normal.z <= hi]
    if lo_f: a._paint(lo_f, dark)
    if mid_f: a._paint(mid_f, mid)
    if hi_f: a._paint(hi_f, light)

def fan(a, center, ring, m, flip=False):
    c = a.bm.verts.new(center); out = []
    n = len(ring)
    for i in range(n):
        j = (i + 1) % n
        out.append(a.bm.faces.new((c, ring[j], ring[i]) if flip else (c, ring[i], ring[j])))
    a._paint(out, m); return out

def band(a, r0, r1, m=None):
    out = []; n = len(r0)
    for i in range(n):
        j = (i + 1) % n
        out.append(a.bm.faces.new((r0[i], r0[j], r1[j], r1[i])))
    if m: a._paint(out, m)
    return out

def ground(a, target=-0.05):
    """Assenta o asset: desloca tudo para a base ficar em `target` (embutida no chão, sem flutuar nem sobrar embaixo)."""
    zmin = min(v.co.z for v in a.bm.verts)
    for v in a.bm.verts: v.co.z += target - zmin

def hull_rock(a, center, size, seed, npts=16, bevel=0.04, flat=0.0, strata=True):
    """Pedra = casco convexo de pontos num elipsoide (facetas grandes e limpas) + chanfro de 1 segmento."""
    rnd = random.Random(seed)
    tb = bmesh.new()
    for i in range(npts):
        # pontos bem espalhados (Fibonacci) com raio perturbado -> facetas irregulares mas sem "bolha"
        k = (i + 0.5) / npts; phi = math.acos(1 - 2 * k); th = math.pi * (1 + 5 ** 0.5) * i + rnd.uniform(-0.4, 0.4)
        r = rnd.uniform(0.82, 1.08)
        x, y, z = math.sin(phi) * math.cos(th) * r, math.sin(phi) * math.sin(th) * r, math.cos(phi) * r
        if z < 0: z *= 0.35                                          # base achatada (assenta no chão)
        if flat and z > 0.55: z = 0.55 + (z - 0.55) * (1 - flat)     # topo de laje
        tb.verts.new((center[0] + x * size[0], center[1] + y * size[1], center[2] + z * size[2]))
    res = bmesh.ops.convex_hull(tb, input=tb.verts[:])
    inner = [g for g in res.get("geom_interior", []) if isinstance(g, bmesh.types.BMVert)]
    if inner: bmesh.ops.delete(tb, geom=inner, context="VERTS")
    bmesh.ops.recalc_face_normals(tb, faces=tb.faces[:])
    if det() and strata:
        # E2: estrato — corta o casco em 2 alturas e recua o anel do corte (vinco horizontal que pega luz/sombra)
        for zf, k in ((0.12, 0.93), (0.48, 0.95)):
            zc = center[2] + size[2] * (zf + rnd.uniform(-0.06, 0.06))
            res = bmesh.ops.bisect_plane(tb, geom=tb.verts[:] + tb.edges[:] + tb.faces[:], plane_co=(0, 0, zc),
                                         plane_no=(rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), 1))
            for v in [g for g in res["geom_cut"] if isinstance(g, bmesh.types.BMVert)]:
                v.co.x = center[0] + (v.co.x - center[0]) * k; v.co.y = center[1] + (v.co.y - center[1]) * k
        bmesh.ops.recalc_face_normals(tb, faces=tb.faces[:])
    if bevel > 0 and det():
        bmesh.ops.bevel(tb, geom=tb.edges[:], offset=bevel * min(size), segments=1, affect="EDGES", clamp_overlap=True)
        bmesh.ops.remove_doubles(tb, verts=tb.verts[:], dist=0.004 * min(size))   # E5: funde sobras do chanfro (dissolve abria buracos)
        bmesh.ops.delete(tb, geom=[f for f in tb.faces if f.calc_area() < 1e-8], context="FACES_ONLY")
    vm = {v: a.bm.verts.new(v.co) for v in tb.verts}
    faces = [a.bm.faces.new([vm[v] for v in f.verts]) for f in tb.faces]
    tb.free(); return faces

def trunk(a, pts, radii, m, sides=8, flare=0.0, seed=0):
    """Tronco por anéis (lofts) com alargamento na base (raízes) e pequenas torções."""
    rnd = random.Random(seed)
    rings = []
    for i, (p, r) in enumerate(zip(pts, radii)):
        rr = r * (1 + (flare if i == 0 else 0))
        rings.append((p, rr * rnd.uniform(0.93, 1.07), rr * rnd.uniform(0.93, 1.07)))
    return a.loft(rings, m, sides=sides)

# ------------------------------------------------------------------------------------------------ pinheiro / abeto
def tier(a, c, zb, h, R, n, droop, rnd, rot, tones):
    """Camada de galhos: estrela facetada de n galhos (pontas caídas) com 3 tons: embaixo sombra, em cima médio,
    pontas claras. Fechada (casca) para a sombra e o recálculo de normais."""
    dark, mid, light = tones
    prof = [(0.0, h, 0.00), (0.42, h * 0.58, 0.10), (0.76, h * 0.22 - droop * 0.35, 0.24), (1.0, -droop, 0.40)]
    jit = [rnd.uniform(-0.18, 0.18) for _ in range(2 * n)]
    rj = [rnd.uniform(0.86, 1.12) for _ in range(2 * n)]
    def ring(rf, dz, amp):
        out = []
        for k in range(2 * n):
            ang = rot + (k + (jit[k] if k % 2 == 0 else 0) * 0.5) * math.pi / n
            r = R * rf * (1 - amp * (k % 2)) * (rj[k] if k % 2 == 0 else 1)
            dzk = dz - (droop * 0.25 * rf if k % 2 == 0 else 0)          # a ponta do galho cai mais que o vale
            out.append(a.bm.verts.new((c[0] + math.cos(ang) * r, c[1] + math.sin(ang) * r, zb + dzk)))
        return out
    rings = [ring(*p) for p in prof[1:]]
    top = fan(a, (c[0], c[1], zb + prof[0][1]), rings[0], mid)
    b1 = band(a, rings[0], rings[1], mid)
    b2 = band(a, rings[1], rings[2])
    lit = [f for i, f in enumerate(b2) if i % 2 == 0 and rnd.random() < 0.55]
    a._paint([f for f in b2 if f not in lit], mid)                       # vale + galhos sem luz
    a._paint(lit, light)                                                 # só parte dos galhos com ponta clara (sem serrilhado)
    under = []
    for k in range(2 * n):
        ang = rot + k * math.pi / n
        under.append(a.bm.verts.new((c[0] + math.cos(ang) * R * 0.5, c[1] + math.sin(ang) * R * 0.5, zb + h * 0.06)))
    ub = band(a, rings[2], under, dark)
    fan(a, (c[0], c[1], zb + h * 0.12), under, dark, flip=True)
    return top + b1 + b2 + ub

def layered_tree(name, p, spruce=False):
    rnd = random.Random(p["seed"]); a = Asset(name)
    H, n = p["H"], p["tiers"]
    lean = math.radians(p.get("lean", 0)); lean_dir = rnd.uniform(0, 2 * math.pi)
    def center(z):   # tronco inclinado/curvo: desloca com z^1.4 (curva suave)
        s = math.sin(lean) * H * (z / H) ** 1.4
        return (math.cos(lean_dir) * s, math.sin(lean_dir) * s)
    tones = ("BS_PineFrost", "BS_PineFrost2", "BS_PineFrost2") if SNOW else ("BS_Pine", "BS_Pine2", "BS_PineTip")
    # tronco: da base até perto do topo (some dentro das camadas)
    zs = [0, H * 0.08, H * 0.35, H * 0.7, H * 0.93]
    tr = p["trunk"]
    trunk(a, [(*center(z), z) for z in zs], [tr * 1.0, tr * 0.88, tr * 0.68, tr * 0.42, tr * 0.18], "BS_Bark",
          sides=8, flare=0.35 if det() else 0.0, seed=p["seed"])
    if det():                                                       # raízes: 4-5 cunhas saindo da base
        for k in range(rnd.randint(4, 5)):
            ang = k * 2 * math.pi / 5 + rnd.uniform(-0.3, 0.3); L = tr * rnd.uniform(1.6, 2.3)
            p0 = (math.cos(ang) * tr * 0.6, math.sin(ang) * tr * 0.6, tr * 0.55); p1 = (math.cos(ang) * L, math.sin(ang) * L, -0.04)
            a.loft([(p0, tr * 0.32, tr * 0.22), (p1, tr * 0.06, tr * 0.04)], "BS_Bark", sides=5)
    z0 = H * p["bare"]; span = H * 0.97 - z0
    if det() and z0 > 1.5:                                          # tocos de galhos secos no tronco nu
        for k in range(rnd.randint(3, 5)):
            z = rnd.uniform(1.2, z0 * 0.95); ang = rnd.uniform(0, 2 * math.pi); L = rnd.uniform(0.25, 0.6)
            cz = center(z); rr = tr * (1 - z / H) * 0.7
            b = (cz[0] + math.cos(ang) * rr, cz[1] + math.sin(ang) * rr, z)
            a.loft([(b, tr * 0.12, tr * 0.12), ((b[0] + math.cos(ang) * L, b[1] + math.sin(ang) * L, z + L * 0.2), 0.01, 0.01)],
                   "BS_Bark", sides=4)
    wild = p.get("lean", 0) >= 5                                     # árvore torta: camadas fora de eixo e desiguais
    for i in range(n):
        t = i / max(1, n - 1)
        # silhueta: mais larga perto da base (pico em t~0.12), afinando em curva até o topo (E1: sem degraus)
        shape = (1 - t) ** (0.8 if spruce else 0.95) * (1 + 0.12 * math.sin(min(t / 0.25, 1) * math.pi))
        R = p["r1"] + (p["r0"] - p["r1"]) * shape
        R *= rnd.uniform(0.82, 1.15) if wild else rnd.uniform(0.92, 1.06)
        zb = z0 + span * (t ** 1.08) * (0.92 if spruce else 0.9)
        h = span / n * (2.0 if spruce else 1.9)                         # camadas sobrepostas (sem tronco à mostra)
        c = center(zb)
        if wild:
            ang = rnd.uniform(0, 2 * math.pi); d = R * rnd.uniform(0.05, 0.2)
            c = (c[0] + math.cos(ang) * d, c[1] + math.sin(ang) * d)
        tier(a, c, zb, h, R, p["lobes"], p["droop"] * (R / p["r0"]) ** 0.6, rnd, rnd.uniform(0, math.pi), tones)
        if SNOW:                                                     # neve: placa achatada em cima de cada camada
            a.loft([((c[0], c[1], zb + h * 0.92), R * 0.10, R * 0.10), ((c[0], c[1], zb + h * 0.42), R * 0.55, R * 0.55),
                    ((c[0], c[1], zb + h * 0.18), R * 0.72, R * 0.72)], "BS_Snow", sides=p["lobes"], jitter=0.2, seed=p["seed"] + i)
    ct = center(H)                                                   # broto do topo
    a.loft([((ct[0], ct[1], H * 0.94), p["r1"] * 0.35, p["r1"] * 0.35), ((ct[0], ct[1], H * 1.06), 0.02, 0.02)],
           tones[2], sides=6)
    return a

def pine(name): return layered_tree(name, PINES[name])
def spruce(name): return layered_tree(name, SPRUCES[name], spruce=True)

# ------------------------------------------------------------------------------------------------ árvore morta
def dead_tree(name):
    p = DEAD[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    H, tr = p["H"], p["trunk"]; lean = math.radians(p["lean"]); ld = rnd.uniform(0, 2 * math.pi)
    def c(z):
        s = math.sin(lean) * z + rnd.uniform(-0.05, 0.05) * (z > 0.5)
        return (math.cos(ld) * s, math.sin(ld) * s, z)
    zs = [0, H * 0.1, H * 0.35, H * 0.6, H * 0.82, H]
    pts = [c(z) for z in zs]
    trunk(a, pts, [tr, tr * 0.86, tr * 0.7, tr * 0.52, tr * 0.36, tr * (0.3 if p["top"] == "broken" else 0.08)],
          "BS_DeadWood", sides=7, flare=0.3 if det() else 0, seed=p["seed"])
    if p["top"] == "broken" and det():                               # lascas no topo quebrado
        top = pts[-1]
        for k in range(5):
            ang = k * 2 * math.pi / 5 + rnd.uniform(-0.3, 0.3); r = tr * 0.22
            b = (top[0] + math.cos(ang) * r, top[1] + math.sin(ang) * r, top[2] - 0.05)
            a.loft([(b, 0.05, 0.04), ((b[0], b[1], b[2] + rnd.uniform(0.25, 0.7)), 0.01, 0.01)], "BS_DeadWood", sides=4)
    if p["top"] == "fork":
        top = pts[-2]
        for s_ in (-1, 1):
            ang = ld + s_ * 0.6; L = H * 0.28
            p1 = (top[0] + math.cos(ang) * L * 0.5, top[1] + math.sin(ang) * L * 0.5, top[2] + L)
            a.loft([(top, tr * 0.3, tr * 0.3), (lerp(top, p1, 0.5), tr * 0.18, tr * 0.18), (p1, 0.02, 0.02)], "BS_DeadWood", sides=6)
    for i in range(p["branches"]):                                   # galhos secos subindo, com cotovelo
        z = H * rnd.uniform(0.3, 0.86); base = c(z); ang = rnd.uniform(0, 2 * math.pi)
        L = rnd.uniform(1.4, 3.0) * (1.2 - z / H)
        mid = (base[0] + math.cos(ang) * L * 0.55, base[1] + math.sin(ang) * L * 0.55, base[2] + L * 0.25)
        ang2 = ang + rnd.uniform(-0.5, 0.5)
        tip = (mid[0] + math.cos(ang2) * L * 0.5, mid[1] + math.sin(ang2) * L * 0.5, mid[2] + L * 0.45)
        rr = tr * rnd.uniform(0.3, 0.42)
        a.loft([(base, rr, rr), (mid, rr * 0.6, rr * 0.6), (tip, 0.012, 0.012)], "BS_DeadWood", sides=5)
        if SNOW:                                                       # neve assentada em cima do galho
            up = rr * 0.75
            a.loft([((base[0], base[1], base[2] + up), rr * 0.85, rr * 0.4), ((mid[0], mid[1], mid[2] + up * 0.6), rr * 0.5, rr * 0.25)],
                   "BS_Snow", sides=5)
        if det() and L > 1.6:                                          # galhinho saindo do cotovelo
            a2 = ang2 + rnd.choice((-1, 1)) * rnd.uniform(0.6, 1.1); l2 = L * 0.4
            t2 = (mid[0] + math.cos(a2) * l2, mid[1] + math.sin(a2) * l2, mid[2] + l2 * 0.6)
            a.loft([(mid, rr * 0.4, rr * 0.4), (t2, 0.01, 0.01)], "BS_DeadWood", sides=4)
    if SNOW:                                                         # capa de neve no topo e monte na base
        top = pts[-1]
        a.ico(tr * 0.42, (top[0], top[1], top[2] + 0.04), "BS_Snow", scale=(1, 1, 0.45), subdiv=1, noise=0.15, seed=p["seed"])
        a.ico(tr * 2.4, (0, 0, 0.04), "BS_Snow", scale=(1, 1, 0.2), subdiv=1, noise=0.18, seed=p["seed"] + 1)   # monte baixo (não enterrado 50 cm)
    if det():                                                        # raízes
        for k in range(4):
            ang = k * math.pi / 2 + rnd.uniform(-0.4, 0.4); L = tr * 2.0
            a.loft([((math.cos(ang) * tr * 0.5, math.sin(ang) * tr * 0.5, tr * 0.5), tr * 0.3, tr * 0.2),
                    ((math.cos(ang) * L, math.sin(ang) * L, -0.04), tr * 0.05, tr * 0.04)], "BS_DeadWood", sides=5)
    return a

# ------------------------------------------------------------------------------------------------ arbustos
def bush(name):
    p = BUSHES[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    tones = ("BS_PineFrost", "BS_BushFrost", "BS_BushFrost") if SNOW else ("BS_Pine", "BS_Bush", "BS_PineTip")
    if p["kind"] == "spiky":                                         # zimbro rasteiro: cones espinhosos em leque
        for i in range(p["lobes"] * 4):
            ang = rnd.uniform(0, 2 * math.pi); L = p["R"] * rnd.uniform(0.45, 1.0); el = rnd.uniform(0.05, 0.4)
            b = (math.cos(ang) * 0.1, math.sin(ang) * 0.1, 0.06 + rnd.uniform(0, 0.25))
            tip = (math.cos(ang) * L, math.sin(ang) * L, 0.05 + p["H"] * el * (1.2 - L / p["R"]))
            w = rnd.uniform(0.14, 0.22)
            fs = a.loft([(b, w, w * 0.55), (lerp(b, tip, 0.5), w * 0.85, w * 0.45), (tip, 0.01, 0.01)], tones[1], sides=5)
            paint_by_normal(a, fs, *tones)
        if SNOW:                                                       # zimbro meio enterrado na neve
            for k in range(3):
                ang = k * 2.1; d = p["R"] * 0.35
                a.ico(p["R"] * 0.45, (math.cos(ang) * d, math.sin(ang) * d, 0.12), "BS_Snow", scale=(1, 1, 0.38), subdiv=1, noise=0.2, seed=k + 7)
        return a
    lumps = []
    # E2: mais tufos, de tamanhos variados, achatados e com facetas GRANDES (subdiv 1); o tom varia por tufo
    # (os de cima mais claros). Sem "pontas de folha": as pirâmides liam como espinhos (ouriço/cacto).
    n_l = p["lobes"] + (4 if det() else 0)
    for i in range(n_l):
        ang = i * 2 * math.pi / n_l + rnd.uniform(-0.35, 0.35); d = p["R"] * rnd.uniform(0.2, 0.62)
        r = p["R"] * rnd.uniform(0.3, 0.55); z = p["H"] * rnd.uniform(0.3, 0.62)
        lumps.append(((math.cos(ang) * d, math.sin(ang) * d, z), r))
    lumps.append(((0, 0, p["H"] * 0.72), p["R"] * 0.5))
    for k in range(3 if det() else 0):                               # tufos de cima (luz)
        ang = rnd.uniform(0, 2 * math.pi); d = p["R"] * rnd.uniform(0.1, 0.35)
        lumps.append(((math.cos(ang) * d, math.sin(ang) * d, p["H"] * rnd.uniform(0.82, 0.95)), p["R"] * rnd.uniform(0.25, 0.35)))
    for (cc, r) in lumps:
        fs = a.ico(r, cc, tones[1], scale=(1, 1, 0.78), subdiv=1, noise=0.2, seed=rnd.randint(0, 999))
        hi = 0.35 if cc[2] > p["H"] * 0.7 else 0.6                    # tufos altos ganham mais faces claras
        paint_by_normal(a, fs, *tones, lo=-0.3, hi=hi)
        if SNOW and cc[2] > p["H"] * 0.5:                              # neve em cima do tufo
            a.ico(r * 0.78, (cc[0], cc[1], cc[2] + r * 0.42), "BS_Snow", scale=(1, 1, 0.42), subdiv=1, noise=0.18, seed=rnd.randint(0, 999))
    if p["kind"] == "berry" and det() and not SNOW:                  # frutinhas vermelhas na superfície
        for i in range(22):
            cc, r = lumps[rnd.randrange(len(lumps))]
            th = rnd.uniform(0, 2 * math.pi); ph = rnd.uniform(0.15, 1.3)
            pos = (cc[0] + math.cos(th) * math.sin(ph) * r * 0.98, cc[1] + math.sin(th) * math.sin(ph) * r * 0.98,
                   cc[2] + math.cos(ph) * r * 0.82)
            a.ico(0.045, pos, "BS_BarrelRed", subdiv=1, noise=0.1, seed=i)
    a.loft([((0, 0, 0), 0.07, 0.07), ((0, 0, p["H"] * 0.45), 0.04, 0.04)], "BS_Bark", sides=5)   # galho central
    return a

# ------------------------------------------------------------------------------------------------ grama
def blade(a, base, ang, H, w, bend, m_lo, m_hi, rnd):
    """Lâmina facetada: 3 segmentos curvos (dobra) afinando até a ponta; 2 tons (base/ponta)."""
    dx, dy = math.cos(ang), math.sin(ang); px, py = -dy, dx
    pts = []
    for k, t in enumerate((0.0, 0.38, 0.72, 1.0)):
        off = bend * t * t; ww = w * (1 - t) ** 0.8
        cx, cy, cz = base[0] + dx * off, base[1] + dy * off, H * t * (1 - 0.18 * t * bend / max(H, 0.01))
        pts.append(((cx - px * ww, cy - py * ww, cz), (cx + px * ww, cy + py * ww, cz)))
    vs = [(a.bm.verts.new(l), a.bm.verts.new(r)) for l, r in pts]
    lo, hi = [], []
    for k in range(3):
        (l0, r0), (l1, r1) = vs[k], vs[k + 1]
        f = a.bm.faces.new((l0, r0, r1, l1)) if k < 2 else a.bm.faces.new((l0, r0, l1))
        (lo if k == 0 else hi).append(f)
    a._paint(lo, m_lo); a._paint(hi, m_hi)

def grass(name):
    p = GRASSES[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    green, dry = ("BS_GrassDry", "BS_GrassDry2") if SNOW else ("BS_GrassA", "BS_GrassB")
    for i in range(p["blades"]):
        ang = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(0, p["spread"])
        base = (math.cos(ang) * r, math.sin(ang) * r, -0.02)
        H = p["H"] * rnd.uniform(0.6, 1.1); is_dry = rnd.random() < p["dry"]
        blade(a, base, ang + rnd.uniform(-0.6, 0.6), H, rnd.uniform(0.028, 0.05), H * rnd.uniform(0.25, 0.6),
              green if not is_dry else dry, dry if is_dry else green, rnd)
    for i in range(p["seeds"]):                                       # espigas: haste + cacho facetado
        ang = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(0, p["spread"] * 0.6); H = p["H"] * rnd.uniform(0.95, 1.2)
        b = (math.cos(ang) * r, math.sin(ang) * r, 0); tip = (b[0] + math.cos(ang) * 0.08, b[1] + math.sin(ang) * 0.08, H)
        a.loft([(b, 0.008, 0.008), (tip, 0.006, 0.006)], dry, sides=3)
        a.loft([(tip, 0.02, 0.02), ((tip[0], tip[1], tip[2] + 0.12), 0.004, 0.004)], dry, sides=4)
    if not SNOW:
        for i in range(p["flowers"]):                                 # flores: haste + 5 pétalas em leque
            ang = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(0, p["spread"] * 0.8); H = p["H"] * rnd.uniform(0.7, 1.0)
            b = (math.cos(ang) * r, math.sin(ang) * r, 0); top = (b[0], b[1], H)
            a.loft([(b, 0.007, 0.007), (top, 0.006, 0.006)], green, sides=3)
            a.ico(0.038, (top[0], top[1], top[2] + 0.02), "BS_Flower", scale=(1, 1, 0.7), subdiv=1, noise=0.15, seed=i + 3)
    return a

# ------------------------------------------------------------------------------------------------ samambaia
def fern(name):
    p = FERNS[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    m_lo, m_hi = ("BS_GrassDry", "BS_GrassDry2") if SNOW else ("BS_Pine2", "BS_Fern")
    for i in range(p["fronds"]):
        ang = i * 2 * math.pi / p["fronds"] + rnd.uniform(-0.25, 0.25); L = p["L"] * rnd.uniform(0.8, 1.1)
        dx, dy = math.cos(ang), math.sin(ang); px, py = -dy, dx
        segs = 9
        spine = []
        for k in range(segs + 1):                                     # arco: sobe e cai na ponta
            t = k / segs; d = L * t
            z = p["arch"] * math.sin(t * math.pi * 0.85) * (1.1 - t * 0.4) + 0.02
            spine.append((dx * d, dy * d, z))
        for k in range(segs):                                         # folíolos alternados (zigue-zague) dos 2 lados
            t = (k + 0.5) / segs; w = L * 0.17 * math.sin(t * math.pi) ** 0.7 + 0.01
            p0, p1 = spine[k], spine[k + 1]
            mid = lerp(p0, p1, 0.5)
            for s in (-1, 1):
                tip = (mid[0] + px * w * s + dx * w * 0.35, mid[1] + py * w * s + dy * w * 0.35, mid[2] - w * 0.25)
                f = a.bm.faces.new((a.bm.verts.new(p0), a.bm.verts.new(p1), a.bm.verts.new(tip)))
                a._paint([f], m_hi if k > 1 else m_lo)
    return a

# ------------------------------------------------------------------------------------------------ pedras
def rock(name):
    p = ROCKS[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    sx, sy, sz = p["size"]; faces = []
    if p["kind"] == "cluster":
        for i in range(p["parts"]):
            ang = i * 2.1 + rnd.uniform(-0.3, 0.3); d = sx * (0.0 if i == 0 else rnd.uniform(0.7, 1.0))
            s = (sx * rnd.uniform(0.5, 0.9), sy * rnd.uniform(0.5, 0.9), sz * rnd.uniform(0.5, 1.0))
            faces += hull_rock(a, (math.cos(ang) * d, math.sin(ang) * d, s[2] * 0.3), s, p["seed"] + i, npts=14, strata=False)   # seixos: sem estrato (E5: orçamento)
    elif p["kind"] == "outcrop":
        for i in range(p["parts"]):
            s = (sx * (1 - i * 0.25), sy * (1 - i * 0.2), sz * (1 - i * 0.3))
            off = (rnd.uniform(-0.4, 0.4) * sx * 0.5 * i, rnd.uniform(-0.4, 0.4) * sy * 0.5 * i, s[2] * 0.35 + i * sz * 0.1)
            faces += hull_rock(a, off, s, p["seed"] + i, npts=28)
    elif p["kind"] == "slab":
        faces += hull_rock(a, (0, 0, sz * 0.2), (sx, sy, sz), p["seed"], npts=24, flat=0.85)
    else:
        faces += hull_rock(a, (0, 0, sz * 0.35), (sx, sy, sz), p["seed"], npts=34)
    for f in faces: f.normal_update()
    if SNOW and p["kind"] != "cluster":
        zt = max(v.co.z for f in faces for v in f.verts)
        a.ico(1.0, (0, 0, zt - sz * 0.17), "BS_Snow", scale=(sx * 0.42, sy * 0.4, sz * 0.2), subdiv=1, noise=0.15, seed=p["seed"] + 9)   # dentro da borda (0,6 sobrava: "tampa")
    moss = p["moss"] if det() else 0.0
    top = "BS_Snow" if SNOW else ("BS_Moss" if moss > 0 else "BS_Rock")
    a._paint([f for f in faces if f.normal.z > 0.55], "BS_Rock")
    a._paint([f for f in faces if f.normal.z <= 0.55], "BS_RockDark" if not SNOW else "BS_Rock")
    if moss > 0 or SNOW:
        zs = [v.co.z for f in faces for v in f.verts]; zmax = max(zs); zmin = min(zs)
        thr = 0.93 - (moss if not SNOW else 0.5) * 0.18
        hcut = zmin + (zmax - zmin) * (0.55 if not SNOW else 0.4)
        sel = [f for f in faces if f.normal.z > thr and f.calc_center_median().z > hcut]
        a._paint(sel, top)
    ground(a, -0.05)
    return a

# ------------------------------------------------------------------------------------------------ madeira caída
def wood(name):
    p = WOOD[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    if p["kind"] == "log":
        L, R = p["L"], p["R"]; n = 6
        rings = [((-L / 2 + L * k / n, rnd.uniform(-0.05, 0.05), R * 0.9 + rnd.uniform(-0.03, 0.03)), R * rnd.uniform(0.9, 1.05), R * rnd.uniform(0.85, 1.0))
                 for k in range(n + 1)]
        fs = a.loft(rings, "BS_Bark", sides=8)
        for f in fs: f.normal_update()
        ends = [f for f in fs if abs(f.normal.x) > 0.9]
        a._paint(ends, "BS_DeadWood")                                             # pontas cortadas (claras)
        if det():                                                                 # anel de casca em volta do corte
            res = bmesh.ops.inset_individual(a.bm, faces=ends, thickness=R * 0.16, depth=-R * 0.05)
            a._paint(res["faces"], "BS_Bark")
        if det():
            a._paint([f for f in fs if f.normal.z > 0.8 and abs(f.normal.x) < 0.9], "BS_Snow" if SNOW else "BS_Moss")
            for k in range(3):                                                    # tocos de galho
                x = rnd.uniform(-L * 0.35, L * 0.35); ang = rnd.uniform(0.3, 2.8)
                b = (x, 0, R * 0.9); t = (x + rnd.uniform(-0.2, 0.2), math.cos(ang) * R * 1.8, R * 0.9 + math.sin(ang) * R * 1.6)
                a.loft([(b, R * 0.22, R * 0.22), (t, 0.02, 0.02)], "BS_Bark", sides=5)
    elif p["kind"] == "stump":
        H, R = p["L"], p["R"]
        fs = trunk(a, [(0, 0, 0), (0, 0, H * 0.5), (0, 0, H)], [R * 1.25, R * 1.02, R], "BS_Bark", sides=9, seed=p["seed"])
        for f in fs: f.normal_update()
        tops = [f for f in fs if f.normal.z > 0.9]
        a._paint(tops, "BS_Snow" if SNOW else "BS_DeadWood")                      # corte claro em cima (neve no inverno)
        if det():
            res = bmesh.ops.inset_individual(a.bm, faces=tops, thickness=R * 0.14, depth=-R * 0.06)
            a._paint(res["faces"], "BS_Bark")
        if det():
            for k in range(5):
                ang = k * 2 * math.pi / 5 + rnd.uniform(-0.3, 0.3); Lr = R * rnd.uniform(1.6, 2.3)
                a.loft([((math.cos(ang) * R * 0.7, math.sin(ang) * R * 0.7, H * 0.35), R * 0.34, R * 0.24),
                        ((math.cos(ang) * Lr, math.sin(ang) * Lr, -0.05), R * 0.08, R * 0.06)], "BS_Bark", sides=5)
            for k in range(4):                                                    # lascas no topo
                ang = rnd.uniform(0, 2 * math.pi); r = R * 0.75
                b = (math.cos(ang) * r, math.sin(ang) * r, H - 0.03)
                a.loft([(b, 0.07, 0.05), ((b[0], b[1], H + rnd.uniform(0.08, 0.22)), 0.01, 0.01)], "BS_DeadWood", sides=4)
    else:                                                                         # pilha de galhos
        for k in range(7):
            ang = rnd.uniform(0, math.pi); L = p["L"] * rnd.uniform(0.6, 1.0); z = 0.06 + k * 0.035
            b = (-math.cos(ang) * L / 2, -math.sin(ang) * L / 2, z); e = (math.cos(ang) * L / 2, math.sin(ang) * L / 2, z + rnd.uniform(-0.03, 0.05))
            r = p["R"] * rnd.uniform(0.7, 1.3)
            a.loft([(b, r, r), (lerp(b, e, 0.5), r * 0.85, r * 0.85), (e, r * 0.4, r * 0.4)], "BS_DeadWood" if k % 3 else "BS_Bark", sides=5)
        if SNOW:
            a.ico(p["L"] * 0.36, (0, 0, 0.2), "BS_Snow", scale=(1.2, 0.8, 0.32), subdiv=1, noise=0.2, seed=p["seed"])
    return a

# ------------------------------------------------------------------------------------------------ só no mapa de gelo
def snow_only(name):
    p = SNOW_ONLY[name]; rnd = random.Random(p["seed"]); a = Asset(name)
    sx, sy, sz = p["size"]
    if p["kind"] == "drift":                                          # monte de neve: casco achatado + monte menor
        fs = hull_rock(a, (0, 0, 0), (sx, sy, sz), p["seed"], npts=26, bevel=0.06)
        fs += hull_rock(a, (sx * 0.45, sy * 0.2, 0), (sx * 0.5, sy * 0.6, sz * 0.7), p["seed"] + 1, npts=18, bevel=0.06)
        for f in fs: f.normal_update()
        a._paint(fs, "BS_Snow")
        a._paint([f for f in fs if f.normal.z < 0.35], "BS_Snow2")      # lados sombreados levemente mais escuros
        ground(a, -0.08)
        return a
    fs = hull_rock(a, (0, 0, sz * 0.35), (sx, sy, sz), p["seed"], npts=28)   # pedra com gelo e cristais
    for f in fs: f.normal_update()
    a._paint(fs, "BS_RockDark")
    a._paint([f for f in fs if f.normal.z > 0.35], "BS_Ice")
    zt = max(v.co.z for f in fs for v in f.verts)
    a.ico(1.0, (0, 0, zt - sz * 0.1), "BS_Snow", scale=(sx * 0.55, sy * 0.5, sz * 0.2), subdiv=1, noise=0.15, seed=p["seed"])
    for i in range(p["crystals"]):                                    # cristais de gelo pontiagudos (inclinados para fora)
        ang = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(0.35, 0.85); h = sz * rnd.uniform(0.6, 1.3)
        b = (math.cos(ang) * sx * r, math.sin(ang) * sy * r, sz * rnd.uniform(0.3, 0.7))
        t = (b[0] * 1.25, b[1] * 1.25, b[2] + h)
        a.loft([(b, sz * 0.14, sz * 0.11), (lerp(b, t, 0.6), sz * 0.08, sz * 0.06), (t, 0.01, 0.01)], "BS_Ice", sides=5)
    ground(a, -0.05)
    return a

# ------------------------------------------------------------------------------------------------ E5: LOD
# Árvores/arbustos/pedras: LOD1/LOD2 por redução (Decimate collapse; mantém silhueta e cores). Plantas baixas e madeira
# pequena: só LOD0 (o LODGroup da Unity faz o corte por distância). FBX: raiz vazia <nome> + filhos <nome>_LOD0.._LODn
# (a Unity cria o LODGroup sozinha pelo sufixo _LODn).
LOD_RATIOS = {"PineV2": (0.45, 0.18), "SpruceV2": (0.45, 0.18), "DeadV2": (0.5, 0.25), "BushV2": (0.5,), "RockV2": (0.5,),
              "IceRockV2": (0.5,), "SnowDriftV2": (0.5,), "LogV2": (0.6,)}

def lod_ratios(name):
    for k, v in LOD_RATIOS.items():
        if name.startswith("BS_" + k): return v
    return ()

def decimated_copy(sc, ob, ratio, name):
    me = ob.data.copy(); me.name = name
    tmp = bpy.data.objects.new(name + "_tmp", me); sc.collection.objects.link(tmp)
    md = tmp.modifiers.new("D", "DECIMATE"); md.decimate_type = "COLLAPSE"; md.ratio = ratio; md.use_collapse_triangulate = True
    # depsgraph da PRÓPRIA cena (o export usa a cena BS_Export, que não é a ativa: sem ativar, o depsgraph dela é None)
    win = bpy.context.window_manager.windows[0]; old = win.scene; win.scene = sc
    try:
        with bpy.context.temp_override(window=win, scene=sc, view_layer=sc.view_layers[0]):
            dg = bpy.context.evaluated_depsgraph_get(); dg.update(); ev = tmp.evaluated_get(dg)
            new_me = bpy.data.meshes.new_from_object(ev); new_me.name = name
    finally:
        win.scene = old
    for p in new_me.polygons: p.use_smooth = False
    bpy.data.objects.remove(tmp, do_unlink=True); bpy.data.meshes.remove(me)
    out = bpy.data.objects.new(name, new_me); sc.collection.objects.link(out)
    return out

TREES_W = ("PineV2", "SpruceV2", "DeadV2")
PLANTS_W = ("BushV2", "GrassV2", "FernV2")

def apply_wind_uv(ob, name):
    """E6: pesos do vento na UV0 (lidos por Shaders/BSWind.hlsl). Árvore: u = (z/H)², v = tremor do galho (longe do eixo,
    cresce com a altura). Planta: u = (z/H)^1,5, v = 2 + u (marca 'planta': reage à passagem). Rígido: (0, 0)."""
    fam = name.split("_")[1]
    me = ob.data
    uv = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
    vs = me.vertices
    H = max(max(v.co.z for v in vs), 0.05)
    rmax = max(max(math.hypot(v.co.x, v.co.y) for v in vs), 0.05)
    for lp in me.loops:
        co = vs[lp.vertex_index].co; h = max(co.z, 0.0) / H
        if fam in TREES_W:
            r = min(math.hypot(co.x, co.y) / rmax, 1.0)
            val = (h * h, r * h)
        elif fam in PLANTS_W:
            b = h ** 1.5
            val = (b, 2.0 + b)
        else:
            val = (0.0, 0.0)
        uv.data[lp.index].uv = val

def build_with_lods(sc, name, fn):
    """Constrói o asset e as versões reduzidas; devolve (lista para exportar, {LODn: tris})."""
    a = fn(); kids = a.build(sc); ob = kids[0]
    apply_wind_uv(ob, name)                                          # antes da redução: os LODs herdam os pesos
    ratios = lod_ratios(name)
    root = bpy.data.objects.new(name, None); sc.collection.objects.link(root)
    ob.name = name + "_LOD0"; ob.data.name = name + "_LOD0"; ob.parent = root
    out = [root, ob]; tris = {"LOD0": a.tris}
    for i, r in enumerate(ratios):
        lo = decimated_copy(sc, ob, r, "%s_LOD%d" % (name, i + 1)); lo.parent = root
        tris["LOD%d" % (i + 1)] = sum(len(p.vertices) - 2 for p in lo.data.polygons)
        out.append(lo)
    return out, tris

# ------------------------------------------------------------------------------------------------ lista e export
def all_items():
    items = [(n, (lambda n=n: pine(n))) for n in PINES] + [(n, (lambda n=n: spruce(n))) for n in SPRUCES]
    items += [(n, (lambda n=n: dead_tree(n))) for n in DEAD]
    low = [(n, (lambda n=n: bush(n))) for n in BUSHES] + [(n, (lambda n=n: grass(n))) for n in GRASSES]
    low += [(n, (lambda n=n: fern(n))) for n in FERNS] + [(n, (lambda n=n: rock(n))) for n in ROCKS]
    low += [(n, (lambda n=n: wood(n))) for n in WOOD]
    if SNOW: low += [(n, (lambda n=n: snow_only(n))) for n in SNOW_ONLY]
    return items, low

def generate_vegetation(snow=False, stage="E2"):
    global SNOW, STAGE
    SNOW, STAGE = snow, stage
    sc = export_scene(); out = {}
    try:
        trees, low = all_items()
        for name, fn in trees + low:
            clear_scene(sc)
            suffix = "_Snow" if snow else ""
            objs, tris = build_with_lods(sc, name, fn)
            export(objs, name + suffix + ".fbx", sc, subdir=SUB); out[name + suffix] = tris
    finally:
        SNOW = False; STAGE = "E2"
    return out
