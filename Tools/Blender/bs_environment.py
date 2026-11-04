
"""
Blindspot - Cenario pos-apocaliptico (floresta) - geracao procedural low poly (ref.: Never Be Alone).
Uso: exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_environment.py", encoding="utf-8").read()); generate_environment()
Exporta para Assets/_Blindspot/Models/Environment. A estrada (ROAD_UNITY) e compartilhada com o builder da Unity.
"""
import os, math, random
_lib = r"D:\GameDev\BlindSpot\BlindSpot\Tools\Blender\bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))
from mathutils import Vector, noise

SUB = "Environment"

# ---- Variante de inverno: generate_environment(snow=True) exporta os mesmos assets com sufixo "_Snow" ----
# Materiais trocados por tons frios/secos + geometria extra de neve acumulada (topos de copas, rochas, carros, lajes).
SNOW = False
PALETTE.update({
    "BS_Snow": (0.86, 0.89, 0.93), "BS_Snow2": (0.80, 0.84, 0.89), "BS_SnowDirt": (0.66, 0.68, 0.72),
    "BS_RoadIce": (0.35, 0.38, 0.42), "BS_PineFrost": (0.15, 0.23, 0.21), "BS_PineFrost2": (0.20, 0.28, 0.26),
    "BS_BushFrost": (0.31, 0.35, 0.32), "BS_GrassDry": (0.58, 0.52, 0.38), "BS_GrassDry2": (0.67, 0.61, 0.46),
    "BS_VineDead": (0.34, 0.30, 0.24), "BS_Ice": (0.68, 0.80, 0.88),
})
SNOW_REMAP = {
    "BS_TerrainGrass": "BS_Snow", "BS_TerrainGrass2": "BS_Snow2", "BS_TerrainDirt": "BS_SnowDirt", "BS_Road": "BS_RoadIce",
    "BS_Pine": "BS_PineFrost", "BS_Pine2": "BS_PineFrost2", "BS_Bush": "BS_BushFrost", "BS_GrassA": "BS_GrassDry",
    "BS_GrassB": "BS_GrassDry2", "BS_Moss": "BS_Snow", "BS_Vine": "BS_VineDead", "BS_Vine2": "BS_VineDead",
}

def snow_remap(obj):
    """Troca os materiais do objeto pela versao de inverno."""
    me = obj.data
    for i, m in enumerate(me.materials):
        if m and m.name in SNOW_REMAP: me.materials[i] = mat(SNOW_REMAP[m.name])

def snow_box(a, size, center, rot=(0,0,0)):
    if SNOW: a.box(size, center, "BS_Snow", rot=rot, bevel=min(size)*0.35)
# Estrada em coordenadas da UNITY (x, z). Blender: (x_b, y_b) = (-x, -z)
ROAD_UNITY = [(-75,-10),(-45,-5),(-20,4),(4,11),(28,6),(50,-4),(75,-14)]
HALF = 65.0

def _road_b(): return [(-x, -z) for (x, z) in ROAD_UNITY]

def dist_to_road(x, y):
    pts = _road_b(); best = 1e9
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        dx, dy = bx-ax, by-ay; L2 = dx*dx+dy*dy
        t = max(0.0, min(1.0, ((x-ax)*dx + (y-ay)*dy) / L2))
        px, py = ax+dx*t, ay+dy*t
        best = min(best, math.hypot(x-px, y-py))
    return best

def height(x, y):
    h = 1.8*noise.noise(Vector((x*0.028, y*0.028, 0.3))) + 0.7*noise.noise(Vector((x*0.085, y*0.085, 1.7)))
    d = dist_to_road(x, y)
    road_h = 0.6*noise.noise(Vector((x*0.012, y*0.012, 5.0))) - 0.2
    if d < 9: h = road_h + (h - road_h) * max(0.0, (d - 4.5) / 4.5)
    r = math.hypot(x, y)
    if r < 14: h *= max(0.0, (r - 9) / 5)                     # clareira central plana
    e = max(abs(x), abs(y))
    if e > 52: h += (e - 52) * 0.35                            # bordas sobem (limite natural)
    return h

