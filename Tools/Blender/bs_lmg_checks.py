"""
Blindspot - verificacao da metralhadora "Martelo" (super prompt low poly, L4/L5): renders das camaras fixas,
comparacao de escala com o fuzil e com o player, auditoria.
Uso (blender -b --factory-startup --python-expr):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_lmg_checks.py", encoding="utf-8").read()); render_stage("E1")
Saida: Captures/LMG/<etapa>_*.png
"""
import os, math
_w = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_weapons.py"
exec(compile(open(_w, encoding="utf-8").read(), _w, "exec"))
import numpy as np

CAP = r"D:/GameDev/BlindSpot/BlindSpot/Captures/LMG"
PLAYER_FBX = os.path.join(MODELS_DIR, "BS_Player.fbx")

def _studio(res=(1000, 620)):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = eng; break
        except Exception: pass
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.12, 0.13, 0.15, 1); bg.inputs[1].default_value = 0.9
    for i, (el, hd, en, col) in enumerate([(50, -35, 3.2, (1, .97, .92)), (30, 150, 1.2, (.82, .88, 1)), (20, 80, 1.6, (1, 1, 1))]):
        l = bpy.data.lights.new("L%d" % i, "SUN"); l.energy = en; l.color = col
        lo = bpy.data.objects.new("L%d" % i, l); sc.collection.objects.link(lo)
        lo.rotation_euler = (math.radians(90 - el), 0, math.radians(180 + hd))
    return sc

def _cam(sc, loc, target, ortho=None, lens=50):
    cam = bpy.data.cameras.get("C") or bpy.data.cameras.new("C")
    if ortho: cam.type = "ORTHO"; cam.ortho_scale = ortho
    else: cam.type = "PERSP"; cam.lens = lens
    cam.clip_start = 0.01; cam.clip_end = 2000
    co = bpy.data.objects.get("C") or bpy.data.objects.new("C", cam)
    if co.name not in sc.collection.objects: sc.collection.objects.link(co)
    co.location = loc; co.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); sc.camera = co

def _shot(sc, path):
    sc.render.filepath = path; bpy.ops.render.render(write_still=True); return path

def _load(p):
    im = bpy.data.images.load(p, check_existing=False); w, h = im.size
    a_ = np.empty(w * h * 4, dtype=np.float32); im.pixels.foreach_get(a_); bpy.data.images.remove(im)
    return a_.reshape(h, w, 4)

def _grid(rows, out):
    """rows = [[png, png], [png, png]] do mesmo tamanho -> uma folha (linha 0 em cima)."""
    R = [np.concatenate([_load(p) for p in r], axis=1) for r in rows]
    full = np.concatenate(list(reversed(R)), axis=0)            # pixels do Blender comecam embaixo
    h, w = full.shape[:2]
    img = bpy.data.images.new("grid", w, h, alpha=False); img.pixels.foreach_set(full.ravel())
    img.filepath_raw = out; img.file_format = "PNG"; img.save()
    for r in rows:
        for p in r: os.remove(p)
    return out

def build_lmg(sc, stage):
    a = lmg(stage); kids = a.build(sc); tris = a.tris; objs = {"BS_LMG": kids[0]}
    for p in a.parts:
        pk = p.build(sc); pk[0].parent = kids[0]; kids += pk; tris += p.tris; objs[p.name] = pk[0]
    for k in kids:
        if k.type == "EMPTY": k.empty_display_size = 0.02
        if k is not kids[0]:                              # Asset.build apaga objeto E malha de MESMO nome (o Mag do fuzil apagava o da Martelo)
            k.name = "LMG_" + k.name
            if k.data: k.data.name = "LMG_" + k.data.name
    return a, kids, tris, objs

