"""Build the coastal and enemy harbor props. Pass the blender-skills checkout after --."""
import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

SOURCE = Path(__file__).resolve().parent
RESOURCES = SOURCE.parents[1] / "Assets/_Game/Resources/Environment"
sys.path.insert(0, str(Path(sys.argv[sys.argv.index("--") + 1]) / "skills/blender-export-pipelines/scripts"))
import export_asset

PALETTE = {
    "MAT_IslandCliff": (.35, .28, .22), "MAT_IslandRock": (.22, .25, .26),
    "MAT_IslandSand": (.61, .48, .30), "MAT_IslandTree": (.12, .24, .11),
    "MAT_IslandGrass": (.29, .38, .14),
    "HB_concrete": (.40, .41, .38), "HB_concrete_light": (.64, .63, .57),
    "HB_steel_dark": (.10, .14, .16), "HB_safety_yellow": (.87, .62, .07),
    "HB_box_orange": (.57, .24, .095), "HB_rubber": (.045, .054, .049),
}


def mesh(name, vertices, faces, colors):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    for material in dict.fromkeys(colors):
        data.materials.append(bpy.data.materials[material])
    for face, material in zip(data.polygons, colors):
        face.material_index = data.materials.find(material)
    edit = bmesh.new()
    edit.from_mesh(data)
    bmesh.ops.recalc_face_normals(edit, faces=list(edit.faces))
    edit.to_mesh(data)
    edit.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def box(position, size, material, bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=position)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(bpy.data.materials[material])
    if bevel:
        modifier = obj.modifiers.new("Chamfer", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1
        bpy.ops.object.modifier_apply(modifier=modifier.name)


def tube(start, end, radius, end_radius, material, sides=10):
    start, end = Vector(start), Vector(end)
    axis = end - start
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=radius, radius2=end_radius,
        depth=axis.length, location=(start + end) / 2)
    obj = bpy.context.object
    obj.rotation_euler = axis.to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(bpy.data.materials[material])


def rock(rng, x, y, width, depth, height, layered):
    sides = 7
    angle = rng.uniform(0, math.tau)
    base = [(math.cos(angle + math.tau * i / sides) * rng.uniform(.74, 1.0),
             math.sin(angle + math.tau * i / sides) * rng.uniform(.74, 1.0)) for i in range(sides)]
    levels = [(1, -.24), (1.03, .19), (.91, .27), (.79, .66), (.68, .78), (.49, 1)]
    if not layered:
        levels = [(1, -.24), (1.03, .22), (.75, .78), (.44, 1)]
    lean = rng.uniform(-.32, .32)
    vertices = []
    for scale, z in levels:
        vertices.extend((x + width * (u * scale + lean * z), y + depth * (v * scale + .10 * z),
                         height * (z + .14 * u + rng.uniform(-.045, .045))) for u, v in base)
    faces = [tuple(reversed(range(sides)))]
    colors = ["MAT_IslandRock"]
    for row in range(len(levels) - 1):
        for i in range(sides):
            a, b = row * sides + i, row * sides + (i + 1) % sides
            faces.extend(((a, b, b + sides), (a, b + sides, a + sides)))
            color = ("MAT_IslandCliff" if row == 0 or (layered and row in (1, 3)) else "MAT_IslandRock")
            colors.extend((color, color))
    faces.append(tuple(range(len(vertices) - sides, len(vertices))))
    colors.append("MAT_IslandCliff" if layered else "MAT_IslandRock")
    mesh("Weathered rock", vertices, faces, colors)


def ledges(rng):
    for x, y, w, d, h in [(-.5, .18, .78, .49, .83), (.35, -.09, .59, .48, .57),
                           (.91, .2, .25, .22, .23), (-1.1, -.38, .25, .2, .24)]:
        rock(rng, x, y, w, d, h, True)


def boulders(rng):
    for x, y, w, d, h in [(-.4, .1, .66, .54, 1.10), (.41, -.1, .39, .38, .53),
                           (.78, .22, .22, .22, .24), (-.62, -.5, .25, .19, .24)]:
        rock(rng, x, y, w, d, h, False)


