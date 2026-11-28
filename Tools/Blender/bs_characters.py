"""
Blindspot - Personagens v4 (referencia maxima: Never Be Alone) + animacoes.
Uso (Blender > Scripting):
    import sys; sys.path.insert(0, r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender")
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_characters.py", encoding="utf-8").read()); generate_characters()

Player (esqueleto 20 ossos: Hips > Spine > Chest > Neck > Head, Clavicle_L/R > UpperArm > LowerArm > Hand, pernas):
    bind pose em "A" relaxado; os bracos NAO sao animados nos clipes -> o PlayerWeaponRig (Unity) posiciona as maos
    na arma via IK de 2 ossos. Clipes: Idle (respiracao), Breath (aditivo), Walk/Run x8, Sprint, CrouchIdle, Crouch x4,
    JumpAir, Land.
Zumbis (16 ossos, compativeis com o ragdoll): Idle, Walk, Run, Attack, Hit.
"""
import os, math, random
_lib = r"D:\GameDev\BlindSpot\BlindSpot\Tools\Blender\bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))
from mathutils import Vector

TAU = 2*math.pi; PI = math.pi
S, C = math.sin, math.cos
def ss(x): x = max(0.0, min(1.0, x)); return x*x*(3-2*x)
def add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def mirror(p): return (-p[0], p[1], p[2])
def tip(a, b, l): d = (Vector(b)-Vector(a)).normalized(); return tuple(Vector(b)+d*l)

# Mesmas cores do Palette do BlindspotSceneBuilder (a Unity remapeia pelo nome; aqui e so para o preview no Blender).
PALETTE.update({
    "BS_Skin": (0.86, 0.66, 0.50), "BS_SkinShade": (0.70, 0.50, 0.38), "BS_Hair": (0.17, 0.12, 0.09),
    "BS_Jacket": (0.34, 0.35, 0.24), "BS_JacketDark": (0.23, 0.24, 0.17), "BS_Vest": (0.24, 0.25, 0.24),
    "BS_VestDark": (0.15, 0.16, 0.16), "BS_Pants": (0.46, 0.40, 0.30), "BS_Shirt": (0.58, 0.56, 0.52),
    "BS_Strap": (0.13, 0.12, 0.11), "BS_Lips": (0.55, 0.32, 0.28), "BS_Boots": (0.20, 0.15, 0.11),
    "BS_Leather": (0.38, 0.25, 0.15), "BS_Tape": (0.62, 0.60, 0.55), "BS_ZRag": (0.36, 0.33, 0.28),
    "BS_ZSkin": (0.50, 0.56, 0.45), "BS_ZSkin2": (0.64, 0.65, 0.58), "BS_ZSkin3": (0.42, 0.46, 0.39),
    "BS_ZSkinDark": (0.28, 0.32, 0.26), "BS_ZMouth": (0.18, 0.03, 0.03), "BS_ZHair": (0.12, 0.11, 0.10),
    "BS_ZBile": (0.72, 0.78, 0.30), "BS_Acid": (0.55, 0.95, 0.20),
})

def scale_bone(a, bone, center, k):
    """Escala os vertices rigidos de um osso em torno de um ponto (proporcao estilizada: cabeca maior)."""
    idx = a.bones.index(bone) + 1; c = Vector(center)
    for v in a.bm.verts:
        if v[a.layer] == idx and v[a.layer2] == 0: v.co = c + (v.co - c) * k

def strap(a, pts, width, m, bones, thick=0.008):
    """Fita plana passando pelos pontos (bandoleira, alcas). bones: osso por ponto."""
    a.loft([(p, thick, width, (b, None, 0)) for p, b in zip(pts, bones)], m, sides=4)

def rags(a, center, rx, ry, m, n, length, seed, bone, flare=0.03):
    """Farrapos pendurados em volta de um anel (barra rasgada de camisa/calca), comprimentos irregulares."""
    rnd = random.Random(seed); a.bone(bone); cx, cy, z = center
    for k in range(n):
        if rnd.random() < 0.3: continue
        a0 = TAU*k/n + rnd.uniform(-0.1, 0.1); a1 = a0 + TAU/n*rnd.uniform(0.5, 0.9)
        p0 = (cx+math.cos(a0)*rx, cy+math.sin(a0)*ry, z); p1 = (cx+math.cos(a1)*rx, cy+math.sin(a1)*ry, z)
        L = length*rnd.uniform(0.4, 1.0); am = (a0+a1)/2
        tipp = (cx+math.cos(am)*(rx+flare), cy+math.sin(am)*(ry+flare), z - L)
        mid0 = (cx+math.cos(a0)*(rx+flare*0.5), cy+math.sin(a0)*(ry+flare*0.5), z - L*0.55)
        a.tri(p0, p1, tipp, m); a.tri(p0, tipp, mid0, m)

def joints(base):
    J = dict(base)
    for k, v in list(base.items()):
        if isinstance(v, tuple) and k.endswith("_L") and (k[:-2]+"_R") not in J: J[k[:-2]+"_R"] = mirror(v)
    for s in ("L", "R"): J["hd_"+s] = tip(J["el_"+s], J["wr_"+s], J.get("hand_len", 0.09))
    return J

def _up(h, t):
    d = (Vector(t)-Vector(h)).normalized()
    return (0,-1,0) if abs(d.z) > 0.7 else (0,0,1)

def skeleton(J, chest=False):
    """chest=True: Spine > Chest > Neck e claviculas (player). False: 16 ossos (zumbis/ragdoll)."""
    if chest:
        B = [("Hips", None, J["hip_c"], add(J["hip_c"], (0,0,0.1))),
             ("Spine", "Hips", add(J["hip_c"], (0,0,0.06)), J["spine_mid"]),
             ("Chest", "Spine", J["spine_mid"], J["spine_top"]),
             ("Neck", "Chest", J["spine_top"], J["head_base"]),
             ("Head", "Neck", J["head_base"], J["head_top"])]
        arm_parent = lambda s: "Clavicle_"+s
        for s in ("L", "R"): B.append(("Clavicle_"+s, "Chest", J["clav_"+s], J["sh_"+s]))
    else:
        B = [("Hips", None, J["hip_c"], add(J["hip_c"], (0,0,0.12))),
             ("Spine", "Hips", add(J["hip_c"], (0,0,0.08)), J["spine_top"]),
             ("Neck", "Spine", J["spine_top"], J["head_base"]),
             ("Head", "Neck", J["head_base"], J["head_top"])]
        arm_parent = lambda s: "Spine"
    for s in ("L", "R"):
        B += [("UpperArm_"+s, arm_parent(s), J["sh_"+s], J["el_"+s]), ("LowerArm_"+s, "UpperArm_"+s, J["el_"+s], J["wr_"+s]),
              ("Hand_"+s, "LowerArm_"+s, J["wr_"+s], J["hd_"+s]),
              ("UpperLeg_"+s, "Hips", J["hip_"+s], J["kn_"+s]), ("LowerLeg_"+s, "UpperLeg_"+s, J["kn_"+s], J["an_"+s]),
              ("Foot_"+s, "LowerLeg_"+s, J["an_"+s], J["to_"+s])]
    return [(n, p, h, t, _up(h, t)) for (n, p, h, t) in B]

def torso(a, bottom, top, specs, m, sides=8, cap=True, skip=()):
    """specs: (t, dy, rx, ry, (ossoA, ossoB, peso))"""
    a.loft([(add(lerp(bottom, top, sp[0]), (0, sp[1], 0)), sp[2], sp[3], sp[4]) for sp in specs], m, sides=sides, cap=cap, skip=skip)

# =====================================================================================================
# PLAYER
# =====================================================================================================
def p_leg(a, s, J):
    UL, LL, F = "UpperLeg_"+s, "LowerLeg_"+s, "Foot_"+s
    hip, kn, an, to = J["hip_"+s], J["kn_"+s], J["an_"+s], J["to_"+s]
    sx = 1 if s == "L" else -1
    # calca cargo: coxa cheia, joelho marcado, panturrilha
    a.loft([(add(hip,(0,0,0.06)), .108,.112, (UL,"Hips",0.5)),
            (hip, .106,.11, (UL,"Hips",0.2)),
            (lerp(hip,kn,.35), .098,.102, (UL,None,0)),
            (lerp(hip,kn,.75), .083,.087, (UL,LL,0.08)),
            (kn, .076,.08, (UL,LL,0.5)),
            (lerp(kn,an,.18), .074,.08, (LL,UL,0.12)),
            (add(lerp(kn,an,.4),(0,0.012,0)), .073,.082, (LL,None,0)),
            (lerp(kn,an,.72), .064,.068, (LL,None,0))], "BS_Pants", sides=8)
    a.bone(LL)                                                           # joelheira
    a.box((.095,.045,.115),(kn[0],kn[1]-.072,kn[2]+.01),"BS_VestDark",rot=(-6,0,0),bevel=.016)
    a.box((.11,.012,.025),(kn[0],kn[1]-.05,kn[2]+.035),"BS_Strap")
    # bota de cano medio (p_boot: biqueira arredondada, sola no contorno do pe)
    p_boot(a, s, J, [(0.17, .066, .07), (0.06, .068, .074), (0.045, .066, .074)], cuff="BS_Strap")

# Bota compartilhada (player e personagens jogaveis). Antes: o pe era um loft de 3 aneis terminando num corte reto
# na ponta + uma sola retangular maior que o pe -> a bota parecia "cortada". Agora: biqueira afinando ate fechar
# arredondada, calcanhar dentro do cano, peito do pe alto e sola que segue o contorno do pe.
BOOT_RINGS = [   # (dy a partir do tornozelo, z do centro, meia-largura, meia-altura) do calcanhar para a ponta
    (0.058, 0.058, 0.034, 0.026), (0.035, 0.070, 0.052, 0.040), (-0.015, 0.084, 0.062, 0.054),
    (-0.085, 0.066, 0.064, 0.036), (-0.135, 0.057, 0.060, 0.027), (-0.168, 0.050, 0.048, 0.020),
    (-0.186, 0.045, 0.024, 0.012)]

