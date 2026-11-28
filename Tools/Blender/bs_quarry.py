"""
Blindspot - Mapa do modo Defesa: VALE DA MINA (pedreira abandonada ao entardecer). Low poly facetado.
Uso (Blender > Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_quarry.py", encoding="utf-8").read()); generate_quarry()
Exporta para Assets/_Blindspot/Models/Quarry.
Conceito: os mortos saem de uma mina desabada no paredao oeste e seguem os trilhos dos vagoes, serpenteando pelo fundo
da cava, ate subir a rampa leste para o forte dos sobreviventes. A cava tem patamares (bancadas) de pedra com estratos
coloridos — altura para as torres — e um paredao alto em volta (limite natural do mapa).
A trilha TRAIL_UNITY e compartilhada com o builder da Unity (BlindspotSceneBuilder.Quarry.cs): mude nos dois.
Coordenadas: tudo pensado em XZ da Unity; Blender (x, y) = (-x_unity, -z_unity).
"""
import math, random
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))
from mathutils import Vector, noise

SUB = "Quarry"
PALETTE.update({
    "BS_QRock": (0.62, 0.44, 0.31), "BS_QRock2": (0.53, 0.36, 0.26), "BS_QRock3": (0.70, 0.55, 0.40),
    "BS_QGravel": (0.40, 0.38, 0.35), "BS_QDust": (0.52, 0.47, 0.40), "BS_QTrail": (0.35, 0.27, 0.20),
    "BS_QGrass": (0.40, 0.42, 0.24), "BS_Rail": (0.30, 0.22, 0.18), "BS_Sleeper": (0.33, 0.24, 0.17),
    "BS_Tin": (0.46, 0.50, 0.52), "BS_TinRust": (0.50, 0.30, 0.18), "BS_LampGlow": (1.0, 0.70, 0.35),
    "BS_Shadow": (0.03, 0.03, 0.03), "BS_Log": (0.42, 0.30, 0.19), "BS_LogEnd": (0.66, 0.52, 0.34),
    "BS_Excavator": (0.86, 0.62, 0.12), "BS_Sand": (0.62, 0.55, 0.40), "BS_SandDark": (0.50, 0.44, 0.32),
    "BS_Olive": (0.33, 0.37, 0.24),
})

# ------------------------------------------------------------------------------------------- trilha (XZ da Unity)
TRAIL_UNITY = [(-40, 24), (-18, 24), (-18, 8), (-30, 8), (-30, -12), (-6, -12), (-6, 20), (12, 20), (12, -24),
               (28, -24), (28, 4), (49, 4), (54, 4)]
RAMP = (32.0, 47.0, 7.0)          # rampa leste: x de inicio/fim (Unity) e altura no topo (forte)
HALF = 60.0
GRID_N = 120                      # 1 m por celula

def _chaikin(pts, it=3):
    for _ in range(it):
        nxt = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            nxt.append((a[0]*0.75 + b[0]*0.25, a[1]*0.75 + b[1]*0.25))
            nxt.append((a[0]*0.25 + b[0]*0.75, a[1]*0.25 + b[1]*0.75))
        nxt.append(pts[-1]); pts = nxt
    return pts

TRAIL_SMOOTH = _chaikin(TRAIL_UNITY)

def trail_dist(xu, zu):
    best = 1e9
    for (ax, az), (bx, bz) in zip(TRAIL_SMOOTH, TRAIL_SMOOTH[1:]):
        dx, dz = bx-ax, bz-az; L2 = dx*dx + dz*dz or 1e-6
        t = max(0.0, min(1.0, ((xu-ax)*dx + (zu-az)*dz) / L2))
        best = min(best, math.hypot(xu - (ax+dx*t), zu - (az+dz*t)))
    return best

def ramp_h(xu):
    a, b, h = RAMP
    return h * max(0.0, min(1.0, (xu - a) / (b - a)))

def in_fort(xu, zu): return 44.0 <= xu <= 58.0 and -11.0 <= zu <= 19.0

