"""
Blindspot - Personagem jogavel "Sargento Lobo" (original: comando dos anos 80, desenho proprio).
Identidade propria: rosto autoral (queixo largo, sobrancelha pesada, nariz torto, cicatriz na sobrancelha esquerda,
barba por fazer), cabelo curto nas laterais com topo penteado para tras, rabo de cavalo curto e grisalho nas temporas,
bandana verde-oliva amarrada atras, regata caqui, tatuagem de lobo no ombro direito, plaquetas no pescoco, calca
camuflada em blocos grandes, cartucheira, cinto com bolsinhas e faca na coxa, coturno, munhequeiras.
(Decisao de E2: nada de cabelo comprido + faixa vermelha + regata preta — essa combinacao lembra um personagem de
cinema; o Lobo tem de ler como personagem PROPRIO.)

Uso (Blender > Scripting, ou blender -b):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_commando.py", encoding="utf-8").read())
    check_skeleton()          # E0: esqueleto identico ao do BS_Player.fbx exportado
    reference_sheet()         # E0: folha de referencia (vistas ortograficas + cotas) em Captures/Lobo

Regras (super prompt low poly):
  - MESMO esqueleto do player (PLAYER_JOINTS em bs_characters.py, 19 ossos, Humanoid na Unity): clipes de mocap, IK das
    armas, agachar e pose de motorista funcionam sem mexer. A musculatura vem do VOLUME dos aneis, nunca de mover juntas.
  - Cotas abaixo = fonte da verdade das proporcoes (nada de numero magico nas funcoes de modelagem).
  - Cabelo, faixa e pontas presos SO ao osso Head (somem juntos na camera interna, que esconde a cabeca).
Convencao: frente = -Y (vira +Z na Unity), +Z para cima, +X = esquerda do personagem; 1 un = 1 m; pivo no chao.
"""
import os, math
_chars = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_characters.py"
exec(compile(open(_chars, encoding="utf-8").read(), _chars, "exec"))

CAPTURES = r"D:/GameDev/BlindSpot/BlindSpot/Captures/Lobo"
PLAYER_FBX = os.path.join(MODELS_DIR, "BS_Player.fbx")

# ----------------------------------------------------------------------------------------------- COTAS
# Meias-larguras (rx, eixo X) e meias-profundidades (ry, eixo Y) em metros, por altura z. Corpo SEM jaqueta/colete
# (o player atual tem jaqueta + colete por cima; o Lobo mostra os bracos e o tronco na regata).
COTAS = {
    "altura_total": 1.80,          # topo da cabeca (com cabelo) ~ igual ao player
    # tronco (pele / regata) — de baixo para cima
    "quadril":     dict(z=0.96, rx=0.168, ry=0.112),   # cinto
    "cintura":     dict(z=1.04, rx=0.150, ry=0.104),   # abdomen
    "dorsal":      dict(z=1.18, rx=0.192, ry=0.118),   # costas largas (V)
    "peito":       dict(z=1.30, rx=0.206, ry=0.132),   # peitoral
    "trapezio":    dict(z=1.44, rx=0.150, ry=0.100),   # descida do pescoco para o ombro (trapezio alto e largo)
    "pescoco":     dict(z=1.50, rx=0.066, ry=0.062),   # pescoco grosso
    # braco (raios do anel ao longo do osso; t = 0 no ombro, 1 no cotovelo / punho)
    "deltoide":    dict(t=0.00, rx=0.088, ry=0.086),   # ombro: borda externa em x ~ 0,286 (player com jaqueta: 0,272)
    "biceps":      dict(t=0.38, rx=0.070, ry=0.068),
    "cotovelo":    dict(t=1.00, rx=0.054, ry=0.052),
    "antebraco":   dict(t=0.22, rx=0.056, ry=0.052),   # medido a partir do cotovelo
    "punho":       dict(t=0.90, rx=0.040, ry=0.038),
    # pernas: calca cargo com o mesmo volume do player (mesma silhueta de perna)
    "coxa":        dict(rx=0.108, ry=0.112),
    "panturrilha": dict(rx=0.073, ry=0.082),
    # cabeca: mesmo tamanho do player (escala 1,1 no osso Head), cabelo ate a nuca
    "cabelo_nuca_z": 1.47,
}
TRI_BUDGET = (5500, 7000)

# cores novas do Lobo (tambem precisam entrar no Palette do BlindspotSceneBuilder)
PALETTE.update({
    "BS_SkinTan": (0.80, 0.55, 0.40), "BS_HairDark": (0.10, 0.07, 0.05),
    "BS_TankKhaki": (0.45, 0.41, 0.29), "BS_Scar": (0.88, 0.88, 0.85), "BS_HairGray": (0.33, 0.32, 0.31),
    "BS_Camo1": (0.33, 0.36, 0.22), "BS_Camo2": (0.22, 0.24, 0.15),
    "BS_Stubble": (0.50, 0.35, 0.26),
})
SKIN, HAIR, TANK = "BS_SkinTan", "BS_HairDark", "BS_TankKhaki"
SHADE = "BS_Stubble"          # olheira/sombra do rosto: mesmo slot da barba por fazer (E4: economia de material)
GRAY = "BS_HairGray"
# E7 (otimizacao): bandana = oliva do camuflado (0,30/0,33/0,20 x 0,33/0,36/0,22: indistinguiveis), olhos = cabelo
# escuro, tatuagem = tinta preta das tiras. 16 -> 13 materiais.
BANDANA, EYE, INK = "BS_Camo1", "BS_HairDark", "BS_Strap"
CAMO, CAMO_DARK = "BS_Camo1", "BS_Camo2"

# ----------------------------------------------------------------------------------------------- E1: massas
def _ring(name, t_override=None):
    """Anel do tronco a partir das COTAS: (t ao longo de quadril-baixo -> topo da coluna, dy, rx, ry)."""
    c = COTAS[name]; z0, z1 = 0.86, PLAYER_JOINTS["spine_top"][2]
    return ((c["z"] - z0) / (z1 - z0) if t_override is None else t_override), c["rx"], c["ry"]

def shaped_loft(a, rings, sides, mat_fn, cap_bottom=False):
    """Loft de aneis HORIZONTAIS com relevo: rings = [(centro, rx, ry, (ossoA, ossoB, peso), bumps)], bumps =
    [(amplitude, angulo_graus, potencia)] somados ao raio (angulo 0 = +X/esquerda, -90 = frente/-Y, 90 = costas).
    mat_fn(i, k, angulo_medio_graus, z_medio) -> material da face entre os aneis i e i+1, segmento k."""
    allv = []
    for (c, rx, ry, wts, bumps) in rings:
        A, B, w = wts
        ring = []
        for k in range(sides):
            ang = 2 * math.pi * k / sides + math.pi / sides
            sc = 1.0 + sum(amp * max(0.0, math.cos(ang - math.radians(bang))) ** pw for (amp, bang, pw) in bumps)
            v = a.bm.verts.new((c[0] + math.cos(ang) * rx * sc, c[1] + math.sin(ang) * ry * sc, c[2]))
            v[a.layer] = a.bidx(A); v[a.layer2] = a.bidx(B) if B else 0; v[a.wl] = w
            ring.append(v)
        allv.append(ring)
    for i in range(len(allv) - 1):
        zm = (rings[i][0][2] + rings[i + 1][0][2]) * 0.5
        for k in range(sides):
            angm = math.degrees(2 * math.pi * (k + 1) / sides)
            f = a.bm.faces.new((allv[i][k], allv[i][(k + 1) % sides], allv[i + 1][(k + 1) % sides], allv[i + 1][k]))
            a._paint([f], mat_fn(i, k, ((angm + 180) % 360) - 180, zm), tag=False)
    top = allv[-1]; f = a.bm.faces.new(list(reversed(top)) if False else top); a._paint([f], mat_fn(len(allv) - 2, 0, 90, rings[-1][0][2]), tag=False)
    if cap_bottom:
        f = a.bm.faces.new(list(reversed(allv[0]))); a._paint([f], mat_fn(0, 0, 0, rings[0][0][2]), tag=False)

def _off(a1, a2):
    d = abs((a1 - a2 + 180) % 360 - 180); return d

def tank_or_skin(i, k, ang, z):
    """Regata: decote em U na frente, cava larga nas laterais (mostra ombros e dorsais), costas um pouco mais altas."""
    front, side, back = _off(ang, -90), min(_off(ang, 0), _off(ang, 180)), _off(ang, 90)
    if z > 1.33 and front < 42: return SKIN                    # decote
    if z > 1.20 and side < 38: return SKIN                     # cavas
    if z > 1.415 and back < 50: return SKIN                    # nuca
    return TANK