def p_boot(a, s, J, shaft, boot="BS_Boots", sole="BS_Strap", lace="BS_Strap", cuff=None, k=1.0):
    """shaft = [(dz acima do tornozelo ou z absoluto se < 0.06, rx, ry)] do cano (de cima para baixo).
    k = escala da largura (personagens mais fortes). Pe e sola presos ao osso Foot; cano ao LowerLeg."""
    LL, F = "LowerLeg_"+s, "Foot_"+s
    an, to = J["an_"+s], J["to_"+s]; x = an[0]
    a.bone(LL)
    a.loft([((x, an[1] + 0.005, (an[2] + dz) if dz >= 0.06 else dz), rx * k, ry) for (dz, rx, ry) in shaft], boot, sides=8)
    if cuff: a.loft([((x, an[1] + 0.003, an[2] + shaft[0][0] - 0.02), shaft[0][1] * k + 0.004, shaft[0][2] + 0.004),
                     ((x, an[1] + 0.003, an[2] + shaft[0][0]), shaft[0][1] * k + 0.004, shaft[0][2] + 0.004)], cuff, sides=8)
    a.bone(F)
    toe_y = to[1] - 0.016                                                    # a ponta passa um pouco do osso do dedo
    sy = (toe_y - an[1]) / BOOT_RINGS[-1][0]                                  # estica os aneis ate a ponta deste pe
    rings = [((x, an[1] + dy * (sy if dy < 0 else 1.0), z), w * k, h) for (dy, z, w, h) in BOOT_RINGS]
    a.loft(rings, boot, sides=8)
    # sola: prisma pelo contorno do pe (1 cm mais larga) do calcanhar a ponta, levantada na ponta (toe spring)
    out = [(c[1], w + 0.008) for (c, w, h) in rings]
    pts = [(x + w, y) for (y, w) in out] + [(x - w, y) for (y, w) in reversed(out)]
    top = lambda y: 0.03 if y > toe_y + 0.05 else 0.03 + (toe_y + 0.05 - y) * 0.12
    bot = lambda y: 0.0 if y > toe_y + 0.05 else (toe_y + 0.05 - y) * 0.16
    ring_b = [a.bm.verts.new((px, py, bot(py))) for (px, py) in pts]
    ring_t = [a.bm.verts.new((px, py, top(py))) for (px, py) in pts]
    for v in ring_b + ring_t: v[a.layer] = a.bidx(F); v[a.layer2] = 0; v[a.wl] = 0.0
    n = len(pts); faces = [a.bm.faces.new(list(reversed(ring_b))), a.bm.faces.new(ring_t)]
    for i in range(n):
        j = (i + 1) % n; faces.append(a.bm.faces.new((ring_b[i], ring_b[j], ring_t[j], ring_t[i])))
    a._paint(faces, sole, tag=False)
    for dy, z in ((-0.066, 0.112), (-0.086, 0.100), (-0.106, 0.092)):                           # cadarco no peito do pe (frente do cano)
        a.box((0.064 * k, 0.012, 0.007), (x, an[1] + dy * (sy if sy < 1.2 else 1.0), z + 0.002), lace, rot=(27, 0, 0))

def p_arm(a, s, J):
    UA, LA, H, CL = "UpperArm_"+s, "LowerArm_"+s, "Hand_"+s, "Clavicle_"+s
    sh, el, wr, hd = J["sh_"+s], J["el_"+s], J["wr_"+s], J["hd_"+s]
    # manga da jaqueta: ombro cheio, biceps, cotovelo, antebraco afunilando ate o punho
    a.loft([(lerp(sh,el,-0.16), .072,.07, (UA,CL,0.45)),
            (sh, .074,.072, (UA,CL,0.2)),
            (lerp(sh,el,.35), .068,.066, (UA,None,0)),
            (lerp(sh,el,.8), .058,.056, (UA,LA,0.1)),
            (el, .057,.055, (UA,LA,0.5)),
            (lerp(el,wr,.18), .057,.054, (LA,UA,0.12)),
            (lerp(el,wr,.55), .05,.047, (LA,None,0)),
            (lerp(el,wr,.86), .043,.041, (LA,H,0.05))], "BS_Jacket", sides=8)
    a.loft([(lerp(el,wr,.78), .049,.047, (LA,None,0)), (lerp(el,wr,.93), .048,.046, (LA,H,0.1))], "BS_JacketDark", sides=8)   # punho
    # ombro estruturado (reforco da jaqueta)
    a.bone(UA)
    a.loft([(lerp(sh,el,-0.12),.086,.084),(lerp(sh,el,0.12),.084,.082),(lerp(sh,el,0.3),.075,.073)], "BS_JacketDark", sides=8)
    p_hand(a, s, J)

def p_hand(a, s, J, glove="BS_Glove", skin="BS_Skin", strap="BS_Strap"):
    """Mao na pose de empunhadura (compartilhada pelos personagens jogaveis: o IK das armas conta com ela).
    Luva sem dedos: palma enluvada + 4 dedos (3 falanges) e polegar ja curvados (o IK sempre poe a mao numa empunhadura).
    pn = normal da palma (para o corpo na bind "A"), w = lado do indicador."""
    H = "Hand_"+s
    wr, hd = J["wr_"+s], J["hd_"+s]
    a.bone(H)
    d = (Vector(hd)-Vector(wr)).normalized()
    p = lambda k: Vector(wr)+d*k
    pn = Vector((-1,0,0) if s == "L" else (1,0,0)); pn = (pn - d*pn.dot(d)).normalized()
    w = Vector((0,-1,0)); w = (w - d*w.dot(d) - pn*w.dot(pn)).normalized()
    a.loft([(tuple(p(-0.01)),.025,.037),(tuple(p(0.03)),.027,.045),(tuple(p(0.066)),.024,.046),(tuple(p(0.078)),.02,.043)], glove, sides=6)
    a.loft([(tuple(p(0.07)+pn*0.004),.016,.045),(tuple(p(0.082)+pn*0.004),.014,.043)], glove, sides=6)       # nos dos dedos
    fingers = ((0.029, 1.0, .0095), (0.01, 1.08, .0098), (-0.009, 1.0, .0094), (-0.027, 0.82, .0082))    # indicador -> minimo
    for i, (off, ln, r) in enumerate(fingers):
        q = p(0.078) + w*off + pn*0.006
        for k, (seg, ang) in enumerate(((0.03, 25 + 4*i), (0.022, 72 + 5*i), (0.017, 112 + 4*i))):
            dk = (d*math.cos(math.radians(ang)) + pn*math.sin(math.radians(ang))).normalized()
            q2 = q + dk*seg*ln
            a.loft([(tuple(q), r, r*1.05), (tuple(q2), r*0.92, r*0.97)], glove if k == 0 else skin, sides=5, cap=True)
            q = q2
    # polegar: sai da base da palma pelo lado do indicador e envolve a empunhadura
    t0 = p(0.018) + w*0.03 + pn*0.012
    t1 = t0 + (d*0.45 + w*0.55 + pn*0.7).normalized()*0.036
    t2 = t1 + (d*0.65 + pn*0.75 - w*0.15).normalized()*0.027
    a.loft([(tuple(t0), .0125, .0135), (tuple(t1), .011, .012)], glove, sides=5)
    a.loft([(tuple(t1), .0105, .011), (tuple(t2), .0095, .01)], skin, sides=5)
    a.box((.03,.05,.03),tuple(p(0.0)),strap,bevel=.006)   # velcro do punho

def p_head(a, J):
    """Cabeca 10 lados: queixo, mandibula, macas e cranio com o rosto deslocado para frente."""
    hb, ht = J["head_base"], J["head_top"]
    H = "Head"
    a.bone(H)
    prof = [(0.0,-0.034,.044,.038),(0.08,-0.026,.07,.068),(0.24,-0.01,.084,.092),(0.44,0.0,.09,.102),
            (0.62,0.006,.092,.104),(0.8,0.012,.084,.096),(0.93,0.016,.062,.074),(1.0,0.018,.03,.036)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H,None,0)) for (t,dy,rx,ry) in prof], "BS_Skin", sides=10)
    z = lambda t: hb[2] + (ht[2]-hb[2])*t
    eye_z = z(0.47); fy = -0.1
    for sx in (-1, 1):
        a.box((0.024,0.01,0.013),(0.036*sx, fy, eye_z), "BS_Eye")
        a.box((0.03,0.006,0.008),(0.036*sx, fy+0.002, eye_z-0.012), "BS_SkinShade")              # olheira
        a.box((0.032,0.012,0.009),(0.037*sx, fy+0.002, eye_z+0.022), "BS_Hair", rot=(0,0,-12*sx), bevel=0.002)   # sobrancelha
        a.box((0.016,0.034,0.05),(0.091*sx, 0.006, z(0.43)), "BS_Skin", rot=(0,0,-8*sx), bevel=0.006)          # orelha
    a.box((0.024,0.032,0.046),(0, fy-0.01, z(0.33)), "BS_Skin", rot=(-16,0,0), bevel=0.006)                   # nariz
    # barba curta (so frente/lados) + bigode + boca
    beard = [(0.0,-0.036,.049,.044),(0.08,-0.028,.075,.074),(0.2,-0.014,.088,.096),(0.27,-0.01,.09,.1)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H,None,0)) for (t,dy,rx,ry) in beard], "BS_Hair", sides=10, cap=True)   # anel fechado (normais consistentes)
    a.box((0.056,0.012,0.012),(0, fy-0.009, z(0.22)), "BS_Hair", bevel=0.003)
    a.box((0.036,0.01,0.007),(0, fy-0.006, z(0.18)), "BS_Lips")
    # cabelo v5: calota volumosa + mechas facetadas em camadas varridas para tras + laterais + nuca + coque
    cap = [(0.3,0.016,.104,.116),(0.52,0.014,.108,.121),(0.7,0.012,.109,.122),(0.86,0.016,.099,.111),(0.97,0.02,.075,.085),(1.05,0.022,.032,.036)]
    torso(a, hb, ht, [(t, dy, rx, ry, (H,None,0)) for (t,dy,rx,ry) in cap], "BS_Hair", sides=10, cap=True,
          skip={(0,5),(0,6),(0,7),(0,8),(0,9),(1,6),(1,7),(1,8)})
    rnd = random.Random(7)
    for i in range(10):                                                                   # mechas do topo, frente -> tras
        k = i/9; y = -0.088 + k*0.16; zz = z(0.99 - 0.16*k*k)
        for x in ((-0.03, 0.03) if i % 2 else (0.0,)):
            a.box((0.06 - 0.015*k, 0.055, 0.028), (x + rnd.uniform(-0.01, 0.01), y, zz), "BS_Hair",
                  rot=(-34 + 62*k, rnd.uniform(-8, 8), rnd.uniform(-16, 16)), bevel=0.009)
    a.box((0.075,0.06,0.03),(0.03,-0.098,z(0.9)), "BS_Hair", rot=(-48,12,28), bevel=0.01)                        # franja caindo
    for sx in (-1, 1):                                                                    # laterais varridas para tras
        a.box((0.028,0.12,0.065),(0.1*sx, 0.014, z(0.74)), "BS_Hair", rot=(-8,6*sx,0), bevel=0.01)
        a.box((0.02,0.06,0.03),(0.098*sx, -0.035, z(0.6)), "BS_Hair", rot=(0,4*sx,0), bevel=0.006)                # costeleta
    a.box((0.14,0.05,0.13),(0, 0.104, z(0.6)), "BS_Hair", rot=(14,0,0), bevel=0.02)                              # nuca
    a.ico(0.046,(0, 0.118, z(0.86)), "BS_Hair", scale=(1,0.9,0.85), subdiv=1, noise=0.12, seed=3)               # coque
    a.loft([((0,0.1,z(0.83)),.032,.028),((0,0.108,z(0.85)),.032,.028)], "BS_Leather", sides=8)                # elastico

