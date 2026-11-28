"""
Blindspot - Torres do modo Defesa (Tower Defense). Low poly fosco, mesmo estilo das torretas do bs_props.py.
Uso (Blender > Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_towers.py", encoding="utf-8").read()); generate_towers()
Exporta para Assets/_Blindspot/Models/Towers. Cada torre: base fixa + sub-objeto "Head" (gira para mirar, pivo no eixo
vertical da torre) com o empty "Muzzle" (ponto de disparo). Peca extra: "Coil" (tesla). Nada de peca dentro de peca: o FBX inverte o neto.
Convencao: frente = -Y (vira +Z na Unity), +Z para cima, pivo no chao. Base hexagonal de concreto comum a todas
(~1,6 m de diametro) — e o "lote" que o jogador reconhece como torre.
Material novo => adicionar a cor tambem no Palette do BlindspotSceneBuilder.
"""
import math
_lib = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))

PALETTE.update({
    "BS_Sand": (0.62, 0.55, 0.40), "BS_SandDark": (0.50, 0.44, 0.32), "BS_Olive": (0.33, 0.37, 0.24),
    "BS_LedRed": (1.0, 0.15, 0.10), "BS_LedGreen": (0.20, 1.0, 0.35),
    "BS_Copper": (0.72, 0.42, 0.22), "BS_TeslaGlow": (0.35, 0.85, 1.0), "BS_FlameGlow": (1.0, 0.45, 0.10),
    "BS_TowerPlate": (0.42, 0.44, 0.40), "BS_FuelTank": (0.76, 0.58, 0.12),
})
SUB = "Towers"

def part(a, name):
    p = Asset(name)
    if not hasattr(a, "parts"): a.parts = []
    a.parts.append(p)
    return p

def pad(a, top=0.2):
    """Base hexagonal de concreto + faixa de alerta: identidade comum das torres."""
    a.loft([((0, 0, 0.0), .82, .82), ((0, 0, top - 0.04), .8, .8), ((0, 0, top), .74, .74)], "BS_Concrete", sides=6)
    a.loft([((0, 0, top), .52, .52), ((0, 0, top + 0.05), .5, .5)], "BS_Hazard", sides=6)
    for i in range(6):                                            # parafusos
        ang = i * math.pi / 3 + math.pi / 6
        a.box((0.06, 0.06, 0.03), (math.cos(ang) * 0.66, math.sin(ang) * 0.66, top + 0.01), "BS_GunMetal")

def sandbag(a, x, y, z, rz, m):
    a.box((0.5, 0.27, 0.16), (x, y, z), m, rot=(0, 0, rz), bevel=0.06)

# --------------------------------------------------------------------------------------- 1) metralhadora
def machine_gun():
    a = Asset("BS_TowerMG"); pad(a)
    a.loft([((0, 0, 0.25), .16, .16), ((0, 0, 0.82), .12, .12)], "BS_GunDark", sides=8)      # coluna
    a.box((0.26, 0.2, 0.18), (0.3, 0.25, 0.32), "BS_Olive", bevel=0.015)                     # caixa de municao
    h = part(a, "Head"); z = 0.98
    h.box((0.34, 0.5, 0.24), (0, 0.04, z), "BS_Olive", bevel=0.03)
    h.box((0.5, 0.07, 0.34), (0, -0.25, z + 0.04), "BS_GunMetal", bevel=0.02)               # escudo
    for x in (-0.08, 0.08):                                                                  # cano duplo
        h.tube((x, -0.2, z + 0.03), (x, -0.86, z + 0.03), 0.026, "BS_GunDark", sides=8)
        h.tube((x, -0.8, z + 0.03), (x, -0.92, z + 0.03), 0.038, "BS_GunMetal", sides=8)
    h.box((0.14, 0.16, 0.14), (0.22, 0.08, z - 0.03), "BS_GunDark", bevel=0.01)
    h.box((0.06, 0.02, 0.04), (0, -0.3, z + 0.23), "BS_LedGreen")
    h.empty("Muzzle", (0, -0.94, z + 0.03))
    return a

