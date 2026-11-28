"""
Blindspot - verificação do cenário v2 (vegetação/pedras; super prompt low poly L4/L5): lineup com o player para escala,
câmeras fixas (frente ortográfica + 3/4 perspectiva), estúdio de luz da floresta/neve e contagem de triângulos.
Uso (blender -b --factory-startup --python-expr):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_veg_checks.py", encoding="utf-8").read())
    lineup_old("E0")          # modelos ATUAIS (bs_environment.py), referência do antes
Saída: Captures/Vegetation/<etapa>_*.png
"""
import os, math
import numpy as np
_env = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_environment.py"
exec(compile(open(_env, encoding="utf-8").read(), _env, "exec"))

CAP = r"D:/GameDev/BlindSpot/BlindSpot/Captures/Vegetation"
PLAYER_FBX = os.path.join(MODELS_DIR, "BS_Player.fbx")

def _studio(res=(1600, 900), kind="floresta"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    if kind == "neve":
        bg.inputs[0].default_value = (0.42, 0.5, 0.62, 1); bg.inputs[1].default_value = 1.2; suns = [(30, -60, 2.2, (0.86, 0.91, 1.0))]
        ground = (0.80, 0.84, 0.89)
    else:
        bg.inputs[0].default_value = (0.20, 0.21, 0.23, 1); bg.inputs[1].default_value = 1.0
        suns = [(50, -35, 3.0, (1, .97, .92)), (30, 150, 1.1, (.82, .88, 1)), (22, 200, 1.6, (1, 1, 1))]
        ground = (0.30, 0.31, 0.27)
    for i, (el, hd, en, col) in enumerate(suns):
        l = bpy.data.lights.new("L%d" % i, "SUN"); l.energy = en; l.color = col; l.angle = math.radians(3)
        lo = bpy.data.objects.new("L%d" % i, l); sc.collection.objects.link(lo)
        lo.rotation_euler = (math.radians(90 - el), 0, math.radians(180 + hd))
    me = bpy.data.meshes.new("Chao"); me.from_pydata([(-200, -200, 0), (200, -200, 0), (200, 200, 0), (-200, 200, 0)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("Chao", me); sc.collection.objects.link(g)
    m = bpy.data.materials.new("Chao"); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*_lin(ground), 1); b.inputs["Roughness"].default_value = 1
    b.inputs["Specular IOR Level"].default_value = 0.0; me.materials.append(m)
    return sc

def _cam(sc, loc, target, ortho=None, lens=50):
    cam = bpy.data.cameras.get("C") or bpy.data.cameras.new("C")
    if ortho: cam.type = "ORTHO"; cam.ortho_scale = ortho
    else: cam.type = "PERSP"; cam.lens = lens
    cam.clip_start = 0.05; cam.clip_end = 2000
    co = bpy.data.objects.get("C") or bpy.data.objects.new("C", cam)
    if co.name not in sc.collection.objects: sc.collection.objects.link(co)
    co.location = loc; co.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); sc.camera = co

def _shot(sc, path):
    sc.render.filepath = path; bpy.ops.render.render(write_still=True); return path

def _label(sc, text, loc, size=0.35):
    cu = bpy.data.curves.new("T", "FONT"); cu.body = text; cu.size = size; cu.align_x = "CENTER"
    ob = bpy.data.objects.new("T_" + text[:12], cu); ob.location = loc; ob.rotation_euler = (math.radians(90), 0, 0)
    m = bpy.data.materials.get("Label") or bpy.data.materials.new("Label"); m.diffuse_color = (1, 1, 1, 1)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (0.95, 0.95, 0.95, 1)
    out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], out.inputs[0])
    cu.materials.append(m); sc.collection.objects.link(ob)

def _import_player(sc, x):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PLAYER_FBX)
    for o in bpy.data.objects:
        if o in before: continue
        o.animation_data_clear()
        if o.type == "ARMATURE":
            for pb in o.pose.bones: pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0)
        if o.parent is None: o.location.x += x

