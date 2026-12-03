"""Build the harbor examples. Arguments after -- are the two upstream checkout paths."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

out = Path(__file__).resolve().parent
skills, studio = map(Path, sys.argv[sys.argv.index("--") + 1:])
sys.path.insert(0, str(skills / "skills/blender-export-pipelines/scripts"))
sys.path.insert(0, str(studio))
import export_asset
from studio_import import validate_glb

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
palette = {}
for name, rgb in {
    "Gunmetal": (.07, .10, .12), "Deck Grey": (.27, .33, .34),
    "Warning Yellow": (.97, .55, .035), "Rescue orange red": (.92, .10, .025),
    "Medical White": (.88, .91, .86), "Naval Blue Grey": (.12, .23, .30),
}.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (*rgb, 1)
    palette[name] = mat

def finish(material):
    bpy.context.object.data.materials.append(palette[material])

def box(pos, size, material):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bevel = obj.modifiers.new("Cast edges", "BEVEL")
    bevel.width = min(size) * .10
    bevel.segments = 1
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    finish(material)

def drum(pos, radius, depth, material, horizontal=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=radius, depth=depth,
        location=pos, rotation=(0, math.pi / 2 if horizontal else 0, 0))
    finish(material)

def bollard():
    box((0, 0, .08), (1.6, .76, .16), "Deck Grey")
    for x in (-.46, .46):
        drum((x, 0, .40), .21, .52, "Gunmetal")
        drum((x, 0, .66), .27, .10, "Warning Yellow")
    for x in (-.64, .64):
        for y in (-.26, .26):
            drum((x, y, .18), .045, .04, "Gunmetal")

def reel():
    for x in (-.58, .58):
        box((x, 0, .09), (.25, 1.18, .18), "Naval Blue Grey")
        box((x, 0, .47), (.15, .33, .78), "Naval Blue Grey")
        drum((x, 0, .80), .15, .28, "Warning Yellow", True)
    for x in (-.45, .45):
        drum((x, 0, .8), .60, .08, "Deck Grey", True)
    for i in range(10):
        drum(((i - 4.5) * .084, 0, .8), .46, .079, "Gunmetal", True)

def rescue():
    box((0, 0, .07), (.85, .58, .14), "Deck Grey")
    box((0, 0, .93), (.16, .16, 1.68), "Naval Blue Grey")
    box((0, 0, 1.32), (.96, .14, 1.03), "Naval Blue Grey")
    bpy.ops.mesh.primitive_torus_add(major_segments=32, minor_segments=8,
        major_radius=.32, minor_radius=.088, location=(0, -.15, 1.32),
        rotation=(math.pi / 2, 0, 0))
    obj = bpy.context.object
    finish("Rescue orange red")
    obj.data.materials.append(palette["Medical White"])
    for face in obj.data.polygons:
        angle = math.atan2(face.center.y, face.center.x)
        face.material_index = int(abs(math.sin(2 * angle)) < .32)
    box((0, 0, 1.87), (1.08, .32, .07), "Warning Yellow")

assets = []
for name, make in (("DockBollard", bollard), ("CableReel", reel), ("RescueStation", rescue)):
    before = set(bpy.context.scene.objects)
    make()
    parts = set(bpy.context.scene.objects) - before
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = sorted(parts, key=lambda part: part.name)[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.name = name
    for preset, ext in (("unity", "fbx"), ("gltf", "glb")):
        export_asset.run(preset=preset, objects=[name], out=str(out / f"{name}.{ext}"), no_anim=True)
    doc = validate_glb(out / f"{name}.glb")
    assert len(doc["meshes"]) == 1
    assets.append((obj, obj.dimensions.copy(), {m.name for m in obj.data.materials}))

for (obj, _, _), x in zip(assets, (-2, 0, 2)):
    obj.location.x = x
scene = bpy.context.scene
scene.world = bpy.data.worlds.new("Harbor studio")
scene.world.color = (.27, .30, .34)
bpy.ops.object.camera_add(location=(4, -10, 5))
camera = bpy.context.object
camera.rotation_euler = (Vector((0, 0, .8)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera.data.type = "ORTHO"
camera.data.ortho_scale = 6.6
scene.camera = camera
bpy.ops.object.light_add(type="AREA", location=(-3, -5, 7))
light = bpy.context.object
light.rotation_euler = (-light.location).to_track_quat("-Z", "Y").to_euler()
light.data.energy = 750
light.data.shape = "DISK"
light.data.size = 5
scene.render.engine = "CYCLES"
scene.cycles.samples = 12
scene.render.resolution_x, scene.render.resolution_y = 1080, 520
scene.render.resolution_percentage = 100
scene.render.filepath = "//preview.png"
bpy.ops.wm.save_as_mainfile(filepath=str(out / "HarborProps.blend"))
bpy.ops.render.render(write_still=True)

expected = [(obj.name, dims, mats) for obj, dims, mats in assets]
for name, dims, mats in expected:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(out / f"{name}.fbx"))
    obj, = bpy.context.scene.objects
    corners = [obj.matrix_world @ Vector(corner) for corner in obj.bound_box]
    size = Vector([max(p[i] for p in corners) - min(p[i] for p in corners) for i in range(3)])
    assert obj.name == name and (size - dims).length < .001, (obj.name, name, size, dims)
    assert obj.location.length < .001 and {m.name for m in obj.data.materials} == mats
    obj.data.calc_loop_triangles()
    print(name, len(obj.data.loop_triangles), "triangles, FBX round trip and Studio GLB passed")
