import bpy, bmesh, random, json, math
from mathutils import Vector

random.seed(7)
SRC = r"D:\fork\queen-must-die\Assets\Visual\3D models\ASSET PACKS\Modular Prison Asset Pack\Models\Doors\Wood Door.fbx"
TEX = r"D:\fork\queen-must-die\Assets\Visual\3D models\ASSET PACKS\Modular Prison Asset Pack\Materials\Wood Door\Wood Door_BaseColor.png"
OUT_DIR = r"D:\fork\queen-must-die\ArtSource\Door"

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
src = bpy.data.objects["Door"]
src_me = src.data.copy()
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)

coll = bpy.context.scene.collection

# --- разбить на связные куски (в координатах данных меша, см, Y вверх) ---
bm = bmesh.new(); bm.from_mesh(src_me)
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
comp_of = {}
cid = 0
for v in bm.verts:
    if v.index in comp_of: continue
    stack = [v]; comp_of[v.index] = cid
    while stack:
        x = stack.pop()
        for e in x.link_edges:
            y = e.other_vert(x)
            if y.index not in comp_of:
                comp_of[y.index] = cid; stack.append(y)
    cid += 1
comps = {}
for v in bm.verts:
    comps.setdefault(comp_of[v.index], []).append(v)
info = []
for c, vs in comps.items():
    xs = [p.co.x for p in vs]; ys = [p.co.y for p in vs]
    info.append((c, min(xs), max(xs), max(ys) - min(ys)))
planks = sorted([i for i in info if i[3] > 150], key=lambda i: i[1])
metal = [i for i in info if i[3] <= 150]
print("planks", len(planks), "metal", len(metal))

def make_obj(name, comp_ids):
    b2 = bm.copy()
    keep = set()
    for v in b2.verts:
        pass
    b2.verts.ensure_lookup_table()
    dele = [v for v in b2.verts if comp_of[v.index] not in comp_ids]
    bmesh.ops.delete(b2, geom=dele, context='VERTS')
    me = bpy.data.meshes.new(name); b2.to_mesh(me); b2.free()
    me.materials.append(src_me.materials[0])
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    return ob

P = [p[0] for p in planks]
groups = {
    "G1": ([P[0], P[1]], 0.55),
    "G2": ([P[2], P[3]], 0.30),
    "G3": ([P[4], P[5], P[6]], 0.70),
}
whole = make_obj("Door_Hinge", [P[7]] + [m[0] for m in metal])

H = 191.287
Z0, Z1 = -12.5, 1.5

def uv_of(x, y, z, base):
    return (0.30 + (x + 0.7 * z) * 0.005, 0.34 + (y - base) * 0.004)

def make_cutter(name, xmin, xmax, base, plank_edges):
    """Призма «всё ниже рваной линии»: верхний край — зубцы вдоль волокон (по Y), у каждой доски своя высота излома."""
    xs = []
    x = xmin
    while x < xmax:
        xs.append(x); x += random.uniform(0.8, 3.2)
    xs.append(xmax)
    plank_off = {}
    tops = []
    for i, x in enumerate(xs):
        k = sum(1 for e in plank_edges if x > e)
        if k not in plank_off: plank_off[k] = random.uniform(-9, 9)
        tooth = (random.uniform(3, 20) if random.random() < 0.8 else random.uniform(20, 30)) if i % 2 == 0 else random.uniform(-14, -2)
        tops.append(base + plank_off[k] + tooth)
    bmc = bmesh.new()
    uvl = bmc.loops.layers.uv.new("UVMap")
    F, B, BF, BB = [], [], [], []
    for x, t in zip(xs, tops):
        shift = random.uniform(-4, 4)
        F.append(bmc.verts.new((x, t, Z0)))
        B.append(bmc.verts.new((x, t + shift, Z1)))
        BF.append(bmc.verts.new((x, -10, Z0)))
        BB.append(bmc.verts.new((x, -10, Z1)))
    n = len(xs)
    faces = []
    for i in range(n - 1):
        faces.append(bmc.faces.new((BF[i], BF[i+1], F[i+1], F[i])))      # перед
        faces.append(bmc.faces.new((BB[i+1], BB[i], B[i], B[i+1])))      # зад
        faces.append(bmc.faces.new((F[i], F[i+1], B[i+1], B[i])))        # рваный верх
        faces.append(bmc.faces.new((BF[i+1], BF[i], BB[i], BB[i+1])))    # низ
    faces.append(bmc.faces.new((BF[0], F[0], B[0], BB[0])))
    faces.append(bmc.faces.new((BF[-1], BB[-1], B[-1], F[-1])))
    bmesh.ops.recalc_face_normals(bmc, faces=bmc.faces)
    bmesh.ops.triangulate(bmc, faces=bmc.faces)
    for f in bmc.faces:
        f.smooth = False
        for l in f.loops:
            l[uvl].uv = uv_of(*l.vert.co, base)
    me = bpy.data.meshes.new(name); bmc.to_mesh(me); bmc.free()
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    return ob