# Juntas do esqueleto jogavel (Humanoid na Unity). COMPARTILHADAS por todos os personagens jogaveis (bs_commando.py):
# mesmo esqueleto = mesmos clipes de mocap, mesmo IK das armas, mesmo agachar e mesma pose de motorista.
PLAYER_JOINTS = {"hip_c":(0,0,0.96), "spine_mid":(0,0.005,1.2), "spine_top":(0,0.015,1.45),
                 "head_base":(0,0.0,1.552), "head_top":(0,0.012,1.795),
                 "clav_L":(0.03,0.0,1.425), "sh_L":(0.198,0.01,1.405), "el_L":(0.265,0.035,1.125), "wr_L":(0.305,-0.015,0.865),
                 "hip_L":(0.1,0,0.94), "kn_L":(0.11,-0.02,0.51), "an_L":(0.115,0.01,0.09), "to_L":(0.115,-0.17,0.03),
                 "hand_len":0.09}

def build_player(sc):
    J = joints(PLAYER_JOINTS)
    a = Asset("BS_Player")
    # mantem as cores que o player sempre teve no jogo (colete/bolsos/joelheiras cor da calca com borda escura): ver
    # legacy_bevel_main em Asset.box. False = cores "de projeto" (colete e joelheiras escuros).
    a.legacy_bevel_main = True
    for s in ("L","R"): p_leg(a, s, J)
    hb, ht = (0,0,0.86), J["spine_top"]
    # ---- tronco: camiseta (frente aberta) + jaqueta ----
    torso(a, hb, ht, [(0.0,0,.168,.11,("Hips",None,0)),(0.17,0,.172,.112,("Hips","Spine",0.25)),(0.35,0.002,.165,.108,("Spine","Hips",0.2)),
                      (0.55,0.004,.184,.118,("Spine","Chest",0.25)),(0.74,0.008,.214,.126,("Chest","Spine",0.15)),
                      (0.88,0.012,.226,.122,("Chest",None,0)),(0.96,0.014,.18,.1,("Chest",None,0)),(1.0,0.015,.085,.07,("Chest","Neck",0.2))],
          "BS_Jacket", sides=10)
    a.bone("Chest")
    a.box((0.11,0.03,0.34),(0,-0.112,1.24),"BS_Shirt",bevel=0.01)                                           # camiseta aparecendo
    for sx in (-1, 1):                                                                                     # lapelas / gola
        a.box((0.06,0.03,0.12),(0.075*sx,-0.088,1.4),"BS_JacketDark",rot=(12,0,-22*sx),bevel=0.01)
    # ---- capuz abaixado (volume atras do pescoco) ----
    a.loft([((0,0.035,1.405),.15,.118,("Chest",None,0)),((0,0.045,1.46),.135,.108,("Chest","Neck",0.3)),((0,0.06,1.5),.1,.085,("Neck","Chest",0.3))],
           "BS_Jacket", sides=10, cap=True)
    a.bone("Chest"); a.box((0.2,0.08,0.13),(0,0.12,1.42),"BS_JacketDark",rot=(-20,0,0),bevel=0.03)
    # ---- colete / plate carrier ----
    torso(a, hb, ht, [(0.3,0.003,.183,.124,("Spine",None,0)),(0.48,0.004,.192,.13,("Spine","Chest",0.3)),
                      (0.68,0.008,.214,.136,("Chest",None,0)),(0.82,0.01,.218,.13,("Chest",None,0))], "BS_Vest", sides=10)
    a.bone("Chest")
    a.box((0.23,0.04,0.2),(0,-0.148,1.25),"BS_Vest",bevel=0.018)                                            # placa frontal
    a.box((0.2,0.012,0.05),(0,-0.17,1.31),"BS_VestDark",bevel=0.004)                                        # velcro de patch
    a.box((0.035,0.04,0.09),(0.13,-0.152,1.33),"BS_Strap",bevel=0.006)                                      # radio
    a.box((0.007,0.007,0.12),(0.14,-0.15,1.42),"BS_Strap")
    for sx in (-1, 1):                                                                                     # alcas de ombro (ombro estruturado)
        a.box((0.075,0.26,0.03),(0.125*sx,0.0,1.432),"BS_VestDark",rot=(0,8*sx,0),bevel=0.008)
    a.bone("Spine")
    for x in (-0.105, -0.035, 0.035, 0.105):                                                              # porta-carregadores
        a.box((0.06,0.05,0.085),(x,-0.158,1.1),"BS_VestDark",bevel=0.01)
        a.box((0.062,0.052,0.02),(x,-0.158,1.14),"BS_Vest",bevel=0.005)
    a.box((0.07,0.06,0.09),(0.17,-0.06,1.1),"BS_VestDark",bevel=0.012)                                     # bolsa lateral
    # ---- cinto tatico, coldre de perna ----
    a.bone("Hips")
    a.loft([((0,0,0.935),.178,.118),((0,0,0.99),.178,.118)], "BS_Strap", sides=10)
    a.box((0.05,0.012,0.042),(0,-0.122,0.962),"BS_Brass",bevel=0.004)
    a.box((0.08,0.06,0.08),(0.12,0.1,0.95),"BS_VestDark",bevel=0.01)                                       # pochete traseira
    a.bone("UpperLeg_R")
    a.box((0.022,0.012,0.17),(-0.165,-0.02,0.86),"BS_Strap")                                               # alca do coldre
    a.loft([((-0.11,-0.005,0.78),.112,.116),((-0.11,-0.005,0.81),.112,.116)], "BS_Strap", sides=8)
    a.box((0.055,0.11,0.17),(-0.21,0.0,0.77),"BS_VestDark",bevel=0.014)                                    # coldre
    a.box((0.035,0.04,0.08),(-0.21,0.03,0.88),"BS_GunMetal",rot=(-18,0,0),bevel=0.006)                      # empunhadura do sidearm
    a.bone("UpperLeg_L"); a.box((0.05,0.13,0.14),(0.2,-0.015,0.73),"BS_Pants",bevel=0.014)                 # bolso cargo
    a.box((0.052,0.132,0.03),(0.2,-0.015,0.8),"BS_Pants",bevel=0.006)
    # ---- mochila tatica (acento laranja) ----
    a.bone("Chest")
    a.box((0.31,0.18,0.38),(0,0.215,1.2),"BS_Pack",bevel=0.04)
    a.box((0.32,0.17,0.08),(0,0.21,1.405),"BS_PackDark",bevel=0.025)
    a.box((0.25,0.05,0.2),(0,0.325,1.14),"BS_PackDark",bevel=0.018)
    for sx in (-1, 1):
        a.box((0.05,0.12,0.18),(0.175*sx,0.215,1.13),"BS_PackDark",bevel=0.014)
        a.box((0.025,0.01,0.12),(0.06*sx,0.354,1.16),"BS_Strap")
    a.loft([((-0.17,0.215,1.48),.06,.06),((0.17,0.215,1.48),.06,.06)], "BS_Shirt", sides=8)               # saco de dormir
    for x in (-0.1, 0.1): a.loft([((x-0.012,0.215,1.48),.064,.064),((x+0.012,0.215,1.48),.064,.064)], "BS_Strap", sides=8)
    a.box((0.022,0.032,0.36),(0.19,0.27,1.24),"BS_Wood",rot=(0,-12,0),bevel=0.006)                        # machadinha
    a.box((0.018,0.11,0.07),(0.225,0.27,1.4),"BS_GunMetal",rot=(0,-12,0),bevel=0.006)
    # ---- pescoco + cachecol ----
    a.loft([(add(J["spine_top"],(0,-0.005,-0.02)),.062,.06,("Neck","Chest",0.4)),(add(J["head_base"],(0,0.008,0.03)),.056,.056,("Neck","Head",0.3))], "BS_Skin", sides=8)
    a.loft([((0,0.01,1.41),.094,.086,("Chest","Neck",0.3)),((0,0.006,1.46),.088,.08,("Neck","Chest",0.3)),((0,0.004,1.5),.076,.07,("Neck",None,0))], "BS_Bandana", sides=10)
    p_head(a, J)
    scale_bone(a, "Head", add(J["head_base"], (0,0,0.02)), 1.1)                 # cabeca estilizada um pouco maior
    for s in ("L","R"): p_arm(a, s, J)
    p_details(a, J)
    rig = make_rig(sc, skeleton(J, chest=True))
    return a, rig, J