def _smooth(t): t = max(0.0, min(1.0, t)); return t*t*(3 - 2*t)

def base_height(xu, zu):
    """Cava em patamares: fundo (0), bancada 1 (3,5), bancada 2 (7), paredao (12+) — superelipse com borda ruidosa."""
    e = ((abs(xu)/52.0)**4 + (abs(zu)/52.0)**4) ** 0.25
    e += 0.035 * noise.noise(Vector((xu*0.06, zu*0.06, 2.0)))
    h = 0.0
    for edge, lift in ((0.70, 3.5), (0.80, 3.5), (0.90, 5.0)):
        h += lift * _smooth((e - edge) / 0.018)                          # degrau quase vertical (paredao facetado)
    if e > 0.9: h += (e - 0.9) * 28.0                                     # o paredao continua subindo para fora
    # fundo: ondulacao leve + montes de cascalho
    floor_bump = 0.35*noise.noise(Vector((xu*0.08, zu*0.08, 7.0))) + 0.6*max(0.0, noise.noise(Vector((xu*0.05, zu*0.05, 11.0))) - 0.25)
    h += floor_bump * (1.0 - _smooth((e - 0.66) / 0.04))
    # patamares: borda superior levemente irregular
    h += 0.25*noise.noise(Vector((xu*0.15, zu*0.15, 4.0))) * _smooth((e - 0.72) / 0.03)
    return h

def height(xu, zu):
    h = base_height(xu, zu)
    if in_fort(xu, zu): h = 7.0 + 0.08*noise.noise(Vector((xu*0.2, zu*0.2, 1.0)))   # plato do forte
    d = trail_dist(xu, zu)
    th = ramp_h(xu) if xu > 26.0 and abs(zu - 4.0) < 9.0 else 0.0
    if xu > 47.0 and abs(zu - 4.0) < 9.0: th = RAMP[2]
    # corte da trilha: leito plano (2,4 m) e taludes ate 6 m
    if d < 2.4: h = th
    elif d < 6.0: h = th + (h - th) * _smooth((d - 2.4) / 3.6)
    # rampa: corredor largo (as bancadas sao cortadas)
    if 28.0 < xu < 50.0 and abs(zu - 4.0) < 3.4: h = min(h, th) if h > th else h
    return h

_hcache = {}
def grid_h(i, j):
    k = (i, j)
    if k not in _hcache:
        cell = HALF*2/GRID_N
        xb, yb = -HALF + i*cell, -HALF + j*cell
        _hcache[k] = height(-xb, -yb)
    return _hcache[k]

def surface_u(xu, zu):
    """Altura exata da malha no ponto (coordenadas da Unity)."""
    xb, yb = -xu, -zu; cell = HALF*2/GRID_N
    fi = (xb + HALF)/cell; fj = (yb + HALF)/cell
    i = min(GRID_N-1, max(0, int(math.floor(fi)))); j = min(GRID_N-1, max(0, int(math.floor(fj))))
    u = fi - i; v = fj - j
    h00, h10, h11, h01 = grid_h(i, j), grid_h(i+1, j), grid_h(i+1, j+1), grid_h(i, j+1)
    if (i + j) % 2 == 0:
        return h00 + u*(h10-h00) + v*(h11-h10) if u >= v else h00 + v*(h01-h00) + u*(h11-h01)
    return h00 + u*(h10-h00) + v*(h01-h00) if u + v <= 1 else h11 + (1-u)*(h01-h11) + (1-v)*(h10-h11)