def make_box(name, cx, cy, sx, sy, z0, z1, angle, base):
    bmc = bmesh.new()
    uvl = bmc.loops.layers.uv.new("UVMap")
    bmesh.ops.create_cube(bmc, size=1.0)
    ca, sa = math.cos(angle), math.sin(angle)
    for v in bmc.verts:
        x = v.co.x * sx; y = v.co.y * sy; z = (z0 + z1) / 2 + v.co.z * (z1 - z0)
        # сужение к концам — щепа, а не брусок
        x *= (1.0 - 1.6 * abs(v.co.y)) if abs(v.co.y) > 0.2 else 1.0
        v.co = Vector((cx + x * ca - y * sa, cy + x * sa + y * ca, z))
    for f in bmc.faces:
        f.smooth = False
        for l in f.loops:
            l[uvl].uv = uv_of(*l.vert.co, base)
    me = bpy.data.meshes.new(name); bmc.to_mesh(me); bmc.free()
    ob = bpy.data.objects.new(name, me); coll.objects.link(ob)
    return ob

def boolean(target, cutter, op):
    m = target.modifiers.new("b", 'BOOLEAN')
    m.operation = op; m.object = cutter; m.solver = 'EXACT'
    bpy.context.view_layer.objects.active = target
    for o in bpy.context.selected_objects: o.select_set(False)
    target.select_set(True)
    bpy.ops.object.modifier_apply(modifier="b")

def volume(ob):
    b = bmesh.new(); b.from_mesh(ob.data)
    v = b.calc_volume() if len(b.faces) else 0.0
    b.free(); return abs(v)

pieces = [whole]
splinters = []
sp_index = 1
for gname, (ids, frac) in groups.items():
    xmin = min(p[1] for p in planks if p[0] in ids); xmax = max(p[2] for p in planks if p[0] in ids)
    edges = sorted(p[1] for p in planks if p[0] in ids)[1:]
    base = H * frac
    lower = make_obj(gname + "_Low", ids)
    upper = make_obj(gname + "_High", ids)
    cutter = make_cutter(gname + "_Cut", xmin - 1, xmax + 1, base, edges)
    boolean(lower, cutter, 'INTERSECT')
    boolean(upper, cutter, 'DIFFERENCE')
    bpy.data.objects.remove(cutter)
    # щепки: тонкие длинные осколки у излома, по одной-две с каждой стороны
    made = 0; tries = 0
    while made < 3 and tries < 80:
        tries += 1
        src_piece = lower if made % 2 == 0 else upper
        cx = random.uniform(xmin + 2, xmax - 2)
        cy = base + (random.uniform(0, 10) if src_piece is lower else random.uniform(-10, 0))
        sx = random.uniform(2.2, 4.0); sy = random.uniform(14, 30)
        side = random.choice([0, 1])
        th = random.uniform(2.5, 5.0)
        z0, z1 = (-11.4, -11.4 + th) if side == 0 else (0.2 - th, 0.2)
        box = make_box("tmpbox", cx, cy, sx, sy, z0, z1, math.radians(random.uniform(-6, 6)), base)
        sp = src_piece.copy(); sp.data = src_piece.data.copy(); coll.objects.link(sp)
        boolean(sp, box, 'INTERSECT')
        v = volume(sp)
        if v < 15.0 or len(sp.data.polygons) < 8:
            bpy.data.objects.remove(sp); bpy.data.objects.remove(box); continue
        boolean(src_piece, box, 'DIFFERENCE')
        bpy.data.objects.remove(box)
        sp.name = "Splinter_%02d" % sp_index; sp.data.name = sp.name
        sp_index += 1; made += 1
        splinters.append(sp)
    pieces += [lower, upper]