def lobo_torso(a, J):
    """E2: tronco esculpido em V com relevo de peitoral, dorsais e sulco da coluna; a regata pinta as faces."""
    x0 = J["spine_top"]
    PEC = lambda k: [(0.10 * k, -62, 6), (0.10 * k, -118, 6)]
    LAT = lambda k: [(0.08 * k, 22, 5), (0.08 * k, 158, 5)]
    SPINE = [(-0.05, 90, 14)]
    ABS = [(-0.035, -90, 4)]
    def R(z, rx, ry, w, bumps, dy=0.0):
        return ((0.0, dy, z), rx, ry, w, bumps)
    rings = [R(0.86, .160, .108, ("Hips", None, 0), []),
             R(0.96, .168, .112, ("Hips", "Spine", 0.25), []),
             R(1.04, .150, .104, ("Spine", "Hips", 0.2), ABS + SPINE, -0.004),
             R(1.12, .170, .112, ("Spine", None, 0), ABS + LAT(0.5) + SPINE, -0.006),
             R(1.18, .190, .118, ("Spine", "Chest", 0.3), LAT(1.0) + SPINE, -0.008),
             R(1.245, .200, .124, ("Chest", "Spine", 0.15), PEC(0.45) + LAT(0.8) + SPINE, -0.012),
             R(1.30, .206, .132, ("Chest", None, 0), PEC(1.0) + LAT(0.4) + SPINE, -0.014),
             R(1.355, .203, .126, ("Chest", None, 0), PEC(0.7) + SPINE, -0.008),
             R(1.40, .192, .114, ("Chest", None, 0), PEC(0.2), 0.004),
             R(1.44, .150, .100, ("Chest", "Neck", 0.1), [], 0.012),
             R(1.45, .100, .080, ("Chest", "Neck", 0.25), [], 0.015)]
    shaped_loft(a, rings, 16, tank_or_skin)
    c = COTAS["pescoco"]
    a.bone("Neck")
    a.loft([(add(J["spine_top"], (0, 0.004, -0.05)), c["rx"] + 0.034, c["ry"] + 0.018, ("Neck", "Chest", 0.45)),
            (add(J["spine_top"], (0, -0.002, 0.03)), c["rx"] + 0.02, c["ry"] + 0.01, ("Neck", "Chest", 0.2)),
            (add(J["head_base"], (0, 0.008, 0.03)), c["rx"] + 0.002, c["ry"], ("Neck", "Head", 0.3))], SKIN, sides=10)
    for sx in (-1, 1):                                                         # trapezio: rampa do pescoco ao ombro
        a.box((0.09, 0.06, 0.03), (0.088 * sx, 0.016, 1.434), SKIN, rot=(0, -26 * sx, 0), bevel=0.013)

def lobo_arm(a, s, J):
    """Braco musculoso (deltoide cheio, biceps, antebraco grosso) e a mao de empunhadura compartilhada."""
    UA, LA, H, CL = "UpperArm_"+s, "LowerArm_"+s, "Hand_"+s, "Clavicle_"+s
    sh, el, wr = J["sh_"+s], J["el_"+s], J["wr_"+s]
    d, b, c = COTAS["deltoide"], COTAS["biceps"], COTAS["cotovelo"]
    fa, pw = COTAS["antebraco"], COTAS["punho"]
    faces = a.loft([(lerp(sh, el, -0.09), d["rx"] - 0.034, d["ry"] - 0.030, (UA, CL, 0.45)),
            (lerp(sh, el, -0.03), d["rx"] - 0.010, d["ry"] - 0.008, (UA, CL, 0.3)),
            (lerp(sh, el, 0.06), d["rx"], d["ry"], (UA, CL, 0.15)),
            (lerp(sh, el, 0.2), d["rx"] - 0.012, d["ry"] - 0.012, (UA, None, 0)),
            (lerp(sh, el, b["t"]), b["rx"], b["ry"], (UA, None, 0)),
            (lerp(sh, el, 0.78), 0.060, 0.058, (UA, LA, 0.1)),
            (el, c["rx"], c["ry"], (UA, LA, 0.5)),
            (lerp(el, wr, fa["t"]), fa["rx"], fa["ry"], (LA, UA, 0.12)),
            (lerp(el, wr, 0.55), 0.050, 0.046, (LA, None, 0)),
            (lerp(el, wr, pw["t"]), pw["rx"], pw["ry"], (LA, H, 0.05))], SKIN, sides=10)
    p_hand(a, s, J, glove="BS_Strap", skin=SKIN, strap="BS_Strap")    # luva = mesmo slot das tiras (cor ~igual)
    return faces

def lobo_leg(a, s, J):
    """Calca cargo com o mesmo volume do player (mesma silhueta de perna) e coturno."""
    UL, LL, F = "UpperLeg_"+s, "LowerLeg_"+s, "Foot_"+s
    hip, kn, an, to = J["hip_"+s], J["kn_"+s], J["an_"+s], J["to_"+s]
    cx, ca = COTAS["coxa"], COTAS["panturrilha"]
    pants = a.loft([(add(hip, (0, 0, 0.06)), cx["rx"], cx["ry"], (UL, "Hips", 0.5)),
            (hip, cx["rx"] - 0.002, cx["ry"] - 0.002, (UL, "Hips", 0.2)),
            (lerp(hip, kn, .35), 0.100, 0.104, (UL, None, 0)),
            (lerp(hip, kn, .75), 0.085, 0.089, (UL, LL, 0.08)),
            (kn, 0.079, 0.083, (UL, LL, 0.5)),
            (lerp(kn, an, .18), 0.076, 0.082, (LL, UL, 0.12)),
            (add(lerp(kn, an, .4), (0, 0.012, 0)), ca["rx"], ca["ry"], (LL, None, 0)),
            (lerp(kn, an, .72), 0.066, 0.070, (LL, None, 0))], CAMO, sides=8)
    p_boot(a, s, J, [(0.19, .068, .072), (0.06, .07, .076), (0.045, .068, .076)], k=1.03)    # coturno (bota compartilhada)
    return pants

def lobo_head_blockout(a, J):
    """E1: cranio no mesmo tamanho do player (escala 1,1 no osso Head) + volume do cabelo ate a nuca + faixa."""
    hb, ht = J["head_base"], J["head_top"]
    a.bone("Head")
    prof = [(0.0, -0.034, .046, .040), (0.08, -0.026, .074, .070), (0.24, -0.01, .086, .094), (0.44, 0.0, .09, .102),
            (0.62, 0.006, .092, .104), (0.8, 0.012, .084, .096), (0.93, 0.016, .062, .074), (1.0, 0.018, .03, .036)]
    torso(a, hb, ht, [(t, dy, rx, ry, ("Head", None, 0)) for (t, dy, rx, ry) in prof], SKIN, sides=10)
    z = lambda t: hb[2] + (ht[2] - hb[2]) * t
    # massa do cabelo: calota + volume ondulado descendo atras ate a nuca (so no osso Head)
    cap = [(0.34, 0.02, .1, .114), (0.55, 0.018, .106, .12), (0.75, 0.016, .104, .118), (0.9, 0.02, .09, .1), (1.04, 0.024, .05, .055)]
    torso(a, hb, ht, [(t, dy, rx, ry, ("Head", None, 0)) for (t, dy, rx, ry) in cap], HAIR, sides=10, cap=True,
          skip={(0, 5), (0, 6), (0, 7), (0, 8), (0, 9), (1, 6), (1, 7), (1, 8)})
    a.loft([((0, 0.075, z(0.75)), .105, .05), ((0, 0.09, z(0.35)), .11, .055), ((0, 0.085, z(-0.25)), .1, .045)], HAIR, sides=8)
    # faixa
    a.loft([((0, 0.012, z(0.74)), .108, .121), ((0, 0.012, z(0.82)), .104, .117)], "BS_Bandana", sides=10)