GRID_N = 104                                                   # 1,25 m por celula
_hcache = {}

def grid_h(i, j):
    k = (i, j)
    if k not in _hcache:
        cell = HALF*2/GRID_N; _hcache[k] = height(-HALF + i*cell, -HALF + j*cell)
    return _hcache[k]

def surface(x, y):
    """Altura exata da malha do terreno (interpolacao no mesmo triangulo da diagonal alternada)."""
    cell = HALF*2/GRID_N
    fi = (x + HALF)/cell; fj = (y + HALF)/cell
    i = min(GRID_N-1, max(0, int(math.floor(fi)))); j = min(GRID_N-1, max(0, int(math.floor(fj))))
    u = fi - i; v = fj - j
    h00, h10, h11, h01 = grid_h(i, j), grid_h(i+1, j), grid_h(i+1, j+1), grid_h(i, j+1)
    if (i + j) % 2 == 0:
        return h00 + u*(h10-h00) + v*(h11-h10) if u >= v else h00 + v*(h01-h00) + u*(h11-h01)
    return h00 + u*(h10-h00) + v*(h01-h00) if u + v <= 1 else h11 + (1-u)*(h01-h11) + (1-v)*(h10-h11)

def terrain_mat(cx, cy):
    """Material por triangulo (centroide): manchas organicas em vez de quadrados de celula inteira."""
    d = dist_to_road(cx, cy)
    nz = noise.noise(Vector((cx*0.07, cy*0.07, 9.0))) + 0.12*noise.noise(Vector((cx*0.4, cy*0.4, 3.0)))
    if d < 4.6 or nz > 0.42 or math.hypot(cx, cy) < 5.0 + 1.2*nz: return "BS_TerrainDirt"   # acostamento/trilhas
    return "BS_TerrainGrass2" if nz > 0.05 else "BS_TerrainGrass"

def terrain():
    a = Asset("BS_Terrain"); n = GRID_N; cell = HALF*2/n
    grid = [[a.bm.verts.new((-HALF + i*cell, -HALF + j*cell, grid_h(i, j))) for j in range(n+1)] for i in range(n+1)]
    for i in range(n):
        for j in range(n):
            v = (grid[i][j], grid[i+1][j], grid[i+1][j+1], grid[i][j+1])
            # triangula na diagonal alternada (look facetado); o asfalto fica na malha BS_RoadStrip
            tris = ((0, 1, 2), (0, 2, 3)) if (i + j) % 2 == 0 else ((0, 1, 3), (1, 2, 3))
            for t in tris:
                f = a.bm.faces.new([v[k] for k in t])
                c = f.calc_center_median()
                a._paint([f], terrain_mat(c.x, c.y))
    return a

def road_strip():
    """Asfalto continuo seguindo o tracado (sem degraus de celula), colado na superficie do terreno."""
    a = Asset("BS_RoadStrip"); pts = _road_b(); W = 3.4; lanes = (-1.0, -0.5, 0.0, 0.5, 1.0)
    samples = []
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):
        L = math.hypot(bx-ax, by-ay); n = max(1, int(L / 1.0))
        for k in range(n): samples.append((ax + (bx-ax)*k/n, ay + (by-ay)*k/n))
    samples.append(pts[-1])
    rows = []
    for idx, (x, y) in enumerate(samples):
        p0 = samples[max(0, idx-2)]; p1 = samples[min(len(samples)-1, idx+2)]      # tangente suavizada nas curvas
        tx, ty = p1[0]-p0[0], p1[1]-p0[1]; tl = math.hypot(tx, ty) or 1.0
        sx, sy = -ty/tl, tx/tl
        row = []
        for l in lanes:
            px, py = x + sx*W*l, y + sy*W*l
            px = max(-HALF, min(HALF, px)); py = max(-HALF, min(HALF, py))
            row.append(a.bm.verts.new((px, py, surface(px, py) + 0.04)))
        rows.append(row)
    for r0, r1 in zip(rows, rows[1:]):
        for k in range(len(lanes)-1):
            f = a.bm.faces.new((r0[k], r0[k+1], r1[k+1], r1[k])); f.normal_update()
            if f.normal.z < 0: f.normal_flip()                      # face sempre para cima
            a._paint([f], "BS_Road")
    return a