def terrain_mat(f):
    c = f.calc_center_median(); n = f.normal
    xu, zu = -c.x, -c.y
    if n.z < 0.62:                                                         # paredoes: estratos coloridos por altura
        band = int(math.floor((c.z + 0.6*noise.noise(Vector((xu*0.1, zu*0.1, 3.0)))) / 1.15)) % 3
        return ("BS_QRock", "BS_QRock2", "BS_QRock3")[band]
    if trail_dist(xu, zu) < 2.0 + 0.4*noise.noise(Vector((xu*0.3, zu*0.3, 8.0))): return "BS_QTrail"
    nz = noise.noise(Vector((xu*0.07, zu*0.07, 9.0))) + 0.15*noise.noise(Vector((xu*0.35, zu*0.35, 2.0)))
    if c.z > 9.5: return "BS_QGrass" if nz > -0.2 else "BS_QGravel"           # topo do paredao: mato ralo
    if in_fort(xu, zu): return "BS_QDust" if nz > 0.1 else "BS_QGravel"
    return "BS_QDust" if nz > 0.25 else "BS_QGravel"

def terrain():
    a = Asset("BS_QuarryTerrain"); n = GRID_N; cell = HALF*2/n
    grid = [[a.bm.verts.new((-HALF + i*cell, -HALF + j*cell, grid_h(i, j))) for j in range(n+1)] for i in range(n+1)]
    faces = []
    for i in range(n):
        for j in range(n):
            v = (grid[i][j], grid[i+1][j], grid[i+1][j+1], grid[i][j+1])
            tris = ((0, 1, 2), (0, 2, 3)) if (i + j) % 2 == 0 else ((0, 1, 3), (1, 2, 3))
            for t in tris:
                f = a.bm.faces.new([v[k] for k in t]); f.normal_update()
                if f.normal.z < 0: f.normal_flip()
                faces.append(f)
    for f in faces: a._paint([f], terrain_mat(f))
    return a

# ------------------------------------------------------------------------------------------- trilhos
def _trail_samples(step):
    pts = TRAIL_SMOOTH; out = []
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        L = math.hypot(bx-ax, bz-az); k = max(1, int(L / step))
        for s in range(k): out.append((ax + (bx-ax)*s/k, az + (bz-az)*s/k))
    out.append(pts[-1]); return out

def rails():
    """Dormentes + 2 trilhos continuos seguindo o leito (colados no terreno)."""
    a = Asset("BS_QuarryRails"); S = _trail_samples(0.25)
    gauge = 0.55
    def frame(idx):
        p0 = S[max(0, idx-3)]; p1 = S[min(len(S)-1, idx+3)]
        tx, tz = p1[0]-p0[0], p1[1]-p0[1]; tl = math.hypot(tx, tz) or 1.0
        return tx/tl, tz/tl
    # trilhos: perfil de 2 faces (topo + lado de fora) por trilho, em tiras
    for side in (-1, 1):
        prev = None
        for idx in range(0, len(S), 2):
            xu, zu = S[idx]; tx, tz = frame(idx); sx, sz = -tz, tx
            px, pz = xu + sx*gauge*side, zu + sz*gauge*side
            y = surface_u(px, pz) + 0.16
            pts = [(-(px - sx*0.04), -(pz - sz*0.04), y), (-(px + sx*0.04), -(pz + sz*0.04), y),
                   (-(px + sx*0.04), -(pz + sz*0.04), y - 0.1), (-(px - sx*0.04), -(pz - sz*0.04), y - 0.1)]
            cur = [a.bm.verts.new(p) for p in pts]
            if prev:
                for k in range(4):
                    f = a.bm.faces.new((prev[k], prev[(k+1) % 4], cur[(k+1) % 4], cur[k]))
                    a._paint([f], "BS_Rail")
            prev = cur
    # dormentes
    rnd = random.Random(3)
    for idx in range(0, len(S), 4):
        xu, zu = S[idx]; tx, tz = frame(idx)
        if rnd.random() < 0.06: continue                                   # dormentes faltando
        yaw = math.degrees(math.atan2(-tz, -tx))
        y = surface_u(xu, zu) + 0.04
        a.box((0.2, 1.55, 0.09), (-xu, -zu, y), "BS_Sleeper", rot=(rnd.uniform(-2, 2), 0, yaw + rnd.uniform(-5, 5)), bevel=0.015)
    return a

# ------------------------------------------------------------------------------------------- props
def part(a, name):
    p = Asset(name)
    if not hasattr(a, "parts"): a.parts = []
    a.parts.append(p)
    return p