# --------------------------------------------------------------------------------------- 2) canhao
def cannon():
    a = Asset("BS_TowerCannon"); pad(a)
    for i in range(8):                                                                       # anel de sacos de areia
        ang = i * math.pi / 4
        sandbag(a, math.cos(ang) * 0.6, math.sin(ang) * 0.6, 0.28, math.degrees(ang) + 90, "BS_Sand" if i % 2 else "BS_SandDark")
    a.loft([((0, 0, 0.25), .3, .3), ((0, 0, 0.6), .26, .26)], "BS_GunDark", sides=8)
    h = part(a, "Head"); z = 0.82
    h.loft([((0, 0.18, z - 0.16), .26, .2), ((0, 0.18, z + 0.18), .26, .2)], "BS_TowerPlate", sides=8)   # culatra
    h.box((0.62, 0.3, 0.12), (0, 0.18, z - 0.2), "BS_GunMetal", bevel=0.02)                  # reparo
    h.tube((0, 0.05, z), (0, -0.82, z + 0.06), 0.13, "BS_GunDark", sides=10, r1=0.1)        # tubo grosso
    h.tube((0, -0.74, z + 0.055), (0, -0.92, z + 0.07), 0.14, "BS_GunMetal", sides=10)      # boca
    h.empty("Muzzle", (0, -0.95, z + 0.07))
    return a

# --------------------------------------------------------------------------------------- 3) sniper (posto alto)
def sniper():
    a = Asset("BS_TowerSniper"); pad(a)
    for i in range(4):                                                                       # torre de vigia: 4 pernas
        ang = i * math.pi / 2 + math.pi / 4
        a.tube((math.cos(ang) * 0.55, math.sin(ang) * 0.55, 0.2), (math.cos(ang) * 0.3, math.sin(ang) * 0.3, 1.7), 0.05, "BS_PoleWood", sides=6)
    for zb in (0.75, 1.3):                                                                   # travessas
        r = 0.55 - (zb - 0.2) / 1.5 * 0.25
        for i in range(4):
            a0 = i * math.pi / 2 + math.pi / 4; a1 = a0 + math.pi / 2
            a.tube((math.cos(a0) * r, math.sin(a0) * r, zb), (math.cos(a1) * r, math.sin(a1) * r, zb), 0.025, "BS_PoleWood", sides=5)
    a.box((0.9, 0.9, 0.08), (0, 0, 1.74), "BS_Plank", bevel=0.01)                            # plataforma
    for sx, sy, w, d in ((0, 0.43, 0.9, 0.05), (0.43, 0, 0.05, 0.9), (-0.43, 0, 0.05, 0.9)):
        a.box((w, d, 0.3), (sx, sy, 1.93), "BS_Plank", bevel=0.01)                           # guarda-corpo
    h = part(a, "Head"); z = 2.0
    h.box((0.16, 0.5, 0.14), (0.0, 0.1, z), "BS_Olive", bevel=0.02)                          # coronha/corpo
    h.tube((0, -0.12, z + 0.02), (0, -1.25, z + 0.02), 0.022, "BS_GunDark", sides=8)        # cano longo
    h.tube((0, -1.18, z + 0.02), (0, -1.32, z + 0.02), 0.034, "BS_GunMetal", sides=8)       # quebra-chama
    h.tube((0, 0.06, z + 0.13), (0, -0.3, z + 0.13), 0.045, "BS_GunDark", sides=8)          # luneta
    h.box((0.04, 0.01, 0.04), (0, -0.31, z + 0.13), "BS_TeslaGlow")                          # lente
    for s in (-1, 1): h.tube((0, -0.6, z - 0.02), (s * 0.18, -0.65, z - 0.22), 0.012, "BS_GunMetal", sides=5)   # bipe
    h.empty("Muzzle", (0, -1.34, z + 0.02))
    return a

# --------------------------------------------------------------------------------------- 4) lanca-chamas
def flamethrower():
    a = Asset("BS_TowerFlame"); pad(a)
    for x in (-0.28, 0.0, 0.28):                                                             # tanques de combustivel
        a.loft([((x, 0.32, 0.22), .13, .13), ((x, 0.32, 0.95), .13, .13), ((x, 0.32, 1.02), .08, .08)], "BS_FuelTank", sides=8)
        a.box((0.27, 0.02, 0.06), (x, 0.19, 0.72), "BS_Hazard")
    a.loft([((0, -0.05, 0.25), .12, .12), ((0, -0.05, 0.8), .1, .1)], "BS_GunDark", sides=8)
    a.tube((0, 0.2, 0.9), (0, -0.05, 0.86), 0.035, "BS_GunMetal", sides=6)                  # mangueira
    h = part(a, "Head"); z = 0.95
    h.box((0.26, 0.36, 0.22), (0, -0.05, z), "BS_TowerPlate", bevel=0.03)
    h.tube((0, -0.22, z), (0, -0.78, z + 0.02), 0.06, "BS_GunDark", sides=8, r1=0.045)       # bocal
    h.tube((0, -0.74, z + 0.02), (0, -0.84, z + 0.02), 0.07, "BS_Copper", sides=8)
    h.box((0.04, 0.04, 0.04), (0, -0.86, z - 0.04), "BS_FlameGlow")                          # chama piloto
    h.empty("Muzzle", (0, -0.86, z + 0.02))
    return a

