"""
Blindspot - Itens construiveis (modo construcao, tecla B). Low poly fosco no estilo do resto do jogo.
Uso (Blender > Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_props.py", encoding="utf-8").read()); generate_props()
Exporta para Assets/_Blindspot/Models/Props. Pecas moveis sao sub-objetos (Head das torretas, Spikes, Supply);
empties: Muzzle (cano da torreta, filho do Head), LightPoint (LED/luz).
Convencao: frente = -Y (vira +Z na Unity), +Z para cima, pivo no chao.
Material novo => adicionar a cor tambem no Palette do BlindspotSceneBuilder.
"""
import math, random
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))

PALETTE.update({
    "BS_Sand": (0.62, 0.55, 0.40), "BS_SandDark": (0.50, 0.44, 0.32), "BS_Olive": (0.33, 0.37, 0.24),
    "BS_LedRed": (1.0, 0.15, 0.10), "BS_LedGreen": (0.20, 1.0, 0.35), "BS_MedWhite": (0.86, 0.86, 0.82),
    "BS_MedRed": (0.78, 0.12, 0.10),
})
SUB = "Props"

def part(a, name):
    p = Asset(name)
    if not hasattr(a, "parts"): a.parts = []
    a.parts.append(p)
    return p

def sandbag(a, x, y, z, rz, m):
    a.box((0.56, 0.3, 0.17), (x, y, z), m, rot=(0, 0, rz), bevel=0.07)

def sandbags():
    a = Asset("BS_Sandbags"); rnd = random.Random(4)
    for row in range(3):                                         # muro em "U" baixo, juntas desencontradas
        off = 0.27 if row % 2 else 0.0
        for i in range(5 if row % 2 == 0 else 4):
            x = -1.08 + off + i * 0.54
            sandbag(a, x + rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03), 0.09 + row * 0.165, rnd.uniform(-5, 5),
                    "BS_Sand" if (i + row) % 3 else "BS_SandDark")
    for sx in (-1, 1):                                           # alas
        for row in range(2):
            sandbag(a, sx * 1.32, 0.3, 0.09 + row * 0.165, 90 + sx * 8, "BS_SandDark" if row else "BS_Sand")
    return a

def barbed_wire():
    a = Asset("BS_BarbedWire"); rnd = random.Random(7)
    for x in (-1.15, 1.15):                                      # cavaletes em X
        for s in (-1, 1):
            a.box((0.07, 0.07, 1.05), (x, s * 0.12, 0.45), "BS_PoleWood", rot=(s * 28, 0, 0), bevel=0.01)
    for z in (0.28, 0.52, 0.76):                                 # fios + farpas
        a.tube((-1.2, 0, z), (1.2, 0, z), 0.008, "BS_GunMetal", sides=4)
        for i in range(16):
            x = -1.1 + i * 0.147 + rnd.uniform(-0.02, 0.02)
            a.box((0.05, 0.008, 0.008), (x, 0, z), "BS_GunMetal", rot=(rnd.uniform(0, 180), 45, 0))
    for i in range(10):                                          # serpentina (concertina)
        ang0 = i * 0.9
        cx = -1.0 + i * 0.22
        pts = [(cx + 0.03 * k, 0.32 * math.cos(ang0 + k * 0.9), 0.4 + 0.32 * math.sin(ang0 + k * 0.9)) for k in range(8)]
        for p0, p1 in zip(pts, pts[1:]): a.tube(p0, p1, 0.006, "BS_GunMetal", sides=4)
    return a

def landmine():
    a = Asset("BS_Landmine")
    a.loft([((0, 0, 0), .2, .2), ((0, 0, 0.05), .19, .19), ((0, 0, 0.07), .15, .15)], "BS_Olive", sides=12)
    a.loft([((0, 0, 0.07), .07, .07), ((0, 0, 0.095), .06, .06)], "BS_GunDark", sides=10)   # placa de pressao
    for i in range(4):
        ang = i * math.pi / 2
        a.box((0.03, 0.03, 0.02), (math.cos(ang) * 0.15, math.sin(ang) * 0.15, 0.06), "BS_GunMetal")
    a.box((0.02, 0.02, 0.012), (0.1, -0.06, 0.07), "BS_LedRed")
    a.empty("LightPoint", (0.1, -0.06, 0.12))
    return a

def spike_trap():
    a = Asset("BS_SpikeTrap"); rnd = random.Random(3)
    a.box((1.3, 1.3, 0.06), (0, 0, 0.03), "BS_Plank", bevel=0.01)
    for x in (-0.6, 0.6): a.box((0.08, 1.32, 0.08), (x, 0, 0.06), "BS_PoleWood", bevel=0.01)
    s = part(a, "Spikes")
    for i in range(6):
        for j in range(6):
            x = -0.5 + i * 0.2 + rnd.uniform(-0.03, 0.03); y = -0.5 + j * 0.2 + rnd.uniform(-0.03, 0.03)
            h = rnd.uniform(0.16, 0.24)
            s.loft([((x, y, 0.05), .025, .025), ((x, y, 0.05 + h), .003, .003)], "BS_Rust" if (i + j) % 3 else "BS_GunMetal", sides=4)
    return a

