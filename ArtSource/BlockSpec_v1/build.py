"""Build the eight specialization models from the current Lv3 FBXs."""
import math
import re
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

OUT = Path(__file__).resolve().parent
PROJECT = OUT.parents[1]
MODELS = OUT / "Models"
sys.path.insert(0, str(OUT.parent / "ModuleUpgrades"))
from build_module_upgrades import box, cylinder, empty, finish, mat, palette

SOURCES = {
    "Autocannon": "ArtSource/ModuleUpgrades/MOD_Autocannon_U2.fbx",
    "Gun76": "ArtSource/ModuleUpgrades/MOD_Gun76_U2.fbx",
    "Nobong": "ArtSource/NobongAutomated_v22/Models/MOD_Nobong_U2.fbx",
    "Vls": "Assets/_Game/Art/Models/MOD_VLS.fbx",
}

BRANCHES = {
    "Autocannon": (("AP", "ARMOR PIERCING"), ("PD", "POINT DEFENSE")),
    "Gun76": (("Rapid", "RAPID FIRE"), ("Precision", "PRECISION")),
    "Nobong": (("AA", "ANTI-AIR"), ("HE", "HIGH EXPLOSIVE")),
    "Vls": (("Heavy", "HEAVY WARHEAD"), ("Cluster", "CLUSTER")),
}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"