def lobo_head(a, J, stage="E2"):
    """E2: rosto ORIGINAL (desenho proprio): queixo largo e quadrado, sobrancelha pesada sobre olhos fundos, nariz largo
    levemente torto (ja quebrado), macas marcadas, boca reta, barba por fazer, cicatriz vertical na sobrancelha
    ESQUERDA (+X). Cabelo escuro ondulado em mechas ate a nuca. Tudo preso ao osso Head."""
    hb, ht = J["head_base"], J["head_top"]
    H = "Head"; a.bone(H)
    prof = [(0.0, -0.036, .054, .044), (0.08, -0.028, .082, .072), (0.2, -0.013, .089, .090), (0.3, -0.006, .092, .098),
            (0.44, 0.0, .091, .102), (0.62, 0.006, .092, .104), (0.8, 0.012, .085, .096), (0.93, 0.016, .063, .074), (1.0, 0.018, .03, .036)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H, None, 0)) for (t, dy, rx, ry) in prof], SKIN, sides=10)
    z = lambda t: hb[2] + (ht[2] - hb[2]) * t
    fy = -0.101; eye_z = z(0.47)
    # barba por fazer: anel um pouco maior no terco de baixo (frente/lados; atras fica sob o cabelo)
    stub = [(0.0, -0.038, .057, .047), (0.08, -0.030, .085, .075), (0.2, -0.015, .092, .093), (0.27, -0.011, .094, .099)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H, None, 0)) for (t, dy, rx, ry) in stub], "BS_Stubble", sides=10, cap=True)
    a.box((0.07, 0.014, 0.014), (0, fy - 0.008, z(0.235)), "BS_Stubble", bevel=0.003)                  # bigode ralo
    a.box((0.072, 0.014, 0.03), (0, fy + 0.021, z(0.065)), "BS_Stubble", bevel=0.005)                  # queixo quadrado
    a.box((0.042, 0.01, 0.008), (0, fy - 0.0045, z(0.185)), "BS_Lips")                                  # boca reta
    for sx in (-1, 1):
        a.box((0.02, 0.01, 0.01), (0.036 * sx, fy + 0.008, eye_z), EYE)                               # olho fundo
        a.box((0.032, 0.008, 0.008), (0.036 * sx, fy + 0.0035, eye_z - 0.013), SHADE)                    # olheira
        a.box((0.024, 0.016, 0.016), (0.052 * sx, fy + 0.016, z(0.38)), SKIN, rot=(0, 0, -24 * sx), bevel=0.004)   # maca do rosto
        a.box((0.04, 0.014, 0.013), (0.038 * sx, fy - 0.004, eye_z + 0.022), HAIR, rot=(0, -10 * sx, -14 * sx), bevel=0.002)  # sobrancelha grossa
        a.box((0.018, 0.034, 0.05), (0.093 * sx, 0.006, z(0.43)), SKIN, rot=(0, 0, -8 * sx), bevel=0.006)          # orelha
    a.box((0.1, 0.028, 0.02), (0, fy + 0.002, eye_z + 0.012), SKIN, bevel=0.006)                       # arcada pesada
    a.box((0.026, 0.038, 0.052), (0.004, fy - 0.012, z(0.33)), SKIN, rot=(-14, 0, 6), bevel=0.007)     # nariz largo, torto
    a.box((0.016, 0.02, 0.03), (0.002, fy - 0.006, z(0.43)), SKIN, rot=(-6, 0, 4), bevel=0.004)        # ponte do nariz
    a.box((0.005, 0.006, 0.034), (0.046, fy - 0.012, eye_z + 0.02), "BS_Scar", rot=(0, 14, 0))         # cicatriz (sobrancelha esq.)
    # ---- cabelo: calota + mechas onduladas em camadas (topo -> lados -> costas ate a nuca)
    cap = [(0.36, 0.02, .1, .114), (0.55, 0.018, .107, .121), (0.75, 0.016, .106, .119), (0.9, 0.02, .092, .102), (1.04, 0.024, .052, .057)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H, None, 0)) for (t, dy, rx, ry) in cap], HAIR, sides=10, cap=True,
          skip={(0, 5), (0, 6), (0, 7), (0, 8), (0, 9), (1, 6), (1, 7), (1, 8)})
    rnd = random.Random(23)
    for i in range(6):                                                         # topo: mechas penteadas para tras, deitadas no cranio
        k = i / 5.0; y = -0.07 + k * 0.16
        for sx in (-1, 1):
            a.box((0.07, 0.066, 0.016), (0.032 * sx, y, z(0.955 - 0.16 * k * k) - 0.004 * (1 - k)), HAIR,
                  rot=(6 + 26 * k, -10 * sx + rnd.uniform(-3, 3), rnd.uniform(-4, 4)), bevel=0.005)
    for sx in (-1, 1):                                                         # laterais curtas = a propria calota
        a.box((0.005, 0.05, 0.04), (0.1035 * sx, -0.004, z(0.62)), GRAY, rot=(-6, 0, 0), bevel=0.002)       # grisalho na tempora (rente)
        a.box((0.006, 0.02, 0.04), (0.093 * sx, -0.02, z(0.52)), GRAY, rot=(0, 0, 10 * sx), bevel=0.002)     # costeleta (na frente da orelha)
    a.box((0.15, 0.036, 0.14), (0, 0.1, z(0.54)), HAIR, rot=(12, 0, 0), bevel=0.014)                          # nuca curta
    # rabo de cavalo curto preso na nuca (sai de baixo da bandana e se afasta da nuca: le na silhueta de lado)
    a.loft([((0, 0.12, z(0.64)), .03, .026), ((0, 0.146, z(0.46)), .028, .024), ((0, 0.152, z(0.28)), .02, .017)], HAIR, sides=6)
    a.loft([((0, 0.122, z(0.62)), .034, .03), ((0, 0.126, z(0.58)), .034, .03)], "BS_Leather", sides=6)      # elastico
    # bandana verde-oliva amarrada atras: faixa + no' + duas pontas soltas caindo nas costas da cabeca
    a.loft([((0, 0.012, z(0.73)), .109, .122), ((0, 0.012, z(0.82)), .105, .118)], BANDANA, sides=10)
    a.box((0.05, 0.03, 0.04), (0, 0.13, z(0.78)), BANDANA, bevel=0.01)
    if stage >= "E3":
        a.box((0.032, 0.007, 0.10), (0.022, 0.15, z(0.6)), BANDANA, rot=(-16, 12, 0), bevel=0.002)
        a.box((0.028, 0.007, 0.08), (-0.02, 0.152, z(0.64)), BANDANA, rot=(-22, -16, 0), bevel=0.002)

# ----------------------------------------------------------------------------------------------- E3: roupa e acessorios
BRASS, TIP, METAL, CANVAS = "BS_Brass", "BS_Lips", "BS_Scar", BANDANA   # reaproveita slots: ponta de cobre = labios, metal claro = cicatriz

def _set_w(a, v, wts):
    A, B, w = wts
    v[a.layer] = a.bidx(A); v[a.layer2] = a.bidx(B) if B else 0; v[a.wl] = w if B else 0.0

def torso_w(z):
    """Pesos de um ponto preso ao tronco pela altura (mesma transicao dos aneis do lobo_torso)."""
    if z >= 1.30: return ("Chest", None, 0)
    if z >= 1.12: return ("Chest", "Spine", min(1.0, (1.30 - z) / 0.18) * 0.9)
    if z >= 0.98: return ("Spine", "Hips", (1.12 - z) / 0.14 * 0.5)
    return ("Hips", None, 0)

def obox(a, c, ex, ey, ez, h, m, wts):
    """Caixa orientada pelos eixos (ex, ey, ez) com meias-medidas h; pesos fixos wts. 12 tris."""
    c, ex, ey, ez = Vector(c), Vector(ex).normalized(), Vector(ey).normalized(), Vector(ez).normalized()
    vs = {}
    for i in (-1, 1):
        for j in (-1, 1):
            for k in (-1, 1):
                v = a.bm.verts.new(c + ex * h[0] * i + ey * h[1] * j + ez * h[2] * k); _set_w(a, v, wts); vs[(i, j, k)] = v
    quads = [((-1,-1,-1),(-1,1,-1),(-1,1,1),(-1,-1,1)), ((1,-1,-1),(1,-1,1),(1,1,1),(1,1,-1)),
             ((-1,-1,-1),(-1,-1,1),(1,-1,1),(1,-1,-1)), ((-1,1,-1),(1,1,-1),(1,1,1),(-1,1,1)),
             ((-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1)), ((-1,-1,1),(-1,1,1),(1,1,1),(1,-1,1))]
    faces = [a.bm.faces.new([vs[q] for q in quad]) for quad in quads]
    a._paint(faces, m, tag=False); return faces

def camo_paint(a, faces, seed=7):
    """Camuflado em blocos grandes: cada face da calca recebe um dos 3 tons (oliva, oliva escuro, caqui)."""
    rnd = random.Random(seed)
    for f in faces:
        r = rnd.random()
        a._paint([f], CAMO if r < 0.5 else CAMO_DARK if r < 0.78 else TANK, tag=False)

def lobo_bandolier(a, segs=32):
    """Cartucheira cruzada: do ombro ESQUERDO ao quadril DIREITO. O traçado e' um anel num plano inclinado; cada
    ponto e' achado por raio (do centro do anel ate a ultima superficie do tronco), entao a faixa assenta no peito,
    no ombro e nas costas sem flutuar nem afundar. Balas de latao (ponta de cobre) na frente."""
    from mathutils.bvhtree import BVHTree
    a.bm.faces.ensure_lookup_table(); tree = BVHTree.FromBMesh(a.bm)
    P1, P2 = Vector((0.115, 0.02, 1.47)), Vector((-0.165, 0.0, 0.985))
    c = (P1 + P2) * 0.5; c.y = -0.012
    d = (P1 - P2).normalized(); t = Vector((d.z, 0.0, -d.x))            # eixo do anel (normal ao plano da faixa)
    u = Vector((0.0, -1.0, 0.0)); v = t.cross(u).normalized()
    W, TH, GAP = 0.066, 0.011, 0.003
    st = []
    for k in range(segs):
        ang = 2 * math.pi * k / segs
        dr = (u * math.cos(ang) + v * math.sin(ang)).normalized()
        o, far = c.copy(), None
        for _ in range(12):
            hit = tree.ray_cast(o, dr, 0.42 - (o - c).length)
            if hit[0] is None: break
            far = hit[0]; o = hit[0] + dr * 1e-4
        p = far if far is not None else c + dr * 0.15
        st.append((p + dr * GAP, dr))
    # suaviza o raio (a faixa e' esticada: entra no maximo 1 cm nos vales entre peitoral, ombro e barriga)
    rad = [(p - c).length for p, _ in st]
    rad = [max(rad[i], (rad[i - 1] + rad[(i + 1) % segs]) * 0.5 - 0.01) for i in range(segs)]
    st = [(c + dr * r, dr) for r, (_, dr) in zip(rad, st)]
    ring = []
    for p, dr in st:
        q = [p + t * W * 0.5, p - t * W * 0.5, p - t * W * 0.5 + dr * TH, p + t * W * 0.5 + dr * TH]
        vs = [a.bm.verts.new(x) for x in q]
        for vv in vs: _set_w(a, vv, torso_w(vv.co.z))
        ring.append(vs)
    faces = []
    for i in range(segs):
        A, B = ring[i], ring[(i + 1) % segs]
        for j in range(4):
            faces.append(a.bm.faces.new((A[j], A[(j + 1) % 4], B[(j + 1) % 4], B[j])))
    a._paint(faces, "BS_Leather", tag=False)
    # balas: no trecho da frente (peito/abdomen), duas por segmento
    for i in range(segs):
        (p0, d0), (p1, d1) = st[i], st[(i + 1) % segs]
        for f in (0.25, 0.75):
            p = p0.lerp(p1, f); dr = d0.lerp(d1, f).normalized()
            if p.y > -0.07 or not (1.07 < p.z < 1.35): continue          # longe do ombro e da coxa (E5: batiam no braco/coxa)
            tg = (p1 - p0).normalized()
            base = p + dr * (TH + 0.0055)
            w = torso_w(base.z)
            obox(a, base - t * 0.004, t, tg, dr, (0.020, 0.0055, 0.0055), BRASS, w)            # estojo (couro aparece nas bordas)
            obox(a, base + t * 0.022, t, tg, dr, (0.006, 0.0038, 0.0038), TIP, w)              # ponta

