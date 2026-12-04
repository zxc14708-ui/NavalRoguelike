"""Build editable visual studies for the four modern starting ships."""
import gzip
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
MODELS = OUT / "Models"
sys.dont_write_bytecode = True
sys.path.insert(0, str(OUT.parent / "ModuleUpgrades"))
from build_module_upgrades import box, cylinder, empty, finish, mat, model_objects

SHIPS = {
    "Patrol": ("GENERAL PATROL", (.055, .52, .47), [(8.55, -8.45, 3.26), (9.65, -9.82, 3.92)]),
    "Command": ("FLEET COMMAND", (.29, .52, .21), [(8.65, -11.90, 3.94), (10.00, -14.22, 4.85)]),
    "Assault": ("FAST ASSAULT", (.90, .37, .095), [(9.10, -8.48, 3.07), (10.50, -9.57, 3.58)]),
    "Missile": ("MISSILE DESTROYER", (.12, .33, .68), [(9.65, -8.64, 3.51), (11.2, -9.94, 4.68)]),
}

DECK = .40
WATER = -.90


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"


def ship_palette(kind):
    return {
        "plate": mat("Naval Blue Grey", (.37, .46, .50), .22),
        "deck": mat("Deck Grey", (.25, .34, .39), .19),
        "hull": mat("MAT_hull_side", (.26, .34, .38), .20),
        "tread": mat("Nonslip deck", (.105, .16, .18), .10),
        "dark": mat("Gunmetal", (.059, .082, .098), .20),
        "glass": mat("Sensor Glass", (.034, .12, .15), .21),
        "white": mat("Medical White", (.84, .90, .88), .08),
        "yellow": mat("Warning Yellow", (.85, .56, .09), .06),
        "accent": mat("Role_" + kind, SHIPS[kind][1], .06),
    }


def reference(kind):
    with gzip.open(OUT / "References" / f"{kind}.json.gz", "rt", encoding="utf-8") as data:
        return json.load(data)


def xyz(value):
    # Swap Unity vertical and longitudinal axes. The source's clockwise winding is retained.
    return value["x"], value["z"], value["y"]


