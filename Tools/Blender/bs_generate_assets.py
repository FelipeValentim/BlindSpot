
"""
Blindspot - Gerador de assets v2 (personagens riggados + animados, armas, estruturas).
Uso no Blender (Scripting):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_generate_assets.py", encoding="utf-8").read())
Exporta para Assets/_Blindspot/Models. Depois rode na Unity: Blindspot > Build MVP Scene.
Clipes: Player = Idle, RunFwd, RunBack, StrafeL, StrafeR | Zumbis = Idle, Walk, Run, Attack, Hit
"""
import os, math
_lib = r"D:\GameDev\BlindSpot\BlindSpot\Tools\Blender\bs_lowpoly.py"
exec(compile(open(_lib, encoding="utf-8").read(), _lib, "exec"))
from mathutils import Vector

TAU = 2*math.pi; PI = math.pi
S, C = math.sin, math.cos
def ss(x): x = max(0.0, min(1.0, x)); return x*x*(3-2*x)
def add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def mirror(p): return (-p[0], p[1], p[2])
def tip(a, b, l): d = (Vector(b)-Vector(a)).normalized(); return tuple(Vector(b)+d*l)

def joints(base):
    J = dict(base)
    for k, v in list(base.items()):
        if isinstance(v, tuple) and k.endswith("_L") and (k[:-2]+"_R") not in J: J[k[:-2]+"_R"] = mirror(v)
    for s in ("L", "R"): J["hd_"+s] = tip(J["el_"+s], J["wr_"+s], J.get("hand_len", 0.09))
    return J

def _up(h, t):
    d = (Vector(t)-Vector(h)).normalized()
    return (0,-1,0) if abs(d.z) > 0.7 else (0,0,1)

def skeleton(J):
    B = [("Hips", None, J["hip_c"], add(J["hip_c"], (0,0,0.12))),
         ("Spine", "Hips", add(J["hip_c"], (0,0,0.08)), J["spine_top"]),
         ("Neck", "Spine", J["spine_top"], J["head_base"]),
         ("Head", "Neck", J["head_base"], J["head_top"])]
    for s in ("L", "R"):
        B += [("UpperArm_"+s, "Spine", J["sh_"+s], J["el_"+s]), ("LowerArm_"+s, "UpperArm_"+s, J["el_"+s], J["wr_"+s]),
              ("Hand_"+s, "LowerArm_"+s, J["wr_"+s], J["hd_"+s]),
              ("UpperLeg_"+s, "Hips", J["hip_"+s], J["kn_"+s]), ("LowerLeg_"+s, "UpperLeg_"+s, J["kn_"+s], J["an_"+s]),
              ("Foot_"+s, "LowerLeg_"+s, J["an_"+s], J["to_"+s])]
    return [(n, p, h, t, _up(h, t)) for (n, p, h, t) in B]

# ---------------- pecas do corpo ----------------
def leg(a, s, J, pants, boot, r=1.0, torn=False, skin=None, barefoot=False, kneepad=None):
    hip, kn, an, to = J["hip_"+s], J["kn_"+s], J["an_"+s], J["to_"+s]
    a.bone("UpperLeg_"+s)
    a.loft([(hip,.09*r,.092*r),(lerp(hip,kn,.55),.076*r,.079*r),(kn,.062*r,.066*r)], pants, sides=7)
    a.bone("LowerLeg_"+s)
    mid = lerp(kn, an, .45)
    if torn:
        a.loft([(kn,.062*r,.066*r),(mid,.058*r,.061*r)], pants, sides=7)
        a.loft([(mid,.046*r,.049*r),(an,.04*r,.042*r)], skin, sides=6)
    else:
        a.loft([(kn,.062*r,.066*r),(mid,.058*r,.062*r),(lerp(kn,an,.75),.052*r,.056*r)], pants, sides=7)
    if kneepad: a.box((.1*r,.05,.11),(kn[0],kn[1]-.066*r,kn[2]+.01),kneepad,bevel=.012)
    if not barefoot:
        a.loft([((an[0],an[1],an[2]+0.12),.056*r,.061*r),((an[0],an[1],0.035),.061*r,.073*r)], boot, sides=7)
    a.bone("Foot_"+s)
    fm = skin if barefoot else boot
    a.loft([((an[0],an[1]+0.05,0.05),.055*r,.045),((to[0],an[1]-0.09,0.05),.056*r,.045),((to[0],to[1],0.04),.045*r,.032)], fm, sides=6)

def arm(a, s, J, sleeve, lower, hand, r=1.0, cuff=None, fist=1.0):
    sh, el, wr, hd = J["sh_"+s], J["el_"+s], J["wr_"+s], J["hd_"+s]
    a.bone("UpperArm_"+s)
    a.loft([(sh,.064*r,.062*r),(lerp(sh,el,.5),.057*r,.054*r),(el,.05*r,.048*r)], sleeve, sides=6)
    a.bone("LowerArm_"+s)
    a.loft([(el,.047*r,.045*r),(lerp(el,wr,.5),.044*r,.04*r),(wr,.036*r,.033*r)], lower, sides=6)
    if cuff: a.loft([(lerp(el,wr,.8),.043*r,.04*r),(lerp(el,wr,.97),.043*r,.04*r)], cuff, sides=6)
    a.bone("Hand_"+s)
    f = fist
    a.loft([(wr,.037*r*f,.027*r*f),(lerp(wr,hd,.6),.042*r*f,.026*r*f),(hd,.031*r*f,.019*r*f)], hand, sides=6)

