"""Round legacy construction-island outlines; keep height and material seams intact.

Run with Blender --background --python this_file. Originals are retained so rebuilds
are idempotent and the original FBX transforms, sockets and material names survive.
"""
from pathlib import Path
import math
import shutil
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[1]
SOURCE = OUT / 'Originals'
SOURCE.mkdir(exist_ok=True)
targets = sorted((ROOT / 'Assets/_Game/Resources/Environment/Military').glob('MIL_Island_*.fbx'))
targets += [ROOT / 'Assets/_Game/Resources/Environment/Nature/NAT_IsletBase.fbx']
for target in targets:
    original = SOURCE / target.name
    if not original.exists():
        shutil.copy2(target, original)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(original))
    objects = list(bpy.context.selected_objects)
    meshes = [o for o in objects if o.type == 'MESH']
    # FBX root may contain the legacy axis conversion. Work in root coordinates.
    root = next(o for o in objects if o.parent is None)
    inv_root = root.matrix_world.inverted()
    points = [inv_root @ o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    # Imported source uses Blender Z for height.
    ax = max(abs(p.x) for p in points)
    ay = max(abs(p.y) for p in points)
    for obj in meshes:
        matrix = inv_root @ obj.matrix_world
        inverse = matrix.inverted()
        for vertex in obj.data.vertices:
            p = matrix @ vertex.co
            u, v = p.x / ax, p.y / ay
            angle = math.atan2(v, u)
            # Continuous square-to-disc mapping softens straight grass/beach edges.
            # Mild lobes create unequal coves without changing any ground heights.
            x = p.x * math.sqrt(max(.5, 1 - .5*v*v))
            y = p.y * math.sqrt(max(.5, 1 - .5*u*u))
            lobe = 1 + .035*math.sin(3*angle+.7) + .022*math.sin(5*angle-1.1)
            p.x = (p.x*.35 + x*.65) * lobe
            p.y = (p.y*.35 + y*.65) * lobe
            vertex.co = inverse @ p
        obj.data.update()
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(target), use_selection=True,
        object_types={'EMPTY','MESH'}, add_leaf_bones=False, bake_anim=False,
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True)
    print('COAST_UPGRADED', target.name, flush=True)