def pine(name, H, tiers, seed):
    rnd = random.Random(seed); a = Asset(name)
    a.loft([((0,0,0),.26,.26),((0,0,H*0.35),.18,.18),((0,0,H),.05,.05)], "BS_Bark", sides=7)
    base = H*0.22
    for k in range(tiers):
        t = k/(tiers-1)
        zb = base + (H-base)*t*0.9; zt = zb + (H-base)*0.28
        R = (2.6 - 2.1*t) * (H/12.0) * rnd.uniform(0.9, 1.1)
        m = "BS_Pine" if k % 2 == 0 else "BS_Pine2"
        a.loft([((0,0,zt),R*0.12,R*0.12),((0,0,zb+0.35),R*0.92,R*0.92),((0,0,zb),R,R)], m, sides=9, jitter=0.18, seed=seed*7+k)
        if SNOW:                                                   # neve acumulada no topo de cada camada (irregular)
            zc = zb + 0.42 + (zt - zb - 0.42) * 0.35
            a.loft([((0,0,zt+0.04),R*0.13,R*0.13),((0,0,zc),R*0.62,R*0.62),((0,0,zb+0.44),R*0.86,R*0.86)], "BS_Snow",
                   sides=9, jitter=0.22, seed=seed*13+k)
    a.loft([((0,0,H*0.93),.35,.35),((0,0,H*1.08),.03,.03)], "BS_Pine2", sides=6)
    if SNOW: a.loft([((0,0,H*0.97),.3,.3),((0,0,H*1.1),.04,.04)], "BS_Snow", sides=6)
    return a

def dead_tree(seed=3):
    rnd = random.Random(seed); a = Asset("BS_DeadTree")
    a.loft([((0,0,0),.3,.3),((0.15,0.05,2.5),.2,.2),((0.05,0.2,5),.14,.14),((-0.2,0.25,7.2),.05,.05)], "BS_DeadWood", sides=7)
    for i in range(5):
        z = 2.2 + i*1.0; ang = rnd.uniform(0, 2*math.pi); L = rnd.uniform(1.2, 2.2) * (1 - i*0.12)
        p0 = (0.08, 0.1, z); p1 = (p0[0]+math.cos(ang)*L, p0[1]+math.sin(ang)*L, z + L*0.55)
        a.loft([(p0,.08,.08),(lerp(p0,p1,.6),.05,.05),(p1,.015,.015)], "BS_DeadWood", sides=5)
    return a

def bush(name, seed, m="BS_Bush"):
    rnd = random.Random(seed); a = Asset(name)
    for i in range(5):
        r = rnd.uniform(0.35, 0.6); c = (rnd.uniform(-0.45,0.45), rnd.uniform(-0.45,0.45), r*0.65)
        a.ico(r, c, m if i % 2 == 0 else "BS_Pine2", scale=(1,1,0.8), subdiv=1, noise=0.18, seed=seed+i)
        if SNOW: a.ico(r*0.75, (c[0], c[1], c[2]+r*0.45), "BS_Snow", scale=(1,1,0.45), subdiv=1, noise=0.2, seed=seed+i+20)
    return a