# --------------------------------------------------------------------------------------- 5) tesla
def tesla():
    a = Asset("BS_TowerTesla"); pad(a)
    a.loft([((0, 0, 0.22), .34, .34), ((0, 0, 0.5), .3, .3), ((0, 0, 0.55), .2, .2)], "BS_TowerPlate", sides=8)
    for i in range(4):                                                                       # isoladores
        ang = i * math.pi / 2
        a.loft([((math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.22), .06, .06), ((math.cos(ang) * 0.42, math.sin(ang) * 0.42, 0.62), .04, .04)], "BS_BarrelRed", sides=6)
    a.tube((0, 0, 0.55), (0, 0, 1.75), 0.09, "BS_GunDark", sides=8)                         # mastro
    c = part(a, "Coil")                                                                      # bobina (gira devagar)
    for i in range(7):
        zc = 0.75 + i * 0.15
        c.loft([((0, 0, zc), .22, .22), ((0, 0, zc + 0.06), .22, .22)], "BS_Copper", sides=10)
    h = part(a, "Head"); z = 2.0
    h.loft([((0, 0, 1.78), .1, .1), ((0, 0, 1.86), .36, .36), ((0, 0, 1.94), .36, .36), ((0, 0, 2.0), .12, .12)], "BS_GunMetal", sides=10)   # toroide
    h.ico(0.2, (0, 0, z + 0.14), "BS_TeslaGlow", subdiv=1)
    h.empty("Muzzle", (0, 0, z + 0.14))
    return a

# --------------------------------------------------------------------------------------- 6) morteiro
def mortar():
    a = Asset("BS_TowerMortar"); pad(a)
    for row in range(2):                                                                     # fosso de sacos de areia
        for i in range(10):
            ang = i * math.pi / 5 + row * 0.3
            sandbag(a, math.cos(ang) * 0.66, math.sin(ang) * 0.66, 0.28 + row * 0.15, math.degrees(ang) + 90, "BS_Sand" if (i + row) % 2 else "BS_SandDark")
    a.box((0.5, 0.5, 0.06), (0, 0.08, 0.24), "BS_GunMetal", bevel=0.01)                      # placa-base
    for i in range(3):                                                                       # granadas empilhadas
        a.loft([((0.42, 0.3 + i * 0.1, 0.24), .04, .04), ((0.42, 0.3 + i * 0.1, 0.4), .04, .04), ((0.42, 0.3 + i * 0.1, 0.45), .015, .015)], "BS_Olive", sides=6)
    h = part(a, "Head"); z = 0.3
    h.box((0.14, 0.14, 0.12), (0, 0.08, z), "BS_GunDark", bevel=0.01)
    for s in (-1, 1): h.tube((0, -0.3, z + 0.35), (s * 0.22, -0.42, z - 0.02), 0.018, "BS_GunMetal", sides=5)   # bipe
    b = h                                                                                    # tubo a 55 graus, na propria cabeca (peca neta inverte no FBX)
    b.tube((0, 0.08, z + 0.02), (0, -0.42, z + 0.75), 0.075, "BS_GunDark", sides=10)
    b.tube((0, -0.38, z + 0.7), (0, -0.44, z + 0.79), 0.09, "BS_GunMetal", sides=10)
    b.empty("Muzzle", (0, -0.45, z + 0.81))
    return a

def _build_tree(a, sc):
    kids = a.build(sc)
    for p in getattr(a, "parts", []):
        pk = _build_tree(p, sc); pk[0].parent = kids[0]; kids += pk
    return kids

def _tris(a):
    return a.tris + sum(_tris(p) for p in getattr(a, "parts", []))

def generate_towers():
    sc = export_scene(); out = {}
    for fn in (machine_gun, cannon, sniper, flamethrower, tesla, mortar):
        clear_scene(sc)
        a = fn(); kids = _build_tree(a, sc)
        export(kids, a.name + ".fbx", sc, subdir=SUB); out[a.name] = _tris(a)
    return out