VIEWS = [  # nome, posicao da camera, alvo, ortho (None = perspectiva)
    ("lado_esq", (3, -0.11, 0.03), (0, -0.11, 0.03), 1.32),
    ("lado_dir", (-3, -0.11, 0.03), (0, -0.11, 0.03), 1.32),
    ("34_frente", (0.75, -1.25, 0.42), (0, -0.14, 0.02), None),
    ("34_tras", (-0.8, 1.05, 0.45), (0, -0.12, 0.03), None),
    ("cima", (0, -0.11, 3), (0, -0.111, 0), 1.32),
    ("frente", (0, -3, 0.01), (0, 0, 0.01), 0.62),
]

def render_stage(stage="E1"):
    os.makedirs(CAP, exist_ok=True)
    sc = _studio()
    a, kids, tris, objs = build_lmg(sc, stage)
    paths = []
    for name, loc, tgt, ortho in VIEWS:
        _cam(sc, loc, tgt, ortho, lens=55)
        if name == "cima": sc.camera.rotation_euler = (0, 0, math.radians(90))   # arma na horizontal, cano a esquerda
        paths.append(_shot(sc, os.path.join(CAP, "_t_%s.png" % name)))
    sheet = _grid([paths[0:2], paths[2:4], paths[4:6]], os.path.join(CAP, "%s_vistas.png" % stage))
    return {"tris": tris, "por_peca": {k: len(o.data.polygons) for k, o in objs.items()}, "materiais": sorted({m.name for o in objs.values() for m in o.data.materials}), "folha": sheet}

def compare_scale(stage="E1"):
    """Lado esquerdo em ortho: Martelo em cima, fuzil atual embaixo (mesma escala), e o player em pe ao lado."""
    os.makedirs(CAP, exist_ok=True)
    sc = _studio(res=(1500, 900))
    a, kids, tris, objs = build_lmg(sc, stage)
    kids[0].location = (0, 0, 1.25)
    r = rifle(); rk = r.build(sc)
    for p in getattr(r, "parts", []): pk = p.build(sc); pk[0].parent = rk[0]
    rk[0].location = (0, 0, 0.95)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=PLAYER_FBX)
    for o in bpy.data.objects:
        if o in before: continue
        o.animation_data_clear()
        if o.type == "ARMATURE":
            for pb in o.pose.bones: pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0)
        if o.parent is None: o.location.y += 1.0           # de perfil (olha para -Y, como o cano)
    _cam(sc, (4, 0.05, 0.95), (0, 0.05, 0.95), 3.2)
    return {"png": _shot(sc, os.path.join(CAP, "%s_escala.png" % stage))}


def _wire_overlay(sc, objs, color=(0.02, 0.35, 0.9, 1)):
    """Copia cada malha com modificador Wireframe fino (emissivo): as arestas aparecem por cima das cores."""
    wm = bpy.data.materials.new("Wire"); wm.use_nodes = True
    nt = wm.node_tree; nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = color; em.inputs[1].default_value = 1.5
    out = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], out.inputs[0])
    for o in objs:
        if o.type != "MESH": continue
        w = o.copy(); w.data = o.data; w.name = o.name + "_wire"; sc.collection.objects.link(w)
        w.parent = o.parent; w.matrix_world = o.matrix_world.copy()
        md = w.modifiers.new("W", "WIREFRAME"); md.thickness = 0.0009; md.use_replace = True
        md.material_offset = 99
        w.data = o.data.copy(); w.data.materials.clear(); w.data.materials.append(wm)

def render_wire(stage="E2"):
    os.makedirs(CAP, exist_ok=True)
    sc = _studio()
    a, kids, tris, objs = build_lmg(sc, stage)
    _wire_overlay(sc, kids)
    paths = []
    for name, loc, tgt, ortho in (VIEWS[0], VIEWS[2], VIEWS[3], VIEWS[5]):
        _cam(sc, loc, tgt, ortho, lens=55)
        paths.append(_shot(sc, os.path.join(CAP, "_t_w_%s.png" % name)))
    return {"folha": _grid([paths[0:2], paths[2:4]], os.path.join(CAP, "%s_wire.png" % stage))}