def p_details(a, J):
    """v5: equipamento que da leitura de 'sobrevivente tatico' na silhueta (bandoleira, protecoes, fitas, faca, lanterna)."""
    # bandoleira de couro: ombro esquerdo -> quadril direito, por cima do colete
    strap(a, [(0.16,-0.13,1.44),(0.08,-0.172,1.32),(-0.03,-0.182,1.18),(-0.13,-0.16,1.05),(-0.19,-0.1,0.97)], 0.026, "BS_Leather",
          ["Chest","Chest","Spine","Spine","Hips"])
    a.bone("Spine"); a.box((0.034,0.016,0.03),(-0.035,-0.185,1.17),"BS_GunMetal",rot=(0,0,40),bevel=0.004)   # fivela
    # lanterna presa na alca do colete + faca no colete
    a.bone("Chest")
    a.loft([((-0.11,-0.16,1.39),.016,.016),((-0.11,-0.2,1.39),.018,.018)], "BS_GunDark", sides=8)
    a.loft([((-0.11,-0.2,1.39),.02,.02),((-0.11,-0.206,1.39),.02,.02)], "BS_Tape", sides=8)
    a.box((0.04,0.03,0.05),(-0.11,-0.152,1.39),"BS_Strap",bevel=0.006)
    a.bone("Spine")
    a.box((0.03,0.025,0.13),(-0.16,-0.15,1.2),"BS_Leather",rot=(0,-20,0),bevel=0.006)                        # bainha
    a.box((0.022,0.022,0.06),(-0.18,-0.15,1.29),"BS_GunDark",rot=(0,-20,0),bevel=0.004)                       # cabo da faca
    # patch no ombro esquerdo (acento laranja) + bolsa de cinto
    a.bone("UpperArm_L")
    sh, el = J["sh_L"], J["el_L"]
    pp = lerp(sh, el, 0.28)
    a.box((0.012,0.07,0.06),(pp[0]+0.07,pp[1],pp[2]),"BS_Pack",rot=(0,-14,0),bevel=0.004)
    a.bone("Hips")
    a.box((0.07,0.05,0.08),(-0.15,-0.07,0.93),"BS_Leather",bevel=0.01)
    a.box((0.072,0.052,0.02),(-0.15,-0.07,0.975),"BS_JacketDark",bevel=0.005)
    for s in ("L","R"):
        el, wr = J["el_"+s], J["wr_"+s]
        a.bone("LowerArm_"+s)
        a.loft([(lerp(el,wr,-0.06),.064,.062,("LowerArm_"+s,"UpperArm_"+s,0.35)),(lerp(el,wr,0.14),.064,.062,("LowerArm_"+s,None,0))], "BS_VestDark", sides=8)  # cotoveleira
        for k in (0.5, 0.6, 0.7):                                                                                 # fita no antebraco
            a.loft([(lerp(el,wr,k),.051,.048,("LowerArm_"+s,None,0)),(lerp(el,wr,k+0.06),.049,.046,("LowerArm_"+s,None,0))], "BS_Tape", sides=8)
    wr = J["wr_L"]; el = J["el_L"]
    a.bone("LowerArm_L")
    a.loft([(lerp(el,wr,0.84),.047,.045),(lerp(el,wr,0.9),.047,.045)], "BS_Strap", sides=8)                     # relogio
    w = lerp(el, wr, 0.87); a.box((0.016,0.03,0.03),(w[0]+0.044,w[1],w[2]),"BS_GunMetal",bevel=0.004)

# =====================================================================================================
# ZUMBIS
# =====================================================================================================
def leg(a, s, J, pants, boot, r=1.0, torn=False, skin=None, barefoot=False, sole=None):
    UL, LL, F = "UpperLeg_"+s, "LowerLeg_"+s, "Foot_"+s
    hip, kn, an, to = J["hip_"+s], J["kn_"+s], J["an_"+s], J["to_"+s]
    upper = [(add(hip,(0,0,0.05)), .1*r,.104*r, (UL,"Hips",0.45)),
             (hip, .098*r,.1*r, (UL,"Hips",0.15)),
             (lerp(hip,kn,.45), .088*r,.09*r, (UL,None,0)),
             (lerp(hip,kn,.82), .074*r,.078*r, (UL,LL,0.12)),
             (kn, .07*r,.074*r, (UL,LL,0.5)),
             (lerp(kn,an,.16), .068*r,.072*r, (LL,UL,0.12)),
             (lerp(kn,an,.42), .066*r,.072*r, (LL,None,0))]
    if torn:
        a.loft(upper, pants, sides=8)
        jag(a, lerp(kn,an,.42), .067*r, .073*r, pants, n=8, depth=0.06, seed=hash(s) % 50, bone=LL)
        a.loft([(lerp(kn,an,.4), .052*r,.056*r, (LL,None,0)), (an, .042*r,.045*r, (LL,F,0.2))], skin, sides=7)
    else:
        a.loft(upper + [(lerp(kn,an,.78), .056*r,.06*r, (LL,None,0))], pants, sides=8)
    if not barefoot:
        a.bone(LL)
        a.loft([((an[0],an[1],an[2]+0.13),.06*r,.066*r),((an[0],an[1],0.04),.066*r,.078*r)], boot, sides=8)
    a.bone(F)
    fm = skin if barefoot else boot
    a.loft([((an[0],an[1]+0.055,0.055),.058*r,.05),((to[0],an[1]-0.09,0.055),.06*r,.05),((to[0],to[1],0.045),.05*r,.036)], fm, sides=6)
    if sole and not barefoot:
        a.box((.125*r,.27,.03),(to[0],(an[1]+to[1])*0.5-0.01,0.015),sole,bevel=.006)

def arm(a, s, J, sleeve, lower, hand, r=1.0, fist=1.0, torn_sleeve=False, claws=None):
    UA, LA, H = "UpperArm_"+s, "LowerArm_"+s, "Hand_"+s
    sh, el, wr, hd = J["sh_"+s], J["el_"+s], J["wr_"+s], J["hd_"+s]
    up = [(lerp(sh,el,-0.12), .072*r,.07*r, (UA,"Spine",0.4)),
          (sh, .07*r,.068*r, (UA,"Spine",0.15)),
          (lerp(sh,el,.5), .06*r,.057*r, (UA,None,0)),
          (lerp(sh,el,.86), .053*r,.05*r, (UA,LA,0.12)),
          (el, .051*r,.049*r, (UA,LA,0.5))]
    lo = [(el, .051*r,.049*r, (UA,LA,0.5)),
          (lerp(el,wr,.16), .05*r,.047*r, (LA,UA,0.12)),
          (lerp(el,wr,.55), .045*r,.042*r, (LA,None,0)),
          (wr, .037*r,.034*r, (LA,H,0.12))]
    if sleeve == lower: a.loft(up + lo[1:], sleeve, sides=8)
    else:
        a.loft(up, sleeve, sides=8); a.loft(lo, lower, sides=8)
        if torn_sleeve: jag(a, el, .054*r, .052*r, sleeve, n=7, depth=0.05, seed=len(s)+3, bone=UA)
    a.bone(H)
    f = fist
    d = (Vector(hd)-Vector(wr)).normalized()
    p = lambda k: tuple(Vector(wr)+d*k)
    a.loft([(p(-0.01),.03*r*f,.04*r*f),(p(0.04),.03*r*f,.048*r*f),(p(0.08),.025*r*f,.046*r*f),(p(0.12),.016*r*f,.034*r*f)], hand, sides=6)
    if claws:
        for k in (-1, 0, 1):
            base = Vector(p(0.12)) + Vector((0, k*0.014*r, 0))
            a.tri(tuple(base + Vector((0.008,0,0))), tuple(base - Vector((0.008,0,0))), tuple(base + d*0.035), claws)

def jag(a, center, rx, ry, m, n=9, depth=0.09, seed=1, bone=None):
    """Barra rasgada (triangulos pendurados) em volta de um anel horizontal."""
    rnd = random.Random(seed)
    if bone: a.bone(bone)
    cx, cy, z = center
    for k in range(n):
        a0 = TAU*k/n; a1 = TAU*(k+1)/n
        p0 = (cx+math.cos(a0)*rx, cy+math.sin(a0)*ry, z)
        p1 = (cx+math.cos(a1)*rx, cy+math.sin(a1)*ry, z)
        pm = ((p0[0]+p1[0])/2*1.03 + cx*-0.03, (p0[1]+p1[1])/2*1.03 + cy*-0.03, z - depth*rnd.uniform(0.35, 1.0))
        a.tri(p0, p1, pm, m)

def z_head(a, J, skin, r=1.0, hair=None, seed=1, helmet=None):
    """Cabeca de zumbi: cranio 10 lados, arcada pesada, olhos fundos brilhando, sem nariz, mandibula aberta com dentes."""
    hb, ht = J["head_base"], J["head_top"]
    a.bone("Head")
    fwd = (Vector(ht) - Vector(hb)); fwd.z = 0
    prof = [(0.0,-0.02,.05,.045),(0.1,-0.016,.072,.07),(0.26,-0.006,.084,.094),(0.45,0.0,.089,.101),
            (0.64,0.006,.09,.102),(0.82,0.012,.082,.094),(0.95,0.016,.058,.066),(1.0,0.018,.03,.034)]
    torso(a, hb, ht, [(t, dy, rx*r, ry*r, ("Head",None,0)) for (t,dy,rx,ry) in prof], skin, sides=10)
    P = lambda t, dx, dy: (lerp(hb,ht,t)[0]+dx*r, lerp(hb,ht,t)[1]+dy*r, lerp(hb,ht,t)[2])
    for sx in (-1, 1):
        a.box((0.034*r,0.016,0.024*r), P(0.5, 0.036*sx, -0.094), "BS_ZMouth")                         # orbita funda
        a.box((0.016*r,0.01,0.01*r), P(0.5, 0.036*sx, -0.1), "BS_ZEye")                               # brilho do olho
        a.box((0.05*r,0.026,0.018*r), P(0.58, 0.036*sx, -0.098), skin, rot=(10,0,16*sx), bevel=0.004)  # arcada agressiva
        a.box((0.03*r,0.02,0.02*r), P(0.36, 0.06*sx, -0.088), "BS_ZSkinDark", bevel=0.004)             # maca encovada
    a.box((0.024*r,0.012,0.022*r), P(0.38, 0, -0.1), "BS_ZMouth")                                      # cavidade nasal
    # mandibula caida + dentes
    a.box((0.075*r,0.026,0.05*r), P(0.17, 0, -0.084), "BS_ZMouth", rot=(8,0,0), bevel=0.006)        # boca escancarada
    a.box((0.082*r,0.06,0.026*r), P(0.03, 0, -0.06), skin, rot=(28,0,0), bevel=0.008)                 # mandibula caida
    for i, x in enumerate((-0.024, -0.008, 0.009, 0.025)):
        a.box((0.01,0.01,0.014-0.003*(i%2)), P(0.215, x, -0.094), "BS_Bone", rot=(0,0,(i-1.5)*6))       # dentes de cima tortos
    for x in (-0.018, 0.014): a.box((0.01,0.01,0.012), P(0.105, x, -0.088), "BS_Bone")
    # orelha rasgada / ferida
    a.box((0.016,0.034*r,0.045*r), P(0.43, 0.09, 0.006), skin, bevel=0.005)
    a.box((0.016,0.02*r,0.022*r), P(0.4, -0.09, 0.006), "BS_Flesh", bevel=0.004)
    a.box((0.05*r,0.05*r,0.03), P(0.86, -0.04, -0.01), "BS_Flesh", rot=(15,10,0), bevel=0.006)        # couro cabeludo exposto
    if hair:
        rnd = random.Random(seed)
        for i in range(7):
            ang = rnd.uniform(0, TAU)
            if math.sin(ang) < -0.6: continue
            a.box((0.045,0.05,0.03), P(0.8+rnd.uniform(0,0.15), math.cos(ang)*0.07, math.sin(ang)*0.07+0.01), hair,
                  rot=(rnd.uniform(-25,25), rnd.uniform(-25,25), math.degrees(ang)), bevel=0.006)

