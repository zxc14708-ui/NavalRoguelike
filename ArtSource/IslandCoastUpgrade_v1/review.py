"""Render original/updated shore silhouettes and verify exported geometry."""
from pathlib import Path
import json
import math
import bpy
from mathutils import Vector

out = Path(__file__).resolve().parent
root_dir = out.parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x = 1500
scene.render.resolution_y = 1000
scene.render.resolution_percentage = 100
scene.display.shading.color_type = 'MATERIAL'
scene.display.shading.light = 'STUDIO'
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.display.shading.background_type = 'WORLD'
scene.world = bpy.data.worlds.new('Sea backdrop')
scene.world.color = (.035, .11, .14)
report = []
for row in range(2):
    for col, size in enumerate(('S', 'M', 'L')):
        name = 'MIL_Island_' + size + '.fbx'
        path = out/'Originals'/name if row == 0 else root_dir/'Assets/_Game/Resources/Environment/Military'/name
        bpy.ops.import_scene.fbx(filepath=str(path))
        objects = list(bpy.context.selected_objects)
        root = next(o for o in objects if o.parent is None)
        pts = [o.matrix_world @ v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
        bounds = [(min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(3)]
        assert all(math.isfinite(n) for pair in bounds for n in pair)
        assert bounds[2][1] - bounds[2][0] < 10, (name, bounds)
        root.location += Vector(((col-1)*110, (0.5-row)*95, 0))
        report.append({'file': name, 'updated': bool(row), 'bounds': bounds,
                       'vertices': len(pts)})
camera_data = bpy.data.cameras.new('Review')
camera = bpy.data.objects.new('Review', camera_data)
scene.collection.objects.link(camera)
camera.location = (0, -150, 320)
camera.rotation_euler = (Vector((0,0,0))-camera.location).to_track_quat('-Z','Y').to_euler()
camera_data.type = 'ORTHO'
camera_data.ortho_scale = 370
scene.camera = camera
scene.view_settings.view_transform = 'Standard'
scene.render.filepath = str(out/'Coast_Before_After.png')
bpy.ops.render.render(write_still=True)
(out/'geometry-report.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