CLOSE = [  # closes dos detalhes: fita/boca (esq.), janela de ejecao (dir.), camisa e quebra-chamas, caixa por baixo
    ("c_fita", (0.42, -0.30, 0.17), (0.03, -0.07, 0.05)),
    ("c_ejecao", (-0.42, -0.25, 0.16), (-0.03, -0.04, 0.06)),
    ("c_cano", (0.30, -0.95, 0.25), (0.0, -0.50, 0.075)),
    ("c_baixo", (0.30, -0.35, -0.30), (0.0, -0.03, -0.04)),
]

def render_close(stage="E3"):
    os.makedirs(CAP, exist_ok=True)
    sc = _studio()
    a, kids, tris, objs = build_lmg(sc, stage)
    paths = []
    for name, loc, tgt in CLOSE:
        _cam(sc, loc, tgt, None, lens=50)
        paths.append(_shot(sc, os.path.join(CAP, "_t_%s.png" % name)))
    return {"folha": _grid([paths[0:2], paths[2:4]], os.path.join(CAP, "%s_closes.png" % stage))}

# ----------------------------------------------------------------------------------------------- E4: cor sob 3 luzes
LIGHTS = {   # (cor do mundo, forca, chao, [(elevacao, rumo, cor, energia)]) - mesmas luzes do E4 do Lobo
    "estudio":  ((0.20, 0.21, 0.23), 1.0, (0.30, 0.30, 0.31), [(50, -35, (1.0, 0.97, 0.92), 3.0), (35, 150, (0.82, 0.88, 1.0), 1.1),
                                                                 (25, 200, (1.0, 1.0, 1.0), 2.2)]),
    "floresta": ((0.42, 0.36, 0.28), 0.9, (0.27, 0.22, 0.15), [(13, 205, (1.0, 0.70, 0.42), 4.2), (30, 25, (0.55, 0.66, 0.88), 1.0)]),
    "neve":     ((0.62, 0.68, 0.78), 1.4, (0.86, 0.89, 0.93), [(30, -60, (0.86, 0.91, 1.0), 1.6)]),
}

def _plain_mat(name, rgb):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = 1.0; b.inputs["Specular IOR Level"].default_value = 0.0
    return m

def _light_rig(sc, kind):
    for o in [o for o in sc.objects if o.type == "LIGHT" or o.name == "Chao"]: bpy.data.objects.remove(o, do_unlink=True)
    wc, ws, ground, suns = LIGHTS[kind]
    bg = sc.world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (*_lin(wc), 1); bg.inputs[1].default_value = ws
    for i, (el, hd, col, en) in enumerate(suns):
        l = bpy.data.lights.new("Luz%d" % i, "SUN"); l.energy = en; l.color = col; l.angle = math.radians(4)
        lo = bpy.data.objects.new("Luz%d" % i, l); sc.collection.objects.link(lo)
        lo.rotation_euler = (math.radians(90 - el), 0, math.radians(180 + hd))
    me = bpy.data.meshes.new("Chao"); me.from_pydata([(-300, -300, -0.3), (300, -300, -0.3), (300, 300, -0.3), (-300, 300, -0.3)], [], [(0, 1, 2, 3)])
    g = bpy.data.objects.new("Chao", me); sc.collection.objects.link(g); me.materials.append(_plain_mat("Chao_" + kind, _lin(ground)))

def _strip(paths, out):
    full = np.concatenate([_load(p) for p in paths], axis=1); h, w = full.shape[:2]
    img = bpy.data.images.new("strip", w, h, alpha=False); img.pixels.foreach_set(full.ravel())
    img.filepath_raw = out; img.file_format = "PNG"; img.save()
    return out

