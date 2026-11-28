
"""
Blindspot - Biblioteca de modelagem Low Poly estilizada v3 (referencia: Never Be Alone / Synty / Surroundead).
  * Personagens: lofts facetados CONTINUOS atravessando as articulacoes, com pesos suavizados por anel
    (ate 2 ossos por vertice) -> joelhos/cotovelos/quadril dobram sem rachar (agachar, correr, mirar).
  * Pecas rigidas (bolsos, mochila, rosto) pertencem a um osso so.
  * Armas: silhuetas laterais extrudadas + chanfro.   * Cenario: blocos chanfrados, lofts e icosferas facetadas.
Convencao: frente = -Y (exporta como +Z na Unity), pivot no chao, 1 un = 1 m, esquerda do personagem = +X.
"""
import bpy, bmesh, math, os, random
from mathutils import Matrix, Vector

MODELS_DIR = r"D:\GameDev\BlindSpot\BlindSpot\Assets\_Blindspot\Models"

PALETTE = {
 "BS_Skin":(0.88,0.68,0.52),"BS_Hair":(0.20,0.14,0.10),"BS_Shirt":(0.62,0.62,0.60),"BS_Vest":(0.30,0.33,0.24),
 "BS_Pants":(0.26,0.30,0.38),"BS_Boots":(0.14,0.12,0.10),"BS_Bandana":(0.72,0.18,0.14),"BS_Eye":(0.05,0.05,0.05),
 "BS_Jacket":(0.22,0.25,0.29),"BS_Glove":(0.12,0.11,0.10),"BS_Pack":(0.80,0.44,0.16),"BS_PackDark":(0.30,0.20,0.14),
 "BS_ZSkin":(0.50,0.62,0.38),"BS_ZSkin2":(0.66,0.70,0.60),"BS_ZSkin3":(0.44,0.50,0.40),"BS_ZShirt":(0.45,0.36,0.28),
 "BS_ZPants":(0.27,0.27,0.34),"BS_ZTop":(0.58,0.57,0.53),"BS_ZTankSuit":(0.80,0.42,0.12),
 "BS_ZEye":(1.0,0.15,0.1),"BS_Blood":(0.40,0.05,0.05),"BS_Flesh":(0.60,0.22,0.22),"BS_Bone":(0.86,0.83,0.72),
 "BS_GunMetal":(0.18,0.18,0.20),"BS_GunDark":(0.09,0.09,0.10),"BS_Wood":(0.55,0.35,0.17),"BS_Brass":(0.79,0.64,0.15),
 "BS_Concrete":(0.55,0.55,0.53),"BS_ConcreteDark":(0.38,0.38,0.37),"BS_Hazard":(0.95,0.75,0.10),"BS_CrateWood":(0.62,0.44,0.24),
 "BS_CrateFrame":(0.40,0.26,0.13),"BS_BarrelRed":(0.72,0.14,0.12),
 # cenario
 "BS_Pine":(0.17,0.27,0.17),"BS_Pine2":(0.23,0.34,0.20),"BS_Bark":(0.30,0.22,0.16),"BS_DeadWood":(0.40,0.36,0.31),
 "BS_Bush":(0.28,0.36,0.20),"BS_GrassA":(0.42,0.48,0.24),"BS_GrassB":(0.56,0.55,0.30),"BS_Rock":(0.46,0.46,0.44),
 "BS_RockDark":(0.33,0.33,0.32),"BS_Rust":(0.45,0.24,0.14),"BS_CarBlue":(0.30,0.40,0.48),"BS_CarRed":(0.52,0.18,0.14),
 "BS_Glass":(0.10,0.13,0.15),"BS_Tire":(0.08,0.08,0.08),"BS_TerrainGrass":(0.33,0.38,0.22),"BS_TerrainGrass2":(0.38,0.41,0.25),
 "BS_TerrainDirt":(0.40,0.33,0.24),"BS_Road":(0.20,0.20,0.21),"BS_Vine":(0.26,0.40,0.18),"BS_Vine2":(0.34,0.47,0.22),
 "BS_Plank":(0.46,0.36,0.26),"BS_PoleWood":(0.32,0.25,0.18),"BS_Moss":(0.30,0.38,0.20),
}

def _lin(c): return tuple(((x+0.055)/1.055)**2.4 if x>0.04045 else x/12.92 for x in c)