def lantern(a, x, y, z):
    a.box((0.16, 0.16, 0.04), (x, y, z + 0.14), "BS_GunDark")
    a.box((0.12, 0.12, 0.2), (x, y, z), "BS_LampGlow")
    a.box((0.14, 0.14, 0.03), (x, y, z - 0.11), "BS_GunDark")

def mine_portal():
    """Boca da mina: escoramento de madeira no paredao, viga caida, breu la dentro, placa e lampioes."""
    a = Asset("BS_MinePortal"); W, H = 4.6, 4.2
    a.box((W - 0.1, 0.6, H - 0.1), (0, 0.45, H/2), "BS_Shadow")                     # breu do tunel (so dentro da moldura)
    for x in (-W/2, W/2):
        a.box((0.42, 0.42, H), (x, 0, H/2), "BS_Log", rot=(0, 0, 3), bevel=0.05)
        a.box((0.5, 0.5, 0.3), (x, 0, 0.15), "BS_RockDark", bevel=0.08)
    a.box((W + 1.2, 0.48, 0.5), (0, 0, H + 0.1), "BS_Log", rot=(0, 2, 0), bevel=0.05)  # verga
    for s in (-1, 1): a.box((0.24, 0.24, 1.9), (s*(W/2 - 0.6), -0.05, H - 0.55), "BS_Log", rot=(0, s*40, 0), bevel=0.03)  # mao-francesa
    a.box((0.34, 0.34, 3.4), (0.6, -0.9, 0.9), "BS_Log", rot=(25, 58, 0), bevel=0.04)  # viga caida
    a.box((2.2, 0.12, 0.7), (0, -0.32, H + 0.75), "BS_Plank", rot=(0, 3, 0), bevel=0.02)  # placa
    a.box((1.6, 0.02, 0.18), (0, -0.39, H + 0.78), "BS_BarrelRed")                       # letreiro "PERIGO"
    for x in (-W/2 - 0.1, W/2 + 0.1): lantern(a, x, -0.35, H - 0.9)
    rnd = random.Random(8)
    for i in range(9):                                                                   # entulho no pe
        a.ico(rnd.uniform(0.25, 0.55), (rnd.uniform(-W/2 - 1.6, W/2 + 1.6), rnd.uniform(-1.6, -0.3), 0.1), rnd.choice(("BS_QRock", "BS_QRock2", "BS_Rock")),
              scale=(1, 1, 0.7), subdiv=1, noise=0.25, seed=i)
    a.empty("LightPoint", (0, -0.6, H - 0.9))
    return a

def headframe():
    """Castelo de mineracao: torre trelicada de madeira com a roda da polia no topo (marco visual da cava)."""
    a = Asset("BS_Headframe"); H = 12.0; b0, b1 = 2.4, 1.2
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.tube((sx*b0, sy*b0, 0), (sx*b1, sy*b1, H), 0.16, "BS_Log", sides=6)
    for k in range(1, 6):
        z = H * k / 6.0; r = b0 + (b1 - b0) * k / 6.0
        for (p, q) in (((-r, -r), (r, -r)), ((r, -r), (r, r)), ((r, r), (-r, r)), ((-r, r), (-r, -r))):
            a.tube((p[0], p[1], z), (q[0], q[1], z), 0.09, "BS_Log", sides=5)
        z0 = H * (k - 1) / 6.0; r0 = b0 + (b1 - b0) * (k - 1) / 6.0
        for (p, q) in (((-r0, -r0), (r, -r)), ((r0, r0), (-r, r))):
            a.tube((p[0], p[1], z0), (q[0], q[1], z), 0.06, "BS_Log", sides=4)       # diagonais
    a.box((3.0, 3.0, 0.2), (0, 0, H), "BS_Plank", bevel=0.02)                          # plataforma
    w = part(a, "Wheel")                                                                # roda da polia (gira)
    for k in range(12):
        ang = k / 12 * 2 * math.pi; ang2 = (k + 1) / 12 * 2 * math.pi; R = 1.5
        w.tube((0, R*math.cos(ang), H + 1.9 + R*math.sin(ang)), (0, R*math.cos(ang2), H + 1.9 + R*math.sin(ang2)), 0.1, "BS_TinRust", sides=5)
        if k % 3 == 0: w.tube((0, 0, H + 1.9), (0, R*math.cos(ang), H + 1.9 + R*math.sin(ang)), 0.05, "BS_GunMetal", sides=4)
    for s in (-1, 1): a.tube((s*0.5, 0, H), (s*0.25, 0, H + 1.9), 0.1, "BS_Log", sides=5)
    a.tube((0, 0, H + 3.3), (0, 6.5, 0.4), 0.025, "BS_GunMetal", sides=4)              # cabo descendo
    lantern(a, 1.3, -1.3, H + 0.4)
    a.empty("LightPoint", (1.3, -1.3, H + 0.4))
    return a