def lobo_belt_gear(a):
    """Cinto: fivela de latao + bolsinhas de lona com aba (frente-lados e costas)."""
    obox(a, (0, -0.1185, 0.955), (1, 0, 0), (0, 1, 0), (0, 0, 1), (0.026, 0.005, 0.022), BRASS, ("Hips", None, 0))
    rx, ry = 0.174, 0.118
    for ang in (-22, -158, 30, 150, 90):                                   # nas laterais: a coxa nao bate ao agachar/sentar
        r = math.radians(ang)
        p = Vector((math.cos(r) * rx, math.sin(r) * ry, 0.95))
        n = Vector((math.cos(r) / rx, math.sin(r) / ry, 0)).normalized(); tg = Vector((0, 0, 1)).cross(n)
        hw = 0.034 if ang == 90 else 0.028
        obox(a, p + n * 0.017, tg, n, (0, 0, 1), (hw, 0.015, 0.034), CANVAS, ("Hips", None, 0))
        obox(a, p + n * 0.033 + Vector((0, 0, 0.022)), tg, n, (0, 0, 1), (hw + 0.002, 0.003, 0.014), CAMO_DARK, ("Hips", None, 0))

def lobo_knife(a, J):
    """Faca de combate na coxa DIREITA: bainha de couro com tira na coxa, guarda de metal e cabo escuro."""
    hip, kn = Vector(J["hip_R"]), Vector(J["kn_R"])
    ax = (hip - kn).normalized()                                           # sobe pela coxa
    out = Vector((-1, 0, 0)); fw = ax.cross(out).normalized(); out = fw.cross(ax).normalized()
    UL = ("UpperLeg_R", None, 0)
    at = lambda tt, off: kn.lerp(hip, tt) + out * off
    obox(a, at(0.45, 0.104), out, fw, ax, (0.007, 0.022, 0.075), "BS_Leather", UL)              # bainha
    obox(a, at(0.62, 0.106), out, fw, ax, (0.009, 0.028, 0.004), METAL, UL)                     # guarda
    obox(a, at(0.68, 0.106), out, fw, ax, (0.011, 0.014, 0.024), "BS_Strap", UL)                # cabo
    a.bone("UpperLeg_R")
    c0 = kn.lerp(hip, 0.42)                                            # faca mais baixa: sentado, o cabo nao entra na cartucheira
    a.loft([(c0 - ax * 0.012, 0.106, 0.11, UL), (c0 + ax * 0.012, 0.106, 0.11, UL)], "BS_Strap", sides=8)   # tira da coxa

def lobo_dogtags(a):
    """Plaquetas: corrente fina do pescoco ate o peito (2 trechos por lado, seguindo a curva) + 2 chapinhas."""
    W = ("Chest", None, 0)
    for sx in (-1, 1):
        pts = [Vector((0.068 * sx, -0.03, 1.478)), Vector((0.05 * sx, -0.112, 1.425)), Vector((0.012 * sx, -0.146, 1.362))]
        for p0, p1 in zip(pts, pts[1:]):
            dz = (p1 - p0); L = dz.length; dz.normalize()
            side = dz.cross(Vector((0, -1, 0))).normalized(); nrm = side.cross(dz).normalized()
            obox(a, (p0 + p1) * 0.5, side, nrm, dz, (0.0018, 0.0018, L * 0.5 + 0.002), METAL, W)
    for (x, z, rz) in ((0.006, 1.345, 8), (-0.008, 1.337, -12)):
        r = math.radians(rz)
        obox(a, (x, -0.15, z), (math.cos(r), 0, math.sin(r)), (0, 1, 0), (-math.sin(r), 0, math.cos(r)), (0.011, 0.0018, 0.017), METAL, W)

def lobo_tattoo(a, J, arm_faces):
    """Tatuagem de lobo (cabeca estilizada, desenho proprio) na face externa do braco DIREITO: triangulos rentes a
    face 34 do loft (anel 3 -> 4, lado -X), na cor da tinta, com olhos na cor da pele."""
    f = arm_faces[34]; f.normal_update()
    ctr = f.calc_center_median(); n = f.normal.copy()
    sh, el = Vector(J["sh_R"]), Vector(J["el_R"])
    if n.dot(ctr - sh.lerp(el, 0.3)) < 0: n = -n
    up = (sh - el); up = (up - n * up.dot(n)).normalized(); rt = up.cross(n).normalized()
    P = lambda x, y, lift: ctr + rt * x + up * y + n * lift
    sil = [(-0.017, 0.024), (-0.008, 0.012), (0, 0.009), (0.008, 0.012), (0.017, 0.024), (0.02, 0.006), (0.021, -0.006),
           (0.009, -0.016), (0.0, -0.028), (-0.009, -0.016), (-0.021, -0.006), (-0.02, 0.006)]
    a.bone("UpperArm_R")
    def plate(pts, m, z0, z1):
        """Placa fechada (prisma fino) pelo contorno pts: casca fechada -> o recalculo de normais acerta o lado."""
        bot = [a.bm.verts.new(P(x, y, z0)) for (x, y) in pts]; top = [a.bm.verts.new(P(x, y, z1)) for (x, y) in pts]
        fs = [a.bm.faces.new(list(reversed(bot))), a.bm.faces.new(top)]
        for i in range(len(pts)):
            j = (i + 1) % len(pts); fs.append(a.bm.faces.new((bot[i], bot[j], top[j], top[i])))
        a._paint(fs, m)
    plate(sil, INK, -0.0006, 0.0016)
    for sx in (-1, 1):                                                     # olhos puxados (pele aparecendo)
        plate([(0.004 * sx, 0.0), (0.013 * sx, 0.004), (0.011 * sx, -0.003)][::sx], SKIN, 0.0010, 0.0024)
    plate([(-0.004, -0.017), (0, -0.024), (0.004, -0.017)], SKIN, 0.0010, 0.0024)                 # focinho

def lobo_wristband(a, s, J):
    """Munhequeira de couro escuro no antebraco, logo acima da luva."""
    LA = "LowerArm_" + s; el, wr = J["el_" + s], J["wr_" + s]
    a.bone(LA)
    a.loft([(lerp(el, wr, 0.70), 0.051, 0.047, (LA, None, 0)), (lerp(el, wr, 0.86), 0.047, 0.044, (LA, None, 0))],
           "BS_Strap", sides=10)

def build_lobo(sc, stage="E1"):
    J = lobo_joints()
    a = Asset("BS_PlayerCommando")
    e3 = stage >= "E3"
    pants = [f for s in ("L", "R") for f in lobo_leg(a, s, J)]
    a.bone("Hips")
    pants += a.loft([((0, 0.0, 0.80), .150, .100), ((0, 0.0, 0.86), .166, .110), ((0, 0, 0.935), .171, .115)], CAMO, sides=12)   # pelvis da calca
    a.loft([((0, 0, 0.92), .174, .118), ((0, 0, 0.99), .174, .118)], "BS_Leather", sides=12)                          # cinto
    lobo_torso(a, J)
    if e3:
        camo_paint(a, pants)
        lobo_bandolier(a)                 # antes da cabeca e dos bracos: os raios so podem achar o tronco
        lobo_belt_gear(a)
        lobo_knife(a, J)
        lobo_dogtags(a)
    if stage == "E1": lobo_head_blockout(a, J)
    else: lobo_head(a, J, stage)
    scale_bone(a, "Head", add(J["head_base"], (0, 0, 0.02)), 1.1)            # mesma cabeca estilizada do player
    arms = {s: lobo_arm(a, s, J) for s in ("L", "R")}
    if e3:
        lobo_tattoo(a, J, arms["R"])
        for s in ("L", "R"): lobo_wristband(a, s, J)
    rig = build_skeleton(sc)
    return a, rig, J