def torso(a, bottom, top, specs, m, sides=8):
    a.loft([(add(lerp(bottom, top, t), (0, dy, 0)), rx, ry) for (t, dy, rx, ry) in specs], m, sides=sides)

def head(a, base, top, m, r=1.0):
    prof = [(0,.06,.065),(.15,.088,.098),(.37,.1,.11),(.62,.102,.112),(.83,.09,.1),(1.0,.05,.058)]
    a.loft([(lerp(base, top, t), rx*r, ry*r) for (t, rx, ry) in prof], m, sides=8)

def face(a, base, top, eye_m, r=1.0, nose_m=None, ears_m=None, eye_t=0.42, mouth_m=None):
    c = lerp(base, top, eye_t); fy = 0.112*r
    for x in (-0.042*r, 0.042*r): a.box((0.026*r,0.012,0.017*r),(c[0]+x, c[1]-fy, c[2]), eye_m)
    if nose_m: a.box((0.028*r,0.035,0.045*r),(c[0], c[1]-fy-0.006, c[2]-0.035*r), nose_m, rot=(-12,0,0), bevel=0.005)
    if mouth_m:
        m = lerp(base, top, 0.18); a.box((0.07*r,0.03,0.035*r),(m[0], m[1]-0.092*r, m[2]), mouth_m, bevel=0.006)
    if ears_m:
        for x in (-0.103*r, 0.103*r): a.box((0.022,0.035*r,0.05*r),(c[0]+x, c[1], c[2]-0.015), ears_m, bevel=0.004)

# ---------------- PLAYER ----------------
def build_player():
    J = joints({"hip_c":(0,0,0.95), "spine_top":(0,0.01,1.43), "head_base":(0,-0.005,1.5), "head_top":(0,0.01,1.84),
                "sh_L":(0.205,0.0,1.38), "el_L":(0.22,-0.19,1.23), "wr_L":(0.02,-0.42,1.21),
                "sh_R":(-0.205,0,1.38), "el_R":(-0.25,-0.13,1.21), "wr_R":(-0.09,-0.34,1.22),
                "hip_L":(0.1,0,0.93), "kn_L":(0.105,-0.02,0.52), "an_L":(0.11,0.01,0.1), "to_L":(0.11,-0.17,0.04), "hand_len":0.09})
    a = Asset("BS_Player")
    for s in ("L","R"): leg(a, s, J, "BS_Pants", "BS_Boots", kneepad="BS_GunDark")
    a.bone("UpperLeg_R")                                                           # coldre de coxa
    a.loft([((-0.1,0,0.76),.095,.097),((-0.1,0,0.8),.095,.097)], "BS_GunDark", sides=7)
    a.box((0.06,0.1,0.17),(-0.19,-0.01,0.8),"BS_GunDark",bevel=0.012)
    a.box((0.035,0.05,0.07),(-0.19,0.015,0.9),"BS_GunMetal",rot=(-15,0,0),bevel=0.006)
    a.bone("Hips")
    a.loft([((0,0,0.84),.165,.105),((0,0,0.98),.172,.11)], "BS_Pants", sides=8)
    a.loft([((0,0,0.95),.176,.114),((0,0,1.01),.176,.114)], "BS_Boots", sides=8)
    a.box((0.05,0.012,0.04),(0,-0.118,0.98),"BS_Brass",bevel=0.004)
    a.bone("Spine")
    bot, top = (0,0,1.0), J["spine_top"]
    torso(a, bot, top, [(0,0,.175,.115),(0.35,0,.19,.122),(0.75,.01,.214,.12),(1.0,.01,.13,.085)], "BS_Jacket")
    torso(a, bot, top, [(0.08,0,.185,.127),(0.4,0,.2,.136),(0.72,.005,.209,.13)], "BS_Vest")
    a.box((0.2,0.03,0.17),(0,-0.142,1.2),"BS_Vest",bevel=0.015)                                 # placa
    for x in (-0.095, 0, 0.095): a.box((0.075,0.04,0.075),(x,-0.14,1.07),"BS_Vest",bevel=0.01)   # bolsos
    a.box((0.045,0.035,0.085),(0.13,-0.14,1.29),"BS_GunDark",bevel=0.006)                       # radio
    a.box((0.008,0.008,0.12),(0.145,-0.13,1.38),"BS_GunDark")
    a.box((0.08,0.02,0.035),(-0.12,-0.142,1.3),"BS_Hazard",bevel=0.004)
    for x in (-0.1, 0.1): a.box((0.04,0.02,0.24),(x,-0.125,1.32),"BS_GunDark",rot=(8,0,0))       # alcas
    a.box((0.27,0.15,0.33),(0,0.18,1.2),"BS_Vest",bevel=0.03)                                   # mochila
    a.box((0.2,0.04,0.15),(0,0.27,1.15),"BS_GunDark",bevel=0.01)
    a.loft([((-0.15,0.18,1.41),.06,.06),((0.15,0.18,1.41),.06,.06)], "BS_Bandana", sides=8)      # saco de dormir
    a.bone("Neck")
    a.loft([((0,0.01,1.41),.052,.05),((0,0,1.52),.048,.047)], "BS_Skin", sides=6)
    a.loft([((0,0.012,1.41),.08,.075),((0,0.008,1.49),.07,.066)], "BS_Bandana", sides=8)         # cachecol
    a.bone("Head")
    head(a, J["head_base"], J["head_top"], "BS_Skin")
    face(a, J["head_base"], J["head_top"], "BS_Eye", nose_m="BS_Skin")
    a.box((0.13,0.03,0.035),(0,-0.098,1.73),"BS_Hair",bevel=0.005)
    a.box((0.11,0.02,0.04),(0,-0.104,1.555),"BS_Hair",bevel=0.005)                               # barba curta
    hood = [((0,0.02,1.46),.11,.12),((0,0.02,1.56),.124,.134),((0,0.02,1.66),.128,.138),((0,0.022,1.76),.12,.13),((0,0.025,1.84),.09,.1),((0,0.03,1.9),.04,.045)]
    a.loft(hood, "BS_Jacket", sides=8, cap=False, skip={(0,5),(1,5),(2,5)})
    a.loft([((0,0.12,1.52),.05,.05),((0,0.15,1.62),.06,.06)], "BS_Jacket", sides=6)            # ponta do capuz
    for s in ("L","R"): arm(a, s, J, "BS_Jacket", "BS_Jacket", "BS_Glove", cuff="BS_GunDark")
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

