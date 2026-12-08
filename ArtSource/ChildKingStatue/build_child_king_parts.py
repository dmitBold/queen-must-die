# Разрезает childKing.fbx на детали для сборки статуи ребёнка-короля: тело без головы, шею (сокет головы)
# и голову. Трон, руки и меч остаются как в исходнике, материалы и развёртка — исходные.
# Запуск: blender -b --factory-startup --python build_child_king_parts.py
# Результат: Assets/Visual/3D models/childKing_parts.fbx (иерархия Throne_Combined > neck, head, hands, sword
# в той же системе координат, что и childKing.fbx, чтобы меши подменялись в префабе без сдвига).
import bpy, bmesh, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Visual", "3D models"))
SRC = os.path.join(MODELS, "childKing.fbx")
OUT = os.path.join(MODELS, "childKing_parts.fbx")

NECK_SEARCH = (0.36, 0.50)  # где искать самое узкое место шеи мальчика (мировая высота после импорта)
NECK_BAND = 0.06            # высота полосы шеи под срезом, которая подсвечивается как сокет

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.import_scene.fbx(filepath=SRC)
for o in list(bpy.data.objects):
    if o.type != "MESH" or o.name.startswith("Cube"):
        bpy.data.objects.remove(o)
throne = bpy.data.objects["Throne_Combined"]
boy_idx = [i for i, m in enumerate(throne.data.materials) if m and m.name == "Boy"][0]
M = throne.matrix_world.copy()


def to_world(o):
    o.data.transform(M)


def to_local(o):
    o.data.transform(M.inverted())


def narrowest(o):
    # Самое узкое горизонтальное сечение детали Boy — шея.
    ps = [o.data.vertices[i].co for p in o.data.polygons if p.material_index == boy_idx for i in p.vertices]
    best = None; z = NECK_SEARCH[0]
    while z < NECK_SEARCH[1]:
        s = [p for p in ps if z <= p.z < z + 0.01]
        if len(s) > 8:
            a = (max(p.x for p in s) - min(p.x for p in s)) * (max(p.y for p in s) - min(p.y for p in s))
            if best is None or a < best[1]:
                best = (z + 0.005, a)
        z += 0.01
    return best[0]


def copy_obj(o, name):
    n = o.copy(); n.data = o.data.copy(); n.name = n.data.name = name
    bpy.context.scene.collection.objects.link(n)
    return n


def keep(o, pred):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not pred(f)], context="FACES")
    bm.to_mesh(o.data); bm.free()


def bisect(o, z, keep_above, cap):
    # Срез только по детали Boy: трон и руки рядом со срезом не задеваются.
    bm = bmesh.new(); bm.from_mesh(o.data)
    geom = [f for f in bm.faces if f.material_index == boy_idx]
    verts = {v for f in geom for v in f.verts}; edges = {e for f in geom for e in f.edges}
    res = bmesh.ops.bisect_plane(bm, geom=list(verts) + list(edges) + geom, plane_co=(0, 0, z),
                                 plane_no=(0, 0, 1), clear_inner=keep_above, clear_outer=not keep_above)
    if cap:
        ring = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge) and e.is_boundary]
        new = bmesh.ops.holes_fill(bm, edges=ring, sides=0)["faces"]
        for f in new:
            f.material_index = boy_idx
    bm.to_mesh(o.data); bm.free()


to_world(throne)
z_cut = narrowest(throne)
z_band = z_cut - NECK_BAND

boy = copy_obj(throne, "boy_tmp")
keep(boy, lambda f: f.material_index == boy_idx)
# Голова: всё выше среза, снизу закрыта.
head = copy_obj(boy, "head")
bisect(head, z_cut, keep_above=True, cap=True)
# Шея: полоса между z_band и срезом, сверху закрыта; снизу открыта и стыкуется с телом без щели.
neck = copy_obj(boy, "neck")
bisect(neck, z_cut, keep_above=False, cap=True)
bisect(neck, z_band, keep_above=True, cap=False)
# Тело: трон и мальчик ниже полосы шеи.
bisect(throne, z_band, keep_above=False, cap=False)
bpy.data.objects.remove(boy)

for o in (throne, head, neck):
    to_local(o)
# Детали — дочерние Throne_Combined в его системе координат; опорная точка головы и шеи — центр среза.
for o in (head, neck):
    vs = [M @ v.co for v in o.data.vertices]
    c = sum(vs, Vector()) / len(vs)
    pivot = M.inverted() @ Vector((c.x, c.y, z_cut))
    o.data.transform(Matrix.Translation(-pivot))
    o.parent = throne
    o.matrix_parent_inverse = Matrix()
    o.matrix_basis = Matrix.Translation(pivot)
    print(o.name, "verts", len(o.data.vertices), "pivot(local)", tuple(round(x, 4) for x in pivot))
print("neck cut z(world)", round(z_cut, 4), "band", round(z_band, 4))

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"MESH"},
                         apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
                         bake_space_transform=False, axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", use_mesh_modifiers=False, add_leaf_bones=False,
                         path_mode="STRIP", embed_textures=False)