def mine_cart(name="BS_MineCart", tipped=False, seed=1):
    a = Asset(name); rnd = random.Random(seed)
    for sx in (-0.5, 0.5):
        for sy in (-0.42, 0.42):
            a.loft([((sx, sy - 0.06, 0.2), .2, .2), ((sx, sy + 0.06, 0.2), .2, .2)], "BS_GunDark", sides=8)
    a.box((1.5, 1.05, 0.12), (0, 0, 0.36), "BS_GunDark", bevel=0.02)
    a.loft([((0, 0, 0.42), .7, .5), ((0, 0, 1.05), .82, .6)], "BS_TinRust", sides=4)     # cacamba trapezoidal
    a.box((1.66, 0.06, 0.08), (0, 0, 1.05), "BS_Rail")
    if not tipped:
        for i in range(7):                                                                 # minerio
            a.ico(rnd.uniform(0.18, 0.3), (rnd.uniform(-0.45, 0.45), rnd.uniform(-0.3, 0.3), 1.05), rnd.choice(("BS_QRock2", "BS_RockDark", "BS_Brass")),
                  subdiv=1, noise=0.3, seed=seed + i)
    return a

def shack():
    """Barraco de zinco dos mineiros: telhado inclinado, porta, janela com luz, chamine."""
    a = Asset("BS_MinerShack"); W, D, H = 4.2, 3.2, 2.6
    a.box((W, D, 0.25), (0, 0, 0.12), "BS_ConcreteDark", bevel=0.03)
    for i in range(9):                                                                     # chapas onduladas
        x = -W/2 + 0.23 + i * (W - 0.46) / 8
        a.box((0.5, D, H), (x, 0, H/2 + 0.25), "BS_Tin" if i % 3 else "BS_TinRust", bevel=0.01)
    a.box((W + 0.6, D + 0.7, 0.1), (0, 0.15, H + 0.55), "BS_TinRust", rot=(9, 0, 0), bevel=0.01)   # telhado
    a.box((0.9, 0.06, 1.9), (-0.8, -D/2 - 0.03, 1.2), "BS_Plank", bevel=0.01)                # porta
    a.box((0.9, 0.05, 0.6), (1.0, -D/2 - 0.03, 1.7), "BS_LampGlow")                          # janela acesa
    a.box((1.05, 0.08, 0.08), (1.0, -D/2 - 0.05, 1.7), "BS_Plank")
    a.tube((W/2 - 0.5, D/2 - 0.5, H), (W/2 - 0.5, D/2 - 0.5, H + 1.4), 0.12, "BS_GunMetal", sides=6)
    a.box((0.3, 0.3, 0.6), (-W/2 - 0.2, -D/2 + 0.5, 0.3), "BS_BarrelRed", bevel=0.03)
    a.empty("LightPoint", (1.0, -D/2 - 0.6, 1.7))
    return a