def lineup(sc, items, tag, label_size=0.32, gap=0.8):
    """items: [(nome, fabrica)] -> constrói lado a lado (x crescente), player à esquerda. Devolve {nome: tris} e largura."""
    tris = {}; x = 0.0
    _import_player(sc, x); x += 1.4
    for name, fn in items:
        a = fn(); kids = a.build(sc); ob = kids[0]
        xs = [v.co.x for v in ob.data.vertices]; w = max(xs) - min(xs)
        ob.location.x = x + w / 2 - (max(xs) + min(xs)) / 2
        tris[name] = a.tris
        _label(sc, "%s\n%d tris" % (name.replace("BS_", ""), a.tris), (x + w / 2, -2.0, -0.05 - label_size * 2.4), label_size)
        x += w + gap
    return tris, x

def render_lineup(sc, width, height, tag):
    os.makedirs(CAP, exist_ok=True)
    cx = width / 2 - 0.7
    ortho = max(width + 2.0, height * 16 / 9 * 1.15)
    _cam(sc, (cx, -60, height * 0.42), (cx, 0, height * 0.42), ortho)
    a = _shot(sc, os.path.join(CAP, "%s_frente.png" % tag))
    _cam(sc, (cx, -width * 1.2 - 2.0, height * 0.8 + width * 0.18), (cx, 0, height * 0.2), None, lens=40)
    b = _shot(sc, os.path.join(CAP, "%s_34.png" % tag))
    return [a, b]

OLD = [("BS_Pine_A", lambda: pine("BS_Pine_A", 10, 6, 1)), ("BS_Pine_B", lambda: pine("BS_Pine_B", 13, 7, 2)),
       ("BS_Pine_C", lambda: pine("BS_Pine_C", 8, 5, 3)), ("BS_DeadTree", dead_tree),
       ("BS_Bush_A", lambda: bush("BS_Bush_A", 4)), ("BS_Bush_B", lambda: bush("BS_Bush_B", 9)),
       ("BS_Grass_A", lambda: grass("BS_Grass_A", 1)), ("BS_Grass_B", lambda: grass("BS_Grass_B", 2, 14)),
       ("BS_Rock_A", lambda: rock("BS_Rock_A", 3, (1.4, 1.1, 0.8))), ("BS_Rock_B", lambda: rock("BS_Rock_B", 7, (0.9, 0.8, 0.6)))]

def lineup_old(tag="E0"):
    """Árvores numa folha (escala), arbustos/grama/pedras noutra (de perto) — o 'antes' do cenário v2."""
    out = {}
    sc = _studio(); t1, w1 = lineup(sc, OLD[:4], tag, 0.45, 1.2)
    out["arvores"] = render_lineup(sc, w1, 14.0, "%s_atuais_arvores" % tag)
    sc = _studio(); t2, w2 = lineup(sc, OLD[4:], tag, 0.16, 0.5)
    out["baixos"] = render_lineup(sc, w2, 2.2, "%s_atuais_baixos" % tag)
    t1.update(t2); out["tris"] = t1
    return out

def load_v2(stage):
    """Carrega bs_vegetation.py num namespace próprio (os nomes pine/bush/grass/rock colidem com bs_environment.py)."""
    V = {"__name__": "bs_vegetation"}
    path = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_vegetation.py"
    exec(compile(open(path, encoding="utf-8").read(), path, "exec"), V)
    V["STAGE"] = stage
    return V

def lineup_new(tag="E1", stage="E1", snow=False, kind="floresta"):
    V = load_v2(stage); V["SNOW"] = snow
    trees, low = V["all_items"]()
    out = {}
    sc = _studio(kind=kind); t1, w1 = lineup(sc, trees, tag, 0.42, 1.0)
    out["arvores"] = render_lineup(sc, w1, 15.0, "%s_arvores" % tag)
    plants = [x for x in low if any(k in x[0] for k in ("Bush", "Grass", "Fern", "SnowDrift"))]
    hard = [x for x in low if x not in plants]
    sc = _studio(kind=kind); t2, w2 = lineup(sc, plants, tag, 0.09, 0.35)
    out["plantas"] = render_lineup(sc, w2, 1.9, "%s_plantas" % tag)
    sc = _studio(kind=kind); t3, w3 = lineup(sc, hard, tag, 0.14, 0.6)
    out["pedras"] = render_lineup(sc, w3, 2.6, "%s_pedras_madeira" % tag)
    t1.update(t2); t1.update(t3); out["tris"] = t1
    return out