def grass(name, seed, n=11):
    rnd = random.Random(seed); a = Asset(name)
    for i in range(n):
        ang = rnd.uniform(0, 2*math.pi); r = rnd.uniform(0, 0.16)
        bx, by = math.cos(ang)*r, math.sin(ang)*r
        h = rnd.uniform(0.35, 0.65); lean = rnd.uniform(0.05, 0.22); la = rnd.uniform(0, 2*math.pi)
        w = rnd.uniform(0.035, 0.06); px, py = -math.sin(la)*w, math.cos(la)*w
        tip = (bx + math.cos(la)*lean, by + math.sin(la)*lean, h)
        a.tri((bx-px, by-py, 0), (bx+px, by+py, 0), tip, "BS_GrassA" if i % 3 else "BS_GrassB")
    return a

def rock(name, seed, scale):
    a = Asset(name)
    a.ico(1.0, (0,0,scale[2]*0.55), "BS_Rock", scale=scale, subdiv=1, noise=0.22, seed=seed)
    a.ico(0.45, (scale[0]*0.7,0.2,0.25), "BS_RockDark", scale=(1,1,0.8), subdiv=1, noise=0.25, seed=seed+1)
    if SNOW:                                                       # capa de neve + crosta de gelo escorrendo
        a.ico(0.88, (0.05,0,scale[2]*0.95), "BS_Snow", scale=(scale[0]*0.95,scale[1]*0.95,scale[2]*0.32), subdiv=1, noise=0.18, seed=seed+5)
        rnd = random.Random(seed)
        for i in range(4):
            ang = rnd.uniform(0, 2*math.pi); rr = scale[0]*0.85
            a.ico(0.18, (math.cos(ang)*rr, math.sin(ang)*rr*0.8, scale[2]*0.55), "BS_Ice", scale=(0.7,0.7,1.6), subdiv=1, noise=0.3, seed=seed+i+9)
    return a

def ice_rock(name, seed):
    """Rocha coberta de gelo com cristais pontiagudos (so no inverno)."""
    rnd = random.Random(seed); a = Asset(name)
    a.ico(1.0, (0,0,0.45), "BS_RockDark", scale=(1.2,1.0,0.7), subdiv=1, noise=0.25, seed=seed)
    a.ico(0.95, (0,0,0.62), "BS_Ice", scale=(1.15,0.95,0.45), subdiv=1, noise=0.2, seed=seed+1)
    for i in range(7):
        ang = rnd.uniform(0, 2*math.pi); r = rnd.uniform(0.3, 0.9); h = rnd.uniform(0.5, 1.1)
        base = (math.cos(ang)*r, math.sin(ang)*r*0.8, 0.55)
        a.loft([(base, .12, .1), ((base[0]*1.1, base[1]*1.1, base[2]+h), .01, .01)], "BS_Ice", sides=5)
    a.ico(0.7, (0.2,-0.1,0.95), "BS_Snow", scale=(1.2,1.0,0.3), subdiv=1, noise=0.2, seed=seed+3)
    return a

def snow_drift(name, seed, scale):
    """Monte de neve baixo e facetado (substitui parte da grama no inverno)."""
    a = Asset(name)
    a.ico(1.0, (0,0,0), "BS_Snow", scale=scale, subdiv=2, noise=0.12, seed=seed)
    a.ico(0.6, (scale[0]*0.5,0.1,0), "BS_Snow2", scale=(scale[0]*0.6,scale[1]*0.7,scale[2]*0.8), subdiv=1, noise=0.15, seed=seed+1)
    return a