# ----------------------------------------------------------------------------------------------- renders de verificacao
def _studio(res=(1300, 1100)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = res
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.13, 0.14, 0.16, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.3
    l = bpy.data.lights.new("Sol", "SUN"); l.energy = 3.2
    lo = bpy.data.objects.new("Sol", l); lo.rotation_euler = (math.radians(50), 0, math.radians(-35)); sc.collection.objects.link(lo)
    return sc

def _cam(sc, loc, target, ortho=None, lens=50):
    cam = bpy.data.cameras.get("C") or bpy.data.cameras.new("C")
    if ortho: cam.type = "ORTHO"; cam.ortho_scale = ortho
    else: cam.type = "PERSP"; cam.lens = lens
    co = bpy.data.objects.get("C") or bpy.data.objects.new("C", cam)
    if co.name not in sc.collection.objects: sc.collection.objects.link(co)
    co.location = loc; co.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); sc.camera = co

def render_stage(stage="E1", compare=True, clay=False):
    """Lobo (esquerda na vista de frente) ao lado do player atual (direita): frente, lado e 3/4."""
    os.makedirs(CAPTURES, exist_ok=True)
    sc = _studio()
    a, rig, J = make_lobo(sc, stage)
    tris = a.tris
    if clay:
        a.obj.data.materials.clear(); a.obj.data.materials.append(_mat("Barro", (0.62, 0.5, 0.42, 1)))
    if compare:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=PLAYER_FBX)
        for o in bpy.data.objects:
            if o in before: continue
            o.animation_data_clear()                       # a acao importada reposiciona a raiz e desfaz o deslocamento
            if o.type == "ARMATURE":
                for pb in o.pose.bones: pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
            if o.parent is None: o.location.x -= 0.85
    outs = []
    shots = [("frente", (-0.42, -6, 0.92), (-0.42, 0, 0.92), 2.4),
             ("lado", (6, -0.0, 0.92), (0, 0, 0.92), 2.4),
             ("34", (2.0, -3.0, 1.55), (0.0, 0, 1.0), None)]
    if stage != "E1":
        shots += [("rosto", (0.45, -0.95, 1.72), (0.0, 0, 1.66), None), ("costas", (-1.2, 2.6, 1.6), (0, 0, 1.3), None)]
    for name, loc, tgt, ortho in shots:
        _cam(sc, loc, tgt, ortho, lens=55)
        sc.render.filepath = os.path.join(CAPTURES, "%s_%s.png" % (stage, name)); bpy.ops.render.render(write_still=True)
        outs.append(sc.render.filepath)
    return {"tris": tris, "materiais": len(a.mats), "renders": outs}

# ----------------------------------------------------------------------------------------------- E4: estudio de cor
LIGHTS = {   # (cor do mundo, forca, chao, [(elevacao, rumo, cor, energia)])  — rumo 0 = luz vindo da frente (-Y)
    "estudio":  ((0.20, 0.21, 0.23), 1.0, (0.30, 0.30, 0.31), [(50, -35, (1.0, 0.97, 0.92), 3.0), (35, 150, (0.82, 0.88, 1.0), 1.1),
                                                                 (25, 200, (1.0, 1.0, 1.0), 2.2)]),
    "floresta": ((0.42, 0.36, 0.28), 0.9, (0.27, 0.22, 0.15), [(13, 205, (1.0, 0.70, 0.42), 4.2), (30, 25, (0.55, 0.66, 0.88), 1.0)]),
    "neve":     ((0.62, 0.68, 0.78), 1.4, (0.86, 0.89, 0.93), [(30, -60, (0.86, 0.91, 1.0), 1.6)]),
}

def _light_rig(sc, kind):
    for o in [o for o in sc.objects if o.type == "LIGHT" or o.name == "Chao"]: bpy.data.objects.remove(o, do_unlink=True)
    wc, ws, ground, suns = LIGHTS[kind]
    bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (*_lin(wc), 1); bg.inputs[1].default_value = ws
    for i, (el, hd, col, en) in enumerate(suns):
        l = bpy.data.lights.new("Luz%d" % i, "SUN"); l.energy = en; l.color = col; l.angle = math.radians(4)
        lo = bpy.data.objects.new("Luz%d" % i, l); sc.collection.objects.link(lo)
        # o sol aponta para -Z local: inclina (90 - elevacao) e gira o rumo (0 = vindo de -Y, a frente do personagem)
        lo.rotation_euler = (math.radians(90 - el), 0, math.radians(180 + hd))
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0)); g = bpy.context.active_object; g.name = "Chao"
    m = _mat("Chao_" + kind, (*_lin(ground), 1)); g.data.materials.append(m)
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 1.0   # chao fosco (nada de espelho)
    b.inputs["Specular IOR Level"].default_value = 0.0

def _strip(paths, out):
    """Junta PNGs do mesmo tamanho lado a lado (numpy, sem PIL)."""
    import numpy as np
    ims = [bpy.data.images.load(p_, check_existing=False) for p_ in paths]
    w, h = ims[0].size
    arrs = []
    for im in ims:
        a_ = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(a_); arrs.append(a_.reshape(h, w, 4))
    full = np.concatenate(arrs, axis=1)
    img = bpy.data.images.new("strip", w * len(ims), h, alpha=False)
    img.pixels.foreach_set(full.ravel()); img.filepath_raw = out; img.file_format = "PNG"; img.save()
    return out

def _values(src, out):
    """Estudo de valores: luminancia em tons de cinza (le os blocos claro/escuro sem a cor atrapalhar)."""
    import numpy as np
    im = bpy.data.images.load(src, check_existing=False); w, h = im.size
    a_ = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(a_); a_ = a_.reshape(-1, 4)
    y = a_[:, 0] * 0.299 + a_[:, 1] * 0.587 + a_[:, 2] * 0.114
    a_[:, 0] = a_[:, 1] = a_[:, 2] = y
    img = bpy.data.images.new("vals", w, h, alpha=False); img.pixels.foreach_set(a_.ravel())
    img.filepath_raw = out; img.file_format = "PNG"; img.save(); return out

def studio_renders(stage="E4"):
    """E4: o Lobo sozinho sob 3 luzes (estudio neutro, floresta ao entardecer, neve) em 4 vistas cada, mais o estudo
    de valores da vista 3/4 do estudio. Saida: Captures/Lobo/<stage>_<luz>.png (4 vistas lado a lado)."""
    os.makedirs(CAPTURES, exist_ok=True)
    sc = _studio(res=(560, 1000))
    a, rig, J = make_lobo(sc, stage)
    try: sc.eevee.use_shadows = True
    except Exception: pass
    views = [("frente", 0), ("34", 38), ("lado", 90), ("costas", 200)]
    outs = {}
    for kind in LIGHTS:
        _light_rig(sc, kind)
        parts = []
        for name, th in views:
            r = math.radians(th); d = 3.7
            _cam(sc, (math.sin(r) * d, -math.cos(r) * d, 1.15), (0, 0, 0.93), None, lens=50)
            sc.render.filepath = os.path.join(CAPTURES, "_tmp_%s_%s.png" % (kind, name))
            bpy.ops.render.render(write_still=True); parts.append(sc.render.filepath)
        outs[kind] = _strip(parts, os.path.join(CAPTURES, "%s_%s.png" % (stage, kind)))
        if kind == "estudio":
            outs["valores"] = _values(parts[1], os.path.join(CAPTURES, "%s_valores.png" % stage))
        for p_ in parts: os.remove(p_)
    return {"tris": a.tris, "materiais": len(a.mats), "lista": list(a.mats), "renders": outs}

# ----------------------------------------------------------------------------------------------- E5: auditoria + poses
import json, bmesh as _bm
from mathutils import Matrix, kdtree
from mathutils.bvhtree import BVHTree

def _islands(bm):
    """Ilhas (pecas soltas) por vertices ligados. Devolve lista de listas de indices de faces e o mapa vert->ilha."""
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    isl = [-1] * len(bm.verts); n = 0
    for v0 in bm.verts:
        if isl[v0.index] >= 0 or not v0.link_faces: continue
        stack = [v0]; isl[v0.index] = n
        while stack:
            v = stack.pop()
            for e in v.link_edges:
                w = e.other_vert(v)
                if isl[w.index] < 0: isl[w.index] = n; stack.append(w)
        n += 1
    faces = [[] for _ in range(n)]
    for f in bm.faces: faces[isl[f.verts[0].index]].append(f.index)
    return faces, isl

def _island_trees(bm, faces):
    trees, boxes = [], []
    for fl in faces:
        vs = sorted({v.index for fi in fl for v in bm.faces[fi].verts})
        loc = {vi: k for k, vi in enumerate(vs)}
        co = [bm.verts[vi].co.copy() for vi in vs]
        polys = [[loc[v.index] for v in bm.faces[fi].verts] for fi in fl]
        trees.append(BVHTree.FromPolygons(co, polys, all_triangles=False))
        xs = [c.x for c in co]; ys = [c.y for c in co]; zs = [c.z for c in co]
        boxes.append((min(xs), min(ys), min(zs), max(xs), max(ys), max(zs)))
    return trees, boxes

def _box_hit(a, b, pad=0.0):
    return all(a[i] - pad <= b[i + 3] and b[i] - pad <= a[i + 3] for i in range(3))

def _overlaps(bm, faces):
    trees, boxes = _island_trees(bm, faces)
    pairs = set()
    for i in range(len(faces)):
        for j in range(i + 1, len(faces)):
            if _box_hit(boxes[i], boxes[j]) and trees[i].overlap(trees[j]): pairs.add((i, j))
    return pairs, trees, boxes