def _values(src, out):
    a_ = _load(src).reshape(-1, 4).copy(); y = a_[:, 0] * 0.299 + a_[:, 1] * 0.587 + a_[:, 2] * 0.114
    a_[:, 0] = a_[:, 1] = a_[:, 2] = y; h, w = _load(src).shape[:2]
    img = bpy.data.images.new("vals", w, h, alpha=False); img.pixels.foreach_set(a_.ravel())
    img.filepath_raw = out; img.file_format = "PNG"; img.save(); return out

E4_VIEWS = [("34_frente", (0.75, -1.25, 0.42), (0, -0.14, 0.02)), ("lado", (1.6, -0.11, 0.18), (0, -0.11, 0.03)),
            ("34_tras", (-0.8, 1.05, 0.45), (0, -0.12, 0.03))]

def studio_renders(stage="E4"):
    """3 luzes (estudio, floresta ao entardecer, neve) x 3 vistas, + estudo de valores (cinza) da 3/4 do estudio."""
    os.makedirs(CAP, exist_ok=True)
    sc = _studio(res=(760, 560))
    try: sc.eevee.use_shadows = True
    except Exception: pass
    a, kids, tris, objs = build_lmg(sc, stage)
    outs = {}
    for kind in LIGHTS:
        _light_rig(sc, kind); parts = []
        for name, loc, tgt in E4_VIEWS:
            _cam(sc, loc, tgt, None, lens=55 if name != "lado" else 42)
            parts.append(_shot(sc, os.path.join(CAP, "_t_%s_%s.png" % (kind, name))))
        if kind == "estudio": outs["valores"] = _values(parts[0], os.path.join(CAP, "%s_valores.png" % stage))
        outs[kind] = _strip(parts, os.path.join(CAP, "%s_%s.png" % (stage, kind)))
        for p in parts: os.remove(p)
    return {"tris": tris, "materiais": sorted({m.name for o in objs.values() for m in o.data.materials}), "renders": outs}

# ----------------------------------------------------------------------------------------------- E5: auditoria (L5)
import json
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

def _world_bm(obj, M=None):
    bm = bmesh.new(); bm.from_mesh(obj.data); bm.transform(M if M is not None else obj.matrix_world)
    bm.normal_update(); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); return bm

def _islands(bm):
    seen = set(); out = []
    for f0 in bm.faces:
        if f0.index in seen: continue
        stack = [f0]; isl = []; seen.add(f0.index)
        while stack:
            f = stack.pop(); isl.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        out.append(isl)
    return out

class _Isl:
    """Ilha (peca solta) em coordenadas do mundo: arvore BVH, caixa, faces (centro, normal, area), rotulo e volume."""
    def __init__(s, obj, faces):
        vs = sorted({v.index for f in faces for v in f.verts}); loc = {vi: k for k, vi in enumerate(vs)}
        s.co = [None] * len(vs)
        for f in faces:
            for v in f.verts: s.co[loc[v.index]] = v.co.copy()
        s.polys = [[loc[v.index] for v in f.verts] for f in faces]
        s.tree = BVHTree.FromPolygons(s.co, s.polys, all_triangles=False)
        xs, ys, zs = zip(*[(c.x, c.y, c.z) for c in s.co]); s.box = (min(xs), min(ys), min(zs), max(xs), max(ys), max(zs))
        s.faces = [(f.calc_center_median().copy(), f.normal.copy(), f.calc_area()) for f in faces]
        m = obj.data.materials[faces[0].material_index].name.replace("BS_", "")
        c = sum((f.calc_center_median() for f in faces), Vector()) / len(faces)
        s.label = "%s:%s@(%d,%d,%d)" % (obj.name.replace("LMG_", ""), m, round(c.x * 1000), round(c.y * 1000), round(c.z * 1000))
        vol = 0.0
        for f in faces:
            v = [x.co for x in f.verts]
            for i in range(1, len(v) - 1): vol += v[0].dot(v[i].cross(v[i + 1])) / 6.0
        s.vol = vol

def _box_hit(a, b, pad=0.0):
    return all(a[i] - pad <= b[i + 3] and b[i] - pad <= a[i + 3] for i in range(3))