for ob in pieces + splinters:
    b = bmesh.new(); b.from_mesh(ob.data)
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=0.001)
    b.to_mesh(ob.data); b.free()

# --- выгрузка для Unity: позиции в см данных меша, нормали углов, UV ---
result = []
for ob in pieces + splinters:
    me = ob.data
    me.calc_loop_triangles()
    uvl = me.uv_layers.active.data if me.uv_layers.active else None
    cn = me.corner_normals
    verts = {}; vlist = []; tris = []
    for lt in me.loop_triangles:
        idx = []
        for li in lt.loops:
            co = me.vertices[me.loops[li].vertex_index].co
            n = cn[li].vector
            uv = uvl[li].uv if uvl else (0, 0)
            key = (round(co.x, 4), round(co.y, 4), round(co.z, 4), round(n.x, 3), round(n.y, 3), round(n.z, 3), round(uv[0], 5), round(uv[1], 5))
            if key not in verts:
                verts[key] = len(vlist); vlist.append(key)
            idx.append(verts[key])
        tris.append(idx)
    flat = [c for t in tris for c in t]
    result.append({"name": ob.name, "v": [list(k) for k in vlist], "t": flat})
    print("PIECE", ob.name, "tris", len(tris), "verts", len(vlist), "dims", tuple(round(d, 1) for d in ob.dimensions), "vol", round(volume(ob), 1))
total = sum(volume(o) for o in pieces + splinters)
print("TOTAL vol", round(total, 1))
with open(OUT_DIR + r"\door_pieces.json", "w") as f:
    json.dump(result, f)

# --- превью: в сборе и вразнос ---
img = bpy.data.images.load(TEX)
mat = src_me.materials[0]
mat.use_nodes = True
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img; nt.nodes.active = tn
for n in list(nt.nodes):
    if n.type == "TEX_IMAGE" and n is not tn: nt.nodes.remove(n)
nt.links.new(tn.outputs[0], bsdf.inputs[0])
for ob in pieces + splinters:
    if not ob.data.materials: ob.data.materials.append(mat)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.scale = (0.01, 0.01, 0.01)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=OUT_DIR + r"\SM_EntryDoor_Fractured.blend")

sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE'
sc.render.resolution_x = 900; sc.render.resolution_y = 1000
cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data); coll.objects.link(cam)
sc.camera = cam
def shot(path, loc, target):
    cam.location = loc
    d = Vector(target) - Vector(loc)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
shot(OUT_DIR + r"\preview_whole.png", (0.5, -3.2, 1.6), (0.5, 0, 0.95))
shot(OUT_DIR + r"\preview_back.png", (0.9, 3.0, 1.4), (0.5, 0, 0.95))
# вразнос
for ob in pieces + splinters:
    c = sum((ob.matrix_world @ Vector(b) for b in ob.bound_box), Vector()) / 8
    off = Vector((c.x - 0.5, 0, c.z - 0.95)) * 0.6
    if ob.name.startswith("Splinter"): off += Vector((0, -0.35, 0))
    ob.location += off
shot(OUT_DIR + r"\preview_exploded.png", (0.5, -3.6, 1.6), (0.5, 0, 0.95))