def grasses(rng):
    vertices, faces, colors = [], [], []
    for x, y, size, count in [(-.35, .13, 1.0, 13), (.13, -.14, .86, 11),
                              (.47, .16, .64, 8), (-.04, .32, .72, 8)]:
        for blade in range(count):
            angle = rng.uniform(0, math.tau)
            direction = Vector((math.cos(angle), math.sin(angle), 0))
            side = Vector((-direction.y, direction.x, 0))
            start = Vector((x, y, -.13)) + direction * rng.uniform(.015, .18)
            height = size * rng.uniform(.27, .68)
            bend = (direction * rng.uniform(.35, .9) + Vector((.44, .12, 0))) * height
            width = rng.uniform(.012, .034)
            color = "MAT_IslandTree" if blade % 6 == 0 else "MAT_IslandGrass"
            j = len(vertices)
            # A closed, narrow triangular cross-section gives both sides a smooth highlight.
            for t, taper in ((0, .76), (.22, 1), (.46, .84), (.7, .64), (.9, .29)):
                center = start + bend * t**1.85 + Vector((0, 0, height * (1.48 * t - .48 * t * t)))
                across = side.lerp(direction, .26 * t).normalized() * width * taper
                ridge = Vector((-across.y, across.x, 0)) * .28
                vertices.extend((center - across, center + across, center + ridge))
            tip = len(vertices)
            vertices.append(start + bend + Vector((0, 0, height)))
            faces.append((j + 2, j + 1, j))
            for row in range(4):
                a = j + row * 3
                b = a + 3
                for k in range(3):
                    n = (k + 1) % 3
                    faces.append((a + k, a + n, b + n, b + k))
            faces.extend((tip - 3 + k, tip - 3 + (k + 1) % 3, tip) for k in range(3))
            colors.extend([color] * 16)
    obj = mesh("Dune grass", vertices, faces, colors)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True


def driftwood(rng):
    bark = "MAT_IslandCliff"
    tube((-.94, .05, .07), (-.16, -.04, .13), .16, .13, bark, 8)
    tube((-.16, -.04, .13), (.74, .13, .13), .13, .08, bark, 8)
    tube((.74, .13, .13), (.85, .15, .13), .08, .051, "MAT_IslandSand", 8)
    tube((-.53, .01, .14), (-.81, .53, .19), .075, .027, bark, 7)
    tube((.11, .03, .18), (.38, -.36, .39), .079, .036, bark, 7)
    tube((.38, -.36, .39), (.56, -.54, .39), .036, .009, "MAT_IslandSand", 7)
    for i in range(5):
        rock(rng, rng.uniform(-.8, .64), rng.uniform(-.36, .38), .13, .11, .08, False)


def fender(rng):
    concrete, steel, rubber = "HB_concrete", "HB_steel_dark", "HB_rubber"
    box((0, .02, -1.13), (1.48, .37, 2.32), concrete, .055)
    box((0, .27, -1.18), (1.26, .20, 2.18), steel, .04)
    for x in (-.37, .37):
        box((x, .47, -1.17), (.25, .30, 1.99), rubber, .07)
        for z in (-1.91, -.41):
            tube((x, .61, z), (x, .68, z), .059, .059, steel, 8)


def ladder(rng):
    steel, yellow = "HB_steel_dark", "HB_safety_yellow"
    for x in (-.38, .38):
        tube((x, .33, -2.72), (x, .33, .53), .052, .052, steel, 8)
        tube((x, .33, .53), (x, -.32, .53), .052, .052, yellow, 8)
        tube((x, -.32, .53), (x, -.32, -.04), .052, .052, yellow, 8)
        for z in (-2.20, -1.07, -.24):
            tube((x, -.09, z), (x, .34, z), .063, .063, steel, 8)
    for i in range(10):
        z = -2.55 + i * .315
        tube((-.38, .33, z), (.38, .33, z), .029, .029, steel, 8)