def _collect(objs, mats=None):
    isl = []
    for name, o in objs.items():
        bm = _world_bm(o, (mats or {}).get(name))
        for fl in _islands(bm): isl.append(_Isl(o, fl))
        bm.free()
    return isl

def _pairs(A, B=None):
    out = set(); same = B is None; B = A if same else B
    for i, a in enumerate(A):
        for j, b in enumerate(B):
            if same and j <= i: continue
            if _box_hit(a.box, b.box) and a.tree.overlap(b.tree): out.add(tuple(sorted((a.label, b.label))))
    return out

def _coplanar(isl):
    """Faces coplanares de ilhas diferentes, viradas para o MESMO lado e sobrepostas = z-fighting na engine."""
    hits = []
    for i, a in enumerate(isl):
        for j, b in enumerate(isl):
            if i == j or not _box_hit(a.box, b.box, 1e-4): continue
            for c, n, ar in b.faces:
                if ar < 1e-7: continue
                loc, nn, idx, d = a.tree.ray_cast(c + n * 2e-4, -n, 4e-4)
                if loc is not None and nn is not None and nn.dot(n) > 0.999:
                    hits.append([b.label, a.label, "(%d,%d,%d)mm" % (round(c.x * 1000), round(c.y * 1000), round(c.z * 1000))]); break
    return hits

def _mirror(l):
    h, c = l.split("@"); x, y, z = c.strip("()").split(","); return "%s@(%d,%s,%s)" % (h, -int(x), y, z)

def audit(stage="E5", write_baseline=True):
    os.makedirs(CAP, exist_ok=True)
    sc = _studio()
    a, kids, tris, objs = build_lmg(sc, stage)
    rep = {"tris": tris, "por_peca": {}, "procurado": []}
    # 1) higiene da malha
    for name, o in objs.items():
        me = o.data; bm = _world_bm(o)
        nonman = [e for e in bm.edges if len(e.link_faces) != 2]
        degen = [f for f in bm.faces if f.calc_area() < 1e-9]
        loose = [v for v in bm.verts if not v.link_faces]
        dup = len(bm.faces) - len({tuple(sorted(v.index for v in f.verts)) for f in bm.faces})
        tri = sum(len(p.vertices) - 2 for p in me.polygons)
        uv = len({(vi, tuple(round(c, 3) for c in p.normal)) for p in me.polygons for vi in p.vertices})
        rep["por_peca"][name] = dict(tris=tri, vertices_unity=uv, materiais=[m.name for m in me.materials],
                                     nao_manifold=len(nonman), degeneradas=len(degen), soltos=len(loose), duplicadas=dup,
                                     escala=tuple(round(x, 4) for x in o.scale),
                                     sem_material=sum(1 for p in me.polygons if p.material_index >= len(me.materials)))
        bm.free()
    rep["procurado"] += ["nao manifold", "faces degeneradas", "vertices soltos", "faces duplicadas", "escala nao aplicada", "face sem material"]
    # 2) ilhas do avesso (volume negativo) e coplanares (z-fighting)
    isl = _collect(objs)
    rep["avesso"] = [i.label for i in isl if i.vol < 0]
    rep["coplanares_mesmo_lado"] = _coplanar(isl)
    rep["procurado"] += ["casca do avesso", "z-fighting (coplanar mesmo lado)"]
    # 3) intersecoes (linha de base): o que for NOVO em relacao a base e defeito
    pairs = sorted(_pairs(isl)); base = os.path.join(CAP, "E5_intersecoes_base.json")
    if write_baseline or not os.path.exists(base): json.dump(pairs, open(base, "w"), indent=0)
    old = {tuple(p) for p in json.load(open(base))}
    rep["intersecoes"] = len(pairs); rep["intersecoes_novas"] = [p for p in pairs if tuple(p) not in old]
    touching = {l for p in pairs for l in p}
    rep["flutuando"] = [i.label for i in isl if i.label not in touching]
    # 4) simetria esquerda/direita das pecas pequenas fora do centro (rebites, bipe, sapatas)
    lab = [i.label for i in isl]
    rep["sem_par_espelhado"] = [l for l in lab if l.startswith("BS_LMG") and abs(int(l.split("@")[1].strip("()").split(",")[0])) > 3
                                and not _has_mirror(l, lab)]
    # 5) pecas moveis: tampa (gira no eixo X da dobradica) e caixa (desce)
    body = [i for i in isl if i.label.startswith("BS_LMG")]
    hinge = Vector(EMPTIES["Cover_Hinge"]); sweep = {}
    base_cov = _pairs([i for i in isl if i.label.startswith("Cover")], body)
    for ang in (15, 30, 45, 60, 75, 90):
        M = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(ang), 4, "X") @ Matrix.Translation(-hinge)
        cov = _collect({"Cover": objs["Cover"]}, {"Cover": M})
        sweep["tampa_%d" % ang] = sorted(_pairs(cov, body))
    base_mag = _pairs([i for i in isl if i.label.startswith("Mag")], body)
    for dz in (0.03, 0.06, 0.09, 0.12, 0.15):
        mg = _collect({"Mag": objs["Mag"]}, {"Mag": Matrix.Translation((0, 0, -dz))})
        sweep["caixa_-%dcm" % round(dz * 100)] = sorted(_pairs(mg, body))
    rep["contato_tampa_fechada"] = sorted(base_cov); rep["contato_caixa_encaixada"] = sorted(base_mag)
    rep["varredura"] = sweep
    rep["procurado"] += ["intersecoes novas x linha de base", "pecas flutuando", "simetria esq/dir", "tampa 15-90 graus", "caixa descendo 3-15 cm"]
    json.dump(rep, open(os.path.join(CAP, "%s_auditoria.json" % stage), "w"), indent=1, default=str)
    return rep