def build_zombie(sc):
    J = joints({"hip_c":(0,0,0.93), "spine_top":(0.005,-0.12,1.37), "head_base":(0.01,-0.17,1.43), "head_top":(0.045,-0.21,1.68),
                "sh_L":(0.2,-0.1,1.32), "el_L":(0.24,-0.33,1.21), "wr_L":(0.23,-0.56,1.13),
                "sh_R":(-0.2,-0.1,1.32), "el_R":(-0.21,-0.36,1.3), "wr_R":(-0.2,-0.61,1.27),
                "hip_L":(0.1,0.02,0.92), "kn_L":(0.11,-0.04,0.5), "an_L":(0.12,0.03,0.1), "to_L":(0.15,-0.15,0.04),
                "hip_R":(-0.1,-0.02,0.92), "kn_R":(-0.1,-0.08,0.52), "an_R":(-0.1,-0.04,0.1), "to_R":(-0.12,-0.22,0.04), "hand_len":0.12})
    a = Asset("BS_Zombie")
    leg(a, "L", J, "BS_ZPants", "BS_Boots", sole="BS_GunDark")
    leg(a, "R", J, "BS_ZPants", "BS_Boots", torn=True, skin="BS_ZSkin", barefoot=True)
    hb, ht = (0,0,0.82), J["spine_top"]
    # tronco curvado (corcunda), camisa social rasgada
    # v5: tronco em V (ombros largos e curvados, cintura fina) -> silhueta de predador, nao de "saco"
    torso(a, hb, ht, [(0,0,.158,.1,("Hips",None,0)),(0.25,0,.16,.102,("Hips","Spine",0.3)),(0.42,-0.01,.148,.098,("Spine","Hips",0.2)),
                      (0.66,-0.045,.19,.12,("Spine",None,0)),(0.86,-0.075,.218,.126,("Spine",None,0)),(0.97,-0.03,.17,.095,("Spine",None,0)),
                      (1.0,0,.11,.07,("Spine","Neck",0.15))], "BS_ZShirt", sides=10)
    rags(a, (0,-0.012,0.99), .168, .108, "BS_ZShirt", 13, 0.22, 31, "Spine")                              # barra em farrapos
    rags(a, (0,0.02,1.3), .2, .12, "BS_ZRag", 9, 0.16, 33, "Spine", flare=0.015)                          # tiras soltas nas costas
    a.bone("Spine"); a.box((0.11,0.02,0.18),(-0.09,-0.16,1.2),"BS_ZSkin",rot=(-12,0,-8),bevel=0.01)       # pele exposta no rasgo
    a.bone("Hips"); a.loft([((0,0,0.86),.168,.108),((0,0,0.94),.168,.108)], "BS_ZPants", sides=10)
    a.loft([((0,0,0.935),.17,.11),((0,0,0.955),.17,.11)], "BS_Strap", sides=10)
    jag(a, (0,-0.012,1.0), .174, .11, "BS_ZShirt", n=11, depth=0.1, seed=3, bone="Spine")
    a.bone("Spine")
    a.box((0.13,0.03,0.15),(0.06,-0.16,1.15),"BS_Flesh",rot=(-15,0,10),bevel=0.01)                       # rasgo no peito
    for i in range(3): a.box((0.09,0.016,0.015),(0.07,-0.178,1.11+i*0.034),"BS_Bone",rot=(-15,0,10))     # costelas
    a.box((0.15,0.03,0.12),(-0.05,0.07,1.22),"BS_Blood",rot=(15,0,0),bevel=0.008)
    a.box((0.012,0.02,0.2),(0.0,-0.155,1.22),"BS_ZTop")                                                  # placa de botoes
    for sx in (-1,1): a.box((0.07,0.03,0.06),(0.06*sx,-0.12,1.33),"BS_ZShirt",rot=(20,0,-25*sx),bevel=0.008)   # gola
    a.loft([(J["spine_top"],.054,.05,("Neck","Spine",0.35)),(J["head_base"],.05,.048,("Neck","Head",0.25))], "BS_ZSkin", sides=8)
    z_head(a, J, "BS_ZSkin", hair="BS_ZHair", seed=4)
    arm(a, "R", J, "BS_ZShirt", "BS_ZSkin", "BS_ZSkin", torn_sleeve=True, claws="BS_Bone")
    arm(a, "L", J, "BS_ZSkin", "BS_ZSkin", "BS_ZSkin", claws="BS_Bone")
    a.bone("UpperArm_L"); jag(a, lerp(J["sh_L"], J["el_L"], 0.2), .07, .068, "BS_ZShirt", n=7, depth=0.05, seed=9, bone="UpperArm_L")
    a.bone("LowerArm_L"); a.box((0.03,0.07,0.03),(0.255,-0.44,1.18),"BS_Bone",rot=(15,0,0)); a.box((0.06,0.09,0.045),(0.245,-0.45,1.17),"BS_Flesh",rot=(15,0,0),bevel=0.006)
    rags(a, J["el_R"], .056, .054, "BS_ZShirt", 7, 0.1, 35, "UpperArm_R", flare=0.01)                     # manga rasgada
    rags(a, lerp(J["kn_L"], J["an_L"], 0.75), .06, .064, "BS_ZPants", 8, 0.12, 37, "LowerLeg_L", flare=0.012)
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_runner(sc):
    J = joints({"hip_c":(0,0,0.98), "spine_top":(0,-0.2,1.41), "head_base":(0,-0.275,1.46), "head_top":(0,-0.39,1.69),
                "sh_L":(0.17,-0.17,1.37), "el_L":(0.2,-0.07,1.12), "wr_L":(0.21,-0.16,0.9),
                "sh_R":(-0.17,-0.17,1.37), "el_R":(-0.2,-0.1,1.11), "wr_R":(-0.22,-0.2,0.9),
                "hip_L":(0.09,0,0.96), "kn_L":(0.1,-0.1,0.53), "an_L":(0.1,0.0,0.1), "to_L":(0.1,-0.17,0.03), "hand_len":0.13})
    a = Asset("BS_ZombieRunner")
    for s in ("L","R"): leg(a, s, J, "BS_ZPants", "BS_Boots", r=0.8, torn=True, skin="BS_ZSkin2", barefoot=True)
    hb, ht = (0,0,0.86), J["spine_top"]
    # magro, coluna em arco, costelas e vertebras aparentes
    torso(a, hb, ht, [(0,0,.132,.086,("Hips",None,0)),(0.25,0,.134,.088,("Hips","Spine",0.3)),(0.45,-0.02,.128,.084,("Spine","Hips",0.2)),
                      (0.7,-0.035,.152,.094,("Spine",None,0)),(0.9,-0.03,.15,.088,("Spine",None,0)),(1.0,0,.095,.062,("Spine","Neck",0.15))], "BS_ZSkin2", sides=10)
    a.bone("Hips"); a.loft([((0,0,0.88),.14,.092),((0,0,1.0),.143,.094)], "BS_ZPants", sides=10)
    torso(a, hb, ht, [(0.42,-0.02,.138,.091,("Spine",None,0)),(0.62,-0.03,.156,.098,("Spine",None,0)),(0.82,-0.033,.16,.096,("Spine",None,0))], "BS_ZTop", sides=10,
          skip={(0,2),(1,2),(0,7)})
    jag(a, lerp(hb, ht, 0.42), .14, .093, "BS_ZTop", n=9, depth=0.08, seed=5, bone="Spine")
    rags(a, lerp(hb, ht, 0.42), .142, .095, "BS_ZTop", 11, 0.2, 41, "Spine")
    for s in ("L", "R"): rags(a, lerp(J["kn_"+s], J["an_"+s], 0.4), .054, .06, "BS_ZPants", 7, 0.12, 43 + len(s), "LowerLeg_"+s, flare=0.01)
    a.bone("Spine")
    for sgn in (-1, 1):
        for i in range(4): a.box((0.012,0.07,0.012),(0.142*sgn,-0.07,1.1+i*0.04),"BS_Bone",rot=(0,0,8*sgn))
    for i in range(5): a.box((0.03,0.02,0.025),(0,0.035-i*0.045,1.08+i*0.07),"BS_Bone")
    a.loft([(J["spine_top"],.044,.042,("Neck","Spine",0.35)),(J["head_base"],.042,.04,("Neck","Head",0.25))], "BS_ZSkin2", sides=8)
    z_head(a, J, "BS_ZSkin2", r=0.93, hair="BS_ZHair", seed=11)
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin2", "BS_ZSkin2", "BS_ZSkin2", r=0.8, claws="BS_Bone")
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_tank(sc):
    J = joints({"hip_c":(0,0,1.02), "spine_top":(0,-0.1,1.66), "head_base":(0,-0.2,1.7), "head_top":(0,-0.25,1.95),
                "sh_L":(0.37,-0.06,1.58), "el_L":(0.46,-0.22,1.24), "wr_L":(0.44,-0.36,0.96),
                "hip_L":(0.17,0,1.0), "kn_L":(0.19,-0.05,0.55), "an_L":(0.2,0.02,0.1), "to_L":(0.21,-0.21,0.04), "hand_len":0.15})
    a = Asset("BS_ZombieTank")
    for s in ("L","R"): leg(a, s, J, "BS_ZTankSuit", "BS_Boots", r=1.65, sole="BS_GunDark")
    hb, ht = (0,0,0.86), J["spine_top"]
    torso(a, hb, ht, [(0,0,.26,.17,("Hips",None,0)),(0.2,0,.28,.19,("Hips","Spine",0.3)),(0.35,-0.04,.32,.25,("Spine","Hips",0.15)),
                      (0.62,-0.05,.35,.23,("Spine",None,0)),(0.88,-0.03,.31,.2,("Spine",None,0)),(1.0,0,.17,.12,("Spine","Neck",0.15))], "BS_ZSkin3", sides=10)
    a.bone("Hips"); a.loft([((0,0,0.88),.272,.18),((0,0,1.1),.29,.2)], "BS_ZTankSuit", sides=10)
    torso(a, hb, ht, [(0.25,0,.292,.2,("Spine",None,0)),(0.36,-0.04,.334,.262,("Spine",None,0)),(0.46,-0.045,.34,.255,("Spine",None,0))], "BS_ZTankSuit", sides=10)
    jag(a, lerp(hb, ht, 0.46), .342, .257, "BS_ZTankSuit", n=12, depth=0.07, seed=21, bone="Spine")
    rags(a, lerp(hb, ht, 0.46), .344, .26, "BS_ZTankSuit", 14, 0.18, 51, "Spine")
    a.bone("Spine")
    a.box((0.3,0.05,0.26),(0,-0.265,1.38),"BS_ZTankSuit",bevel=0.02)
    for z in (1.31, 1.41): a.box((0.31,0.056,0.035),(0,-0.268,z),"BS_Hazard",bevel=0.004)
    for x in (-0.12, 0.12): a.box((0.065,0.03,0.42),(x,-0.225,1.56),"BS_ZTankSuit",rot=(-20,0,0))
    a.box((0.48,0.27,0.2),(0,0.02,1.63),"BS_ZSkin3",bevel=0.06)                                         # corcunda
    a.box((0.15,0.03,0.13),(-0.14,-0.262,1.56),"BS_Flesh",rot=(-15,0,0),bevel=0.01)
    a.box((0.2,0.03,0.15),(0.1,0.225,1.45),"BS_Blood",rot=(20,0,0),bevel=0.01)
    a.loft([(J["spine_top"],.105,.095,("Neck","Spine",0.35)),(J["head_base"],.09,.085,("Neck","Head",0.25))], "BS_ZSkin3", sides=8)
    z_head(a, J, "BS_ZSkin3", r=1.0)
    hb2, ht2 = J["head_base"], J["head_top"]
    a.bone("Head")                                                                                      # capacete de obra amassado
    a.loft([(lerp(hb2,ht2,.62),.124,.134),(lerp(hb2,ht2,.84),.11,.12),(lerp(hb2,ht2,1.04),.05,.055)], "BS_Hazard", sides=10)
    a.loft([(lerp(hb2,ht2,.6),.158,.17),(lerp(hb2,ht2,.65),.158,.17)], "BS_Hazard", sides=10)
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin3", "BS_ZSkin3", "BS_ZSkin3", r=1.8, fist=1.5)
    a.bone("LowerArm_L"); a.box((0.065,0.13,0.065),(0.48,-0.3,1.1),"BS_Flesh",rot=(30,0,0),bevel=0.01)
    a.box((0.028,0.15,0.028),(0.5,-0.3,1.1),"BS_Bone",rot=(30,0,0))
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_bloater(sc):
    """Inchado: baixo e largo, barriga enorme com pustulas brilhando (explode), cabeca pequena afundada nos ombros."""
    J = joints({"hip_c":(0,0,0.9), "spine_top":(0,-0.06,1.42), "head_base":(0,-0.12,1.46), "head_top":(0,-0.15,1.66),
                "sh_L":(0.3,-0.04,1.36), "el_L":(0.42,-0.16,1.12), "wr_L":(0.4,-0.3,0.92),
                "hip_L":(0.16,0,0.88), "kn_L":(0.19,-0.04,0.48), "an_L":(0.2,0.02,0.1), "to_L":(0.21,-0.17,0.04), "hand_len":0.12})
    a = Asset("BS_ZombieBloater")
    for s in ("L","R"): leg(a, s, J, "BS_ZPants", "BS_Boots", r=1.35, torn=(s == "R"), skin="BS_ZSkin2", sole="BS_GunDark")
    hb, ht = (0,0,0.8), J["spine_top"]
    # barriga: loft bem largo no meio (o ZombieExploder escala o osso Spine para "inchar" antes de estourar)
    torso(a, hb, ht, [(0,0,.24,.18,("Hips",None,0)),(0.15,-0.04,.33,.3,("Hips","Spine",0.3)),(0.35,-0.08,.39,.37,("Spine","Hips",0.15)),
                      (0.55,-0.08,.38,.36,("Spine",None,0)),(0.75,-0.05,.33,.28,("Spine",None,0)),(0.92,-0.02,.25,.2,("Spine",None,0)),
                      (1.0,0,.14,.11,("Spine","Neck",0.15))], "BS_ZSkin2", sides=12)
    # camiseta que nao cobre a barriga (so o peito/costas) + farrapos
    torso(a, hb, ht, [(0.62,-0.07,.375,.355,("Spine",None,0)),(0.78,-0.05,.335,.285,("Spine",None,0)),(0.94,-0.02,.255,.205,("Spine",None,0))],
          "BS_ZShirt", sides=12)
    rags(a, lerp(hb, ht, 0.62), .378, .358, "BS_ZShirt", 14, 0.14, 61, "Spine", flare=0.01)
    a.bone("Hips"); a.loft([((0,0,0.82),.25,.19),((0,0,0.95),.29,.24)], "BS_ZPants", sides=12)
    rnd = random.Random(9)
    a.bone("Spine")
    for i in range(16):                                                                                  # pustulas
        ang = rnd.uniform(-2.6, 2.6); t = rnd.uniform(0.2, 0.62)
        c = lerp(hb, ht, t)
        rx, ry = 0.37, 0.35
        p = (c[0] + math.sin(ang)*rx*0.98, c[1] - 0.07 - math.cos(ang)*ry*0.98, c[2])
        a.ico(rnd.uniform(0.035, 0.07), p, "BS_ZBile", scale=(1,1,0.9), subdiv=1, noise=0.15, seed=i)
    for i in range(3): a.box((0.18,0.02,0.02),(rnd.uniform(-0.15,0.15),-0.43,1.05+i*0.09),"BS_ZSkinDark",rot=(0,rnd.uniform(-20,20),0))   # estrias
    a.loft([(J["spine_top"],.09,.08,("Neck","Spine",0.35)),(J["head_base"],.08,.075,("Neck","Head",0.25))], "BS_ZSkin2", sides=8)
    z_head(a, J, "BS_ZSkin2", r=0.92, hair="BS_ZHair", seed=21)
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin2", "BS_ZSkin2", "BS_ZSkin2", r=1.3, fist=1.25, claws="BS_Bone")
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_spitter(sc):
    """Cuspidor: alto e magro, pescoco comprido, bolsa de acido brilhando na garganta, baba verde."""
    J = joints({"hip_c":(0,0,1.02), "spine_top":(0,-0.08,1.58), "head_base":(0,-0.2,1.72), "head_top":(0,-0.3,1.93),
                "sh_L":(0.17,-0.06,1.52), "el_L":(0.24,-0.2,1.24), "wr_L":(0.27,-0.36,1.0),
                "hip_L":(0.09,0,1.0), "kn_L":(0.1,-0.06,0.55), "an_L":(0.11,0.02,0.1), "to_L":(0.11,-0.16,0.03), "hand_len":0.15})
    a = Asset("BS_ZombieSpitter")
    for s in ("L","R"): leg(a, s, J, "BS_ZPants", "BS_Boots", r=0.82, torn=True, skin="BS_ZSkin3", barefoot=(s == "L"), sole="BS_GunDark")
    hb, ht = (0,0,0.9), J["spine_top"]
    torso(a, hb, ht, [(0,0,.13,.09,("Hips",None,0)),(0.25,0,.13,.088,("Hips","Spine",0.3)),(0.5,-0.02,.135,.09,("Spine","Hips",0.2)),
                      (0.75,-0.04,.16,.1,("Spine",None,0)),(0.92,-0.03,.15,.095,("Spine",None,0)),(1.0,0,.09,.07,("Spine","Neck",0.15))], "BS_ZSkin3", sides=10)
    torso(a, hb, ht, [(0.45,-0.02,.142,.097,("Spine",None,0)),(0.7,-0.035,.165,.106,("Spine",None,0)),(0.88,-0.032,.158,.1,("Spine",None,0))], "BS_ZTop", sides=10,
          skip={(0,1),(1,1),(0,2)})
    rags(a, lerp(hb, ht, 0.45), .145, .1, "BS_ZTop", 11, 0.24, 71, "Spine")
    a.bone("Hips"); a.loft([((0,0,0.92),.14,.1),((0,0,1.04),.142,.1)], "BS_ZPants", sides=10)
    a.bone("Spine")
    for sgn in (-1, 1):
        for i in range(4): a.box((0.012,0.07,0.012),(0.145*sgn,-0.07,1.2+i*0.05),"BS_Bone",rot=(0,0,8*sgn))
    # pescoco comprido + bolsa de acido na garganta (brilha)
    a.loft([(J["spine_top"],.05,.048,("Neck","Spine",0.35)),(lerp(J["spine_top"],J["head_base"],0.5),.045,.043,("Neck",None,0)),
            (J["head_base"],.046,.044,("Neck","Head",0.25))], "BS_ZSkin3", sides=8)
    a.bone("Neck")
    sac = lerp(J["spine_top"], J["head_base"], 0.55)
    a.ico(0.075, (sac[0], sac[1]-0.06, sac[2]), "BS_Acid", scale=(1,0.9,1.1), subdiv=1, noise=0.12, seed=5)
    a.ico(0.05, (sac[0]+0.04, sac[1]-0.05, sac[2]-0.05), "BS_ZBile", scale=(1,1,1), subdiv=1, noise=0.15, seed=6)
    z_head(a, J, "BS_ZSkin3", r=0.95, hair="BS_ZHair", seed=31)
    a.bone("Head")                                                                                      # baba acida
    hb2, ht2 = J["head_base"], J["head_top"]
    for i, x in enumerate((-0.015, 0.012)):
        top = lerp(hb2, ht2, 0.12)
        a.box((0.012,0.012,0.08 + 0.03*i),(top[0]+x, top[1]-0.09, top[2]-0.05),"BS_Acid",bevel=0.004)
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin3", "BS_ZSkin3", "BS_ZSkin3", r=0.85, claws="BS_Bone")
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