def _mesh_bm(obj, evaluated=False):
    bm = _bm.new()
    if evaluated:
        dg = bpy.context.evaluated_depsgraph_get(); oe = obj.evaluated_get(dg); me = oe.to_mesh()
        bm.from_mesh(me); oe.to_mesh_clear()
    else:
        bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    return bm

def _labels(obj, bm, faces):
    """Rotulo estavel de cada ilha: material + osso dominante + centro (cm) na pose de descanso."""
    groups = {g.index: g.name for g in obj.vertex_groups}
    lab = []
    for fl in faces:
        f0 = bm.faces[fl[0]]; m = obj.data.materials[f0.material_index].name
        v = obj.data.vertices[f0.verts[0].index]
        g = max(v.groups, key=lambda x: x.weight) if v.groups else None
        c = sum((bm.faces[fi].calc_center_median() for fi in fl), Vector()) / len(fl)
        lab.append("%s/%s@(%d,%d,%d)" % (m.replace("BS_", ""), groups.get(g.group, "?") if g else "?", round(c.x * 100), round(c.y * 100), round(c.z * 100)))
    return lab

def audit_lobo(stage="E5", baseline_path=None):
    """L5: auditoria automatica da malha final do Lobo. Devolve um dicionario e grava a linha de base de intersecoes."""
    sc = _studio(); a, rig, J = make_lobo(sc, stage)
    ob = a.obj; me = ob.data; bm = _mesh_bm(ob)
    R = {"tris": a.tris, "vertices": len(me.vertices), "materiais": len(me.materials),
         "escala_aplicada": tuple(round(x, 4) for x in ob.scale) == (1.0, 1.0, 1.0)}
    # faces degeneradas / duplicadas (dupla face intencional = mesma posicao com normal oposta -> conta a parte)
    R["faces_degeneradas"] = sum(1 for f in bm.faces if f.calc_area() < 1e-9)
    seen, dup, dbl = {}, 0, 0
    for f in bm.faces:
        k = tuple(sorted(tuple(round(c, 5) for c in v.co) for v in f.verts))
        if k in seen:
            if f.normal.dot(seen[k]) < -0.9: dbl += 1
            else: dup += 1
        else: seen[k] = f.normal.copy()
    R["faces_duplicadas"] = dup; R["faces_dupla_face_intencionais"] = dbl
    R["vertices_soltos"] = sum(1 for v in bm.verts if not v.link_faces)
    R["arestas_soltas"] = sum(1 for e in bm.edges if not e.link_faces)
    # ilhas: fechadas x abertas; volume com sinal (casca do avesso = volume negativo)
    faces, isl = _islands(bm)
    closed, open_, inverted = 0, [], []
    for k, fl in enumerate(faces):
        es = {e for fi in fl for e in bm.faces[fi].edges}
        if all(len(e.link_faces) == 2 for e in es):
            closed += 1
            vol = sum(bm.faces[fi].verts[0].co.dot(bm.faces[fi].normal) * bm.faces[fi].calc_area() for fi in fl) / 3.0
            if vol < 0: inverted.append(k)
        else: open_.append(k)
    lab = _labels(ob, bm, faces)
    R["ilhas"] = len(faces); R["ilhas_fechadas"] = closed
    R["ilhas_abertas"] = sorted({lab[k].split("@")[0] for k in open_})
    R["cascas_do_avesso"] = [lab[k] for k in inverted]
    # pesos: no maximo 2 ossos, soma 1, nenhum vertice sem osso
    nw = [len([g for g in v.groups if g.weight > 1e-4]) for v in me.vertices]
    sums = [sum(g.weight for g in v.groups) for v in me.vertices]
    R["pesos_max_ossos"] = max(nw); R["vertices_sem_osso"] = nw.count(0)
    R["pesos_soma_fora_de_1"] = sum(1 for x in sums if abs(x - 1) > 1e-3)
    # simetria: vertices de ossos _L espelhados devem cair sobre vertices de ossos _R
    gname = {g.index: g.name for g in ob.vertex_groups}
    dom = [gname[max(v.groups, key=lambda x: x.weight).group] if v.groups else "" for v in me.vertices]
    kd = kdtree.KDTree(len(me.vertices)); nR = 0
    for v, d in zip(me.vertices, dom):
        if d.endswith("_R"): kd.insert(v.co, v.index); nR += 1
    kd.balance()
    far = {}
    for v, d in zip(me.vertices, dom):
        if not d.endswith("_L") or nR == 0: continue
        co, idx, dist = kd.find(Vector((-v.co.x, v.co.y, v.co.z)))
        if dist > 0.01: far[d] = far.get(d, 0) + 1
    R["assimetria_L_vs_R(>1cm)"] = far
    R["vertices_L_R"] = (sum(1 for d in dom if d.endswith("_L")), nR)
    # contagem por material e por osso
    tm, tb = {}, {}
    for f in bm.faces:
        n = len(f.verts) - 2; m = me.materials[f.material_index].name; tm[m] = tm.get(m, 0) + n
        b = dom[f.verts[0].index]; tb[b] = tb.get(b, 0) + n
    R["tris_por_material"] = dict(sorted(tm.items(), key=lambda x: -x[1]))
    R["tris_por_osso"] = dict(sorted(tb.items(), key=lambda x: -x[1]))
    # intersecoes (linha de base) e pecas que nao tocam em nada (flutuando?)
    pairs, trees, boxes = _overlaps(bm, faces)
    touched = {i for pr in pairs for i in pr}
    floating = []
    for i in range(len(faces)):
        if i in touched: continue
        vs = {v for fi in faces[i] for v in bm.faces[fi].verts}
        best = 9.0
        for j in range(len(faces)):
            if j == i or not _box_hit(boxes[i], boxes[j], 0.02): continue
            for v in vs:
                hit = trees[j].find_nearest(v.co, 0.02)
                if hit[0] is not None: best = min(best, hit[3])
        floating.append((lab[i], round(best * 1000, 1)))
    R["intersecoes_base"] = len(pairs)
    R["sem_contato(mm ate a peca mais proxima)"] = sorted(floating, key=lambda x: -x[1])
    base = {"labels": lab, "pairs": sorted(pairs)}
    path = baseline_path or os.path.join(CAPTURES, "%s_intersecoes_base.json" % stage)
    with open(path, "w", encoding="utf-8") as fh: json.dump(base, fh, indent=0)
    bm.free()
    return R

# ---------------- poses de teste (IK analitico de 2 ossos sobre o esqueleto real do jogo)
def _upd(): bpy.context.view_layer.update()

def _rot(rig, b, axis, deg):
    pb = rig.pose.bones[b]; M = pb.matrix.copy(); h = M.translation.copy()
    pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, Vector(axis)) @ Matrix.Translation(-h) @ M; _upd()

def _move(rig, b, delta):
    pb = rig.pose.bones[b]; pb.matrix = Matrix.Translation(Vector(delta)) @ pb.matrix; _upd()

def _aim(rig, b, target):
    pb = rig.pose.bones[b]; M = pb.matrix.copy(); h = M.translation.copy()
    q = M.col[1].xyz.normalized().rotation_difference((Vector(target) - h).normalized())
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ M; _upd()

def _ik2(rig, up, lo, target, pole):
    S = rig.pose.bones[up].matrix.translation.copy()
    L1, L2 = rig.data.bones[up].length, rig.data.bones[lo].length
    T = Vector(target); d = T - S; dist = min(d.length, (L1 + L2) * 0.995); dn = d.normalized()
    a_ = (L1 * L1 - L2 * L2 + dist * dist) / (2 * dist); h = math.sqrt(max(0.0, L1 * L1 - a_ * a_))
    pv = Vector(pole) - S; pv = (pv - dn * pv.dot(dn)).normalized()
    _aim(rig, up, S + dn * a_ + pv * h); _aim(rig, lo, S + dn * dist)

def _shoulders(rig):
    return (rig.pose.bones["UpperArm_L"].matrix.translation + rig.pose.bones["UpperArm_R"].matrix.translation) * 0.5

def _arms(rig, hands, poles):
    """hands/poles: {'L': (dx,dy,dz), 'R': ...} relativos ao meio dos ombros (ja com o tronco posado)."""
    m = _shoulders(rig)
    for s_ in ("L", "R"):
        _ik2(rig, "UpperArm_" + s_, "LowerArm_" + s_, m + Vector(hands[s_]), m + Vector(poles[s_]))

def _legs(rig, feet, poles):
    for s_ in ("L", "R"):
        _ik2(rig, "UpperLeg_" + s_, "LowerLeg_" + s_, feet[s_], poles[s_])
        an = rig.pose.bones["Foot_" + s_].matrix.translation
        _aim(rig, "Foot_" + s_, an + Vector((0, -0.17, -0.05)))          # pe chapado, apontando para frente

def pose_corrida(rig):
    _move(rig, "Hips", (0, 0, -0.04)); _rot(rig, "Spine", (1, 0, 0), 10)
    _legs(rig, {"L": (0.11, -0.40, 0.26), "R": (-0.11, 0.36, 0.34)}, {"L": (0.11, -1, 0.6), "R": (-0.11, -1, 0.5)})
    _arms(rig, {"R": (-0.22, -0.26, -0.28), "L": (0.30, 0.14, -0.40)}, {"R": (-0.4, 0.5, -0.3), "L": (0.5, 0.6, -0.1)})