def _grid(rows, out):
    def load(p):
        im = bpy.data.images.load(p, check_existing=False); w, h = im.size
        x = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(x); bpy.data.images.remove(im); return x.reshape(h, w, 4)
    R = [np.concatenate([load(p) for p in r], axis=1) for r in rows]
    full = np.concatenate(list(reversed(R)), axis=0); h, w = full.shape[:2]
    img = bpy.data.images.new("grid", w, h, alpha=False); img.pixels.foreach_set(full.ravel())
    img.filepath_raw = out; img.file_format = "PNG"; img.save()
    for r in rows:
        for p in r: os.remove(p)
    return out

CLOSE = ["BS_PineV2_B", "BS_DeadV2_B", "BS_DeadV2_C", "BS_BushV2_A", "BS_BushV2_C", "BS_GrassV2_C",
         "BS_RockV2_C", "BS_RockV2_B", "BS_LogV2_A"]

def closeups(tag="E2", stage="E2", names=CLOSE, snow=False, kind="floresta"):
    """Cada modelo sozinho, enquadrado pela própria caixa, em 3/4 de cima (detalhe de facetas e cor)."""
    V = load_v2(stage); V["SNOW"] = snow
    trees, low = V["all_items"](); fns = dict(trees + low); paths = []
    for n in names:
        sc = _studio(res=(640, 520), kind=kind)
        a = fns[n](); ob = a.build(sc)[0]
        xs = [v.co.x for v in ob.data.vertices]; ys = [v.co.y for v in ob.data.vertices]; zs = [v.co.z for v in ob.data.vertices]
        c = Vector(((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, (max(zs) + min(zs)) / 2))
        size = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))
        d = size * 1.55 + 0.4
        _cam(sc, (c.x - d * 0.55, c.y - d * 0.8, c.z + d * 0.42), tuple(c), None, lens=45)
        _label(sc, "%s %d tris" % (n.replace("BS_", ""), a.tris), (c.x - d * 0.25, c.y - d * 0.35, c.z - size * 0.62), size * 0.06)
        paths.append(_shot(sc, os.path.join(CAP, "_c_%s.png" % n)))
    rows = [paths[i:i + 3] for i in range(0, len(paths), 3)]
    return _grid(rows, os.path.join(CAP, "%s_closes.png" % tag))