# =====================================================================================================
# ANIMACOES
# =====================================================================================================
# absorb = flexao extra do joelho logo apos o contato (carga do peso) · sway = deslocamento lateral do quadril
# sobre a perna de apoio (m) · roll = queda do quadril do lado em balanco · lag = atraso (fase) do tronco/cabeca
GAITS = {
    "walk":   dict(amp=21, knee=34, kb=5,  bob=0.022, lean=5,  foot=12, length=32, absorb=9,  sway=0.022, roll=3.0, lag=0.45),
    "run":    dict(amp=34, knee=56, kb=12, bob=0.036, lean=9,  foot=15, length=20, absorb=14, sway=0.016, roll=3.5, lag=0.55),
    "sprint": dict(amp=46, knee=82, kb=18, bob=0.05,  lean=15, foot=18, length=16, absorb=16, sway=0.012, roll=3.0, lag=0.6),
    "crouch": dict(amp=16, knee=20, kb=0,  bob=0.012, lean=16, foot=6,  length=34, absorb=6,  sway=0.02,  roll=2.0, lag=0.4,
                   down=-0.27, thigh=55, shin=-95, footbase=40),
}

def stride(x):
    """Ciclo da coxa com assimetria: o balanco (perna indo a frente) e mais rapido que o apoio, como no andar real."""
    return S(x + 0.28*S(x))