def lamp_post():
    a = Asset("BS_LampPost")
    a.tube((0, 0, 0), (0, 0, 3.4), 0.09, "BS_PoleWood", sides=6)
    a.tube((0, 0, 3.2), (0, -0.7, 3.25), 0.05, "BS_PoleWood", sides=5)
    a.tube((0, -0.7, 3.25), (0, -0.7, 3.0), 0.01, "BS_GunMetal", sides=4)
    lantern(a, 0, -0.7, 2.85)
    a.empty("LightPoint", (0, -0.7, 2.85))
    return a

def palisade(name="BS_Palisade", n=9, seed=2):
    """Muro de troncos apontados (4,5 m), com travessa e sacos de areia na base."""
    a = Asset(name); rnd = random.Random(seed)
    for i in range(n):
        x = -2.2 + i * 4.4 / (n - 1); hgt = rnd.uniform(2.6, 3.1)
        a.loft([((x, 0, 0), .2, .2), ((x, 0, hgt - 0.35), .19, .19), ((x, 0, hgt), .02, .02)], "BS_Log", sides=6)
        a.loft([((x, 0, hgt - 0.38), .18, .18), ((x, 0, hgt - 0.34), .19, .19)], "BS_LogEnd", sides=6)
    for z in (0.8, 2.0): a.box((4.8, 0.12, 0.18), (0, 0.22, z), "BS_Plank", rot=(0, rnd.uniform(-2, 2), 0), bevel=0.02)
    for i in range(5): a.box((0.56, 0.3, 0.18), (-1.8 + i*0.9, -0.35, 0.1), "BS_Sand" if i % 2 else "BS_SandDark", bevel=0.07)
    return a

def watchtower():
    a = Asset("BS_Watchtower"); H = 5.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            a.tube((sx*1.2, sy*1.2, 0), (sx*1.0, sy*1.0, H + 1.6), 0.14, "BS_Log", sides=6)
    for z in (1.6, 3.2):
        a.tube((-1.15, -1.15, z), (1.15, 1.15, z + 1.2), 0.07, "BS_Log", sides=4)
        a.tube((1.15, -1.15, z), (-1.15, 1.15, z + 1.2), 0.07, "BS_Log", sides=4)
    a.box((2.6, 2.6, 0.18), (0, 0, H), "BS_Plank", bevel=0.02)
    for (x, y, w, d) in ((0, -1.25, 2.6, 0.1), (0, 1.25, 2.6, 0.1), (-1.25, 0, 0.1, 2.6), (1.25, 0, 0.1, 2.6)):
        a.box((w, d, 0.9), (x, y, H + 0.55), "BS_Plank", bevel=0.01)
    a.loft([((0, 0, H + 1.6), 1.7, 1.7), ((0, 0, H + 2.5), 0.1, 0.1)], "BS_TinRust", sides=4)   # telhado piramidal
    for z in range(5): a.box((0.5, 0.07, 0.07), (1.3, 0, 0.5 + z * 0.95), "BS_Log", rot=(0, 0, 90))   # escada
    lantern(a, 0, -1.3, H + 1.2)
    a.box((0.8, 0.02, 0.5), (0, -1.32, H + 0.65), "BS_Hazard")
    a.empty("LightPoint", (0, -1.3, H + 1.2))
    return a