def turret(name, heavy=False):
    a = Asset(name)
    # tripe / base
    if heavy:
        for i in range(8):                                       # anel de sacos de areia
            ang = i * math.pi / 4
            sandbag(a, math.cos(ang) * 0.62, math.sin(ang) * 0.62, 0.09, math.degrees(ang) + 90, "BS_Sand" if i % 2 else "BS_SandDark")
        a.loft([((0, 0, 0.15), .22, .22), ((0, 0, 0.75), .16, .16)], "BS_GunDark", sides=8)
    else:
        for i in range(3):
            ang = i * 2 * math.pi / 3 + math.pi / 2
            a.tube((0, 0, 0.6), (math.cos(ang) * 0.45, math.sin(ang) * 0.45, 0.0), 0.02, "BS_GunMetal", sides=6)
        a.loft([((0, 0, 0.5), .07, .07), ((0, 0, 0.72), .06, .06)], "BS_GunDark", sides=8)
        a.box((0.22, 0.16, 0.14), (0.2, 0.15, 0.12), "BS_Olive", bevel=0.01)          # caixa de municao no chao
    h = part(a, "Head")
    z = 0.86 if heavy else 0.82
    if heavy:
        h.box((0.42, 0.55, 0.3), (0, 0.05, z), "BS_Olive", bevel=0.03)
        h.box((0.46, 0.08, 0.36), (0, -0.25, z + 0.04), "BS_GunMetal", bevel=0.02)   # escudo
        h.tube((0, -0.2, z + 0.02), (0, -0.95, z + 0.02), 0.055, "BS_GunDark", sides=8)
        h.tube((0, -0.88, z + 0.02), (0, -1.0, z + 0.02), 0.075, "BS_GunMetal", sides=8)
        h.box((0.18, 0.2, 0.16), (0.27, 0.1, z), "BS_GunDark", bevel=0.01)
        h.empty("Muzzle", (0, -1.02, z + 0.02))
    else:
        h.box((0.2, 0.42, 0.18), (0, 0.0, z), "BS_Olive", bevel=0.02)
        h.tube((0, -0.2, z + 0.02), (0, -0.62, z + 0.02), 0.022, "BS_GunDark", sides=8)
        h.tube((0, -0.55, z + 0.02), (0, -0.66, z + 0.02), 0.032, "BS_GunMetal", sides=8)
        h.box((0.12, 0.14, 0.12), (0.15, 0.04, z - 0.03), "BS_GunDark", bevel=0.01)   # carregador lateral
        h.box((0.08, 0.08, 0.06), (0, -0.12, z + 0.13), "BS_GunDark", bevel=0.01)     # sensor
        h.box((0.03, 0.01, 0.03), (0, -0.165, z + 0.13), "BS_LedGreen")
        h.empty("Muzzle", (0, -0.68, z + 0.02))
    h.empty("LightPoint", (0, -0.17, z + (0.13 if not heavy else 0.25)))
    return a

def med_station():
    a = Asset("BS_MedStation")
    a.box((0.7, 0.5, 0.45), (0, 0, 0.225), "BS_MedWhite", bevel=0.03)
    for (sx, sy, rx) in ((0.36, 0, 0), (-0.36, 0, 0)):
        a.box((0.02, 0.22, 0.07), (sx, sy, 0.3), "BS_MedRed")                           # cruz lateral
        a.box((0.02, 0.07, 0.22), (sx, sy, 0.3), "BS_MedRed")
    a.box((0.22, 0.02, 0.07), (0, -0.26, 0.3), "BS_MedRed"); a.box((0.07, 0.02, 0.22), (0, -0.26, 0.3), "BS_MedRed")
    a.box((0.74, 0.54, 0.05), (0, 0, 0.47), "BS_GunMetal", bevel=0.01)
    s = part(a, "Supply")
    for i, (x, y) in enumerate(((-0.18, -0.08), (0.0, 0.08), (0.18, -0.06))):
        s.box((0.14, 0.12, 0.16), (x, y, 0.58), "BS_MedWhite" if i % 2 == 0 else "BS_MedRed", bevel=0.015)
    a.empty("LightPoint", (0, 0, 0.9))
    return a

def decoy():
    a = Asset("BS_Decoy")
    a.box((0.34, 0.16, 0.24), (0, 0, 0.12), "BS_Olive", bevel=0.02)
    a.loft([((-0.08, -0.081, 0.13), .065, .065), ((-0.08, -0.085, 0.13), .06, .06)], "BS_GunDark", sides=10)   # alto-falante
    a.box((0.08, 0.02, 0.05), (0.09, -0.081, 0.17), "BS_GunDark")
    a.box((0.025, 0.012, 0.025), (0.1, -0.085, 0.07), "BS_LedRed")
    a.tube((0.13, 0.04, 0.24), (0.2, 0.08, 0.68), 0.008, "BS_GunMetal", sides=5)                                 # antena
    a.box((0.3, 0.03, 0.03), (0, 0.0, 0.27), "BS_GunDark")                                                       # alca
    a.empty("LightPoint", (0.1, -0.12, 0.08))
    return a

def generate_props():
    sc = export_scene(); out = {}
    for fn in (sandbags, barbed_wire, landmine, spike_trap, lambda: turret("BS_Sentry"), lambda: turret("BS_HeavyTurret", True),
               med_station, decoy):
        clear_scene(sc)
        a = fn(); kids = a.build(sc); tris = a.tris
        for p in getattr(a, "parts", []):
            pk = p.build(sc); pk[0].parent = kids[0]; kids += pk; tris += p.tris
        export(kids, a.name + ".fbx", sc, subdir=SUB); out[a.name] = tris
    return out