def bump(t, center, width):
    """Pulso suave periodico (0..1) centrado em 'center' (fracao do ciclo)."""
    d = abs(((t - center + 0.5) % 1.0) - 0.5)
    return ss(1.0 - d/width) if d < width else 0.0

def breath(t, cycles=1):
    """0..1 respiracao (inspira mais rapido que expira)."""
    x = (t*cycles) % 1.0
    return ss(x/0.42) if x < 0.42 else 1.0 - ss((x-0.42)/0.58)

def locomotion(rig, name, gait, yaw=0, back=False):
    g = GAITS[gait]
    sgn = -1 if back else 1
    th, sh, fb, down = g.get("thigh",0), g.get("shin",0), g.get("footbase",0), g.get("down",0.0)
    amp, knee, kb, bob, lean, foot = g["amp"], g["knee"], g["kb"], g["bob"], g["lean"], g["foot"]
    if back: lean = min(lean, 6) - 6
    br = 0.6 if gait in ("run", "sprint") else 0.35
    absorb, sway, roll, lag = g["absorb"], g["sway"], g["roll"], g["lag"]
    # Contatos: perna L toca o chao em t=0.25 (coxa a frente), R em t=0.75 (para tras: invertido).
    cL, cR = (0.25, 0.75) if not back else (0.75, 0.25)

    def knee_rot(t, ph, c):
        swing = max(0.0, C(TAU*t + ph)) ** 1.3                        # dobra no balanco (pico no meio)
        return sh - (kb + knee*swing + absorb*bump(t, c + 0.06, 0.16))   # + carga do peso apos o contato

    def foot_roll(t, ph, c):
        # calcanhar no contato -> pe chapado -> impulso na ponta antes de sair do chao
        return fb + foot*S(TAU*t + ph + 1.2) - foot*0.6*bump(t, c, 0.07) + foot*0.8*bump(t, c + 0.42, 0.1)

    def dip(t):
        # sobe/desce 2x por ciclo com o ponto mais baixo logo apos cada contato (peso caindo na perna)
        return bob*C(2*TAU*t) - bob*0.4 - bob*0.7*(bump(t, cL + 0.05, 0.12) + bump(t, cR + 0.05, 0.12))

    return action(rig, name, g["length"], {
        "UpperLeg_L": lambda t: ((th + sgn*amp*stride(TAU*t),0,0), None),
        "UpperLeg_R": lambda t: ((th + sgn*amp*stride(TAU*t+PI),0,0), None),
        "LowerLeg_L": lambda t: ((knee_rot(t, 0.0, cL),0,0), None),
        "LowerLeg_R": lambda t: ((knee_rot(t, PI, cR),0,0), None),
        "Foot_L": lambda t: ((foot_roll(t, 0.0, cL),0,0), None),
        "Foot_R": lambda t: ((foot_roll(t, PI, cR),0,0), None),
        # quadril: gira com a passada, desloca sobre a perna de apoio e cai do lado em balanco
        "Hips":  lambda t: ((0, yaw + 6*S(TAU*t), -roll*C(TAU*t)), (-sway*C(TAU*t), down + dip(t), 0)),
        # tronco contra-rotaciona o quadril e chega atrasado (inercia); compensa a inclinacao lateral
        "Spine": lambda t: ((lean*0.55 + 1.6*S(2*TAU*t - lag), -yaw*0.6 - 4.0*S(TAU*t - lag*0.5), roll*0.6*C(TAU*t - lag)), None),
        "Chest": lambda t: ((lean*0.45 + 1.3*S(2*TAU*t - lag*1.6), -yaw*0.4 - 3.0*S(TAU*t - lag), roll*0.4*C(TAU*t - lag*1.5)), None),
        "Clavicle_L": lambda t: ((2.5*br*S(2*TAU*t - lag*2.0), 0, 0), None),
        "Clavicle_R": lambda t: ((2.5*br*S(2*TAU*t - lag*2.0), 0, 0), None),
        # pescoco/cabeca estabilizam o olhar: compensam o balanco do corpo
        "Neck":  lambda t: ((-lean*0.25 - 0.8*S(2*TAU*t - lag), 0, 0), None),
        "Head":  lambda t: ((-lean*0.15 - 1.2*S(2*TAU*t - lag*2.2), 2.5*S(TAU*t - lag*2.0), roll*0.3*C(TAU*t - lag*2.0)), None)}, step=1)

def player_actions(rig):
    acts = []
    # Idle vivo: peito expande, ombros sobem/descem, peso troca de perna, cabeca atenta
    acts.append(action(rig, "Idle", 96, {
        "Hips":  lambda t: ((0, 0, 1.4*S(TAU*t)), (0.006*S(TAU*t), 0.005*breath(t,2) - 0.004, 0)),
        "Spine": lambda t: ((1.0 + 1.2*breath(t,2), 0, -1.2*S(TAU*t)), None),
        "Chest": lambda t: ((1.0 - 2.6*breath(t,2), 0, -0.6*S(TAU*t)), None),
        "Clavicle_L": lambda t: ((4.5*breath(t,2), 0, 0), None),
        "Clavicle_R": lambda t: ((4.5*breath(t,2), 0, 0), None),
        "Neck":  lambda t: ((1.4*breath(t,2), 0, 0), None),
        "Head":  lambda t: ((-1.0, 6*S(TAU*t+0.6), 1.2*S(TAU*t)), None),
        "UpperLeg_L": lambda t: ((2, 0, 1.4*S(TAU*t)), None), "UpperLeg_R": lambda t: ((2, 0, 1.4*S(TAU*t)), None),
        "LowerLeg_L": lambda t: ((-5-3*max(0,S(TAU*t)),0,0), None), "LowerLeg_R": lambda t: ((-5-3*max(0,-S(TAU*t)),0,0), None),
        "Foot_L": lambda t: ((3,0,0), None), "Foot_R": lambda t: ((3,0,0), None)}, step=3))
    # Respiracao isolada para a camada aditiva (frame 0 = pose neutra -> referencia do aditivo)
    acts.append(action(rig, "Breath", 72, {
        "Chest": lambda t: ((-2.2*breath(t), 0, 0), None),
        "Clavicle_L": lambda t: ((3.5*breath(t), 0, 0), None),
        "Clavicle_R": lambda t: ((3.5*breath(t), 0, 0), None),
        "Neck":  lambda t: ((1.2*breath(t), 0, 0), None)}, step=3))
    dirs = (("Fwd",0,False),("FwdL",35,False),("FwdR",-35,False),("L",62,False),("R",-62,False),("Back",0,True),("BackL",-35,True),("BackR",35,True))
    for d, yaw, back in dirs:
        acts.append(locomotion(rig, "Walk"+d, "walk", yaw, back))
        acts.append(locomotion(rig, "Run"+d, "run", yaw, back))
    acts.append(locomotion(rig, "Sprint", "sprint"))
    g = GAITS["crouch"]
    acts.append(action(rig, "CrouchIdle", 80, {
        "UpperLeg_L": lambda t: ((g["thigh"],0,4), None), "UpperLeg_R": lambda t: ((g["thigh"]-8,0,-4), None),
        "LowerLeg_L": lambda t: ((g["shin"],0,0), None), "LowerLeg_R": lambda t: ((g["shin"]+10,0,0), None),
        "Foot_L": lambda t: ((g["footbase"],0,0), None), "Foot_R": lambda t: ((g["footbase"]-2,0,0), None),
        "Hips":  lambda t: ((0,0,0), (0, g["down"] + 0.004*breath(t,2), 0)),
        "Spine": lambda t: ((g["lean"]*0.55 + 0.8*breath(t,2), 0, 0), None),
        "Chest": lambda t: ((g["lean"]*0.45 - 2.0*breath(t,2), 0, 0), None),
        "Clavicle_L": lambda t: ((3.5*breath(t,2), 0, 0), None), "Clavicle_R": lambda t: ((3.5*breath(t,2), 0, 0), None),
        "Head":  lambda t: ((-4, 5*S(TAU*t), 0), None)}, step=4))
    for d, yaw, back in (("Fwd",0,False),("L",62,False),("R",-62,False),("Back",0,True)):
        acts.append(locomotion(rig, "Crouch"+d, "crouch", yaw, back))
    acts.append(action(rig, "JumpAir", 24, {
        "UpperLeg_L": lambda t: ((48 + 4*S(TAU*t),0,3), None), "UpperLeg_R": lambda t: ((22 + 4*S(TAU*t),0,-3), None),
        "LowerLeg_L": lambda t: ((-80,0,0), None), "LowerLeg_R": lambda t: ((-45,0,0), None),
        "Foot_L": lambda t: ((20,0,0), None), "Foot_R": lambda t: ((10,0,0), None),
        "Hips":  lambda t: ((0,0,0), (0, 0.03, 0)),
        "Spine": lambda t: ((3 + 1.0*S(TAU*t),0,0), None), "Chest": lambda t: ((3,0,0), None),
        "Clavicle_L": lambda t: ((5,0,0), None), "Clavicle_R": lambda t: ((5,0,0), None),
        "Head":  lambda t: ((-3,0,0), None)}, step=2))
    def land(t): return S(PI*min(1.0, t*1.6)) * (1.0 - t*0.6) if t < 1 else 0.0
    acts.append(action(rig, "Land", 14, {
        "UpperLeg_L": lambda t: ((40*land(t),0,0), None), "UpperLeg_R": lambda t: ((40*land(t),0,0), None),
        "LowerLeg_L": lambda t: ((-75*land(t),0,0), None), "LowerLeg_R": lambda t: ((-75*land(t),0,0), None),
        "Foot_L": lambda t: ((35*land(t),0,0), None), "Foot_R": lambda t: ((35*land(t),0,0), None),
        "Hips":  lambda t: ((0,0,0), (0, -0.2*land(t), 0)),
        "Spine": lambda t: ((8*land(t),0,0), None), "Chest": lambda t: ((6*land(t),0,0), None),
        "Clavicle_L": lambda t: ((-4*land(t),0,0), None), "Clavicle_R": lambda t: ((-4*land(t),0,0), None)}, step=1))
    return acts

