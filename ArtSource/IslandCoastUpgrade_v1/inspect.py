from pathlib import Path
import bpy
from mathutils import Vector

out = Path(__file__).resolve().parent
for filename in ['MIL_Island_S.fbx', 'NAT_IsletBase.fbx']:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out/'Originals'/filename))
    root = next(o for o in bpy.context.selected_objects if o.parent is None)
    print('ROOT',filename,root.rotation_euler[:],root.scale[:])
    for o in bpy.context.selected_objects:
        if o.type != 'MESH': continue
        pts=[root.matrix_world.inverted() @ o.matrix_world @ v.co for v in o.data.vertices]
        print(o.name, [(min(p[i] for p in pts),max(p[i] for p in pts)) for i in range(3)])