def mat(n):
    m = bpy.data.materials.get(n) or bpy.data.materials.new(n)
    m.use_nodes = True
    lin = _lin(PALETTE[n]); m.diffuse_color = (*lin, 1)
    b = m.node_tree.nodes.get("Principled BSDF")
    if b:
        b.inputs["Base Color"].default_value = (*lin, 1); b.inputs["Roughness"].default_value = 0.9
    return m

def export_scene():
    return bpy.data.scenes.get("BS_Export") or bpy.data.scenes.new("BS_Export")

def clear_scene(sc):
    for o in list(sc.objects): bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.armatures):
        if a.users == 0: bpy.data.armatures.remove(a)
    for me in list(bpy.data.meshes):
        if me.users == 0: bpy.data.meshes.remove(me)

def lerp(a, b, t): return tuple(a[i]+(b[i]-a[i])*t for i in range(3))

class Asset:
    def __init__(s, name):
        s.name = name; s.bm = bmesh.new(); s.mats = []; s.empties = []
        s.bones = []; s.cur = None
        s.layer = s.bm.verts.layers.int.new("bone")
        s.layer2 = s.bm.verts.layers.int.new("bone2")
        s.wl = s.bm.verts.layers.float.new("bw")
    def bone(s, name):
        s.cur = name
        if name not in s.bones: s.bones.append(name)
        return s
    def bidx(s, name):
        if name not in s.bones: s.bones.append(name)
        return s.bones.index(name) + 1
    def mi(s, n):
        if n not in s.mats: s.mats.append(n)
        return s.mats.index(n)
    def _paint(s, faces, m, tag=True):
        i = s.mi(m); idx = s.bones.index(s.cur)+1 if (tag and s.cur) else 0
        for f in faces:
            f.material_index = i
            if idx:
                for v in f.verts: v[s.layer] = idx; v[s.layer2] = 0; v[s.wl] = 0.0

    def loft(s, rings, m, sides=8, cap=True, skip=(), jitter=0.0, seed=0):
        """rings: (centro, rx, ry) ou (centro, rx, ry, (ossoA, ossoB, pesoB)) para skinning suavizado."""
        rnd = random.Random(seed)
        pts = [Vector(r[0]) for r in rings]; n = len(pts); allv = []
        for i, r in enumerate(rings):
            c, rx, ry = Vector(r[0]), r[1], r[2]
            t = (pts[1]-pts[0]) if i == 0 else (pts[-1]-pts[-2]) if i == n-1 else (pts[i+1]-pts[i-1])
            t.normalize()
            u = Vector((1,0,0)) if abs(t.z) >= 0.9 else t.cross(Vector((0,0,1))).normalized()
            v = t.cross(u).normalized()
            ring = []
            for k in range(sides):
                a = 2*math.pi*k/sides + math.pi/sides
                j = 1.0 + (rnd.uniform(-jitter, jitter) if jitter else 0.0)
                vert = s.bm.verts.new(c + u*math.cos(a)*rx*j + v*math.sin(a)*ry*j)
                if len(r) > 3:
                    A, B, w = r[3]
                    vert[s.layer] = s.bidx(A); vert[s.layer2] = s.bidx(B) if B else 0; vert[s.wl] = w
                elif s.cur:
                    vert[s.layer] = s.bones.index(s.cur)+1
                ring.append(vert)
            allv.append(ring)
        faces = []
        for i in range(n-1):
            A, B = allv[i], allv[i+1]
            for k in range(sides):
                if k in skip or (i, k) in skip: continue
                faces.append(s.bm.faces.new((A[k], A[(k+1)%sides], B[(k+1)%sides], B[k])))
        if cap:
            faces.append(s.bm.faces.new(list(reversed(allv[0])))); faces.append(s.bm.faces.new(allv[-1]))
        s._paint(faces, m, tag=False); return faces

    def box(s, size, center, m, rot=(0,0,0), bevel=0.0):
        r = bmesh.ops.create_cube(s.bm, size=1.0); vs = r["verts"]
        M = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.radians(rot[2]),4,'Z') @ Matrix.Rotation(math.radians(rot[1]),4,'Y') @ Matrix.Rotation(math.radians(rot[0]),4,'X') @ Matrix.Diagonal((*size,1))
        bmesh.ops.transform(s.bm, matrix=M, verts=vs)
        faces = list({f for v in vs for f in v.link_faces})
        s._paint(faces, m)              # pinta ANTES do chanfro: o bevel troca os vertices e as 6 faces principais
        if bevel > 0:                   # ficariam inalcancaveis (iam para o material 0 do modelo)
            edges = list({e for f in faces for e in f.edges})
            before = set(s.bm.faces)
            res = bmesh.ops.bevel(s.bm, geom=edges, offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
            # o bevel INVALIDA as 6 faces originais e cria 6 faces principais novas (fora de res["faces"], que traz so o
            # chanfro/cantos): as novas sao as que nao existiam antes
            chamfer = set(res.get("faces", []))
            main = [f for f in s.bm.faces if f not in before and f not in chamfer]
            faces = main + list(chamfer)
            s._paint(faces, m)
            if getattr(s, "legacy_bevel_main", False):
                # visual ANTIGO (antes da correcao): as 6 faces principais ficavam no material 0 do modelo e so o chanfro
                # tinha a cor certa. Mantido de proposito onde esse visual ja foi aprovado (player padrao).
                for f in main: f.material_index = 0
        return faces

    def ico(s, radius, center, m, scale=(1,1,1), subdiv=1, noise=0.0, seed=0, rot=(0,0,0)):
        rnd = random.Random(seed)
        r = bmesh.ops.create_icosphere(s.bm, subdivisions=subdiv, radius=radius); vs = r["verts"]
        for v in vs: v.co *= (1.0 + rnd.uniform(-noise, noise))
        M = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.radians(rot[2]),4,'Z') @ Matrix.Rotation(math.radians(rot[1]),4,'Y') @ Matrix.Rotation(math.radians(rot[0]),4,'X') @ Matrix.Diagonal((*scale,1))
        bmesh.ops.transform(s.bm, matrix=M, verts=vs)
        faces = list({f for v in vs for f in v.link_faces}); s._paint(faces, m); return faces

    def tri(s, p0, p1, p2, m, double=True):
        a, b, c = (s.bm.verts.new(p) for p in (p0, p1, p2))
        faces = [s.bm.faces.new((a, b, c))]
        if double:
            a2, b2, c2 = (s.bm.verts.new(p) for p in (p0, p1, p2))
            faces.append(s.bm.faces.new((a2, c2, b2)))
        s._paint(faces, m); return faces

    def profile(s, pts, thickness, m, x=0.0, bevel=0.003):
        h = thickness/2
        L = [s.bm.verts.new((x-h, y, z)) for (y,z) in pts]; R = [s.bm.verts.new((x+h, y, z)) for (y,z) in pts]
        n = len(pts); faces = [s.bm.faces.new(L), s.bm.faces.new(list(reversed(R)))]
        for i in range(n):
            j = (i+1) % n; faces.append(s.bm.faces.new((L[i], R[i], R[j], L[j])))
        bmesh.ops.recalc_face_normals(s.bm, faces=faces)
        if bevel > 0:
            edges = list({e for f in faces for e in f.edges})
            before = set(s.bm.faces)
            res = bmesh.ops.bevel(s.bm, geom=edges, offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
            chamfer = set(res.get("faces", []))
            faces = [f for f in set(faces) | chamfer if f.is_valid]
            if getattr(s, "profile_fix", False):
                # mesmo bug antigo do box(): o bevel invalida as faces principais e cria novas fora de res["faces"],
                # que ficavam no material 0. As armas antigas mantem o visual aprovado (profile_fix = False).
                faces += [f for f in s.bm.faces if f not in before and f not in chamfer]
        s._paint(faces, m)

    def tube(s, p0, p1, r, m, sides=8, r1=None):
        s.loft([(p0, r, r), (p1, r1 or r, r1 or r)], m, sides=sides)

    def empty(s, n, loc): s.empties.append((n, loc))

    def build(s, sc, rigged=False, recalc=True):
        ng = [f for f in s.bm.faces if len(f.verts) > 4]
        if ng: bmesh.ops.triangulate(s.bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')
        if not rigged: bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=0.0001)
        loose = [v for v in s.bm.verts if not v.link_faces]           # ex.: aneis de loft com faces puladas (skip)
        if loose: bmesh.ops.delete(s.bm, geom=loose, context='VERTS')
        if recalc: bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces)
        old = bpy.data.objects.get(s.name)
        if old: bpy.data.objects.remove(old, do_unlink=True)
        me = bpy.data.meshes.get(s.name)
        if me: bpy.data.meshes.remove(me)
        me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free()
        for n in s.mats: me.materials.append(mat(n))
        for p in me.polygons: p.use_smooth = False
        ob = bpy.data.objects.new(s.name, me); sc.collection.objects.link(ob)
        a1, a2, aw = me.attributes.get("bone"), me.attributes.get("bone2"), me.attributes.get("bw")
        if rigged and s.bones:
            groups = [ob.vertex_groups.new(name=b) for b in s.bones]
            for i in range(len(me.vertices)):
                p, q, w = a1.data[i].value, a2.data[i].value, aw.data[i].value
                if p > 0: groups[p-1].add([i], 1.0 - (w if q > 0 else 0.0), 'ADD')
                if q > 0 and w > 0: groups[q-1].add([i], w, 'ADD')
        for att in (a1, a2, aw):
            if att is not None: me.attributes.remove(me.attributes.get(att.name))
        kids = [ob]
        for n, l in s.empties:
            e = bpy.data.objects.new(n, None); e.empty_display_size = 0.08; e.location = l; e.parent = ob
            sc.collection.objects.link(e); kids.append(e)
        s.tris = sum(len(p.vertices) - 2 for p in me.polygons)
        s.obj = ob
        return kids

