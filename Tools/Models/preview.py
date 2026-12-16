# 내보낸 FBX 를 텍스처를 입혀 한 장 그려 본다(확인용):
#   blender -b --factory-startup --python Tools/Models/preview.py -- <모델.fbx> <out.png> <Tex 폴더> [방위각] [거리]
import bpy, sys, os, math
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; fbx, out, tex = a[0], a[1], a[2]; az = float(a[3]) if len(a) > 3 else -60; dist = float(a[4]) if len(a) > 4 else 0
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
bpy.ops.import_scene.fbx(filepath=fbx)
COL = {'paint': (0.55, 0.08, 0.08), 'cglass': (0.08, 0.1, 0.12), 'trim': (0.06, 0.06, 0.07), 'tire': (0.03, 0.03, 0.03), 'rim': (0.7, 0.72, 0.75), 'chrome': (0.8, 0.8, 0.8), 'headlamp': (0.9, 0.9, 0.85), 'taillamp': (0.6, 0.05, 0.05), 'lampoff': (0.8, 0.4, 0.1), 'plate': (0.95, 0.95, 0.95), 'cargo': (0.2, 0.35, 0.7), 'frame': (0.2, 0.22, 0.24), 'shadow': (0.05, 0.05, 0.05), 'tc_glass': (0.22, 0.36, 0.36), 'shutter': (0.35, 0.36, 0.38), 'roof': (0.5, 0.5, 0.5), 'steel': (0.6, 0.6, 0.62), 'roofgreen': (0.25, 0.55, 0.45),
       'housing': (0.05, 0.05, 0.05), 'lens': (0.9, 0.2, 0.1), 'glass': (0.6, 0.7, 0.75), 'glass_lit': (1, 1, 0.9), 'fence': (0.8, 0.8, 0.8), 'reflector': (1, 0.8, 0), 'stainless': (0.8, 0.8, 0.8), 'wood': (0.5, 0.33, 0.2), 'galv': (0.7, 0.7, 0.7)}
TEX = {'tc_panel': 'tc_panel.png', 'tc_curtain': 'tc_curtain.png', 'tc_sign': 'tc_sign.png', 'tc_plate': 'tc_plate.png', 'sign50': 'sign50.png', 'signbus': 'signbus.png'}
for o in bpy.context.scene.objects:
    if o.type != 'MESH': continue
    m = o.name.split('__')[-1].split('.')[0]; mat = bpy.data.materials.new(m); mat.use_nodes = True; bsdf = mat.node_tree.nodes['Principled BSDF']
    if m in TEX and os.path.exists(os.path.join(tex, TEX[m])):
        t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(tex, TEX[m])); mat.node_tree.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    else: bsdf.inputs['Base Color'].default_value = (*COL.get(m, (0.7, 0.7, 0.7)), 1)
    o.data.materials.clear(); o.data.materials.append(mat)
mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
for o in bpy.context.scene.objects:
    if o.type == 'MESH':
        for c in o.bound_box: w = o.matrix_world @ Vector(c); mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
cen = (mn + mx) / 2; r = (mx - mn).length * 0.75 + dist
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); bpy.context.collection.objects.link(cam); bpy.context.scene.camera = cam
# 정면은 Blender -Y (FBX 를 다시 들여오면 축이 그대로 돌아온다)
ang = math.radians(az); cam.location = cen + Vector((math.sin(ang) * r, -math.cos(ang) * r, r * 0.25)); cam.rotation_euler = (cen - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 35
sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); bpy.context.collection.objects.link(sun); sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sun.data.energy = 3
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.55, 0.65, 0.8); sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x = 1200; sc.render.resolution_y = 600; sc.render.filepath = out; bpy.ops.render.render(write_still=True); print('PREVIEW', out)