# ----------------------------------------------------------------------------------------------- E4: diorama na luz do jogo
GAME_LIGHT = {   # (sol: elevação, rumo, cor, energia; preenchimento; mundo; chão) — mesmas luzes das cenas da Unity
    "floresta": ((13, 200, (1.0, 0.79, 0.55), 4.2), ((32, 20, (0.7, 0.78, 0.95), 0.9)), (0.66, 0.58, 0.48), (0.33, 0.38, 0.22)),
    "neve":     ((17, 235, (1.0, 0.72, 0.50), 2.6), ((32, 55, (0.62, 0.72, 1.0), 0.7)), (0.66, 0.72, 0.80), (0.86, 0.89, 0.93)),
}
# (v2, antigo, x, y, giro, escala): fundo de árvores, meio com arbustos/pedras/mortas, frente com grama/samambaia
LAYOUT = [
    ("BS_PineV2_C", "BS_Pine_B", -7, 16, 10, 1.0), ("BS_SpruceV2_B", "BS_Pine_A", -2, 19, 40, 1.0), ("BS_PineV2_B", "BS_Pine_A", 3, 15, 80, 1.0),
    ("BS_SpruceV2_C", "BS_Pine_B", 8, 20, 120, 1.0), ("BS_PineV2_D", "BS_Pine_C", 12, 13, 200, 1.0), ("BS_PineV2_A", "BS_Pine_C", -11, 11, 250, 1.0),
    ("BS_DeadV2_B", "BS_DeadTree", 6, 9, 30, 1.0), ("BS_SpruceV2_A", "BS_Pine_C", -4, 10, 160, 1.0),
    ("BS_BushV2_A", "BS_Bush_A", -3, 5, 0, 1.0), ("BS_BushV2_C", "BS_Bush_B", 4, 4.5, 90, 1.0), ("BS_BushV2_B", "BS_Bush_A", 8, 6, 45, 1.0),
    ("BS_RockV2_C", "BS_Rock_A", -7, 6, 20, 1.0), ("BS_RockV2_B", "BS_Rock_B", 1, 7, 70, 1.0), ("BS_LogV2_A", "BS_Rock_B", 5, 2.5, 100, 1.0),
    ("BS_StumpV2_A", "BS_Rock_B", -1, 3, 0, 1.0), ("BS_RockV2_A", "BS_Rock_B", 2, 1.2, 0, 1.0),
    ("BS_FernV2_B", "BS_Grass_B", -2, 1.6, 0, 1.0), ("BS_FernV2_A", "BS_Grass_A", -5, 3, 40, 1.0),
    ("BS_GrassV2_A", "BS_Grass_A", 0.3, 0.6, 0, 1.0), ("BS_GrassV2_C", "BS_Grass_B", 1.2, 0.2, 30, 1.0), ("BS_GrassV2_B", "BS_Grass_B", -0.8, 2.2, 60, 1.0),
    ("BS_GrassV2_D", "BS_Grass_A", 3, 1.5, 0, 1.0), ("BS_GrassV2_A", "BS_Grass_A", -3.2, 0.4, 90, 1.0), ("BS_GrassV2_D", "BS_Grass_B", 6.5, 2, 120, 1.0),
]
SNOW_SWAP = {"BS_FernV2_B": "BS_SnowDriftV2_A", "BS_RockV2_A": "BS_IceRockV2_C", "BS_GrassV2_C": "BS_SnowDriftV2_C"}

def _game_lights(sc, kind):
    for o in [o for o in sc.objects if o.type == "LIGHT"]: bpy.data.objects.remove(o, do_unlink=True)
    (el, hd, col, en), (fel, fhd, fcol, fen), wc, ground = GAME_LIGHT[kind]
    for nm, (e, h, c, n) in (("Sol", (el, hd, col, en)), ("Fill", (fel, fhd, fcol, fen))):
        l = bpy.data.lights.new(nm, "SUN"); l.energy = n; l.color = c; l.angle = math.radians(2)
        lo = bpy.data.objects.new(nm, l); sc.collection.objects.link(lo)
        lo.rotation_euler = (math.radians(90 - e), 0, math.radians(180 + h))
    bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (*_lin(wc), 1); bg.inputs[1].default_value = 0.9
    g = bpy.data.objects["Chao"].data.materials[0].node_tree.nodes["Principled BSDF"]
    g.inputs["Base Color"].default_value = (*_lin(ground), 1)

def diorama(tag="E4", kind="floresta", version="v2", stage="E4"):
    """Mesmo cenário montado com os modelos v2 ou os antigos, na luz do jogo (contraluz dourado ou neve)."""
    os.makedirs(CAP, exist_ok=True)
    snow = kind == "neve"
    sc = _studio(res=(1600, 900), kind=kind); _game_lights(sc, kind)
    if version == "v2":
        V = load_v2(stage); V["SNOW"] = snow
        trees, low = V["all_items"](); fns = dict(trees + low)
    else:
        global SNOW
        SNOW = snow
        fns = {n: f for n, f in OLD}
    tris = 0
    for nv2, nold, x, y, yaw, s in LAYOUT:
        n = nv2 if version == "v2" else nold
        if version == "v2" and snow: n = SNOW_SWAP.get(n, n)
        a = fns[n](); ob = a.build(sc)[0]
        ob.location = (x, y, 0); ob.rotation_euler = (0, 0, math.radians(yaw)); ob.scale = (s, s, s); tris += a.tris
    if version != "v2": SNOW = False
    out = []
    # contraluz (câmera de 3ª pessoa olhando para o sol) e a favor do sol (de costas para ele)
    sun_dir = math.radians(GAME_LIGHT[kind][0][1])
    for nm, back in (("contraluz", True), ("afavor", False)):
        tgt = Vector((0.5, 7, 1.6))
        dv = Vector((math.sin(sun_dir), -math.cos(sun_dir), 0))   # direção de onde vem o sol (rumo 0 = de -Y)
        cam = tgt - dv * 13 + Vector((0, 0, 3.2)) if back else tgt + dv * 13 + Vector((0, 0, 3.2))
        _cam(sc, tuple(cam), tuple(tgt), None, lens=32)
        out.append(_shot(sc, os.path.join(CAP, "_d_%s_%s.png" % (version, nm))))
    return out, tris