# ---------------- ZUMBIS ----------------
def build_zombie():
    J = joints({"hip_c":(0,0,0.93), "spine_top":(0.005,-0.115,1.37), "head_base":(0.01,-0.165,1.43), "head_top":(0.042,-0.215,1.72),
                "sh_L":(0.19,-0.1,1.32), "el_L":(0.22,-0.33,1.21), "wr_L":(0.22,-0.55,1.13),
                "sh_R":(-0.19,-0.1,1.32), "el_R":(-0.21,-0.36,1.3), "wr_R":(-0.2,-0.6,1.27),
                "hip_L":(0.1,0.02,0.92), "kn_L":(0.11,-0.04,0.5), "an_L":(0.12,0.03,0.1), "to_L":(0.15,-0.14,0.04),
                "hip_R":(-0.1,-0.02,0.92), "kn_R":(-0.1,-0.08,0.52), "an_R":(-0.1,-0.04,0.1), "to_R":(-0.12,-0.21,0.04), "hand_len":0.1})
    a = Asset("BS_Zombie")
    leg(a, "L", J, "BS_ZPants", "BS_Boots")
    leg(a, "R", J, "BS_ZPants", "BS_Boots", torn=True, skin="BS_ZSkin", barefoot=True)
    a.bone("Hips")
    a.loft([((0,0,0.82),.16,.1),((0,0,0.96),.165,.105)], "BS_ZPants", sides=8)
    a.loft([((0,0,0.93),.168,.108),((0,0,0.97),.168,.108)], "BS_GunDark", sides=8)
    a.bone("Spine")
    bot, top = (0,0,0.98), J["spine_top"]
    torso(a, bot, top, [(0,0,.155,.1),(0.45,-0.04,.17,.11),(0.82,-0.09,.188,.105),(1.0,0,.12,.075)], "BS_ZShirt")
    torso(a, bot, top, [(0,0.004,.15,.097),(0.18,0,.158,.1)], "BS_ZSkin")
    a.box((0.1,0.025,0.1),(0.06,-0.15,1.16),"BS_Flesh",rot=(-15,0,10),bevel=0.008)
    for i in range(3): a.box((0.07,0.015,0.012),(0.07,-0.163,1.13+i*0.03),"BS_Bone",rot=(-15,0,10))
    a.box((0.07,0.02,0.08),(-0.09,-0.13,1.05),"BS_Blood",rot=(-8,0,-20),bevel=0.006)
    a.box((0.12,0.02,0.09),(-0.05,0.08,1.25),"BS_Blood",rot=(15,0,0),bevel=0.006)
    a.bone("Neck")
    a.loft([(J["spine_top"],.05,.049),(J["head_base"],.047,.046)], "BS_ZSkin", sides=6)
    a.bone("Head")
    head(a, J["head_base"], J["head_top"], "BS_ZSkin")
    face(a, J["head_base"], J["head_top"], "BS_ZEye", nose_m="BS_ZSkin", mouth_m="BS_Blood", ears_m="BS_ZSkin")
    a.box((0.07,0.06,0.04),(-0.04,-0.18,1.69),"BS_Flesh",rot=(10,0,0),bevel=0.006)
    for x, y in ((0.05,-0.15),(-0.02,-0.12),(0.08,-0.2)): a.box((0.05,0.05,0.02),(x,y,1.735),"BS_Hair",bevel=0.006)
    arm(a, "R", J, "BS_ZShirt", "BS_ZSkin", "BS_ZSkin")
    arm(a, "L", J, "BS_ZSkin", "BS_ZSkin", "BS_ZSkin")
    a.bone("LowerArm_L"); a.box((0.03,0.06,0.03),(0.245,-0.44,1.18),"BS_Bone",rot=(15,0,0))
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_runner():
    J = joints({"hip_c":(0,0,0.98), "spine_top":(0,-0.2,1.4), "head_base":(0,-0.27,1.45), "head_top":(0,-0.39,1.7),
                "sh_L":(0.165,-0.17,1.37), "el_L":(0.2,-0.07,1.12), "wr_L":(0.21,-0.16,0.9),
                "sh_R":(-0.165,-0.17,1.37), "el_R":(-0.2,-0.1,1.11), "wr_R":(-0.22,-0.2,0.9),
                "hip_L":(0.09,0,0.96), "kn_L":(0.1,-0.1,0.53), "an_L":(0.1,0.0,0.1), "to_L":(0.1,-0.16,0.03), "hand_len":0.11})
    a = Asset("BS_ZombieRunner")
    for s in ("L","R"): leg(a, s, J, "BS_ZPants", "BS_Boots", r=0.8, torn=True, skin="BS_ZSkin2", barefoot=True)
    a.bone("Hips")
    a.loft([((0,0,0.86),.135,.088),((0,0,1.0),.14,.09)], "BS_ZPants", sides=8)
    a.bone("Spine")
    bot, top = (0,0,1.02), J["spine_top"]
    torso(a, bot, top, [(0,0,.13,.085),(0.5,-0.02,.145,.09),(0.85,-0.02,.16,.088),(1.0,0,.1,.065)], "BS_ZSkin2")
    torso(a, bot, top, [(0.05,0,.136,.09),(0.5,-0.02,.15,.095),(0.72,-0.015,.158,.094)], "BS_ZTop")
    for s in (-1, 1):
        for i in range(4): a.box((0.012,0.06,0.012),(0.142*s,-0.05+0.0,1.1+i*0.04),"BS_Bone",rot=(0,0,8*s))
    for i in range(4): a.box((0.03,0.02,0.025),(0,0.02-i*0.035,1.12+i*0.07),"BS_Bone")             # vertebras
    a.box((0.06,0.02,0.07),(0.05,-0.115,1.2),"BS_Blood",rot=(-20,0,0),bevel=0.005)
    a.bone("Neck")
    a.loft([(J["spine_top"],.042,.041),(J["head_base"],.04,.039)], "BS_ZSkin2", sides=6)
    a.bone("Head")
    head(a, J["head_base"], J["head_top"], "BS_ZSkin2", r=0.92)
    face(a, J["head_base"], J["head_top"], "BS_ZEye", r=0.92, mouth_m="BS_Blood")
    for x in (-0.06, -0.02, 0.03, 0.07):
        a.box((0.025,0.02,0.2),(x,-0.24+0.0,1.55),"BS_Hair",rot=(35,0,x*80),bevel=0.004)          # cabelo longo
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin2", "BS_ZSkin2", "BS_ZSkin2", r=0.8)
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