def pose_agachado(rig):
    _move(rig, "Hips", (0, 0.04, -0.36)); _rot(rig, "Spine", (1, 0, 0), 15)
    _legs(rig, {"L": (0.15, -0.20, 0.09), "R": (-0.14, 0.14, 0.09)}, {"L": (0.15, -1, 0.6), "R": (-0.14, -1, 0.3)})
    _arms(rig, {"R": (-0.09, -0.30, -0.22), "L": (0.06, -0.50, -0.20)}, {"R": (-0.5, 0.1, -0.4), "L": (0.3, -0.3, -0.6)})

def pose_mira_fuzil(rig):
    # postura de lado das armas longas (stanceYaw ~52 graus): ombro esquerdo para frente, cabeca volta para a mira
    _rot(rig, "Spine", (0, 0, 1), -18); _rot(rig, "Chest", (0, 0, 1), -30); _rot(rig, "Neck", (0, 0, 1), 34); _rot(rig, "Head", (0, 0, 1), 12)
    _rot(rig, "Head", (1, 0, 0), 8)
    _arms(rig, {"R": (-0.12, -0.30, -0.04), "L": (-0.02, -0.58, -0.06)}, {"R": (-0.6, 0.3, -0.4), "L": (0.1, -0.3, -0.6)})

def pose_dirigindo(rig):
    _move(rig, "Hips", (0, 0.0, -0.40)); _rot(rig, "Spine", (1, 0, 0), -12)
    _legs(rig, {"L": (0.14, -0.62, 0.14), "R": (-0.14, -0.62, 0.14)}, {"L": (0.14, -1.0, 1.0), "R": (-0.14, -1.0, 1.0)})
    _arms(rig, {"R": (-0.19, -0.42, -0.08), "L": (0.19, -0.42, -0.08)}, {"R": (-0.6, 0.0, -0.5), "L": (0.6, 0.0, -0.5)})

def pose_bracos_cima(rig):
    _arms(rig, {"R": (-0.24, -0.06, 0.48), "L": (0.24, -0.06, 0.48)}, {"R": (-0.8, 0.1, 0.2), "L": (0.8, 0.1, 0.2)})

POSES = [("corrida", pose_corrida), ("agachado", pose_agachado), ("mira_fuzil", pose_mira_fuzil),
         ("dirigindo", pose_dirigindo), ("bracos_cima", pose_bracos_cima)]

def pose_tests(stage="E5"):
    """Renderiza as poses (3/4 frente e 3/4 costas = camera de jogo) e lista as intersecoes NOVAS em cada pose em
    relacao a linha de base da pose de descanso (audit_lobo grava a base)."""
    os.makedirs(CAPTURES, exist_ok=True)
    sc = _studio(res=(560, 1000)); a, rig, J = make_lobo(sc, stage)
    _light_rig(sc, "estudio")
    for o in sc.objects:
        if o.name == "Chao": o.location.z = 0.0
    rig.data.pose_position = "POSE"
    bm0 = _mesh_bm(a.obj); faces, _ = _islands(bm0); lab = _labels(a.obj, bm0, faces)
    base, _, _ = _overlaps(bm0, faces); bm0.free()
    report, fr, bk = {}, [], []
    for name, fn in POSES:
        for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
        _upd(); fn(rig); _upd()
        if name in ("agachado", "dirigindo"):
            pass
        bm = _mesh_bm(a.obj, evaluated=True); pairs, _, _ = _overlaps(bm, faces); bm.free()
        new = sorted(pairs - base)
        report[name] = [lab[i] + "  x  " + lab[j] for i, j in new]
        for tag, loc, tgt, lst in (("f", (2.0, -3.1, 1.25), (0, 0, 0.8), fr), ("c", (-1.9, 3.0, 1.45), (0, 0, 0.85), bk)):
            _cam(sc, loc, tgt, None, lens=50)
            sc.render.filepath = os.path.join(CAPTURES, "_tmp_%s_%s.png" % (name, tag)); bpy.ops.render.render(write_still=True)
            lst.append(sc.render.filepath)
    outs = [_strip(fr, os.path.join(CAPTURES, "%s_poses_frente.png" % stage)), _strip(bk, os.path.join(CAPTURES, "%s_poses_costas.png" % stage))]
    for p_ in fr + bk: os.remove(p_)
    return {"intersecoes_novas": report, "renders": outs}

def feet_closeup(stage="E5", tag="pes"):
    """Close dos pes: Lobo (esquerda) e player gerado do script (direita), 3 vistas."""
    sc = _studio(res=(900, 600)); _light_rig(sc, "estudio")
    a, rig, J = make_lobo(sc, stage)
    pa, prig, _ = build_player(sc); pa.build(sc, rigged=True); bind(pa.obj, prig); prig.location.x = -0.6
    outs = []
    for name, loc, tgt in (("34", (0.55, -0.95, 0.35), (-0.3, -0.05, 0.08)), ("lado", (1.6, -0.05, 0.12), (-0.3, -0.05, 0.08)),
                           ("tras", (-0.55, 1.0, 0.32), (-0.3, 0.0, 0.08))):
        _cam(sc, loc, tgt, None, lens=50)
        sc.render.filepath = os.path.join(CAPTURES, "_tmp_%s_%s.png" % (tag, name)); bpy.ops.render.render(write_still=True)
        outs.append(sc.render.filepath)
    out = _strip(outs, os.path.join(CAPTURES, "%s_%s.png" % (stage, tag)))
    for p_ in outs: os.remove(p_)
    return out

# ----------------------------------------------------------------------------------------------- E7: otimizacao
def make_lobo(sc, stage="E7"):
    """Monta o Lobo pronto: geometria -> malha -> rig -> (E7+) remove faces sempre ocultas. Devolve (asset, rig, J)."""
    a, rig, J = build_lobo(sc, stage); a.build(sc, rigged=True); bind(a.obj, rig)
    if stage >= "E7":
        # o teste de faces ocultas avalia o depsgraph da cena ATIVA: na cena de exportacao (export_scene) as poses nao
        # eram avaliadas e so a pose de descanso contava (removia faces que aparecem ao dobrar o corpo)
        win = bpy.context.window_manager.windows[0] if bpy.context.window_manager.windows else None
        old = win.scene if win else None
        if win: win.scene = sc
        try: a.culled = cull_hidden(a.obj, rig)
        finally:
            if win: win.scene = old
        a.tris = sum(len(pl.vertices) - 2 for pl in a.obj.data.polygons)
    return a, rig, J

def unity_vertices(me):
    """Vertices que a engine cria com sombreamento facetado: um por (vertice, normal da face) — coplanares dividem."""
    return len({(vi, tuple(round(c, 3) for c in pl.normal)) for pl in me.polygons for vi in pl.vertices})

_RAY = Vector((0.317, 0.419, 0.851)).normalized()

def _inside(tree, p):
    n, o = 0, p.copy()
    for _ in range(24):
        hit = tree.ray_cast(o, _RAY, 10.0)
        if hit[0] is None: break
        n += 1; o = hit[0] + _RAY * 1e-5
    return n % 2 == 1

def _hidden_faces(obj):
    """Faces cujo centro E todos os vertices (afastados 1 mm para fora da face) ficam DENTRO de uma mesma peca fechada."""
    bm = _mesh_bm(obj, evaluated=True); bm.normal_update()
    faces, isl = _islands(bm)
    closed = [k for k, fl in enumerate(faces)
              if all(len(e.link_faces) == 2 for e in {e for fi in fl for e in bm.faces[fi].edges})]
    sub = [faces[k] for k in closed]
    trees, boxes = _island_trees(bm, sub)
    hidden = set()
    for f in bm.faces:
        own = isl[f.verts[0].index]; n = f.normal
        c = f.calc_center_median() + n * 0.001
        pts = [v.co + n * 0.001 for v in f.verts]
        for j, k in enumerate(closed):
            if k == own: continue
            b = boxes[j]
            if not (b[0] <= c.x <= b[3] and b[1] <= c.y <= b[4] and b[2] <= c.z <= b[5]): continue
            if _inside(trees[j], c) and all(_inside(trees[j], q) for q in pts):
                hidden.add(f.index); break
    bm.free()
    return hidden

def cull_hidden(obj, rig):
    """L9: remove faces que nunca aparecem (tampas de loft dentro do tronco, interior de encaixes...). Conservador: a face
    precisa estar escondida na pose de descanso E nas 5 poses de teste (corrida, agachado, mira, dirigindo, bracos para
    cima). Devolve quantas faces sairam."""
    hidden = None
    for fn in [None] + [f for _, f in POSES]:
        for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
        _upd()
        if fn: fn(rig); _upd()
        h = _hidden_faces(obj)
        hidden = h if hidden is None else hidden & h
    for pb in rig.pose.bones: pb.matrix_basis = Matrix.Identity(4)
    _upd()
    bm = _bm.new(); bm.from_mesh(obj.data); bm.faces.ensure_lookup_table()
    dead = [bm.faces[i] for i in sorted(hidden)]
    _bm.ops.delete(bm, geom=dead, context='FACES')
    bm.to_mesh(obj.data); bm.free(); obj.data.update()
    return len(hidden)