def car(name, paint, missing_wheel, seed):
    rnd = random.Random(seed); a = Asset(name)
    a.box((1.8,4.3,0.55),(0,0,0.62),paint,bevel=0.08)                        # carroceria
    a.box((1.7,2.1,0.5),(0,0.25,1.13),paint,bevel=0.12)                       # cabine
    a.box((1.72,0.06,0.36),(0,-0.86,1.12),"BS_Glass",rot=(-28,0,0))          # para-brisa
    a.box((1.72,0.06,0.32),(0,1.34,1.1),"BS_Glass",rot=(30,0,0))
    for y in (-0.2, 0.7): a.box((1.74,0.75,0.3),(0,y,1.15),"BS_Glass")       # janelas laterais
    for (x, y) in ((-0.82,-1.35),(0.82,-1.35),(-0.82,1.35),(0.82,1.35)):
        if (x, y) == missing_wheel:
            a.box((0.3,0.5,0.25),(x*0.95,y,0.32),"BS_Rust",bevel=0.04); continue
        a.loft([((x-0.12,y,0.36),.36,.36),((x+0.12,y,0.36),.36,.36)], "BS_Tire", sides=8)
    for i in range(5):
        a.box((rnd.uniform(0.3,0.7),rnd.uniform(0.3,0.8),0.02),(rnd.uniform(-0.5,0.5),rnd.uniform(-1.8,1.6),0.905 if i < 3 else 1.385),"BS_Rust",rot=(0,0,rnd.uniform(0,90)))
    a.box((1.82,0.25,0.18),(0,-2.17,0.48),"BS_GunDark",bevel=0.03); a.box((1.82,0.25,0.18),(0,2.17,0.48),"BS_GunDark",bevel=0.03)
    for x in (-0.6, 0.6): a.box((0.3,0.04,0.12),(x,-2.16,0.75),"BS_Glass")
    a.ico(0.35,(0.3,0.6,1.42),"BS_Moss",scale=(1.6,1.2,0.4),noise=0.2,seed=seed)    # musgo no teto
    snow_box(a, (1.6,1.9,0.1), (0,0.25,1.42)); snow_box(a, (1.7,1.3,0.09), (0,-1.5,0.93)); snow_box(a, (1.7,0.8,0.08), (0,1.8,0.93))
    return a

def power_pole():
    a = Asset("BS_PowerPole")
    a.loft([((0,0,0),.16,.16),((0,0,8),.12,.12)], "BS_PoleWood", sides=7)
    a.box((2.2,0.14,0.14),(0,0,7.3),"BS_PoleWood",bevel=0.02)
    for x in (-0.9,-0.3,0.3,0.9): a.loft([((x,0,7.37),.05,.05),((x,0,7.55),.035,.035)], "BS_Bone", sides=6)
    a.box((0.4,0.4,0.6),(0,-0.25,6.2),"BS_ConcreteDark",bevel=0.05)          # transformador
    snow_box(a, (2.1,0.16,0.06), (0,0,7.4)); snow_box(a, (0.38,0.38,0.08), (0,-0.25,6.53))
    return a

def fence(seed=5):
    rnd = random.Random(seed); a = Asset("BS_FenceBroken")
    for x in (-1.9, 0, 1.9): a.box((0.12,0.12,1.3),(x,0,0.65),"BS_PoleWood",rot=(rnd.uniform(-6,6),0,0),bevel=0.015)
    a.box((3.9,0.05,0.16),(0,-0.08,1.05),"BS_Plank",bevel=0.01)
    a.box((2.1,0.05,0.16),(-0.9,-0.08,0.6),"BS_Plank",rot=(0,8,0),bevel=0.01)
    a.box((1.6,0.05,0.16),(1.4,-0.2,0.25),"BS_Plank",rot=(0,-35,20),bevel=0.01)       # tabua caida
    snow_box(a, (3.8,0.07,0.04), (0,-0.08,1.15))
    for x in (-1.9, 0, 1.9): snow_box(a, (0.13,0.13,0.05), (x,0,1.32))
    return a