def build_tank():
    J = joints({"hip_c":(0,0,1.02), "spine_top":(0,-0.1,1.66), "head_base":(0,-0.2,1.7), "head_top":(0,-0.25,1.96),
                "sh_L":(0.36,-0.06,1.58), "el_L":(0.45,-0.22,1.24), "wr_L":(0.43,-0.36,0.96),
                "hip_L":(0.17,0,1.0), "kn_L":(0.19,-0.05,0.55), "an_L":(0.2,0.02,0.1), "to_L":(0.21,-0.2,0.04), "hand_len":0.14})
    a = Asset("BS_ZombieTank")
    for s in ("L","R"): leg(a, s, J, "BS_ZTankSuit", "BS_Boots", r=1.65)
    a.bone("Hips")
    a.loft([((0,0,0.86),.26,.17),((0,0,1.06),.28,.19)], "BS_ZTankSuit", sides=8)
    a.bone("Spine")
    bot, top = (0,0,1.08), J["spine_top"]
    torso(a, bot, top, [(0,0,.27,.18),(0.3,-0.04,.32,.25),(0.62,-0.05,.35,.23),(0.88,-0.03,.31,.2),(1.0,0,.17,.12)], "BS_ZSkin3")
    torso(a, bot, top, [(0,0,.282,.192),(0.3,-0.04,.332,.262),(0.42,-0.045,.335,.255)], "BS_ZTankSuit")      # macacao
    a.box((0.3,0.05,0.24),(0,-0.26,1.36),"BS_ZTankSuit",bevel=0.02)                                       # peitilho
    for z in (1.3, 1.4): a.box((0.31,0.055,0.035),(0,-0.262,z),"BS_Hazard",bevel=0.004)
    for x in (-0.12, 0.12): a.box((0.06,0.03,0.4),(x,-0.22,1.55),"BS_ZTankSuit",rot=(-20,0,0))        # alcas
    a.box((0.45,0.25,0.18),(0,0.02,1.62),"BS_ZSkin3",bevel=0.05)                                        # trapezio
    a.box((0.14,0.03,0.12),(-0.14,-0.255,1.55),"BS_Flesh",rot=(-15,0,0),bevel=0.01)
    a.box((0.18,0.03,0.14),(0.1,0.22,1.45),"BS_Blood",rot=(20,0,0),bevel=0.01)
    a.bone("Neck")
    a.loft([(J["spine_top"],.1,.09),(J["head_base"],.085,.08)], "BS_ZSkin3", sides=6)
    a.bone("Head")
    head(a, J["head_base"], J["head_top"], "BS_ZSkin3", r=0.95)
    face(a, J["head_base"], J["head_top"], "BS_ZEye", r=0.95, nose_m="BS_ZSkin3", mouth_m="BS_Blood")
    hb, ht = J["head_base"], J["head_top"]
    a.loft([(lerp(hb,ht,.62),.118,.128),(lerp(hb,ht,.85),.105,.115),(lerp(hb,ht,1.08),.05,.055)], "BS_Hazard", sides=8)  # capacete
    a.loft([(lerp(hb,ht,.6),.15,.16),(lerp(hb,ht,.64),.15,.16)], "BS_Hazard", sides=8)
    for s in ("L","R"): arm(a, s, J, "BS_ZSkin3", "BS_ZSkin3", "BS_ZSkin3", r=1.75, fist=1.5)
    a.bone("LowerArm_L"); a.box((0.06,0.12,0.06),(0.47,-0.3,1.1),"BS_Flesh",rot=(30,0,0),bevel=0.01)
    a.box((0.025,0.14,0.025),(0.49,-0.3,1.1),"BS_Bone",rot=(30,0,0))
    rig = make_rig(sc, skeleton(J))
    return a, rig, J