# ---------------- Rig ----------------
def make_rig(sc, bones):
    win = bpy.context.window_manager.windows[0]; old = win.scene; win.scene = sc
    arm = bpy.data.armatures.new("Rig"); rig = bpy.data.objects.new("Rig", arm); sc.collection.objects.link(rig)
    with bpy.context.temp_override(window=win, scene=sc):
        for o in sc.objects: o.select_set(False)
        rig.select_set(True); bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode='EDIT')
        eb = arm.edit_bones
        for name, parent, head, tail, up in bones:
            b = eb.new(name); b.head = head; b.tail = tail; b.align_roll(Vector(up))
            if parent: b.parent = eb[parent]
        bpy.ops.object.mode_set(mode='OBJECT')
    win.scene = old
    for pb in rig.pose.bones: pb.rotation_mode = 'XYZ'
    return rig

def bind(mesh_obj, rig):
    mesh_obj.parent = rig
    mod = mesh_obj.modifiers.new("Armature", 'ARMATURE'); mod.object = rig

def reset_pose(rig):
    for pb in rig.pose.bones:
        pb.rotation_euler = (0,0,0); pb.location = (0,0,0)

def action(rig, name, length, tracks, step=2):
    """tracks: {osso: funcao(t)->((rx,ry,rz) graus, (lx,ly,lz) ou None)}, t em [0,1]."""
    rig.animation_data_create()
    act = bpy.data.actions.get(name)
    if act: bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name); act.use_fake_user = True
    rig.animation_data.action = act
    frames = list(range(0, length+1, step))
    if frames[-1] != length: frames.append(length)
    for f in frames:
        t = f / length
        reset_pose(rig)
        for pb in rig.pose.bones:
            fn = tracks.get(pb.name)
            if fn:
                rot, loc = fn(t)
                pb.rotation_euler = tuple(math.radians(a) for a in rot)
                if loc is not None: pb.location = loc
            pb.keyframe_insert("rotation_euler", frame=f, group=pb.name)
            pb.keyframe_insert("location", frame=f, group=pb.name)
    reset_pose(rig)
    return act

def export(kids, fname, sc, animated=False, subdir=None):
    folder = os.path.join(MODELS_DIR, subdir) if subdir else MODELS_DIR
    os.makedirs(folder, exist_ok=True)
    win = bpy.context.window_manager.windows[0]; old = win.scene; win.scene = sc
    with bpy.context.temp_override(window=win, scene=sc):
        for o in sc.objects: o.select_set(False)
        for o in kids: o.select_set(True)
        bpy.context.view_layer.objects.active = kids[0]
        kw = dict(filepath=os.path.join(folder, fname), use_selection=True, axis_forward='-Z', axis_up='Y',
                  apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=not animated,
                  mesh_smooth_type='FACE', add_leaf_bones=False)
        if animated:
            kw.update(object_types={'ARMATURE','MESH'}, bake_anim=True, bake_anim_use_all_actions=True,
                      bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                      armature_nodetype='NULL', use_armature_deform_only=True, primary_bone_axis='Y', secondary_bone_axis='X')
        else:
            kw.update(object_types={'MESH','EMPTY'}, bake_anim=False)
        bpy.ops.export_scene.fbx(**kw)
    win.scene = old
