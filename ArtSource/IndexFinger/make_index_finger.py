# Указательный палец из среднего (Severed Fingers, CC BY 4.0, Farkas Interactive):
# короче и тоньше, с небольшим изгибом. Запуск: blender -b --python make_index_finger.py -- <MiddleFinger.fbx> <out.fbx> <preview.png>
import bpy, sys, math
src, out, preview = sys.argv[-3:]
LENGTH, GIRTH, BEND_DEG = 0.92, 0.93, 12.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o = bpy.data.objects["MiddleFinger"]
o.name = "IndexFinger"; o.data.name = "IndexFinger"
for v in o.data.vertices:
    v.co.x *= GIRTH; v.co.y *= LENGTH; v.co.z *= GIRTH
bpy.context.view_layer.objects.active = o; o.select_set(True)
m = o.modifiers.new("Bend", 'SIMPLE_DEFORM')
m.deform_method = 'BEND'; m.deform_axis = 'X'; m.angle = math.radians(BEND_DEG)
bpy.ops.object.modifier_apply(modifier="Bend")
me = o.data
ys = [v.co for v in me.vertices]
print("NEW dims", tuple(round(d,4) for d in o.dimensions), "verts", len(me.vertices))
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH'}, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False)

# Превью: средний и указательный рядом.
bpy.ops.import_scene.fbx(filepath=src)
mid = bpy.data.objects["MiddleFinger"]; mid.location.x = -0.04
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'; sc.render.resolution_x = 900; sc.render.resolution_y = 600
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam)
cam_data.type = 'ORTHO'; cam_data.ortho_scale = 0.14
cam.location = (-0.02, -0.4, 0.0); cam.rotation_euler = (math.radians(90), 0, 0)
sc.camera = cam
sc.render.filepath = preview
bpy.ops.render.render(write_still=True)