def diorama_compare(tag="E4", kind="floresta", stage="E4"):
    """Folha 2x2: linha de cima antigos, de baixo v2; colunas contraluz / a favor do sol. + estudo de valores do v2."""
    old, t_old = diorama(tag, kind, "old", stage)
    new, t_new = diorama(tag, kind, "v2", stage)
    # valores (cinza) do v2 contraluz antes de apagar os temporários
    im = bpy.data.images.load(new[0], check_existing=False); w, h = im.size
    x = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(x); x = x.reshape(-1, 4)
    yv = x[:, 0] * 0.299 + x[:, 1] * 0.587 + x[:, 2] * 0.114; x[:, 0] = x[:, 1] = x[:, 2] = yv
    vimg = bpy.data.images.new("v", w, h, alpha=False); vimg.pixels.foreach_set(x.ravel())
    vimg.filepath_raw = os.path.join(CAP, "%s_%s_valores.png" % (tag, kind)); vimg.file_format = "PNG"; vimg.save()
    sheet = _grid([old, new], os.path.join(CAP, "%s_%s_antes_depois.png" % (tag, kind)))
    return {"folha": sheet, "tris_antigos": t_old, "tris_v2": t_new}


# ----------------------------------------------------------------------------------------------- E5: auditoria + LOD
import json, bmesh as _bm

def _islands(bm):
    seen = set(); out = []
    for f0 in bm.faces:
        if f0.index in seen: continue
        st = [f0]; isl = []; seen.add(f0.index)
        while st:
            f = st.pop(); isl.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); st.append(g)
        out.append(isl)
    return out

CLOSED = ("PineV2", "SpruceV2", "DeadV2", "BushV2", "RockV2", "LogV2", "StumpV2", "BranchV2", "IceRockV2", "SnowDriftV2")
BUDGET_KEY = {"PineV2": "pine", "SpruceV2": "spruce", "DeadV2": "dead", "BushV2": "bush", "GrassV2": "grass", "FernV2": "fern",
              "RockV2": "rock", "IceRockV2": "rock", "SnowDriftV2": "rock", "LogV2": "wood", "StumpV2": "wood", "BranchV2": "wood"}