# ---------------- ANIMACOES ----------------
def player_actions(rig):
    """Locomocao em 8 direcoes. Todas usam a MESMA passada de corrida (frente ou re); a direcao vem do
    giro do quadril (pernas apontam para onde o corpo vai) com o tronco contra-girado para a frente (mira).
    Assim clipes vizinhos na Blend Tree sao parecidos e as diagonais misturam sem 'cancelar' as pernas."""
    acts = []
    acts.append(action(rig, "Idle", 60, {
        "Spine": lambda t: ((1.5*S(TAU*t), 0, 0), None),
        "Head":  lambda t: ((1.5*S(TAU*t+1), 2*S(TAU*t), 0), None),
        "Hips":  lambda t: ((0,0,0), (0, 0.004*S(TAU*t), 0)),
        "LowerLeg_L": lambda t: ((-3-1.5*S(TAU*t),0,0), None), "LowerLeg_R": lambda t: ((-3-1.5*S(TAU*t),0,0), None)}))
    # yaw > 0 gira o quadril para a esquerda do personagem (+X no Blender)
    for name, yaw, back in (("RunFwd", 0, False), ("RunFwdL", 35, False), ("RunFwdR", -35, False),
                            ("StrafeL", 62, False), ("StrafeR", -62, False),
                            ("RunBack", 0, True), ("RunBackL", -35, True), ("RunBackR", 35, True)):
        amp = 26 if back else 34
        sgn = -1 if back else 1
        lean = -2 if back else 8
        acts.append(action(rig, name, 20, {
            "UpperLeg_L": lambda t, a=amp, g=sgn: ((g*a*S(TAU*t),0,0), None),
            "UpperLeg_R": lambda t, a=amp, g=sgn: ((g*a*S(TAU*t+PI),0,0), None),
            "LowerLeg_L": lambda t, b=back: ((-(15+(40 if b else 50)*max(0,C(TAU*t))),0,0), None),
            "LowerLeg_R": lambda t, b=back: ((-(15+(40 if b else 50)*max(0,C(TAU*t+PI))),0,0), None),
            "Foot_L": lambda t: ((10*S(TAU*t+1.2),0,0), None), "Foot_R": lambda t: ((10*S(TAU*t+PI+1.2),0,0), None),
            "Hips":  lambda t, y=yaw: ((0, y + 5*S(TAU*t), 0), (0, 0.028*C(2*TAU*t)-0.012, 0)),
            "Spine": lambda t, y=yaw, l=lean: ((l+2*S(2*TAU*t), -y - 6*S(TAU*t), 0), None),
            "Head":  lambda t: ((-3, 3*S(TAU*t), 0), None)}, step=1))
    return acts

