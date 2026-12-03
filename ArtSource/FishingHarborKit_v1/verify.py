"""Validate the delivered Blender file and round-trip the seven exported models."""
import json
from pathlib import Path
import re

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
manifest = json.loads((HERE/'manifest.json').read_text(encoding='utf-8'))

for name, spec in manifest.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(HERE/'Models'/(name+'.fbx')))
    objects = list(bpy.context.selected_objects)
    root, = (obj for obj in objects if obj.parent is None)
    assert root.name == name and root.location.length < .001
    assert all(abs(value-1)<.001 for value in root.scale), (name,tuple(root.scale))
    meshes = [obj for obj in objects if obj.type == 'MESH']
    actual_triangles = sum(len(face.vertices)-2 for obj in meshes for face in obj.data.polygons)
    assert actual_triangles == spec['triangles'], (name,actual_triangles)
    points = [obj.matrix_world @ vert.co for obj in meshes for vert in obj.data.vertices]
    for axis, expected in enumerate(spec['bounds_xyz_m']):
        actual = (min(v[axis] for v in points),max(v[axis] for v in points))
        assert all(abs(a-b)<.002 for a,b in zip(expected,actual)), (name,axis,actual,expected)
    materials = {re.sub(r'\.\d{3}$','',mat.name) for obj in meshes for mat in obj.data.materials}
    assert materials == set(spec['materials']), (name,materials)
    for socket,coord in spec['sockets_blender_xyz_m'].items():
        transform, = (obj.matrix_world for obj in objects if obj.name == socket)
        assert (transform.translation-Vector(coord)).length < .002, (name,socket)
    print(f'PASS {name} | {actual_triangles} triangles | {len(materials)} materials | {len(spec["sockets_blender_xyz_m"])} sockets')

bpy.ops.wm.open_mainfile(filepath=str(HERE/'FishingHarbor_Layouts.blend'))
references = {
    'A': {'ENV_FishQuay_12m','ENV_FishLandingShed','ENV_DiscardedFishingNets','ENV_TimberFishCrates',
          'Existing breakwater','Existing fishing boat'},
    'B': {'ENV_FishQuay_12m','ENV_DiscardedFishingNets','ENV_TimberFishCrates',
          'Existing breakwater','Existing fishing boat'},
    'C': {'ENV_FishQuay_12m','ENV_FishSlipway','ENV_DiscardedFishingNets','ENV_TimberFishCrates',
          'Existing breakwater','Existing fishing boat'},
}
for label, names in references.items():
    scene, = (s for s in bpy.data.scenes if s.name.startswith(label+'  '))
    instances = {obj.instance_collection.name for obj in scene.objects if obj.instance_collection}
    assert names <= instances and scene.camera, (scene.name, names-instances)
    print(f'PASS {scene.name} | {len(instances)} referenced asset types')
    if label == 'B':
        assert 'ENV_FishPier_8m' not in instances
        bpy.context.window.scene = scene
        bpy.context.view_layer.update()
        # The approach between X -5 and +11 remains clear from open sea to the mouth.
        for item in bpy.context.evaluated_depsgraph_get().object_instances:
            if not item.is_instance or item.object.type != 'MESH':
                continue
            points = [item.matrix_world @ Vector(p) for p in item.object.bound_box]
            crosses_x = min(p.x for p in points) < 11 and max(p.x for p in points) > -5
            crosses_y = min(p.y for p in points) < -10.6 and max(p.y for p in points) > -20
            assert not (crosses_x and crosses_y), item.object.name
        print('PASS B harbor entrance | 16 m unobstructed approach')