def fort_gate():
    """Portao do forte: dois postes com faixa de alerta, cancela quebrada, sacos de areia e holofote."""
    a = Asset("BS_FortGate")
    for x in (-2.6, 2.6):
        a.box((0.5, 0.5, 3.6), (x, 0, 1.8), "BS_Log", bevel=0.05)
        for k in range(4): a.box((0.52, 0.52, 0.22), (x, 0, 0.6 + k*0.8), "BS_Hazard" if k % 2 == 0 else "BS_GunDark")
    a.box((6.0, 0.4, 0.4), (0, 0, 3.7), "BS_Log", bevel=0.04)
    a.box((2.6, 0.12, 0.16), (-1.2, -0.3, 1.0), "BS_BarrelRed", rot=(0, -12, 0))           # cancela
    for i in range(6): a.box((0.56, 0.3, 0.18), (-3.6 + (i % 2) * 0.1, -0.6 + (i // 2) * 0.32, 0.1 + (i % 2) * 0.17), "BS_Sand", bevel=0.07)
    a.box((0.6, 0.5, 0.4), (2.6, -0.3, 3.95), "BS_GunMetal", bevel=0.04)                    # holofote
    a.box((0.4, 0.04, 0.3), (2.6, -0.56, 3.95), "BS_LampGlow")
    a.empty("LightPoint", (2.6, -0.9, 3.9))
    return a

def excavator():
    """Escavadeira enferrujada parada com a cacamba no chao (marco amarelo no fundo da cava)."""
    a = Asset("BS_Excavator")
    for s in (-1, 1):                                                                       # esteiras
        a.box((1.0, 4.4, 0.95), (s*1.45, 0, 0.48), "BS_GunDark", bevel=0.25)
        for k in range(7): a.box((1.04, 0.12, 0.08), (s*1.45, -2.0 + k*0.66, 0.96), "BS_GunMetal")
    a.box((2.4, 2.4, 0.4), (0, 0, 1.15), "BS_GunMetal", bevel=0.05)
    a.box((2.9, 3.2, 1.3), (0, 0.4, 2.0), "BS_Excavator", bevel=0.1)                         # corpo
    a.box((1.3, 1.4, 1.3), (-0.75, -0.9, 3.0), "BS_Excavator", bevel=0.08)                   # cabine
    a.box((1.2, 0.05, 0.8), (-0.75, -1.62, 3.05), "BS_Glass")
    a.box((2.9, 0.9, 1.0), (0, 1.9, 2.2), "BS_TinRust", bevel=0.06)                          # contrapeso
    a.tube((0.6, -0.8, 2.3), (0.6, -4.2, 4.6), 0.3, "BS_Excavator", sides=6)                 # lanca
    a.tube((0.6, -4.2, 4.6), (0.6, -6.0, 1.2), 0.24, "BS_Excavator", sides=6)                # braco
    a.loft([((0.6, -6.3, 0.2), .55, .45), ((0.6, -5.9, 1.2), .7, .5)], "BS_TinRust", sides=4)   # cacamba
    for k in range(4): a.box((0.08, 0.2, 0.18), (0.6 - 0.45 + k*0.3, -6.6, 0.15), "BS_GunMetal")
    a.box((0.3, 0.02, 0.3), (0.6, -1.0, 1.0), "BS_Hazard")
    return a

def conveyor():
    """Esteira transportadora inclinada sobre cavaletes, com minerio na lona (liga o fundo a bancada)."""
    a = Asset("BS_Conveyor"); L, H = 11.0, 4.2
    ang = math.atan2(H, L)
    a.box((L / math.cos(ang) + 0.4, 0.9, 0.16), (0, 0, H/2 + 0.6), "BS_GunDark", rot=(0, -math.degrees(ang), 0), bevel=0.02)
    a.box((L / math.cos(ang) + 0.4, 0.75, 0.05), (0, 0, H/2 + 0.7), "BS_Tire", rot=(0, -math.degrees(ang), 0))
    for k in range(4):
        x = -L/2 + 1 + k * (L - 2) / 3; z = 0.6 + H * (x + L/2) / L
        for s in (-1, 1): a.tube((x, s*0.4, 0), (x, s*0.4, z - 0.05), 0.07, "BS_TinRust", sides=5)
        a.tube((x, -0.45, z * 0.5), (x, 0.45, z * 0.5), 0.05, "BS_TinRust", sides=4)
    rnd = random.Random(4)
    for i in range(10):
        x = rnd.uniform(-L/2 + 0.5, L/2 - 0.5); z = 0.6 + H * (x + L/2) / L + 0.12
        a.ico(rnd.uniform(0.12, 0.22), (x, rnd.uniform(-0.2, 0.2), z + 0.08), "BS_QRock2", subdiv=1, noise=0.3, seed=i)
    a.box((1.4, 1.4, 0.9), (L/2 + 0.5, 0, H + 0.2), "BS_TinRust", bevel=0.04)                # funil no topo
    return a

def ore_pile(name, seed, s):
    a = Asset(name); rnd = random.Random(seed)
    a.ico(1.0, (0, 0, 0), "BS_QGravel", scale=(s, s*0.85, s*0.45), subdiv=2, noise=0.12, seed=seed)
    for i in range(6):
        ang = rnd.uniform(0, 2*math.pi); r = rnd.uniform(0.3, 0.9) * s
        a.ico(rnd.uniform(0.15, 0.35), (math.cos(ang)*r, math.sin(ang)*r*0.8, rnd.uniform(0.1, 0.35)*s), rnd.choice(("BS_QRock", "BS_QRock2")),
              subdiv=1, noise=0.3, seed=seed + i)
    return a

def boulder(name, seed, scale):
    a = Asset(name)
    a.ico(1.0, (0, 0, scale[2]*0.5), "BS_QRock", scale=scale, subdiv=1, noise=0.25, seed=seed)
    a.ico(0.5, (scale[0]*0.6, 0.3, 0.3), "BS_QRock2", scale=(1, 1, 0.8), subdiv=1, noise=0.3, seed=seed + 1)
    return a

def crate_stack():
    a = Asset("BS_CrateStack"); rnd = random.Random(6)
    for (x, y, z, s) in ((0, 0, 0.4, 0.8), (0.85, 0.1, 0.4, 0.8), (0.4, 0.05, 1.2, 0.75), (-0.2, 0.9, 0.35, 0.7)):
        a.box((s, s, s), (x, y, z), "BS_CrateWood", rot=(0, 0, rnd.uniform(-12, 12)), bevel=0.04)
        a.box((s + 0.02, 0.06, s + 0.02), (x, y - s/2, z), "BS_CrateFrame", rot=(0, 0, 0))
    a.box((0.6, 0.06, 0.1), (0.4, -0.4, 1.62), "BS_Hazard")
    return a

def dynamite_crate():
    a = Asset("BS_DynamiteCrate")
    a.box((0.9, 0.6, 0.55), (0, 0, 0.28), "BS_CrateWood", bevel=0.03)
    a.box((0.92, 0.62, 0.08), (0, 0, 0.5), "BS_CrateFrame")
    a.box((0.5, 0.02, 0.22), (0, -0.31, 0.28), "BS_BarrelRed")
    for i in range(5): a.tube((-0.3 + i*0.15, -0.1, 0.56), (-0.3 + i*0.15, 0.15, 0.56), 0.035, "BS_BarrelRed", sides=6)
    return a

def _build_tree(a, sc, recalc=True):
    kids = a.build(sc, recalc=recalc)
    for p in getattr(a, "parts", []):
        pk = _build_tree(p, sc); pk[0].parent = kids[0]; kids += pk
    return kids

def _tris(a): return a.tris + sum(_tris(p) for p in getattr(a, "parts", []))

def generate_quarry(only=None):
    sc = export_scene(); out = {}
    jobs = [terrain, rails, mine_portal, headframe, lambda: mine_cart(), lambda: mine_cart("BS_MineCartTipped", True, 3), shack, lamp_post,
            lambda: palisade(), watchtower, fort_gate, excavator, conveyor,
            lambda: ore_pile("BS_OrePile_A", 1, 2.2), lambda: ore_pile("BS_OrePile_B", 5, 1.4),
            lambda: boulder("BS_Boulder_A", 2, (1.6, 1.3, 1.1)), lambda: boulder("BS_Boulder_B", 9, (1.0, 0.9, 0.8)),
            crate_stack, dynamite_crate]
    for job in jobs:
        clear_scene(sc)
        a = job()
        if only and a.name not in only: continue
        kids = _build_tree(a, sc, recalc=(a.name not in ("BS_QuarryTerrain", "BS_QuarryRails")))
        export(kids, a.name + ".fbx", sc, subdir=SUB); out[a.name] = _tris(a)
    return out
