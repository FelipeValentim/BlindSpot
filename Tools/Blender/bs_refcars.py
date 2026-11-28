"""
Blindspot - Carros de referencia jogaveis (Sketchfab, CC-BY 4.0, autor kulonee — ver Assets/_Blindspot/Models/Vehicles/CREDITS.md):
  * ferrari_f599__low_poly_stylized.glb   -> BS_F599 (+ BS_F599WheelF / BS_F599WheelR)
  * porsche_panamera__low_poly_stylized.glb -> BS_Panamera (+ BS_PanameraWheelF / BS_PanameraWheelR)
Uso (Blender > Scripting, ou blender -b):
    exec(open(r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_refcars.py", encoding="utf-8").read()); generate_refcars()
O que a conversao faz (mesmo formato do BS_CarMuscle, ver bs_vehicles.py):
  - carroceria com a textura-paleta original (material BS_<ID>Body -> Models/Vehicles/Textures/<ID>_Base.png e _Emit.png;
    o builder cria o material com essas texturas). As janelas sao faces pintadas de (0.06, 0.09, 0.11) na paleta:
    viram BS_CarGlass (transparente na Unity).
  - forro interno: a casca duplicada 2,5 cm para dentro, invertida (BS_CarLining), com abas fechando a borda das janelas.
  - interior completo (interior(a, cfg) do bs_vehicles) com as medidas da cabine de cada carro (tabela REFCARS).
  - rodas separadas (pivo no centro, aro para +X); empties Wheel_*, Seat, DriverEye, Exit_*, Exhaust_*, Headlight*,
    e as pecas moveis SteeringWheel / Needle_Speed / Needle_Rpm (+ *_Axis).
Convencao igual a dos modelos originais: frente = -Y, +X = esquerda, chao em z = 0.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
_veh = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Blender/bs_vehicles.py"
exec(compile(open(_veh, encoding="utf-8").read(), _veh, "exec"))

REF_DIR = r"D:/GameDev/BlindSpot/BlindSpot/Tools/Reference"
TEX_DIR = os.path.join(MODELS_DIR, "Vehicles", "Textures")
GLASS_RGB = Vector((0.06, 0.09, 0.11))
PALETTE.update({"BS_CarLens": (0.92, 0.94, 0.96)})

# Medidas tiradas com raios na carroceria (ver ref_cabin): para-brisa, teto, paredes internas, assoalho.
REFCARS = {
    "F599": dict(
        file="ferrari_f599__low_poly_stylized.glb", wheels=("Object_7", "Object_11"), lens="Object_5",
        cabin=dict(dx=0.37, floor=0.20, dash_y=-0.21, dash_top=0.86, dash_w=0.72,
                   door_x=0.79, doors=[(-0.25, 0.27)], seat_y=0.46,
                   wheel=(0.37, 0.04, 0.775), wheel_tilt=20, wheel_r=0.165, gauge=(-0.34, 0.91),
                   eye=(0.37, 0.58, 1.02), ws_top=0.12, belt=0.89, rear=None, accent="BS_CarCaliper"),
        exit_y=0.30, exhaust=(0.42, 2.28, 0.30),
        door=dict(y=(-0.86, 0.30), z=(0.35, 1.21), x=0.55)),       # regiao da porta (faces recortadas da malha)
    "Panamera": dict(
        file="porsche_panamera__low_poly_stylized.glb", wheels=("Object_7", "Object_11"), lens="Object_5",
        cabin=dict(dx=0.40, floor=0.24, dash_y=-0.58, dash_top=0.92, dash_w=0.80,
                   door_x=0.83, doors=[(-0.72, 0.28), (0.50, 1.00)], seat_y=0.09,
                   wheel=(0.40, -0.33, 0.83), wheel_tilt=20, wheel_r=0.17, gauge=(-0.71, 0.97),
                   eye=(0.40, 0.21, 1.10), seat_h=0.26, ws_top=-0.15, belt=0.93, rear=dict(y=1.00, w=1.15), accent="BS_CarSpoke"),
        exit_y=0.0, exhaust=(0.50, 2.42, 0.30),
        door=dict(y=(-1.00, 0.33), z=(0.32, 1.30), x=0.58)),
}

def _save_image(img, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path; img.file_format = "PNG"; img.save()

def _mesh_world(o, name):
    me = o.data.copy(); me.name = name; me.transform(o.matrix_world); return me

def convert(cid):
    R = REFCARS[cid]; C = dict(R["cabin"])
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    sc = export_scene(); clear_scene(sc)
    bpy.ops.import_scene.gltf(filepath=os.path.join(REF_DIR, R["file"]))
    bpy.context.view_layer.update()
    src = bpy.data.objects["Object_4"]
    car_mat = src.data.materials[0]
    base_img = emit_img = None
    for n in car_mat.node_tree.nodes:
        if n.type != "TEX_IMAGE" or not n.image: continue
        to = {l.to_socket.name for l in n.outputs[0].links}
        if "Base Color" in to: base_img = n.image
        if "Emission Color" in to: emit_img = n.image
    _save_image(base_img, os.path.join(TEX_DIR, cid + "_Base.png"))
    if emit_img: _save_image(emit_img, os.path.join(TEX_DIR, cid + "_Emit.png"))
    body_mat = bpy.data.materials.get("BS_" + cid + "Body") or bpy.data.materials.new("BS_" + cid + "Body")

    # ---------------- carroceria: janelas -> vidro, forro interno com abas nas bordas das janelas
    bm = bmesh.new(); bm.from_mesh(_mesh_world(src, "tmp_body"))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    uv = bm.loops.layers.uv.active
    W, H = base_img.size; px = base_img.pixels[:]
    def color(f):
        u = sum(l[uv].uv.x for l in f.loops) / len(f.loops); v = sum(l[uv].uv.y for l in f.loops) / len(f.loops)
        x = min(W - 1, max(0, int(u % 1.0 * W))); y = min(H - 1, max(0, int(v % 1.0 * H))); i = (y * W + x) * 4
        return Vector(px[i:i + 3])
    bm.normal_update()
    # janelas = faces na cor do vidro; quase horizontais (teto pintado de preto no F599) continuam opacas
    for f in bm.faces: f.material_index = 1 if (color(f) - GLASS_RGB).length < 0.03 and f.normal.z < 0.95 else 0
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    solid = [f for f in bm.faces if f.material_index == 0]
    res = bmesh.ops.duplicate(bm, geom=solid)
    new_faces = [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]
    orig = {v for f in solid for v in f.verts}
    vmap = {o: n for o, n in res["vert_map"].items() if o in orig}
    back = {n: o for o, n in vmap.items()}
    bm.normal_update()
    newv = {v for f in new_faces for v in f.verts}
    for v in newv: v.co -= v.normal * 0.025
    rims = []
    for e in {e for f in new_faces for e in f.edges}:
        if sum(1 for f in e.link_faces if f in set(new_faces)) == 1 and all(v in back for v in e.verts):
            a1, a2 = e.verts; o1, o2 = back[a1], back[a2]
            try: rims.append(bm.faces.new((o1, o2, a2, a1)))
            except ValueError: pass
    bmesh.ops.reverse_faces(bm, faces=new_faces)
    for f in new_faces + rims: f.material_index = 2
    # ---------------- portas dianteiras: faces dentro da regiao da porta viram pecas proprias (abrem na dobradica)
    D = R["door"]
    def in_door(c, side):
        return side * c.x > D["x"] and D["y"][0] < c.y < D["y"][1] and D["z"][0] < c.z < D["z"][1]
    half_w = max(abs(v.co.x) for v in bm.verts)
    # corta a malha nos planos da porta antes de escolher as faces: os triangulos grandes da lateral atravessariam a
    # borda (escolher pelo centro da face deixava a porta serrilhada)
    for co, no in (((0, D["y"][0], 0), (0, 1, 0)), ((0, D["y"][1], 0), (0, 1, 0)), ((0, 0, D["z"][0]), (0, 0, 1)), ((0, 0, D["z"][1]), (0, 0, 1))):
        bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=Vector(co), plane_no=Vector(no), dist=1e-5)
    door_bms, pivots = {}, {}
    for side in (1, -1):
        b2 = bm.copy()
        bmesh.ops.delete(b2, geom=[f for f in b2.faces if not in_door(f.calc_center_median(), side)], context="FACES")
        front = [v.co for v in b2.verts if v.co.y < D["y"][0] + 0.12]
        hx = max(abs(p.x) for p in front) if front else half_w - 0.05
        pivots[side] = Vector((side * hx, D["y"][0] + 0.02, (D["z"][0] + D["z"][1]) / 2))
        door_bms[side] = b2
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if in_door(f.calc_center_median(), 1) or in_door(f.calc_center_median(), -1)], context="FACES")
    me = bpy.data.meshes.new("BS_" + cid); bm.to_mesh(me); bm.free()
    for m in (body_mat, mat("BS_CarGlass"), mat("BS_CarLining")): me.materials.append(m)
    for p in me.polygons: p.use_smooth = False
    body = bpy.data.objects.new("BS_" + cid, me); sc.collection.objects.link(body)
    kids = [body]

    # faróis (capas transparentes do original)
    lsrc = bpy.data.objects.get(R["lens"])
    if lsrc:
        lme = _mesh_world(lsrc, "Lens_" + cid); lme.materials.clear(); lme.materials.append(mat("BS_CarLens"))
        lo = bpy.data.objects.new("Lens", lme); sc.collection.objects.link(lo); lo.parent = body; kids.append(lo)

    # ---------------- teto (altura do forro) por raio, para o interior
    def roof(y, x=0.0):
        r = tree.ray_cast(Vector((x, y, 3.0)), Vector((0, 0, -1)), 10.0)
        return (r[0].z if r[0] else 1.3) - 0.06
    C["roof"] = roof

    # ---------------- rodas: dianteira e traseira esquerdas viram modelos proprios (pivo no centro)
    centers = {}
    for tag, oname in zip(("F", "R"), R["wheels"]):
        w = bpy.data.objects[oname]
        wme = _mesh_world(w, "BS_%sWheel%s" % (cid, tag))
        ws = [Vector(v.co) for v in wme.vertices]
        lo = Vector((min(p.x for p in ws), min(p.y for p in ws), min(p.z for p in ws)))
        hi = Vector((max(p.x for p in ws), max(p.y for p in ws), max(p.z for p in ws)))
        c = (lo + hi) / 2; centers[tag] = (c, (hi.z - lo.z) / 2)
        wme.transform(Matrix.Translation(-c)); wme.materials.clear(); wme.materials.append(body_mat)
        for p in wme.polygons: p.use_smooth = False
        wo = bpy.data.objects.new(wme.name, wme)
        wsc = bpy.data.scenes.get("BS_Wheel") or bpy.data.scenes.new("BS_Wheel")
        for o in list(wsc.objects): bpy.data.objects.remove(o, do_unlink=True)
        wsc.collection.objects.link(wo)
        export([wo], wme.name + ".fbx", wsc, subdir=SUB)
        print("WHEEL", wme.name, "center", tuple(round(v, 3) for v in c), "radius %.3f" % centers[tag][1])

    # ---------------- interior completo + empties
    ia = Asset("Interior")
    cards = {side: Asset("DoorCard_" + ("L" if side > 0 else "R")) for side in (1, -1)}
    C["door_parts"] = cards                                           # forro da porta dianteira vai junto com a porta
    interior(ia, C)
    for side, dn in ((1, "L"), (-1, "R")):
        ia.empty("Door_%s_Axis" % dn, tuple(pivots[side] + Vector((0, 0, 0.1))))
        ia.empty("DoorPoint_%s" % dn, (side * (half_w + 0.48), D["y"][1] + 0.18, 0.0))
    (cf, rf), (cr, rr) = centers["F"], centers["R"]
    for name, sx, c in (("Wheel_FL", 1, cf), ("Wheel_FR", -1, cf), ("Wheel_RL", 1, cr), ("Wheel_RR", -1, cr)):
        ia.empty(name, (sx * abs(c.x), c.y, c.z))
    ia.empty("Seat", (C["dx"], C["seat_y"] + 0.08, C["floor"] + C.get("seat_h", 0.22)))
    ia.empty("DriverEye", C["eye"])
    half_w = max(abs(v.co.x) for v in me.vertices)
    ia.empty("Exit_L", (half_w + 0.68, R["exit_y"], 0.1)); ia.empty("Exit_R", (-half_w - 0.68, R["exit_y"], 0.1))
    ex, ey, ez = R["exhaust"]
    ia.empty("Exhaust_L", (ex, ey, ez)); ia.empty("Exhaust_R", (-ex, ey, ez))
    front_y = min(v.co.y for v in me.vertices)
    ia.empty("HeadlightL", (0.62, front_y + 0.10, 0.70)); ia.empty("HeadlightR", (-0.62, front_y + 0.10, 0.70))
    ik = ia.build(sc)
    io = ik[0]; io.parent = body; kids.append(io)
    for e in ik[1:]: e.parent = body; kids.append(e)                 # empties: filhos diretos da carroceria
    tris = ia.tris + sum(len(p.vertices) - 2 for p in me.polygons)
    for p in getattr(ia, "parts", []):
        pk = p.build(sc); ob = pk[0]
        ob.data.transform(Matrix.Translation(-p.pivot)); ob.location = p.pivot
        ob.parent = body; kids += pk; tris += p.tris
    # portas: casca recortada + forro de porta do interior numa malha so, origem na dobradica
    for side, dn in ((1, "L"), (-1, "R")):
        dk = cards[side].build(sc); dco = dk[0]
        dme = bpy.data.meshes.new("Door_" + dn); door_bms[side].to_mesh(dme); door_bms[side].free()
        for m in (body_mat, mat("BS_CarGlass"), mat("BS_CarLining")): dme.materials.append(m)
        off = len(dme.materials)
        for m in dco.data.materials: dme.materials.append(m)
        bj = bmesh.new(); bj.from_mesh(dme); nf = len(bj.faces)
        bj.from_mesh(dco.data); bj.faces.ensure_lookup_table()
        for f in list(bj.faces)[nf:]: f.material_index += off
        bj.to_mesh(dme); bj.free()
        bpy.data.objects.remove(dco, do_unlink=True)
        for p in dme.polygons: p.use_smooth = False
        dme.transform(Matrix.Translation(-pivots[side]))
        do = bpy.data.objects.new("Door_" + dn, dme); sc.collection.objects.link(do)
        do.location = pivots[side]; do.parent = body; kids.append(do)
        tris += sum(len(p.vertices) - 2 for p in dme.polygons)
    export(kids, "BS_%s.fbx" % cid, sc, subdir=SUB)
    print("CAR", cid, "tris", tris, "wheels F r=%.3f y=%.3f  R r=%.3f y=%.3f  track %.3f" % (rf, cf.y, rr, cr.y, abs(cf.x)))
    return tris

def generate_refcars(only=None):
    return {cid: convert(cid) for cid in REFCARS if not only or cid in only}