def vines(a, x0, x1, y, z_top, length, seed, axis="x"):
    rnd = random.Random(seed)
    n = int(abs(x1-x0)/0.35)
    for i in range(n):
        if rnd.random() < 0.35: continue
        t = x0 + (x1-x0)*i/n; L = length*rnd.uniform(0.3, 1.0)
        pos = (t, y, z_top-L/2) if axis == "x" else (y, t, z_top-L/2)
        size = (rnd.uniform(0.18,0.35), 0.06, L) if axis == "x" else (0.06, rnd.uniform(0.18,0.35), L)
        a.box(size, pos, "BS_Vine" if i % 2 else "BS_Vine2", rot=(0,0,rnd.uniform(-5,5)))
        if rnd.random() < 0.5:
            cpos = (pos[0], pos[1], z_top - 0.1) 
            a.ico(rnd.uniform(0.25,0.45), cpos, "BS_Vine2", scale=(1.3,0.6,0.8) if axis=="x" else (0.6,1.3,0.8), noise=0.25, seed=seed+i)

def ruin():
    """Predio de concreto de 2 andares, aberturas, terraco e trepadeiras (estilo Never Be Alone)."""
    a = Asset("BS_RuinBuilding"); W, D, H = 10.0, 7.0, 3.1; t = 0.3
    def wall_x(y, segs):
        for (x0, x1, z0, z1) in segs: a.box((x1-x0, t, z1-z0), ((x0+x1)/2, y, (z0+z1)/2), "BS_Concrete", bevel=0.02)
    def wall_y(x, segs):
        for (y0, y1, z0, z1) in segs: a.box((t, y1-y0, z1-z0), (x, (y0+y1)/2, (z0+z1)/2), "BS_Concrete", bevel=0.02)
    for f in range(2):
        zb = f*H; zt = zb+H
        # frente (y = -D/2): porta de 1,6 m (passagem do NavMesh para os zumbis) + 2 janelas
        wall_x(-D/2, [(-5,-3.4,zb,zt),(-2.2,-0.8,zb,zt),(0.8,1.4,zb,zt),(2.6,5,zb,zt),
                      (-3.4,-2.2,zb,zb+1.0),(-3.4,-2.2,zb+2.3,zt),(1.4,2.6,zb+1.0 if f else zb+2.4,zb+1.0 if f else zt),(1.4,2.6,zb+2.3,zt),
                      (-0.8,0.8,zb+2.4,zt)] + ([(-0.8,0.8,zb,zb+1.0)] if f else []))
        # fundos: porta no terreo (segunda entrada: a horda flanqueia, nao da para "acampar" numa porta so), janela em cima
        if f == 0: wall_x(D/2, [(-5,-0.8,zb,zt),(-0.8,0.8,zb+2.4,zt),(0.8,5,zb,zt)])
        else: wall_x(D/2, [(-5,-1.5,zb,zt),(-1.5,1.5,zb,zb+1.0),(-1.5,1.5,zb+2.2,zt),(1.5,5,zb,zt)])
        wall_y(-W/2, [(-3.5,-1,zb,zt),(-1,1,zb,zb+1.0),(-1,1,zb+2.2,zt),(1,3.5,zb,zt)])
        wall_y(W/2, [(-3.5,3.5,zb,zt if f == 0 else zb+1.6)])                 # parede leste quebrada em cima
        a.box((W+0.4, D+0.4, 0.25), (0, 0, zt), "BS_ConcreteDark", bevel=0.04)  # laje
        snow_box(a, (W+0.2, D+0.2, 0.14), (0, 0, zt+0.16))
    for x in (-4.8, 4.8): a.box((0.08,1.4,1.0),(x,-D/2-0.7,H+0.55),"BS_GunDark")   # varanda
    a.box((9.6,0.08,0.08),(0,-D/2-1.4,H+1.05),"BS_GunDark"); a.box((9.8,1.5,0.15),(0,-D/2-0.75,H+0.05),"BS_ConcreteDark")
    for i in range(12): a.box((0.04,0.04,1.0),(-4.6+i*0.84,-D/2-1.4,H+0.55),"BS_GunDark")
    a.box((4.0,3.0,0.12),(2.2,1.2,2*H+0.2),"BS_Moss",bevel=0.02)            # musgo no telhado
    for i in range(4): a.ico(0.8,(-3+i*2.1,-1+i*0.6,2*H+0.35),"BS_Vine",scale=(1.2,1.0,0.5),noise=0.25,seed=40+i)
    vines(a, -5, 5, -D/2-0.18, 2*H+0.2, 3.5, 11)
    vines(a, -5, 5, -D/2-1.45, H+1.0, 1.4, 12)
    vines(a, -3.5, 3.5, -W/2-0.18, 2*H+0.2, 4.2, 13, axis="y")
    vines(a, -5, 5, D/2+0.18, 2*H, 3.0, 14)
    return a