def bollard(rng):
    steel, yellow = "HB_steel_dark", "HB_safety_yellow"
    box((0, 0, .07), (1.05, .64, .14), steel, .07)
    tube((0, 0, .11), (0, 0, .51), .22, .17, steel)
    tube((-.38, 0, .52), (.38, 0, .52), .15, .15, steel)
    for x in (-.34, .34):
        tube((x - .047, 0, .52), (x + .047, 0, .52), .155, .155, yellow)
    for x in (-.39, .39):
        tube((x, -.18, .13), (x, -.18, .18), .055, .055, yellow, 8)


def container(rng):
    color, steel, yellow = "HB_box_orange", "HB_steel_dark", "HB_safety_yellow"
    # Floor at z=0, width 2.4, length 6, repeated in 1.3m tiers in the game.
    box((0, 0, .65), (2.29, 5.90, 1.23), color)
    for x in (-1.16, 1.16):
        for z in (.065, 1.235):
            box((x, 0, z), (.077, 6, .13), steel)
        for i in range(15):
            box((x, (i - 7) * .382, .65), (.078, .081, 1.08), color, .023)
        for y in (-2.94, 2.94):
            box((x, y, .65), (.08, .12, 1.30), steel)
    for y in (-2.97, 2.97):
        box((0, y, .65), (.043, .057, 1.11), steel)
        for x in (-.65, .65):
            tube((x, y * 1.011, .19), (x, y * 1.011, 1.11), .029, .029, steel, 6)
        box((.86, y, .91), (.20, .064, .16), yellow)


def tank(rng):
    steel, light, yellow = "HB_steel_dark", "HB_concrete_light", "HB_safety_yellow"
    tube((0, 0, 0), (0, 0, .24), 3.45, 3.45, "HB_concrete", 24)
    tube((0, 0, .24), (0, 0, 4.87), 3.16, 3.16, light, 24)
    tube((0, 0, 4.87), (0, 0, 5.43), 3.16, 1.92, light, 24)
    for z in (.37, 2.42, 4.79):
        tube((0, 0, z), (0, 0, z + .10), 3.19, 3.19, steel, 24)
    for x in (-.28, .28):
        tube((x, 3.21, .27), (x, 3.21, 4.99), .048, .048, steel, 8)
    for i in range(12):
        z = .42 + i * .387
        tube((-.28, 3.21, z), (.28, 3.21, z), .034, .034, yellow, 8)
    box((0, 2.82, 4.89), (1.11, .99, .12), steel)
    tube((0, 1.02, 5.42), (0, 1.02, 5.75), .33, .29, steel)
    tube((-2.0, 2.41, .62), (-2.0, 3.7, .62), .17, .17, yellow)
    tube((-2.0, 3.7, .62), (-2.0, 3.7, .08), .17, .17, steel)


def cable_and_crates(rng):
    steel, orange, yellow = "HB_steel_dark", "HB_box_orange", "HB_safety_yellow"
    for x in (-.73, .69):
        for y in (-.53, .19):
            box((x, y, .06), (.92, .14, .12), steel)
    box((-.73, -.17, .18), (.97, .88, .12), steel)
    for x, y, z, width in [(-.86, -.24, .41, .74), (-.56, .10, .80, .52), (-1.21, .23, .32, .34)]:
        box((x, y, z), (width, .54, .44), orange, .045)
        for dx in (-.27, .27):
            box((x + width * dx, y, z), (.07, .569, .459), steel)
    box((.8, -.12, .17), (1.25, .93, .18), steel)
    for x in (.32, 1.28):
        tube((x - .055, -.12, .69), (x + .055, -.12, .69), .48, .48, yellow, 16)
    tube((.32, -.12, .69), (1.28, -.12, .69), .34, .34, steel, 16)


ASSETS = [
    ("Nature", "NAT_TidalLedges", ledges, 0, 0),
    ("Nature", "NAT_WaveBoulders", boulders, 3.2, 0),
    ("Nature", "NAT_DuneGrass", grasses, 0, 2.65),
    ("Nature", "NAT_TangledDriftwood", driftwood, 3.2, 2.65),
    ("Military", "MIL_QuayFender", fender, -6.3, 0),
    ("Military", "MIL_QuayLadder", ladder, -4.1, 0),
    ("Military", "MIL_MooringBitt", bollard, 1.2, -2.65),
    ("Military", "MIL_RibbedContainer", container, -.4, 2.5),
    ("Military", "MIL_PipedTank", tank, 5.7, 1.9),
    ("Military", "MIL_DockStores", cable_and_crates, -2.1, -2.9),
]