def render_moving(stage="E5"):
    """Pecas moveis: fechada | tampa a 75 graus | tampa aberta + caixa 12 cm abaixo; + close da fita sem a caixa
    (teste da mancha escura do E3: se sumir, era a sombra dos cartuchos)."""
    sc = _studio()
    a, kids, tris, objs = build_lmg(sc, stage)
    cv, mg = objs["Cover"], objs["Mag"]; hinge = Vector(EMPTIES["Cover_Hinge"]); paths = []
    for name, ang, dz in (("fechada", 0, 0), ("tampa75", 75, 0), ("caixa", 75, 0.12)):
        cv.matrix_world = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(ang), 4, "X") @ Matrix.Translation(-hinge)
        mg.matrix_world = Matrix.Translation((0, 0, -dz)); bpy.context.view_layer.update()
        _cam(sc, (0.62, -0.55, 0.32), (0.0, -0.05, 0.02), None, lens=50)
        paths.append(_shot(sc, os.path.join(CAP, "_t_m_%s.png" % name)))
    cv.matrix_world = Matrix(); mg.matrix_world = Matrix(); mg.hide_render = True
    loc, tgt = CLOSE[0][1], CLOSE[0][2]
    _cam(sc, loc, tgt, None, lens=50); paths.append(_shot(sc, os.path.join(CAP, "_t_m_semfita.png")))
    return _grid([paths[0:2], paths[2:4]], os.path.join(CAP, "%s_pecas_moveis.png" % stage))

def _has_mirror(l, lab, tol=1):
    """Par espelhado em X com tolerancia de 1 mm (0,0345 m arredonda para 34 de um lado e -35 do outro)."""
    h, c = l.split("@"); x, y, z = (int(v) for v in c.strip("()").split(","))
    return any("%s@(%d,%d,%d)" % (h, -x + dx, y + dy, z + dz) in lab for dx in (-tol, 0, tol) for dy in (-tol, 0, tol) for dz in (-tol, 0, tol))
