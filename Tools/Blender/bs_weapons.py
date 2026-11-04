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

def generate_weapons():
    sc = export_scene(); out = {}
    for fn, file in ((pistol, "BS_Pistol.fbx"), (smg, "BS_SMG.fbx"), (shotgun, "BS_Shotgun.fbx"), (rifle, "BS_Rifle.fbx")):
        clear_scene(sc)
        a = fn(); kids = a.build(sc); tris = a.tris
        for p in getattr(a, "parts", []):
            pk = p.build(sc); pk[0].parent = kids[0]; kids += pk; tris += p.tris
        export(kids, file, sc); out[a.name] = tris
    return out