def zombie_actions(rig, kind):
    # reach = bracos estendidos para a presa (L, R) · lean = corcunda agressiva
    k = {"std": dict(walk=36, amp=24, limp=0.65, sway=7, lean=15, atk=60, slam=-40, reach=(10, -6)),
         "runner": dict(walk=30, amp=26, limp=0.9, sway=5, lean=22, atk=55, slam=-45, reach=(55, 50)),
         "tank": dict(walk=48, amp=18, limp=0.85, sway=9, lean=11, atk=115, slam=-25, reach=(16, 16)),
         "bloater": dict(walk=46, amp=15, limp=0.9, sway=13, lean=6, atk=40, slam=-10, reach=(22, 18)),     # gingado pesado
         "spitter": dict(walk=32, amp=24, limp=0.8, sway=6, lean=12, atk=-35, slam=55, reach=(12, 8))}[kind]   # ataque = jogar a cabeca
    rL, rR = k["reach"]
    def twitch(t, c, w=0.05): return bump(t, c, w)                     # espasmo brusco (cabeca/garras)
    def atk_arm(t):
        if t < 0.3: return k["atk"]*ss(t/0.3)
        if t < 0.55: return k["atk"] + (k["slam"]-k["atk"])*ss((t-0.3)/0.25)
        return k["slam"]*(1-ss((t-0.55)/0.45))
    def atk_spine(t):
        if t < 0.3: return -10*ss(t/0.3)
        if t < 0.55: return -10 + 38*ss((t-0.3)/0.25)
        return 28*(1-ss((t-0.55)/0.45))
    def hitv(t): return S(PI*min(1.0, t*3.0)) * (1.0-t) if t < 1 else 0.0
    A, L = k["amp"], k["limp"]
    acts = []
    # Idle: respiracao pesada (ombros sobem), cabeca farejando com espasmos, garras se contraindo
    acts.append(action(rig, "Idle", 60, {
        "Hips":  lambda t: ((0, 0, 2*S(TAU*t)), (0, -0.02 + 0.008*breath(t, 2), 0)),
        "Spine": lambda t: ((k["lean"]*0.8 + 3*breath(t, 2), 3*S(TAU*t), 4*S(TAU*t)), None),
        "Neck":  lambda t: ((-6 + 3*S(TAU*t+0.4), 0, 0), None),
        "Head":  lambda t: ((-8 + 4*S(2*TAU*t) + 10*twitch(t, 0.3), 12*S(TAU*t+1) - 14*twitch(t, 0.72), 6*S(TAU*t+1)), None),
        "UpperLeg_L": lambda t: ((14,0,4), None), "UpperLeg_R": lambda t: ((6,0,-3), None),
        "LowerLeg_L": lambda t: ((-24,0,0), None), "LowerLeg_R": lambda t: ((-12,0,0), None),
        "UpperArm_L": lambda t: ((rL*0.6 + 5*S(TAU*t), 0, 0), None), "UpperArm_R": lambda t: ((rR*0.6 + 5*S(TAU*t+PI), 0, 0), None),
        "LowerArm_L": lambda t: ((12 + 14*twitch(t, 0.5, 0.04), 0, 0), None), "LowerArm_R": lambda t: ((10 + 12*twitch(t, 0.15, 0.04), 0, 0), None),
        "Hand_L": lambda t: ((20*twitch(t, 0.52, 0.04), 0, 0), None), "Hand_R": lambda t: ((18*twitch(t, 0.17, 0.04), 0, 0), None)}, step=2))
    # Walk: arrastado e mancando, quadril cai do lado ruim, bracos estendidos para a presa
    acts.append(action(rig, "Walk", k["walk"], {
        "UpperLeg_L": lambda t: ((A*stride(TAU*t),0,0), None), "UpperLeg_R": lambda t: ((A*L*stride(TAU*t+PI),0,0), None),
        "LowerLeg_L": lambda t: ((-(8+38*max(0,C(TAU*t))**1.3 + 8*bump(t, 0.31, 0.15)),0,0), None),
        "LowerLeg_R": lambda t: ((-(5+35*L*L*max(0,C(TAU*t+PI))),0,0), None),
        "Foot_R": lambda t: ((-10*max(0,C(TAU*t+PI)),0,0), None),                                     # pe arrastando
        "Hips":  lambda t: ((0, 5*S(TAU*t), k["sway"]*0.8*S(TAU*t)), (0.02*S(TAU*t), 0.025*C(2*TAU*t) - 0.03*bump(t, 0.8, 0.14) - 0.012, 0)),
        "Spine": lambda t: ((k["lean"] + 4*S(2*TAU*t - 0.5), 5*S(TAU*t - 0.4), k["sway"]*S(TAU*t+0.5)), None),
        "Neck":  lambda t: ((-5 + 2*S(2*TAU*t+1), 0, 0), None),
        "Head":  lambda t: ((-6 + 5*S(2*TAU*t - 1.0), 6*S(TAU*t), 8*S(TAU*t+1)), None),
        "UpperArm_L": lambda t: ((rL + 8*S(TAU*t), 0, 0), None), "UpperArm_R": lambda t: ((rR + 8*S(TAU*t+PI), 0, 0), None),
        "LowerArm_L": lambda t: ((10 + 6*S(TAU*t+1), 0, 0), None), "LowerArm_R": lambda t: ((8 + 6*S(TAU*t+PI+1), 0, 0), None)}, step=2))
    # Run: investida — tronco quase horizontal, cabeca a frente, bracos esticados
    acts.append(action(rig, "Run", 18, {
        "UpperLeg_L": lambda t: ((44*stride(TAU*t),0,0), None), "UpperLeg_R": lambda t: ((42*stride(TAU*t+PI),0,0), None),
        "LowerLeg_L": lambda t: ((-(20+64*max(0,C(TAU*t))**1.2),0,0), None), "LowerLeg_R": lambda t: ((-(20+64*max(0,C(TAU*t+PI))**1.2),0,0), None),
        "Hips":  lambda t: ((0, 8*S(TAU*t), 0), (0, 0.045*C(2*TAU*t)-0.02, 0)),
        "Spine": lambda t: ((k["lean"]+10+5*S(2*TAU*t - 0.6), -8*S(TAU*t), 3*S(TAU*t)), None),
        "Neck":  lambda t: ((-10, 0, 0), None),
        "Head":  lambda t: ((-12+4*S(2*TAU*t - 1.2), 6*S(TAU*t), 0), None),
        "UpperArm_L": lambda t: ((rL + 22 + 22*S(TAU*t+PI),0,0), None), "UpperArm_R": lambda t: ((rR + 22 + 22*S(TAU*t),0,0), None),
        "LowerArm_L": lambda t: ((5+12*S(TAU*t),0,0), None), "LowerArm_R": lambda t: ((5+12*S(TAU*t+PI),0,0), None)}, step=1))
    acts.append(action(rig, "Attack", 21, {
        "UpperArm_L": lambda t: ((atk_arm(t),0,0), None), "UpperArm_R": lambda t: ((atk_arm(max(0,t-0.06)),0,0), None),
        "LowerArm_L": lambda t: ((25*S(PI*t),0,0), None), "LowerArm_R": lambda t: ((25*S(PI*t),0,0), None),
        "Spine": lambda t: ((atk_spine(t),0,0), None), "Head": lambda t: ((0.4*atk_spine(t),0,0), None)}, step=1))
    acts.append(action(rig, "Hit", 12, {
        "Spine": lambda t: ((-28*hitv(t), 0, 6*hitv(t)), None), "Head": lambda t: ((-22*hitv(t),0,0), None),
        "UpperArm_L": lambda t: ((25*hitv(t),0,0), None), "UpperArm_R": lambda t: ((20*hitv(t),0,0), None)}, step=1))
    return acts

def finish_character(sc, a, rig, file, acts_fn):
    a.build(sc, rigged=True)
    bind(a.obj, rig)
    for act in list(bpy.data.actions):
        if act.use_fake_user and act.name[:1].isupper(): bpy.data.actions.remove(act)
    acts = acts_fn(rig)
    rig.animation_data.action = None
    export([rig, a.obj], file, sc, animated=True)
    return {"tris": a.tris, "bones": len(rig.data.bones), "clips": len(acts)}

def generate_characters(only=None):
    sc = export_scene(); out = {}
    jobs = (("player", build_player, "BS_Player.fbx", player_actions),
            ("zombie", build_zombie, "BS_Zombie.fbx", lambda r: zombie_actions(r, "std")),
            ("runner", build_runner, "BS_ZombieRunner.fbx", lambda r: zombie_actions(r, "runner")),
            ("tank", build_tank, "BS_ZombieTank.fbx", lambda r: zombie_actions(r, "tank")),
            ("bloater", build_bloater, "BS_ZombieBloater.fbx", lambda r: zombie_actions(r, "bloater")),
            ("spitter", build_spitter, "BS_ZombieSpitter.fbx", lambda r: zombie_actions(r, "spitter")))
    for key, fn, file, acts in jobs:
        if only and key not in only: continue
        clear_scene(sc)
        a, rig, J = fn(sc)
        out[a.name] = finish_character(sc, a, rig, file, acts)
    return out