def audit_v2(tag="E5", stage="E5"):
    """L5: por variação (floresta e neve): triângulos x orçamento, LODs, faces degeneradas, vértices soltos, arestas
    abertas (só conta em família FECHADA), normais do avesso (volume negativo das ilhas fechadas), pivô no chão (base
    entre -0,15 e +0,06 m; centro a < 35% da largura), ilhas soltas no ar (base > 8 cm e sem tocar outra ilha)."""
    rep = {"itens": {}, "procurado": ["tris x orçamento", "LOD1/LOD2", "degeneradas", "soltos", "arestas abertas em peça fechada",
                                      "casca do avesso", "pivô no chão", "ilha flutuando"], "problemas": []}
    for snow in (False, True):
        V = load_v2(stage); V["SNOW"] = snow
        trees, low = V["all_items"]()
        for name, fn in trees + low:
            bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
            objs, tris = V["build_with_lods"](sc, name, fn)
            ob = objs[1]; me = ob.data
            bm = _bm.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); bm.normal_update()
            fam = name.split("_")[1]; key = name + ("_Snow" if snow else "")
            closed = fam in CLOSED
            deg = sum(1 for f in bm.faces if f.calc_area() < 1e-8)
            loose = sum(1 for v in bm.verts if not v.link_faces)
            open_e = sum(1 for e in bm.edges if len(e.link_faces) != 2) if closed else 0
            zs = [v.co.z for v in bm.verts]; xs = [v.co.x for v in bm.verts]; ys = [v.co.y for v in bm.verts]
            w = max(max(xs) - min(xs), max(ys) - min(ys))
            cx, cy = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2
            isl = _islands(bm); inv = 0; floating = 0
            boxes = []
            for fl in isl:
                vs = {v for f in fl for v in f.verts}
                bx = (min(v.co.x for v in vs), min(v.co.y for v in vs), min(v.co.z for v in vs), max(v.co.x for v in vs), max(v.co.y for v in vs), max(v.co.z for v in vs))
                boxes.append(bx)
                if closed and all(len(e.link_faces) == 2 for f in fl for e in f.edges):
                    vol = sum(f.verts[0].co.dot(f.verts[i].co.cross(f.verts[i + 1].co)) for f in fl for i in range(1, len(f.verts) - 1)) / 6
                    if vol < 0: inv += 1
            for i, b in enumerate(boxes):
                if b[2] <= 0.08: continue
                touch = any(j != i and all(b[k] <= boxes[j][k + 3] + 0.01 and boxes[j][k] <= b[k + 3] + 0.01 for k in range(3)) for j in range(len(boxes)))
                if not touch: floating += 1
            lo, hi = V["BUDGET"][BUDGET_KEY[fam]]
            r = dict(tris=tris, orcamento=[lo, hi], degeneradas=deg, soltos=loose, arestas_abertas=open_e, avesso=inv,
                     base_z=round(min(zs), 3), centro_desvio=round(math.hypot(cx, cy) / max(w, 0.01), 2), ilhas=len(isl), flutuando=floating)
            rep["itens"][key] = r
            probs = []
            if tris["LOD0"] > hi * 1.15: probs.append("acima do orçamento")
            if deg: probs.append("%d degeneradas" % deg)
            if loose: probs.append("%d soltos" % loose)
            if open_e: probs.append("%d arestas abertas" % open_e)
            if inv: probs.append("%d ilhas do avesso" % inv)
            if not (-0.16 <= min(zs) <= 0.06): probs.append("base fora do chão (%.2f)" % min(zs))
            if r["centro_desvio"] > 0.35: probs.append("pivô fora do centro (%.2f)" % r["centro_desvio"])
            if floating: probs.append("%d ilhas flutuando" % floating)
            if probs: rep["problemas"].append([key, probs])
            bm.free()
    os.makedirs(CAP, exist_ok=True)
    json.dump(rep, open(os.path.join(CAP, "%s_auditoria.json" % tag), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    return rep

def lod_sheet(tag="E5", stage="E5", names=("BS_PineV2_B", "BS_SpruceV2_C", "BS_DeadV2_B", "BS_BushV2_A", "BS_RockV2_C")):
    """LOD0 | LOD1 | LOD2 lado a lado (mesma escala), para conferir se a silhueta se mantém."""
    V = load_v2(stage); trees, low = V["all_items"](); fns = dict(trees + low); paths = []
    for n in names:
        sc = _studio(res=(900, 520))
        objs, tris = V["build_with_lods"](sc, n, fns[n])
        lods = objs[1:]
        xs = [v.co.x for v in lods[0].data.vertices]; w = max(xs) - min(xs) + 0.6
        zs = [v.co.z for v in lods[0].data.vertices]; h = max(zs)
        for i, o in enumerate(lods):
            o.parent = None; o.location.x = i * w
            _label(sc, "LOD%d %d" % (i, tris["LOD%d" % i]), (i * w, -1.0, -h * 0.12), h * 0.05)
        cx = (len(lods) - 1) * w / 2
        _cam(sc, (cx, -60, h * 0.45), (cx, 0, h * 0.45), max(len(lods) * w, h * 1.9))
        paths.append(_shot(sc, os.path.join(CAP, "_l_%s.png" % n)))
    rows = [[p] for p in paths]
    return _grid(rows, os.path.join(CAP, "%s_lods.png" % tag))