def zombie_actions(rig, kind):
    k = {"std": dict(walk=36, amp=24, limp=0.65, sway=7, lean=8, atk=60, slam=-40),
         "runner": dict(walk=30, amp=26, limp=0.9, sway=5, lean=14, atk=55, slam=-45),
         "tank": dict(walk=48, amp=18, limp=0.85, sway=9, lean=6, atk=115, slam=-25)}[kind]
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
    acts.append(action(rig, "Idle", 48, {
        "Spine": lambda t: ((k["lean"]*0.5+2*S(TAU*t), 0, 4*S(TAU*t)), None),
        "Head":  lambda t: ((5*S(2*TAU*t), 0, 8*S(TAU*t+1)), None),
        "UpperArm_L": lambda t: ((5*S(TAU*t),0,0), None), "UpperArm_R": lambda t: ((5*S(TAU*t+PI),0,0), None)}))
    acts.append(action(rig, "Walk", k["walk"], {
        "UpperLeg_L": lambda t: ((A*S(TAU*t),0,0), None), "UpperLeg_R": lambda t: ((A*L*S(TAU*t+PI),0,0), None),
        "LowerLeg_L": lambda t: ((-(8+35*max(0,C(TAU*t))),0,0), None),
        "LowerLeg_R": lambda t: ((-(5+35*L*L*max(0,C(TAU*t+PI))),0,0), None),
        "Hips":  lambda t: ((0, 0, k["sway"]*0.7*S(TAU*t)), (0, 0.025*C(2*TAU*t)-0.012, 0)),
        "Spine": lambda t: ((k["lean"]+3*S(2*TAU*t), 4*S(TAU*t), k["sway"]*S(TAU*t+0.5)), None),
        "Head":  lambda t: ((5*S(2*TAU*t), 0, 7*S(TAU*t+1)), None),
        "UpperArm_L": lambda t: ((6*S(TAU*t), 0, 0), None), "UpperArm_R": lambda t: ((6*S(TAU*t+PI)+2, 0, 0), None),
        "LowerArm_L": lambda t: ((4*S(TAU*t+1), 0, 0), None), "LowerArm_R": lambda t: ((4*S(TAU*t+PI+1), 0, 0), None)}, step=2))
    acts.append(action(rig, "Run", 18, {
        "UpperLeg_L": lambda t: ((42*S(TAU*t),0,0), None), "UpperLeg_R": lambda t: ((40*S(TAU*t+PI),0,0), None),
        "LowerLeg_L": lambda t: ((-(20+60*max(0,C(TAU*t))),0,0), None), "LowerLeg_R": lambda t: ((-(20+60*max(0,C(TAU*t+PI))),0,0), None),
        "Hips":  lambda t: ((0, 7*S(TAU*t), 0), (0, 0.04*C(2*TAU*t)-0.02, 0)),
        "Spine": lambda t: ((k["lean"]+6+4*S(2*TAU*t), -8*S(TAU*t), 3*S(TAU*t)), None),
        "Head":  lambda t: ((-8+4*S(2*TAU*t), 6*S(TAU*t), 0), None),
        "UpperArm_L": lambda t: ((30*S(TAU*t+PI),0,0), None), "UpperArm_R": lambda t: ((30*S(TAU*t),0,0), None),
        "LowerArm_L": lambda t: ((-15+12*S(TAU*t),0,0), None), "LowerArm_R": lambda t: ((-15+12*S(TAU*t+PI),0,0), None)}, step=1))
    acts.append(action(rig, "Attack", 21, {
        "UpperArm_L": lambda t: ((atk_arm(t),0,0), None), "UpperArm_R": lambda t: ((atk_arm(max(0,t-0.06)),0,0), None),
        "LowerArm_L": lambda t: ((25*S(PI*t),0,0), None), "LowerArm_R": lambda t: ((25*S(PI*t),0,0), None),
        "Spine": lambda t: ((atk_spine(t),0,0), None), "Head": lambda t: ((0.4*atk_spine(t),0,0), None)}, step=1))
    acts.append(action(rig, "Hit", 12, {
        "Spine": lambda t: ((-28*hitv(t), 0, 6*hitv(t)), None), "Head": lambda t: ((-22*hitv(t),0,0), None),
        "UpperArm_L": lambda t: ((25*hitv(t),0,0), None), "UpperArm_R": lambda t: ((20*hitv(t),0,0), None)}, step=1))
    return acts

def finish_character(a, rig, file, acts_fn):
    kids = a.build(sc, rigged=True)
    bind(a.obj, rig)
    for act in list(bpy.data.actions):
        if act.name in ("Idle","Walk","Run","Attack","Hit","RunFwd","RunBack","StrafeL","StrafeR","RunFwdL","RunFwdR","RunBackL","RunBackR"): bpy.data.actions.remove(act)
    acts = acts_fn(rig)
    rig.animation_data.action = None
    export([rig, a.obj], file, sc, animated=True)
    info = {"tris": a.tris, "bones": len(rig.data.bones), "actions": [x.name for x in acts]}
    return info