def mesh(name, vertices, faces, materials, slots, root, normals=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    for material in materials:
        data.materials.append(material)
    for polygon, slot in zip(data.polygons, slots):
        polygon.material_index = slot
        polygon.use_smooth = normals is not None
    if normals is not None:
        data.normals_split_custom_set_from_vertices(normals)
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    return obj


def material_from_source(surface):
    color = surface["color"]
    return mat(surface["material"], (color["r"], color["g"], color["b"]))


def add_reference(root, parts, groups):
    """Keep the source bridge and working deck groups recognizable in the drafts."""
    for source_name, entries in groups.items():
        group_parts = [part for part in parts if part["group"] == source_name]
        if not group_parts:
            raise ValueError(source_name)
        source_anchor = Vector(xyz(group_parts[0]["anchor"]))
        for name, target, scale in entries:
            points, normals, faces, slots, mats = [], [], [], [], []
            for part in group_parts:
                start = len(points)
                points.extend(Vector(target) + (Vector(xyz(v)) - source_anchor) * scale for v in part["points"])
                if len(part["normals"]) == len(part["points"]):
                    normals.extend(xyz(v) for v in part["normals"])
                else:
                    normals.extend([(0, 0, 1)] * len(part["points"]))
                for surface in part["surfaces"]:
                    material = material_from_source(surface)
                    if material not in mats:
                        mats.append(material)
                    indices = surface["triangles"]
                    # Flipping the Y/Z axes changes handedness, so flip each indexed triangle too.
                    for k in range(0, len(indices), 3):
                        a, b, c = indices[k:k + 3]
                        faces.append((start + a, start + c, start + b))
                    slots.extend([mats.index(material)] * (len(indices) // 3))
            mesh(name, points, faces, mats, slots, root, normals)


def original(root, parts):
    groups = {}
    for part in parts:
        group = part["group"]
        if group != "EscortFormation_VisualOnly":
            groups[group] = [(group.split("_")[0], xyz(part["anchor"]), 1.0)]
    add_reference(root, parts, groups)


def hull(root, kind, bow, stern, beam, p):
    half = beam / 2
    # Fraction along the hull, maximum half-beam, and rise of the deck at the ends.
    stern_width = .63 if kind == "Assault" else .81 if kind == "Command" else .73
    stations = [(0, stern_width, 0), (.085, .90, 0), (.22, 1.0, 0), (.55, 1.0, 0),
                (.70, .95, 0), (.81, .81, .035), (.90, .57, .105), (.965, .30, .19), (1.0, .04, .285)]
    levels = [(-1.40, .45), (-1.11, .76), (WATER, .93), (-.37, 1.0), (DECK, .94)]
    vertices = []
    for t, width, rise in stations:
        y = stern + (bow - stern) * t
        starboard = [(half * width * mult, y - (rise * (DECK - z) * .77), z + rise) for z, mult in levels]
        vertices.extend([*starboard, *((-x, y, z) for x, y, z in reversed(starboard))])
    span = 2 * len(levels)
    faces, slots = [tuple(range(span)), tuple(reversed(range(len(vertices) - span, len(vertices))))], [0, 0]
    bands = (0, 1, 2, 2, 3, 2, 2, 1, 0, 0)
    for row in range(len(stations) - 1):
        for k in range(span):
            a, b = row * span + k, row * span + (k + 1) % span
            faces.append((a, a + span, b + span, b))
            slots.append(bands[k])
    body = mesh("Hull and continuous deck", vertices, faces, [p["dark"], p["tread"], p["hull"], p["deck"]], slots, root)
    import bmesh
    edit = bmesh.new()
    edit.from_mesh(body.data)
    bmesh.ops.recalc_face_normals(edit, faces=list(edit.faces))
    edit.to_mesh(body.data)
    edit.free()

    for side in (-1, 1):
        box("Deck identification inlay", (side * half * .85, 1.57, DECK + .008), (.071, 1.42, .019), p["accent"], root)
        for y in (-2.0, .1):
            box("Deck service stripe", (side * half * .84, y, DECK + .005), (.041, 1.03, .012), p["deck"], root)
    box("Bow working pad", (0, bow - 1.37, .51), (.93, .82, .075), p["tread"], root, .07)
    cylinder("Bow capstan", (0, bow - 1.39, .64), .145, .206, p["dark"], root, 10)
    for x in (-.28, .28):
        cylinder("Bow bollard", (x, bow - 1.26, .607), .082, .158, p["plate"], root, 8)
    for x in (-half * .56, half * .56):
        cylinder("Stern bollard", (x, stern + .52, .51), .085, .22, p["plate"], root, 8)


def panel(name, root, pos, size, p, color=None):
    box(name, pos, size, p["plate"], root, .045)
    x, y, z = pos
    w, length, h = size
    box(name + " upper panel", (x, y, z + h / 2 + .013), (w * .79, length * .74, .027),
        color or p["deck"], root, .015)


def mast(root, y, z, height, p, top):
    box("Sensor mast pedestal", (0, y, z + height * .43), (.32, .43, height * .88), p["dark"], root, .036)
    box("Sensor mast crown", (0, y, z + height * .86), (.43, .45, .17), p["plate"], root, .028)
    box("Search array", (0, y, z + height), (top, .13, .241), p["plate"], root, .026)
    box("Search array face", (0, y + .078, z + height), (top * .86, .027, .157), p["glass"], root)


def static_module(stem, root, position, scale=1.0):
    """Use previously delivered game-art shapes for the display-only weapons."""
    before = set(bpy.context.scene.objects)
    path = OUT.parent / "BlockSpec_v1" / "Models" / f"{stem}.fbx"
    bpy.ops.import_scene.fbx(filepath=str(path))
    model, = [obj for obj in set(bpy.context.scene.objects) - before if obj.parent is None]
    model.parent = root
    model.location = position
    model.scale = Vector((scale,) * 3)
    return model


def reference_groups(kind, parts, tier):
    dark_y = -6.66 if tier == 2 else -7.55
    groups = {}
    for part in parts:
        name = part["group"]
        _, y, z = xyz(part["anchor"])
        if "함교" in name:
            groups[name] = [("Class bridge", (0, .18 if kind == "Command" else 0, DECK), 1.0)]
        elif kind == "Patrol":
            if "CIWS" in name:
                groups[name] = [("Centerline defense", (0, -4.07 if tier == 2 else -4.30, DECK), 1.0)]
            elif "기관포" in name:
                pos = 4.53 if tier == 2 else 5.20
                groups[name] = [("Patrol gun", (0, pos if y > 0 else -6.39 if tier == 2 else -6.07, z), 1.0)]
        elif kind == "Command":
            if "헬기데크" in name:
                groups[name] = [("Helicopter and landing pad", (0, -9.56 if tier == 2 else -11.34, DECK + .12), 1.0)]
            elif "기관포" in name and y > 0:
                groups[name] = [("Bow escort gun", (0, 4.74 if tier == 2 else 5.30, z), 1.0)]
            elif "CIWS" in name:
                groups[name] = [("Point defense", (0, -3.99, DECK), .88)] if tier == 2 else [
                    ("Port point defense", (-1.35, -3.63, DECK), .83),
                    ("Starboard point defense", (1.35, -3.63, DECK), .83)]
        elif kind == "Assault":
            if "탄약고" in name:
                groups[name] = [("Ready ammunition locker", (0, -4.11 if tier == 2 else -4.59, z), 1.0)]
            elif "기관포" in name and y < 0:
                groups[name] = [("Stern gun", (0, dark_y, z), 1.0)]
        elif kind == "Missile":
            if "VLS" in name and y < 0:
                groups[name] = [("Stern missile block", (0, -4.25 if tier == 2 else -4.51, DECK), 1.0)]
            elif "기관포" in name:
                groups[name] = [("Stern defensive gun", (0, dark_y, z), 1.0)]
    return groups


def patrol(root, tier, p):
    for side in (-1, 1):
        x = side * (1.17 if tier == 2 else 1.43)
        panel("Sonar handling locker", root, (x, -5.86 if tier == 2 else -5.50, .62),
              (.44 if tier == 2 else .57, 1.18, .40), p, p["accent"])
    if tier == 2:
        mast(root, -2.34, .84, 1.51, p, .98)
        panel("Shallow sonar apron", root, (0, -7.59, .48), (1.64, .76, .15), p)
    else:
        mast(root, -2.54, .77, 2.03, p, 1.43)
        box("Stern mission working deck", (0, -7.48, .473), (2.84, 2.33, .16), p["tread"], root, .057)
        for x in (-.86, .86):
            cylinder("Towed sonar drum", (x, -7.31, .843), .319, .52, p["plate"], root, 12, "X")
            for xx in (x - .23, x + .23):
                cylinder("Sonar reel flange", (xx, -7.31, .843), .348, .067, p["accent"], root, 10, "X")
        box("Aft sonar recovery guide", (0, -8.11, .65), (1.27, .33, .22), p["plate"], root, .035)


def command(root, tier, p):
    y = -9.56 if tier == 2 else -11.34
    width = 2.87 if tier == 2 else 3.63
    box("Flight deck extension", (0, y - .08, .447), (width, 4.05 if tier == 2 else 4.90, .13), p["tread"], root, .08)
    for side in (-1, 1):
        x = side * (width / 2 - .16)
        box("Flight boundary", (x, y - .20, .522), (.069, 3.47 if tier == 2 else 4.12, .021), p["white"], root)
        for delta in (-1.57, -.88, .0, .88, 1.52):
            cylinder("Deck boundary light", (x * .98, y + delta, .535), .043, .037, p["accent"], root, 8)
    hangar_y = -6.86 if tier == 2 else -7.07
    panel("Aviation shelter" if tier == 2 else "Full-width aviation hangar", root,
          (0, hangar_y, .96 if tier == 2 else 1.04),
          (2.52 if tier == 2 else 3.40, 2.32 if tier == 2 else 2.94, 1.10 if tier == 2 else 1.26), p)
    aft_face = hangar_y - (1.17 if tier == 2 else 1.48)
    box("Hangar opening", (0, aft_face, .91), (1.69 if tier == 2 else 2.22, .063, .84), p["dark"], root, .032)
    for i in range(5):
        box("Hangar door slat", (0, aft_face - .042, .57 + i * .144),
            (1.57 if tier == 2 else 2.07, .029, .095), p["deck"], root)
    for x in (-.87 if tier == 2 else -1.18, .87 if tier == 2 else 1.18):
        z = 1.78 if tier == 2 else 2.007
        cylinder("Communications pedestal", (x, hangar_y + .34, z), .158, .28, p["plate"], root, 10)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, radius=.242 if tier == 2 else .317,
                                             location=(x, hangar_y + .34, z + .245))
        finish(bpy.context.object, "Communications radome", p["white"], root, True)
    if tier == 3:
        mast(root, -6.31, 1.55, 1.20, p, 1.52)


def intake(root, x, y, length, height, p):
    panel("Shrouded propulsion intake", root, (x, y, DECK + height / 2), (.55, length, height), p, p["accent"])
    box("Intake mouth", (x, y + length / 2 + .009, DECK + height * .54),
        (.403, .047, height * .62), p["dark"], root, .033)
    for step in (-1, 0, 1):
        box("Intake grille", (x + .101 * step, y + length / 2 + .037, DECK + height * .52),
            (.036, .036, height * .47), p["deck"], root)
    cylinder("Aft cooling duct", (x, y - length / 2 - .057, DECK + height * .46),
             .182, .227, p["dark"], root, 10, "Y")


def assault(root, tier, p):
    gun = "MOD_Autocannon_S_AP" if tier == 2 else "MOD_Gun76_S_Rapid"
    static_module(gun, root, (0, 4.23 if tier == 2 else 4.70, DECK), .97)
    for side in (-1, 1):
        x = side * (1.16 if tier == 2 else 1.36)
        intake(root, x, -4.64 if tier == 2 else -5.23, 2.45 if tier == 2 else 3.30, .61 if tier == 2 else .82, p)
        box("Low armored side chine", (x, -.45, .488), (.22, 4.54 if tier == 2 else 5.43, .181), p["hull"], root, .038)
    if tier == 3:
        for x in (-.85, .85):
            panel("Forward recoil stores", root, (x, 2.89, .64), (.47, 1.09, .47), p, p["accent"])


def missile(root, tier, p):
    if tier == 2:
        for y in (4.07, 6.06):
            static_module("MOD_Vls_S_Heavy", root, (0, y, DECK), 1.0)
        mast(root, -2.58, .65, 1.96, p, 1.32)
    else:
        for x, role in ((-.94, "Heavy"), (.94, "Cluster")):
            for y in (3.98, 5.89):
                static_module(f"MOD_Vls_S_{role}", root, (x, y, DECK), .94)
        mast(root, -2.58, .68, 2.62, p, 1.58)
        for x in (-.89, .89):
            panel("Array cooling pod", root, (x, -2.54, .685), (.59, 1.13, .57), p, p["accent"])
    for x in (-1.18 if tier == 2 else -1.66, 1.18 if tier == 2 else 1.66):
        panel("Missile handling locker", root, (x, -4.64, .643), (.55, 1.71, .46), p)


BUILDERS = {"Patrol": patrol, "Command": command, "Assault": assault, "Missile": missile}


def make_ship(kind, tier, parts):
    p = ship_palette(kind)
    root = empty(f"SHIP_{kind}_T{tier}")
    if tier == 1:
        original(root, parts)
    else:
        bow, stern, beam = SHIPS[kind][2][tier - 2]
        hull(root, kind, bow, stern, beam, p)
        add_reference(root, parts, reference_groups(kind, parts, tier))
        BUILDERS[kind](root, tier, p)
    bpy.context.view_layer.update()
    return root


def export(root):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in model_objects(root):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(MODELS / f"{root.name}.fbx"), use_selection=True,
        object_types={"MESH", "EMPTY"}, axis_forward="-Z", axis_up="Y",
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
        mesh_smooth_type="FACE", use_triangles=True, add_leaf_bones=False, bake_anim=False)


def text(value, position, size, p):
    curve = bpy.data.curves.new(value, "FONT")
    curve.body, curve.size, curve.align_x = value, size, "CENTER"
    curve.materials.append(p)
    obj = bpy.data.objects.new(value, curve)
    bpy.context.collection.objects.link(obj)
    obj.location = position
    return obj


def stage(kind):
    p = ship_palette(kind)
    sea = mat("Presentation water", (.036, .098, .126), .25, .30)
    material = sea.node_tree
    noise = material.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 49
    noise.inputs["Detail"].default_value = 3
    bump = material.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = .30
    bump.inputs["Distance"].default_value = .05
    material.links.new(noise.outputs["Fac"], bump.inputs["Height"])
    material.links.new(bump.outputs["Normal"], material.nodes.get("Principled BSDF").inputs["Normal"])
    box("Waterline preview", (0, 0, WATER - .08), (180, 180, .14), sea)
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("Coastal daylight")
    scene.world.color = (.26, .32, .42)
    bpy.ops.object.light_add(type="SUN", rotation=(.36, -.59, -.52))
    sun = bpy.context.object
    sun.data.energy, sun.data.angle = 2.05, .22
    bpy.ops.object.light_add(type="AREA", location=(1.5, 1.0, 20))
    lamp = bpy.context.object
    lamp.data.energy, lamp.data.size = 2700, 15
    lamp.rotation_euler = (-lamp.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.camera_add()
    scene.camera = bpy.context.object
    scene.camera.data.type = "ORTHO"
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 18
    scene.view_settings.view_transform = "AgX"
    scene.render.resolution_x, scene.render.resolution_y = 1500, 900
    scene.render.resolution_percentage = 100
    return p


def frame(target, eye, width, path):
    scene = bpy.context.scene
    scene.camera.location = Vector(target) + Vector(eye)
    scene.camera.rotation_euler = (-Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.ortho_scale = width
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def compare(kind, export_models):
    reset()
    parts = reference(kind)["parts"]
    if export_models:
        for tier in (2, 3):
            root = make_ship(kind, tier, parts)
            export(root)
            bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{root.name}.blend"))
            for obj in list(root.children_recursive)[::-1]:
                bpy.data.objects.remove(obj, do_unlink=True)
            bpy.data.objects.remove(root, do_unlink=True)
    p = stage(kind)
    for y, tier, label in zip((6.5, 0, -6.5), (1, 2, 3), ("CURRENT", "UPGRADE 02", "UPGRADE 03")):
        root = make_ship(kind, tier, parts)
        root.location.y = y
        root.rotation_euler.z = -.5 * math.pi + .085
        text(label, (12.7, y - .55, WATER + .015), .60, p["white"])
    frame((-.15, 0, .48), (0, -16.0, 44), 34.0, OUT / f"COMPARE_{kind}.png")


def fleet():
    reset()
    p = stage("Patrol")
    for kind, x, y in (("Patrol", -12.45, 6.4), ("Command", 14.5, 6.4),
                       ("Assault", -12.45, -6.4), ("Missile", 14.5, -6.4)):
        root = make_ship(kind, 3, reference(kind)["parts"])
        root.location = (x, y, 0)
        root.rotation_euler.z = -.5 * math.pi + .22
        text(SHIPS[kind][0], (x, y - 4.53, WATER + .015), .81, p["white"])
    frame((.55, -1.0, .55), (0, -21, 45), 56.0, OUT / "FLEET_T3.png")


def main():
    MODELS.mkdir(exist_ok=True)
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    export_models = "--preview-only" not in args
    args = [name for name in args if name != "--preview-only"] or list(SHIPS)
    for kind in (name for name in args if name in SHIPS):
        compare(kind, export_models)
    if all(name in args for name in SHIPS) or "Fleet" in args:
        fleet()


if __name__ == "__main__":
    main()
