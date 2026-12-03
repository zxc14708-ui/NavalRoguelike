"""Reimport the four shipped props, verify their scale, and render a review sheet."""
from pathlib import Path
import re
import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
ENV = HERE.parents[1] / 'Assets/_Game/Resources/Environment'
MATERIALS = ENV.parent / 'Islands'
SPECS = (
    ('Props/ENV_CoastSkiff', (-3, 2.8, 0), (1.53, 3.97, .87)),
    ('Props/ENV_FishingWorkyard', (3, 2.8, 0), (2.90, 1.92, 1.76)),
    ('Nature/NAT_ShoreStones', (-3, -2.8, 0), (1.92, 1.34, .47)),
    ('Military/MIL_ServiceStation', (3, -2.8, 0), (2.80, 1.90, 1.54)),
)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
for name, position, target in SPECS:
    bpy.ops.import_scene.fbx(filepath=str(ENV / (name + '.fbx')))
    imported = list(bpy.context.selected_objects)
    root = next(obj for obj in imported if obj.parent is None)
    points = [obj.matrix_world @ vert.co for obj in imported if obj.type == 'MESH' for vert in obj.data.vertices]
    assert points, name
    size = [max(p[i] for p in points)-min(p[i] for p in points) for i in range(3)]
    assert all(abs(a-b) < .03 for a,b in zip(size,target)), (name,size,target)
    assert root.location.length < .005, (name, root.location)
    assert all(abs(scale-1) < .005 for scale in root.scale), (name, root.scale)
    materials = {mat for obj in imported if obj.type == 'MESH' for mat in obj.data.materials}
    assert len(materials) >= 2, name
    for mat in materials:
        source = MATERIALS / (mat.name.split('.')[0] + '.mat')
        rgba = re.search(r'_BaseColor: \{r: (.*?), g: (.*?), b: (.*?), a: (.*?)\}', source.read_text(encoding='utf-8'))
        mat.diffuse_color = tuple(float(v) for v in rgba.groups())
    root.location += Vector(position)
    print(f'{name}: {tuple(round(v, 2) for v in size)}', flush=True)

data = bpy.data.cameras.new('Prop review camera')
cam = bpy.data.objects.new(data.name, data)
scene.collection.objects.link(cam)
cam.location = (0, -10.5, 13)
cam.rotation_euler = (-cam.location).to_track_quat('-Z','Y').to_euler()
data.type = 'ORTHO'
data.ortho_scale = 11.8
scene.camera = cam
scene.render.engine = 'BLENDER_WORKBENCH'
scene.render.resolution_x, scene.render.resolution_y = 1152, 960
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = 'Standard'
scene.display.shading.color_type = 'MATERIAL'
scene.display.shading.show_cavity = True
scene.display.shading.background_type = 'WORLD'
scene.world = bpy.data.worlds.new('Coastal slate')
scene.world.color = (.038, .085, .10)
scene.render.filepath = str(HERE/'Coastal_Props.png')
bpy.ops.render.render(write_still=True)