# ---------------- ARMAS ----------------
def pistol():
    a = Asset("BS_Pistol")
    a.profile([(-0.175,0.045),(0.03,0.045),(0.03,0.088),(-0.155,0.088),(-0.175,0.074)], 0.027, "BS_GunMetal")
    for i in range(4): a.box((0.029,0.004,0.03),(0,0.0+i*0.008,0.068),"BS_GunDark")
    a.box((0.029,0.03,0.012),(0,-0.06,0.088),"BS_GunDark")                                                   # janela de ejecao
    a.profile([(-0.15,0.014),(0.025,0.014),(0.025,0.046),(-0.15,0.046)], 0.025, "BS_GunDark")
    a.profile([(-0.15,0.014),(-0.1,0.014),(-0.1,0.0),(-0.15,0.0)], 0.02, "BS_GunDark", bevel=0.002)          # trilho
    a.profile([(-0.004,0.016),(0.032,0.016),(0.058,-0.092),(0.016,-0.1),(0.002,-0.06)], 0.03, "BS_GunDark")
    a.profile([(0.014,-0.1),(0.06,-0.092),(0.062,-0.104),(0.012,-0.112)], 0.032, "BS_GunMetal", bevel=0.002)  # base do carregador
    a.profile([(-0.052,0.016),(-0.004,0.016),(-0.004,-0.004),(-0.016,-0.018),(-0.052,-0.018),(-0.058,0.0)], 0.012, "BS_GunDark", bevel=0.002)
    a.box((0.006,0.012,0.012),(0,-0.16,0.094),"BS_Brass"); a.box((0.02,0.01,0.012),(0,0.02,0.094),"BS_GunDark")
    a.empty("Muzzle", (0,-0.18,0.066)); return a

def smg():
    a = Asset("BS_SMG")
    a.profile([(-0.2,0.02),(0.12,0.02),(0.12,0.1),(-0.18,0.1),(-0.2,0.085)], 0.054, "BS_GunMetal", bevel=0.005)
    for i in range(5): a.box((0.056,0.008,0.006),(0,-0.14+i*0.05,0.1),"BS_GunDark")                          # nervuras da tampa
    a.profile([(-0.2,0.0),(-0.12,0.0),(-0.12,0.02),(-0.2,0.02)], 0.05, "BS_GunDark")
    a.tube((0,-0.2,0.062),(0,-0.29,0.062), 0.013, "BS_GunDark", sides=8)
    a.tube((0,-0.27,0.062),(0,-0.3,0.062), 0.018, "BS_GunMetal", sides=8)                                   # porca do cano
    a.profile([(-0.02,0.02),(0.028,0.02),(0.038,-0.175),(-0.012,-0.175)], 0.037, "BS_GunDark", bevel=0.004)
    a.profile([(-0.012,-0.175),(0.038,-0.175),(0.04,-0.19),(-0.014,-0.19)], 0.041, "BS_GunMetal", bevel=0.002)
    a.profile([(-0.07,0.02),(-0.02,0.02),(-0.02,0.0),(-0.035,-0.025),(-0.07,-0.025)], 0.012, "BS_GunDark", bevel=0.002)
    a.profile([(0.12,0.08),(0.33,0.065),(0.33,0.05),(0.12,0.064)], 0.05, "BS_GunDark", bevel=0.002)
    a.profile([(0.3,-0.01),(0.335,-0.01),(0.335,0.075),(0.3,0.075)], 0.056, "BS_GunDark", bevel=0.003)
    a.tube((-0.03,0.12,0.07),(0.03,0.12,0.07), 0.014, "BS_GunMetal", sides=6)                              # dobradica
    a.box((0.012,0.03,0.018),(0,-0.04,0.108),"BS_Brass",bevel=0.003)
    a.box((0.008,0.012,0.022),(0,-0.17,0.11),"BS_GunDark")
    a.empty("Muzzle", (0,-0.31,0.062)); return a

def shotgun():
    a = Asset("BS_Shotgun")
    a.profile([(-0.12,0.02),(0.1,0.02),(0.1,0.085),(-0.1,0.085),(-0.12,0.075)], 0.05, "BS_GunMetal", bevel=0.005)
    a.box((0.052,0.06,0.025),(0,-0.01,0.06),"BS_GunDark")                                                    # janela de ejecao
    a.tube((0,-0.12,0.066),(0,-0.74,0.066), 0.018, "BS_GunDark", sides=8)
    a.tube((0,-0.12,0.032),(0,-0.62,0.032), 0.016, "BS_GunDark", sides=8)
    a.tube((0,-0.6,0.032),(0,-0.64,0.032), 0.02, "BS_GunMetal", sides=8)
    a.profile([(-0.5,0.006),(-0.31,0.006),(-0.3,0.052),(-0.51,0.052)], 0.058, "BS_Wood", bevel=0.006)
    for i in range(4): a.box((0.061,0.006,0.03),(0,-0.47+i*0.04,0.03),"BS_CrateFrame")
    a.profile([(0.09,0.083),(0.43,0.052),(0.45,0.04),(0.45,-0.065),(0.39,-0.07),(0.17,-0.012),(0.09,0.02)], 0.044, "BS_Wood", bevel=0.006)
    a.profile([(0.43,0.05),(0.455,0.05),(0.455,-0.07),(0.43,-0.07)], 0.048, "BS_GunDark", bevel=0.003)
    a.profile([(-0.04,0.02),(0.02,0.02),(0.02,0.0),(0.0,-0.025),(-0.04,-0.025)], 0.012, "BS_GunDark", bevel=0.002)
    for i in range(4): a.box((0.012,0.03,0.014),(0.03,0.02+i*0.035,0.05),"BS_BarrelRed",bevel=0.002)      # cartuchos laterais
    a.box((0.008,0.01,0.01),(0,-0.73,0.09),"BS_Brass")
    a.empty("Muzzle", (0,-0.75,0.066)); return a