def measure_e7():
    """Antes (E6) x depois (E7): triangulos, vertices do Blender, vertices na engine e materiais."""
    out = {}
    for st in ("E6", "E7"):
        sc = _studio(); a, rig, J = make_lobo(sc, st); me = a.obj.data
        out[st] = {"tris": sum(len(pl.vertices) - 2 for pl in me.polygons), "verts_blender": len(me.vertices),
                   "verts_engine": unity_vertices(me), "materiais": len(me.materials),
                   "faces_removidas": getattr(a, "culled", 0)}
    return out

# ----------------------------------------------------------------------------------------------- exportacao
def export_commando(stage="E8"):
    """Exporta Models/BS_PlayerCommando.fbx com as MESMAS opcoes do BS_Player (armature + malha, sem clipes: o jogo usa
    os clipes da UAL/BS_Player por Humanoid). Na Unity, o PlayerSkin troca malha/materiais do player pelo nome dos ossos."""
    sc = export_scene(); clear_scene(sc)
    a, rig, J = make_lobo(sc, stage)
    for act in list(bpy.data.actions): bpy.data.actions.remove(act)
    export([rig, a.obj], "BS_PlayerCommando.fbx", sc, animated=True)
    return {"tris": a.tris, "materiais": list(a.mats), "ossos": len(rig.data.bones), "arquivo": os.path.join(MODELS_DIR, "BS_PlayerCommando.fbx")}

# ----------------------------------------------------------------------------------------------- esqueleto
def lobo_joints():
    return joints(PLAYER_JOINTS)

def build_skeleton(sc):
    return make_rig(sc, skeleton(lobo_joints(), chest=True))

def _bones_world(rig):
    return {b.name: (rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local) for b in rig.data.bones}

def check_skeleton():
    """E0: o esqueleto do Lobo tem de ser IDENTICO ao do BS_Player.fbx exportado (o que a Unity usa)."""
    sc = export_scene(); clear_scene(sc)
    rig = build_skeleton(sc); mine = _bones_world(rig)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PLAYER_FBX)
    imported = [o for o in bpy.data.objects if o not in before and o.type == "ARMATURE"]
    if not imported: return {"erro": "BS_Player.fbx sem armature"}
    ref = _bones_world(imported[0])
    # O FBX guarda posicao e orientacao de cada osso, NAO a ponta (o importador reconstroi o comprimento dos ossos
    # da ponta: pe, mao, cabeca). Compara-se a CABECA (a junta) e a DIRECAO de cada osso.
    missing = sorted(set(ref) ^ set(mine))
    worst_head, worst_dir = (0.0, None), (0.0, None)
    for n in set(ref) & set(mine):
        dh = (ref[n][0] - mine[n][0]).length
        a_ref, a_me = (ref[n][1] - ref[n][0]), (mine[n][1] - mine[n][0])
        ang = math.degrees(a_ref.angle(a_me)) if a_ref.length > 1e-6 and a_me.length > 1e-6 else 0.0
        if dh > worst_head[0]: worst_head = (dh, n)
        if ang > worst_dir[0]: worst_dir = (ang, n)
    for o in list(bpy.data.objects):
        if o not in before: bpy.data.objects.remove(o, do_unlink=True)
    return {"ossos_lobo": len(mine), "ossos_player_fbx": len(ref), "nomes_diferentes": missing,
            "maior_dif_junta_m": round(worst_head[0], 5), "osso_junta": worst_head[1],
            "maior_dif_direcao_graus": round(worst_dir[0], 2), "osso_direcao": worst_dir[1],
            "identico": not missing and worst_head[0] < 1e-4 and worst_dir[0] < 0.1}

# ----------------------------------------------------------------------------------------------- folha de referencia
def _mat(name, rgba, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = rgba
    if emit:
        b.inputs["Emission Color"].default_value = rgba; b.inputs["Emission Strength"].default_value = emit
    return m

def _bar(name, x0, x1, z, y, mat, h=0.006):
    bpy.ops.mesh.primitive_cube_add(size=1, location=((x0 + x1) / 2, y, z))
    o = bpy.context.active_object; o.name = name; o.scale = (abs(x1 - x0), 0.004, h); o.data.materials.append(mat)
    return o

def _label(text, loc, size=0.035, mat=None, rot=(math.radians(90), 0, 0)):
    cu = bpy.data.curves.new(text, "FONT"); cu.body = text; cu.size = size
    o = bpy.data.objects.new(text, cu); o.location = loc; o.rotation_euler = rot
    bpy.context.scene.collection.objects.link(o)
    if mat: cu.materials.append(mat)
    return o

def reference_sheet():
    """E0: BS_Player (silhueta atual) de frente e de lado, juntas do esqueleto compartilhado (pontos vermelhos),
    alturas-chave (linhas cinza) e as COTAS do Lobo (barras laranja = meia-largura alvo de cada lado)."""
    os.makedirs(CAPTURES, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = 1100, 1400
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.13, 0.14, 0.16, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 1.4
    bpy.ops.import_scene.fbx(filepath=PLAYER_FBX)
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.data.materials.clear(); o.data.materials.append(_mat("Silhueta", (0.42, 0.45, 0.5, 1)))
    red = _mat("Junta", (1, 0.15, 0.1, 1), 2.0); gray = _mat("Linha", (0.6, 0.62, 0.66, 1), 0.6)
    orange = _mat("Cota", (1, 0.5, 0.08, 1), 2.0); white = _mat("Texto", (0.95, 0.95, 0.95, 1), 1.0)
    J = lobo_joints()
    pts = [v for v in J.values() if isinstance(v, tuple) and len(v) == 3]
    keys = [("cabeça 1,80", 1.795), ("ombro 1,405", 1.405), ("peito 1,30", 1.30), ("quadril 0,96", 0.96), ("joelho 0,51", 0.51)]
    for side in ("frente", "lado"):
        for o in [o for o in bpy.data.objects if o.name.startswith(("Linha_", "Cota_", "Junta_")) or o.type == "FONT"]:
            bpy.data.objects.remove(o, do_unlink=True)
        # juntas projetadas num plano A FRENTE do corpo (dentro da malha elas nao aparecem no render)
        for i, v in enumerate(pts):
            loc = (v[0], -0.34, v[2]) if side == "frente" else (0.45, v[1], v[2])
            bpy.ops.mesh.primitive_uv_sphere_add(radius=0.013, location=loc, segments=10, ring_count=6)
            o = bpy.context.active_object; o.name = "Junta_%d" % i; o.data.materials.append(red)
        if side == "frente":
            y = -0.30
            for txt, z in keys:
                _bar("Linha_" + txt, -0.55, 0.55, z, y, gray, 0.003); _label(txt, (0.36, y - 0.01, z + 0.008), mat=white)
            for name in ("peito", "dorsal", "cintura", "quadril", "trapezio"):
                c = COTAS[name]; _bar("Cota_" + name, -c["rx"], c["rx"], c["z"], y - 0.01, orange, 0.008)
            sh = J["sh_L"]; d = COTAS["deltoide"]
            _bar("Cota_delt", -(sh[0] + d["rx"]), sh[0] + d["rx"], sh[2], y - 0.012, orange, 0.008)
            _label("laranja = meia-largura alvo do Lobo", (-0.52, y - 0.01, 0.05), size=0.03, mat=orange)
            cam_loc, cam_rot = (0, -5, 0.92), (math.radians(90), 0, 0)
        else:
            x = 0.4
            for txt, z in keys:
                bar = _bar("Linha_" + txt, -0.4, 0.4, z, 0, gray, 0.003); bar.location.x = x; bar.rotation_euler = (0, 0, math.radians(90))
                _label(txt, (x + 0.02, -0.38, z + 0.008), mat=white, rot=(math.radians(90), 0, math.radians(90)))
            for name in ("peito", "dorsal", "cintura", "quadril"):
                c = COTAS[name]; bar = _bar("Cota_" + name, -c["ry"], c["ry"], c["z"], 0, orange, 0.008)
                bar.location.x = x + 0.01; bar.rotation_euler = (0, 0, math.radians(90))
            _label("laranja = meia-profundidade alvo", (x + 0.02, -0.52, 0.05), size=0.03, mat=orange, rot=(math.radians(90), 0, math.radians(90)))
            cam_loc, cam_rot = (5, 0, 0.92), (math.radians(90), 0, math.radians(90))
        cam = bpy.data.cameras.get("C") or bpy.data.cameras.new("C"); cam.type = "ORTHO"; cam.ortho_scale = 2.05
        co = bpy.data.objects.get("C") or bpy.data.objects.new("C", cam)
        if co.name not in sc.collection.objects: sc.collection.objects.link(co)
        co.location = cam_loc; co.rotation_euler = cam_rot; sc.camera = co
        if not bpy.data.objects.get("Sol"):
            l = bpy.data.lights.new("Sol", "SUN"); l.energy = 3.0
            lo = bpy.data.objects.new("Sol", l); lo.rotation_euler = (math.radians(55), 0, math.radians(30)); sc.collection.objects.link(lo)
        sc.render.filepath = os.path.join(CAPTURES, "E0_folha_%s.png" % side)
        bpy.ops.render.render(write_still=True)
    return {"folhas": [os.path.join(CAPTURES, "E0_folha_frente.png"), os.path.join(CAPTURES, "E0_folha_lado.png")]}