def render(name, objects, target, offset, width):
    for obj in bpy.context.scene.objects:
        if obj.type == "MESH":
            obj.hide_render = obj not in objects
    scene = bpy.context.scene
    scene.camera.location = Vector(target) + Vector(offset)
    scene.camera.rotation_euler = (-Vector(offset)).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.ortho_scale = width
    scene.render.filepath = str(SOURCE / name)
    bpy.ops.render.render(write_still=True)


def main():
    # Rebuild the whole editable lineup while limiting writes to the requested FBXs.
    requested = set(sys.argv[sys.argv.index("--") + 2:])
    unknown = requested - {asset[1] for asset in ASSETS}
    if unknown:
        raise ValueError(f"Unknown asset names: {sorted(unknown)}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    for name, rgb in PALETTE.items():
        material = bpy.data.materials.new(name)
        material.diffuse_color = (*rgb, 1)
        material.use_nodes = True
        material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*rgb, 1)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    groups = {"Nature": [], "Military": []}
    for i, (folder, name, make, x, y) in enumerate(ASSETS):
        before = set(scene.objects)
        make(random.Random(8419 + i))
        parts = sorted(set(scene.objects) - before, key=lambda obj: obj.name)
        bpy.ops.object.select_all(action="DESELECT")
        for obj in parts:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        obj = bpy.context.object
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        obj.name = name
        obj.data.name = name
        obj.data.calc_loop_triangles()
        assert len(obj.data.loop_triangles) <= 2200
        path = RESOURCES / folder / (name + ".fbx")
        if not requested or name in requested:
            export_asset.run(preset="unity", objects=[name], out=str(path), no_anim=True)
            before_import = set(scene.objects)
            bpy.ops.import_scene.fbx(filepath=str(path))
            imported, = set(scene.objects) - before_import
            corners = [imported.matrix_world @ Vector(v) for v in imported.bound_box]
            size = Vector([max(p[k] for p in corners) - min(p[k] for p in corners) for k in range(3)])
            assert (size - obj.dimensions).length < .001 and imported.location.length < .001
            assert len(imported.data.materials) == len(obj.data.materials)
            bpy.data.objects.remove(imported, do_unlink=True)
            print(f"{name}: {len(obj.data.loop_triangles)} triangles")
        obj.location = (x + (15 if folder == "Military" else 0), y, 0)
        if name in ("MIL_QuayFender", "MIL_QuayLadder", "MIL_PipedTank"):
            obj.rotation_euler.z = math.pi
        if name in ("MIL_QuayFender", "MIL_QuayLadder"):
            obj.location.z = 2.75
        if name == "MIL_RibbedContainer":
            obj.rotation_euler.z = math.pi / 3
        groups[folder].append(obj)
    scene.world = bpy.data.worlds.new("Daylight")
    scene.world.color = (.30, .33, .39)
    bpy.ops.object.camera_add()
    scene.camera = bpy.context.object
    scene.camera.data.type = "ORTHO"
    bpy.ops.object.light_add(type="SUN", rotation=(.64, -.36, -.24))
    bpy.context.object.data.energy = 2.5
    bpy.context.object.data.angle = .20
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.render.resolution_x, scene.render.resolution_y = 1280, 760
    scene.render.resolution_percentage = 100
    render("CoastalProps.png", groups["Nature"], (1.6, 1.25, .1), (3, -8, 5.4), 7.2)
    if not requested or any(folder == "Military" and name in requested for folder, name, *_ in ASSETS):
        render("EnemyHarborProps.png", groups["Military"], (16, .7, 1.95), (2, -15, 9), 18.2)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / "CoastAndEnemyHarbor.blend"))


if __name__ == "__main__":
    main()