def overpass():
    a = Asset("BS_Overpass"); L = 34.0; Wd = 9.0; Hh = 7.0
    a.box((Wd, L, 1.1),(0, 0, Hh), "BS_Concrete", bevel=0.06)
    snow_box(a, (Wd-1.0, L-0.6, 0.16), (0, 0, Hh+0.6))
    for x in (-Wd/2+0.25, Wd/2-0.25): a.box((0.45, L, 0.9),(x, 0, Hh+1.0), "BS_ConcreteDark", bevel=0.05)
    for y in (-8.5, 8.5):
        a.box((6.5, 1.6, Hh), (0, y, Hh/2), "BS_Concrete", bevel=0.08)
        a.box((7.5, 2.0, 0.6), (0, y, Hh-0.5), "BS_ConcreteDark", bevel=0.06)
    for i in range(6): a.box((Wd*0.9, 0.5, 0.25), (0, L/2+0.25+i*0.42, Hh-0.15-i*0.25), "BS_ConcreteDark", rot=(12+i*4,0,0))  # ponta quebrada
    vines(a, -Wd/2, Wd/2, -L/2+0.1, Hh-0.5, 2.5, 21)
    vines(a, -L/2+2, L/2-2, -Wd/2-0.05, Hh-0.5, 3.0, 22, axis="y")
    vines(a, -L/2+2, L/2-2, Wd/2+0.05, Hh-0.5, 2.2, 23, axis="y")
    return a

def generate_environment(snow=False):
    """snow=True: variante de inverno (BS_*_Snow.fbx) para o Scene_SnowForest."""
    global SNOW
    SNOW = snow
    sc = export_scene(); out = {}
    jobs = [terrain, road_strip, lambda: pine("BS_Pine_A", 10, 6, 1), lambda: pine("BS_Pine_B", 13, 7, 2), lambda: pine("BS_Pine_C", 8, 5, 3),
            dead_tree, lambda: bush("BS_Bush_A", 4), lambda: bush("BS_Bush_B", 9),
            lambda: grass("BS_Grass_A", 1), lambda: grass("BS_Grass_B", 2, 14),
            lambda: rock("BS_Rock_A", 3, (1.4,1.1,0.8)), lambda: rock("BS_Rock_B", 7, (0.9,0.8,0.6)),
            lambda: car("BS_CarWreck_A", "BS_CarBlue", (0.82,1.35), 5), lambda: car("BS_CarWreck_B", "BS_CarRed", (-0.82,-1.35), 6),
            power_pole, fence, ruin, overpass]
    if snow:
        jobs += [lambda: ice_rock("BS_IceRock", 11), lambda: snow_drift("BS_SnowDrift_A", 2, (1.6,1.2,0.35)),
                 lambda: snow_drift("BS_SnowDrift_B", 5, (2.4,1.4,0.5))]
    suffix = "_Snow" if snow else ""
    try:
        for job in jobs:
            clear_scene(sc)
            a = job(); kids = a.build(sc, recalc=(a.name not in ("BS_Terrain", "BS_RoadStrip")))
            if snow: snow_remap(kids[0])
            export(kids, a.name + suffix + ".fbx", sc, subdir=SUB); out[a.name + suffix] = a.tris
    finally:
        SNOW = False
    return out