# ---------------- ESTRUTURAS ----------------
def wall():
    a = Asset("BS_WallSegment")
    a.box((3.7,0.42,2.5),(0,0,1.45),"BS_Concrete",bevel=0.04)
    a.box((4.0,0.6,0.32),(0,0,0.16),"BS_ConcreteDark",bevel=0.06)
    a.box((4.0,0.54,0.2),(0,0,2.8),"BS_ConcreteDark",bevel=0.05)
    for x in (-1.88, 1.88): a.box((0.24,0.62,2.9),(x,0,1.45),"BS_ConcreteDark",bevel=0.05)
    for x in (-0.62, 0.62): a.box((0.06,0.44,2.4),(x,0,1.5),"BS_ConcreteDark")
    for i in range(6): a.box((0.26,0.44,0.11),(-1.35+i*0.54,0,0.48),"BS_Hazard" if i%2==0 else "BS_GunDark",rot=(0,30,0),bevel=0.01)
    a.box((0.5,0.46,0.06),(0.9,0,2.1),"BS_ConcreteDark",rot=(0,12,0),bevel=0.01)                            # rachadura/remendo
    return a

def crate():
    a = Asset("BS_Crate")
    a.box((0.92,0.92,0.92),(0,0,0.5),"BS_CrateWood",bevel=0.02)
    for (sx,sy,sz,cx,cy,cz) in [(1.0,0.1,0.1,0,-0.45,0.05),(1.0,0.1,0.1,0,0.45,0.05),(1.0,0.1,0.1,0,-0.45,0.95),(1.0,0.1,0.1,0,0.45,0.95),
                                (0.1,1.0,0.1,-0.45,0,0.05),(0.1,1.0,0.1,0.45,0,0.05),(0.1,1.0,0.1,-0.45,0,0.95),(0.1,1.0,0.1,0.45,0,0.95),
                                (0.1,0.1,1.0,-0.45,-0.45,0.5),(0.1,0.1,1.0,0.45,-0.45,0.5),(0.1,0.1,1.0,-0.45,0.45,0.5),(0.1,0.1,1.0,0.45,0.45,0.5)]:
        a.box((sx,sy,sz),(cx,cy,cz),"BS_CrateFrame",bevel=0.015)
    for y, r in ((-0.475,45),(0.475,-45)): a.box((1.12,0.05,0.1),(0,y,0.5),"BS_CrateFrame",rot=(0,r,0),bevel=0.012)
    for x, r in ((-0.475,45),(0.475,-45)): a.box((0.05,1.12,0.1),(x,0,0.5),"BS_CrateFrame",rot=(r,0,0),bevel=0.012)
    return a

def barrel():
    a = Asset("BS_Barrel")
    a.loft([((0,0,0.0),.29,.29),((0,0,0.04),.31,.31),((0,0,0.47),.325,.325),((0,0,0.9),.31,.31),((0,0,0.94),.29,.29)], "BS_BarrelRed", sides=12)
    for z in (0.3, 0.64): a.loft([((0,0,z-0.025),.335,.335),((0,0,z+0.025),.335,.335)], "BS_GunDark", sides=12)
    a.loft([((0.14,0.05,0.93),.035,.035),((0.14,0.05,0.97),.035,.035)], "BS_GunDark", sides=6)
    a.box((0.26,0.03,0.2),(0,-0.32,0.5),"BS_Hazard",bevel=0.01)
    a.box((0.1,0.035,0.1),(0,-0.322,0.5),"BS_GunDark",rot=(0,45,0))
    return a

def generate_all():
    global sc
    sc = export_scene(); out = {}
    for builder, file, acts in ((build_player,"BS_Player.fbx",player_actions),
                                (build_zombie,"BS_Zombie.fbx",lambda r: zombie_actions(r,"std")),
                                (build_runner,"BS_ZombieRunner.fbx",lambda r: zombie_actions(r,"runner")),
                                (build_tank,"BS_ZombieTank.fbx",lambda r: zombie_actions(r,"tank"))):
        clear_scene(sc)
        a, rig, J = builder()
        out[a.name] = finish_character(a, rig, file, acts)
    for fn, file in ((pistol,"BS_Pistol.fbx"),(smg,"BS_SMG.fbx"),(shotgun,"BS_Shotgun.fbx"),(wall,"BS_WallSegment.fbx"),(crate,"BS_Crate.fbx"),(barrel,"BS_Barrel.fbx")):
        clear_scene(sc)
        a = fn(); kids = a.build(sc); export(kids, file, sc); out[a.name] = {"tris": a.tris}
    return out

if globals().get('BS_ONLY') is None:
    RESULT = generate_all()
