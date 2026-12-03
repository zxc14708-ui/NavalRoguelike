"""Bake the three concept layouts for optional engine preview.

Run after build.py with Blender --background --python export_review.py -- OUTPUT_DIRECTORY.
The result is review geometry. The modular FBXs remain the assets for integration.
"""
from pathlib import Path
import sys

import bpy

HERE = Path(__file__).resolve().parent
output = Path(sys.argv[sys.argv.index('--')+1]).resolve()
output.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(HERE/'FishingHarbor_Layouts.blend'))
for label in 'ABC':
    source, = (s for s in bpy.data.scenes if s.name.startswith(label+'  '))
    bpy.context.window.scene = source
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bake = []
    for item in depsgraph.object_instances:
        obj = item.object
        if obj.type != 'MESH' or obj.name.startswith(('Harbor water','Streaks on','Preview shallows')):
            continue
        mesh = bpy.data.meshes.new_from_object(obj)
        bake.append((obj.name,mesh,item.matrix_world.copy()))
    target = bpy.data.scenes.new('Unity review '+label)
    target.unit_settings.system = 'METRIC'
    bpy.context.window.scene = target
    for name,mesh,transform in bake:
        obj = bpy.data.objects.new('Review '+name,mesh)
        target.collection.objects.link(obj)
        obj.matrix_world = transform
        obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(output/f'HarborReview_{label}.fbx'),use_selection=True,
        object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',
        bake_anim=False,add_leaf_bones=False,use_triangles=True)