def load(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    root, = [obj for obj in set(bpy.context.scene.objects) - before if obj.parent is None]
    return root


def materials():
    p = palette()
    p["blue"] = mat("Sam Blue", (.09, .30, .64))
    p["tread"] = mat("Nonslip deck", (.12, .16, .17))
    return p


def connect_palette(root, p):
    by_name = {m.name: m for m in p.values()}
    for obj in root.children_recursive:
        if obj.type != "MESH":
            continue
        for i, material in enumerate(obj.data.materials):
            label = re.sub(r"\.\d+$", "", material.name)
            obj.data.materials[i] = by_name.get(label) or bpy.data.materials.get(label) or material


def remove_meshes(nodes):
    for obj in list(nodes):
        if obj.type == "MESH":
            bpy.data.objects.remove(obj, do_unlink=True)


def remove_named(parent, prefixes):
    remove_meshes(obj for obj in parent.children if obj.name.startswith(prefixes))


def combine(parent, name, active=None, parts=None):
    meshes = [obj for obj in parent.children if obj.type == "MESH"] if parts is None else list(parts)
    if not meshes:
        return
    meshes.sort(key=lambda obj: obj.name)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = active or meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    bpy.context.object.name = name
    bpy.context.object.data.name = name


def shape(name, rings, material, parent):
    """Loft aligned octagonal armor plans from bottom to top."""
    vertices = []
    for z, half_width, rear, front, chamfer in rings:
        assert 0 < chamfer < min(half_width, (front - rear) / 2), (name, z, chamfer)
        vertices.extend([
            (-half_width + chamfer, rear, z), (half_width - chamfer, rear, z),
            (half_width, rear + chamfer, z), (half_width, front - chamfer, z),
            (half_width - chamfer, front, z), (-half_width + chamfer, front, z),
            (-half_width, front - chamfer, z), (-half_width, rear + chamfer, z),
        ])
    faces = [tuple(reversed(range(8)))]
    for row in range(len(rings) - 1):
        for i in range(8):
            a, b = row * 8 + i, row * 8 + (i + 1) % 8
            faces.append((a, b, b + 8, a + 8))
    faces.append(tuple(range(len(vertices) - 8, len(vertices))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    obj.parent = parent
    obj.matrix_parent_inverse = parent.matrix_world.inverted()
    return obj


def tube(name, parent, material, x, z, radius, start, end, sides=12):
    return cylinder(name, (x, (start + end) / 2, z), radius, end - start, material, parent, sides, "Y")


def set_forward(node, y):
    # Modelling sources face Blender +Y. The original socket rotations are preserved.
    bbox = node.matrix_world.translation.copy()
    bbox.y = y
    node.location = node.parent.matrix_world.inverted() @ bbox


def autocannon(root, p, branch):
    turret, elevation, muzzle = (bpy.data.objects[n] for n in ("TurretPivot", "ElevationPivot", "Muzzle"))
    for obj in list(turret.children):
        if obj.name == "EOIRPivot":
            remove_meshes(obj.children_recursive)
            bpy.data.objects.remove(obj, do_unlink=True)
    remove_meshes(turret.children)
    remove_meshes(elevation.children)
    if branch == "AP":
        shape("Closed sloped armor shield", ((.58, .46, -.34, .44, .12), (.91, .47, -.32, .49, .10),
              (1.19, .39, -.24, .25, .12)), p["naval"], turret)
        box("Recessed mantlet", (0, .476, .90), (.27, .075, .26), p["gun"], turret, .033)
        box("AP roof stripe", (0, -.016, 1.194), (.53, .13, .012), p["yellow"], turret, .006)
        box("AP ammunition box", (.53, -.085, .83), (.31, .57, .40), p["deck"], turret, .045)
        box("AP ammunition stripe", (.53, -.10, 1.033), (.235, .25, .013), p["yellow"], turret)
        box("AP feed bridge", (.36, -.12, .94), (.24, .32, .12), p["naval"], turret, .022)
        tube("AP breech", elevation, p["gun"], 0, .90, .142, .11, .56)
        end = .10 + (1.45 - .10) * 1.25
        tube("Long heavy barrel", elevation, p["gun"], 0, .90, .076, .48, end - .12)
        tube("Brake collar", elevation, p["deck"], 0, .90, .109, end - .31, end - .25)
        box("AP muzzle brake", (0, end - .135, .90), (.244, .25, .21), p["gun"], elevation, .032)
        for x in (-.121, .121):
            for y in (end - .188, end - .102):
                box("AP brake port", (x, y, .90), (.009, .055, .077), p["tread"], elevation, .004)
        tube("Dark muzzle opening", elevation, p["tread"], 0, .90, .066, end - .014, end - .005)
        set_forward(muzzle, end)
    else:
        shape("Low point-defense housing", ((.58, .51, -.49, .40, .13), (.93, .49, -.43, .44, .12),
              (1.04, .37, -.36, .27, .12)), p["naval"], turret)
        for x in (-.37, .19):
            box("Point defense roof stripe", (x, -.20, 1.047), (.13, .24, .019), p["blue"], turret, .013)
        box("Tracker riser", (.43, -.22, 1.037), (.16, .24, .22), p["deck"], turret, .021)
        box("Fire-control tracker", (.43, -.12, 1.25), (.32, .39, .27), p["naval"], turret, .039)
        box("Tracker front window", (.43, .079, 1.26), (.24, .018, .15), p["sensor"], turret, .013)
        box("Tracker back vent", (.43, -.32, 1.25), (.19, .016, .11), p["gun"], turret)
        tube("Fixed cluster mount", elevation, p["gun"], 0, .90, .183, .16, .545)
        spin = empty("BarrelSpin", (0, .53, .90), elevation)
        # FBX empty axes are inherited locally by Unity with axis baking off.
        spin.rotation_euler.x = -math.pi / 2
        bpy.context.view_layer.update()
        tube("Rotor hub", spin, p["deck"], 0, .90, .153, .53, .65)
        tube("Barrel separator", spin, p["deck"], 0, .90, .144, .799, .846)
        for angle in (math.pi / 4 + i * math.pi / 2 for i in range(4)):
            x, z = math.cos(angle) * .098, .90 + math.sin(angle) * .098
            tube("Short barrel", spin, p["gun"], x, z, .041, .59, .996, sides=10)
            tube("Barrel end", spin, p["deck"], x, z, .051, .950, .999, sides=10)
            tube("Bore face", spin, p["tread"], x, z, .026, .995, 1.000, sides=10)
        set_forward(muzzle, 1.014)
        combine(spin, "SpinningBarrels")
    combine(root, "FixedBase")
    combine(turret, "TurretHousing")
    combine(elevation, "ElevatingAssembly")


def gun76(root, p, branch):
    turret, elevation, muzzle = (bpy.data.objects[n] for n in ("TurretPivot", "ElevationPivot", "Muzzle"))
    if branch == "Rapid":
        remove_named(turret, ("U1 EO", "U1 loader", "U2 Port rangefinder", "U2 Starboard rangefinder", "U2 rear armor"))
        cylinder("Rear feed drum", (0, -.62, .925), .32, .91, p["naval"], turret, 14, "X")
        for x in (-.405, .405):
            cylinder("Feed drum end", (x, -.62, .925), .333, .127, p["deck"], turret, 12, "X")
            box("Drum retention strap", (x, -.62, 1.251), (.115, .29, .022), p["yellow"], turret, .01)
        box("Feed bridge", (0, -.315, 1.092), (.44, .37, .23), p["naval"], turret, .03)
        box("Cartridge ejection housing", (.626, -.18, .925), (.22, .38, .21), p["deck"], turret, .021)
        box("Cartridge ejection port", (.741, -.15, .94), (.011, .194, .104), p["tread"], turret, .008)
        box("Rapid fire roof stripe", (0, -.035, 1.159), (.58, .14, .019), p["yellow"], turret, .008)
        tube("Cooling sleeve", elevation, p["gun"], 0, .94, .114, .69, 1.76, sides=12)
        for y in (.76, .92, 1.08, 1.24, 1.40, 1.56, 1.72):
            tube("Cooling rib", elevation, p["deck"], 0, .94, .140, y, y + .051, sides=12)
    else:
        remove_meshes(turret.children)
        remove_meshes(elevation.children)
        shape("Stealth turret", ((.45, .67, -.63, .39, .14), (.77, .72, -.67, .59, .14),
              (1.05, .60, -.61, .36, .18), (1.28, .36, -.43, .06, .11)), p["naval"], turret)
        shape("Rear armor break", ((.66, .59, -.67, -.52, .04), (.91, .54, -.68, -.53, .04)),
              p["deck"], turret)
        box("Precision roof ID", (0, -.20, 1.286), (.52, .12, .013), p["white"], turret)
        box("Recessed mantlet", (0, .437, .936), (.31, .46, .193), p["gun"], elevation, .024)
        tube("Slim long barrel", elevation, p["gun"], 0, .94, .050, .55, 2.74)
        tube("Front barrel collar", elevation, p["deck"], 0, .94, .073, 2.60, 2.75)
        tube("Bore face", elevation, p["tread"], 0, .94, .041, 2.746, 2.754, sides=10)
        box("Moving optical rangefinder bracket", (-.25, .60, .94), (.42, .20, .10), p["deck"], elevation, .018)
        box("Moving optical rangefinder", (-.43, .577, .988), (.206, .34, .185), p["naval"], elevation, .027)
        tube("Rangefinder glass", elevation, p["sensor"], -.43, .99, .062, .745, .774, sides=10)
        set_forward(muzzle, 2.765)
    combine(root, "FixedBase")
    combine(turret, "TurretHousing")
    combine(elevation, "ElevatingAssembly")


def nobong(root, p, branch):
    turret, barrel = (bpy.data.objects[n] for n in ("TurretPivot", "Barrel"))
    if branch == "AA":
        remove_named(turret, ("ExtendedFeedCassette", "CassetteServiceHatch", "CassetteVent", "FeedRib"))
        box("Tall tapered hopper", (0, -.23, 1.054), (.61, .54, .44), p["naval"], turret, .083)
        box("AA hopper lid", (0, -.23, 1.282), (.48, .38, .039), p["blue"], turret, .024)
        for x in (-.384, .384):
            box("AA feeder shoulder", (x, -.23, 1.036), (.208, .43, .30), p["deck"], turret, .035)
        cylinder("Radar support mast", (0, -.386, 1.328), .067, .17, p["gun"], turret, 10)
        radar = empty("RadarPivot", (0, -.386, 1.414), turret)
        radar.rotation_euler.x = math.pi / 2
        bpy.context.view_layer.update()
        cylinder("Radar rear dish", (0, -.370, 1.424), .175, .091, p["naval"], radar, 12, "Y")
        cylinder("Radar reflecting face", (0, -.318, 1.424), .158, .022, p["radar"], radar, 12, "Y")
        box("Radar feed strut", (0, -.242, 1.424), (.044, .163, .044), p["deck"], radar, .009)
        cylinder("Radar feed head", (0, -.166, 1.424), .039, .074, p["gun"], radar, 8, "Y")
        combine(radar, "RadarDish")
    else:
        remove_named(turret, ("AngularSideProtection", "ArmourAccessPanel", "AutomaticMagazine", "MagazineLid",
                             "MagazineLatch", "ExtendedFeedCassette", "CassetteServiceHatch", "CassetteVent",
                             "FeedRib", "FrontSlopingShield"))
        remove_named(barrel, ("Sight", "EO", "Rangefinder"))
        shape("Low front naval shield", ((.40, .71, .083, .47, .10), (.66, .70, .14, .48, .10),
              (.92, .62, .09, .29, .075)), p["naval"], turret)
        for x in (-.612, .612):
            box("Large HE ammunition case", (x, -.149, .651), (.49, .87, .434), p["deck"], turret, .056)
            box("HE case yellow cap", (x, -.267, .872), (.38, .27, .02), p["yellow"], turret, .014)
            box("HE case latch", (x, .286, .704), (.124, .028, .13), p["gun"], turret, .01)
    combine(root, "FixedBase")
    combine(turret, "TurretHousing")
    combine(barrel, "TwinBarrelAssembly")


def vls(root, p, branch):
    moving = set()
    for index in range(1, 9):
        lid = bpy.data.objects[f"VLSHatch_{index:02}"]
        warning = bpy.data.objects[f"HatchWarning_{index:02}"]
        moving.update((lid, warning))
        if branch == "Heavy":
            warning.data.materials[0] = p["white"]
            for vertex in warning.data.vertices:
                vertex.co.x *= 1.19
                vertex.co.y *= 1.55
        else:
            location = lid.matrix_world.translation
            vertices, faces = [], []
            for dx, dy in ((-.082, -.092), (.082, -.092), (0, .099)):
                start = len(vertices)
                for k in range(6):
                    angle = math.tau * k / 6
                    vertices.append((location.x + dx + .034 * math.cos(angle),
                                     location.y + dy + .034 * math.sin(angle), .8407))
                faces.append(tuple(range(start, start + 6)))
            mesh = bpy.data.meshes.new("Vent marks")
            mesh.from_pydata(vertices, [], faces)
            mesh.materials.append(p["tread"])
            dots = bpy.data.objects.new("Vent marks", mesh)
            bpy.context.collection.objects.link(dots)
            combine(lid, f"VLSHatch_{index:02}", active=lid, parts=[lid, dots])
    if branch == "Heavy":
        for side in (-1, 1):
            box("Heavy outer deck armor", (0, .661 * side, .805), (1.69, .316, .174), p["naval"], root, .032)
            for x in (-.54, .54):
                box("Raised reinforcement rib", (x, .662 * side, .895), (.134, .272, .062), p["gun"], root)
        for x in (-.834, .834):
            box("Armored end rail", (x, 0, .803), (.073, 1.57, .156), p["deck"], root)
    else:
        box("Datalink base", (.656, -.648, .815), (.31, .265, .13), p["naval"], root)
        cylinder("Low datalink antenna", (.656, -.648, .977), .072, .295, p["gun"], root, 8)
        cylinder("Datalink ID cap", (.656, -.648, 1.114), .085, .058, p["yellow"], root, 6)
    combine(root, "FixedLauncherHousing", parts=[
        obj for obj in root.children if obj.type == "MESH" and obj not in moving])


BUILDERS = {"Autocannon": autocannon, "Gun76": gun76, "Nobong": nobong, "Vls": vls}


def stem(weapon, branch):
    return f"MOD_{weapon}_S_{branch}"


def export(weapon, branch):
    reset()
    p = materials()
    root = load(PROJECT / SOURCES[weapon])
    connect_palette(root, p)
    BUILDERS[weapon](root, p, branch)
    root.name = stem(weapon, branch)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [root, *root.children_recursive]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{root.name}.blend"))
    bpy.ops.export_scene.fbx(filepath=str(MODELS / f"{root.name}.fbx"), use_selection=True,
        object_types={"MESH", "EMPTY"}, axis_forward="-Z", axis_up="Y", global_scale=1.0,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", add_leaf_bones=False,
        use_mesh_modifiers=True, mesh_smooth_type="FACE", bake_anim=False)


def floor_label(text, loc, color, size):
    data = bpy.data.curves.new(text, "FONT")
    data.body, data.align_x, data.size = text, "CENTER", size
    data.materials.append(color)
    obj = bpy.data.objects.new(text, data)
    bpy.context.collection.objects.link(obj)
    obj.location = loc


def studio_render(weapon):
    reset()
    p = materials()
    stage = mat("Preview deck", (.037, .060, .077))
    grid = mat("Preview grid", (.19, .24, .27))
    light = mat("Preview white", (.78, .86, .91))
    box("Stage", (0, 0, -.05), (200, 200, .09), stage)
    reference = PROJECT / SOURCES[weapon]
    paths = [reference] + [MODELS / f"{stem(weapon, branch)}.fbx" for branch, _ in BRANCHES[weapon]]
    labels = ["LV3"] + [label for _, label in BRANCHES[weapon]]
    for x, path, label in zip((-3.2, 0, 3.2), paths, labels):
        root = load(path)
        connect_palette(root, p)
        root.location.x = x
        for side in (-1, 1):
            box("2m cell", (x + side, 0, .002), (.018, 2.0, .009), grid)
            box("2m cell", (x, side, .002), (2.0, .018, .009), grid)
        floor_label(label, (x, -1.48, .012), light, .215)
    scene = bpy.context.scene
    scene.world = bpy.data.worlds.new("Backdrop")
    scene.world.color = (.26, .29, .34)
    bpy.ops.object.light_add(type="AREA", location=(-3, 4, 7))
    lamp = bpy.context.object
    lamp.data.energy, lamp.data.size = 1750, 7
    lamp.rotation_euler = (-lamp.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.light_add(type="AREA", location=(3, -3, 7))
    lamp = bpy.context.object
    lamp.data.energy, lamp.data.size = 700, 6
    lamp.rotation_euler = (-lamp.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.camera_add()
    scene.camera = bpy.context.object
    scene.camera.data.type = "ORTHO"
    scene.camera.data.ortho_scale = 10.8
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12
    width, height = 1350, 565
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.color_mode = "RGBA"
    # Stack the close oblique view and the elevated view at matching scale.
    panels = []
    target = Vector((0, .62 if weapon == "Gun76" else .07, .46))
    with tempfile.TemporaryDirectory(prefix="render-", dir=OUT) as temp:
        for i, offset in enumerate(((2.0, -8.1, 5.5), (0, -11.5, 35))):
            scene.camera.location = target + Vector(offset)
            scene.camera.rotation_euler = (-Vector(offset)).to_track_quat("-Z", "Y").to_euler()
            scene.render.filepath = str(Path(temp) / f"{i}.png")
            bpy.ops.render.render(write_still=True)
            image = bpy.data.images.load(scene.render.filepath)
            pixels = np.empty(width * height * 4, dtype=np.float32)
            image.pixels.foreach_get(pixels)
            panels.append(pixels.reshape(height, width, 4))
            bpy.data.images.remove(image)
        comparison = bpy.data.images.new("Comparison", width, 2 * height, alpha=True)
        comparison.pixels.foreach_set(np.vstack(panels[::-1]).ravel())
        comparison.filepath_raw = str(OUT / f"COMPARE_{weapon}_Spec.png")
        comparison.file_format = "PNG"
        comparison.save()


def main():
    MODELS.mkdir(exist_ok=True)
    weapons = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(SOURCES)
    preview_only = "--preview-only" in weapons
    weapons = [weapon for weapon in weapons if weapon != "--preview-only"] or list(SOURCES)
    for weapon in weapons:
        if not preview_only:
            for branch, _ in BRANCHES[weapon]:
                export(weapon, branch)
        studio_render(weapon)


if __name__ == "__main__":
    main()
