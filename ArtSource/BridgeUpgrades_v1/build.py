"""The four modern player bridge blocks, each with two visual upgrade stages."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
MODELS = OUT / "Models"
sys.dont_write_bytecode = True
sys.path.insert(0, str(OUT.parent / "PlayerShipUpgrades_v1"))
from build import add_reference, box, cylinder, empty, finish, mat, model_objects, reference, reset, xyz

NAMES = {
    "Patrol": ("범용 초계함", (.055, .51, .47)),
    "Command": ("지휘함", (.28, .54, .17)),
    "Assault": ("고속 강습함", (.92, .37, .07)),
    "Missile": ("미사일 구축함", (.12, .34, .75)),
}


def palette(kind):
    return {
        "hull": mat("Naval Blue Grey", (.24, .34, .39), .14),
        "deck": mat("Deck Grey", (.36, .43, .46), .13),
        "gun": mat("Gunmetal", (.055, .085, .10), .18),
        "grip": mat("Nonslip deck", (.102, .15, .163)),
        "glass": mat("Blue black glazing", (.025, .17, .22), .36, .24),
        "sensor": mat("Sensor Glass", (.048, .26, .32), .23, .33),
        "array": mat("Radar Glass", (.48, .57, .60), .07, .53),
        "white": mat("Medical White", (.82, .875, .85)),
        "role": mat("Role_" + kind, NAMES[kind][1]),
    }


def panel(name, points, material, root):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], [tuple(range(len(points)))])
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    return obj


def ring(z, x, front, rear, bevel):
    assert 0 < bevel < min(x, (front - rear) / 2)
    return [Vector(p) for p in [
        (-x + bevel, rear, z), (x - bevel, rear, z), (x, rear + bevel, z),
        (x, front - bevel, z), (x - bevel, front, z), (-x + bevel, front, z),
        (-x, front - bevel, z), (-x, rear + bevel, z),
    ]]


def loft(name, sections, material, root):
    rings = [ring(*section) for section in sections]
    vertices = [v for row in rings for v in row]
    faces = [tuple(reversed(range(8)))]
    for row in range(len(rings) - 1):
        for i in range(8):
            a, b = row * 8 + i, row * 8 + (i + 1) % 8
            faces.append((a, b, b + 8, a + 8))
    faces.append(tuple(range(len(vertices) - 8, len(vertices))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    return rings


def wall_panel(name, rings, edge, u, v, material, root, offset=.009):
    bottom, top = rings[-2:]
    a, b, c, d = bottom[edge], bottom[(edge + 1) % 8], top[(edge + 1) % 8], top[edge]
    outside = (b - a).cross(d - a).normalized() * offset
    points = [a.lerp(b, x).lerp(d.lerp(c, x), z) + outside for x, z in (
        (u[0], v[0]), (u[1], v[0]), (u[1], v[1]), (u[0], v[1]))]
    return panel(name, points, material, root)


def windscreen(rings, p, root):
    for lo, hi in ((.04, .30), (.33, .66), (.69, .96)):
        wall_panel("Forward bridge glass", rings, 4, (lo, hi), (.10, .78), p["glass"], root)
    for edge, extent in ((2, (.61, .95)), (3, (.05, .95)), (5, (.05, .95)), (6, (.05, .39))):
        wall_panel("Wraparound bridge glass", rings, edge, extent, (.10, .78), p["glass"], root)


def house(root, p, low, middle, upper, cap):
    boards = loft("Navigation bridge", (low, middle, upper), p["hull"], root)
    windscreen(boards, p, root)
    for side, edge in ((1, 2), (-1, 6)):
        u = (.20, .43) if side == 1 else (.57, .80)
        wall_panel("Bridge access hatch", boards[:2], edge, u, (.11, .81), p["deck"], root)
        wall_panel("Hatch inset", boards[:2], edge, (u[0] + .029, u[1] - .029),
                   (.18, .74), p["hull"], root, .018)
        wall_panel("Hatch marking", boards[:2], edge, (u[0] + .034, u[1] - .034),
                   (.62, .69), p["role"], root, .022)
    loft("Bridge roof rim", (upper, cap), p["deck"], root)


def array_bar(root, y, z, width, p):
    pivot = empty("RadarPivot", (0, y, z), root)
    # Unity's unbaked FBX imports leave local axes in the authored object space.
    pivot.rotation_euler.x = math.pi / 2
    bpy.context.view_layer.update()
    box("Search array", (0, y, z), (width, .19, .16), p["deck"], pivot, .023)
    box("Search array face", (0, y + .093, z), (width * .88, .020, .106), p["sensor"], pivot, .007)
    return pivot


def funnel(root, p, width, height, split=False):
    loft("Exhaust shroud", ((.22, width, -1.63, -2.57, .12),
          (height - .13, width * .83, -1.80, -2.62, .10), (height, width * .86, -1.78, -2.65, .10)),
         p["hull"], root)
    box("Exhaust cap", (0, -2.215, height + .015), (width * 1.6, .74, .056), p["gun"], root, .022)
    vents = (-width * .40, width * .40) if split else (0,)
    for x in vents:
        box("Exhaust recess", (x, -2.214, height + .047), (width * .53, .51, .016), p["grip"], root, .008)
    empty("FunnelTop", (0, -2.22, height + .07), root)


def pedestal(root, p):
    box("Three-cell mounting base", (0, 0, .105), (1.82, 5.78, .21), p["gun"], root, .053)
    box("Nonslip service deck", (0, 0, .22), (1.75, 5.68, .044), p["grip"], root, .019)
    for side in (-1, 1):
        x = side * .841
        box("Hull class stripe", (x, .67, .25), (.059, 1.37, .044), p["role"], root, .011)
        for y in (-2.42, -.40, 2.45):
            box("Mount edge seam", (x, y, .248), (.039, .14, .025), p["deck"], root)
    box("Decoy housing", (.60, -.93, .39), (.36, .44, .27), p["deck"], root, .035)
    box("Decoy cover", (.749, -.93, .47), (.088, .29, .10), p["gun"], root)
    empty("DecoyLaunchPoint", (.79, -.93, .56), root)
    empty("ForwardMarker", (0, 2.86, .25), root)


def patrol(root, p, tier):
    house(root, p, (.24, .74, 2.67, .31, .15),
          (1.30, .80, 2.65, .34, .18), (1.87, .715, 2.48, .46, .17),
          (1.955, .716, 2.49, .45, .17))
    loft("Survey electronics room", ((.24, .65, .42, -1.67, .12), (.84, .68, .38, -1.56, .11)),
         p["hull"], root)
    box("Survey access hatch", (0, -1.20, .864), (.75, .52, .053), p["deck"], root, .026)
    funnel(root, p, .48, 1.64)
    y, z = 1.28, 2.63
    cylinder("Open mast", (0, y, (z + 1.92) / 2), .081, z - 1.92, p["gun"], root, 8)
    radar = array_bar(root, y, z, 1.18, p)
    box("Forward EO", (0, 1.91, 2.088), (.36, .29, .244), p["hull"], root, .039)
    box("Searchlight glass", (0, 2.07, 2.091), (.25, .031, .137), p["white"], root)
    if tier == 3:
        for x in (-.49, .49):
            box("Sensor receiver", (x, -.61, 1.045), (.29, .63, .353), p["hull"], root, .062)
            box("Receiver color plate", (x, -.61, 1.225), (.20, .34, .018), p["role"], root)
        for x in (-.655, .655):
            box("Bolt-on array end module", (x, y, z), (.198, .217, .18), p["deck"], radar, .027)
            box("Array end face", (x, y + .106, z), (.111, .018, .101), p["sensor"], radar)
        box("Mast anti-vibration saddle", (0, y, 2.18), (.40, .37, .32), p["deck"], root, .031)


def command(root, p, tier):
    loft("Armored operations center", ((.23, .835, 2.66, -.24, .19),
         (1.19, .85, 2.60, -.18, .22), (1.36, .782, 2.50, -.14, .22)), p["hull"], root)
    house(root, p, (1.33, .745, 2.54, .72, .19),
          (1.72, .765, 2.55, .70, .20), (2.25, .68, 2.39, .78, .166),
          (2.33, .686, 2.42, .76, .17))
    loft("Communications trunk", ((.23, .57, .72, -1.67, .14), (1.56, .62, .73, -1.61, .14),
          (1.99, .49, .76, -1.52, .14)), p["hull"], root)
    z = 2.99
    box("Comms support mast", (0, -.31, (z + 1.94) / 2), (.36, .46, z - 1.93),
        p["gun"], root, .051)
    array_bar(root, -.31, z, .96, p)
    roof_z = 2.33
    for x in (-.386, .386):
        y, r = 1.56, .235
        cylinder("SATCOM roof cradle", (x, y, roof_z + .10), r, .215, p["deck"], root, 10)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=r, location=(x, y, roof_z + .285))
        finish(bpy.context.object, "SATCOM dome", p["white"], root, True)
    if tier == 3:
        box("Roof datalink base", (0, 1.02, roof_z + .07), (.46, .36, .16), p["deck"], root, .03)
        box("Roof datalink head", (0, 1.035, roof_z + .224), (.34, .23, .19), p["gun"], root, .034)
        box("Roof datalink window", (0, 1.15, roof_z + .222), (.25, .019, .11), p["sensor"], root, .008)
        for side in (-1, 1):
            box("Protected communications panel", (side * .76, .53, 1.59), (.156, .96, .56), p["deck"], root, .048)
            box("Command identifier", (side * .842, .51, 1.66), (.014, .66, .064), p["role"], root)
            cylinder("Whip antenna", (side * .34, -.83, 2.17), .023, .45, p["gun"], root, 8)
    funnel(root, p, .62, 1.88, True)


def assault(root, p, tier):
    house(root, p, (.23, .83, 2.73, .31, .21), (1.12, .785, 2.53, .33, .20),
          (1.49, .60, 2.16, .37, .19), (1.58, .61, 2.18, .355, .19))
    loft("Armored engine casing", ((.23, .74, .38, -2.64, .15), (.72, .74, .36, -2.47, .16),
          (.96, .67, .24, -2.31, .16)), p["hull"], root)
    for x in (-.485, .485):
        y, length, height = -1.58, 1.91, 1.33
        box("Paired armored intake", (x, y, .88), (.66, length, height - .38),
            p["hull"], root, .096)
        front = y + length / 2
        box("Shadowed intake mouth", (x, front, .98), (.47, .056, .42), p["gun"], root, .035)
        for offset in (-.13, 0, .13):
            box("Intake fin", (x + offset, front + .034, .98), (.037, .030, .35), p["deck"], root)
        box("Intake top strip", (x, y + .19, .88 + (height - .38) / 2), (.35, .60, .027), p["role"], root, .012)
        box("Shielded outlet", (x, y - length / 2 + .26, .89 + (height - .38) / 2), (.43, .39, .054), p["gun"], root, .021)
    empty("FunnelTop", (0, -2.23, 1.43), root)
    cylinder("Compact mast", (0, .62, 1.82), .086, .46, p["gun"], root, 8)
    array_bar(root, .62, 2.075, .74, p)
    if tier == 3:
        for x in (-.48, .48):
            box("Bolt-on intercooler", (x, -1.46, 1.46), (.47, .89, .207), p["deck"], root, .052)
            for y in (-1.69, -1.55, -1.41, -1.27):
                box("Cooling louver", (x, y, 1.56), (.322, .057, .032), p["gun"], root, .005)
        for x in (-.69, .69):
            box("Swept armor cheek", (x, 1.45, .64), (.25, 1.66, .65), p["deck"], root, .082)
        box("Recessed observation head", (0, 1.69, 1.652), (.34, .38, .24), p["hull"], root, .045)
        box("Armored sight window", (0, 1.883, 1.65), (.20, .023, .115), p["sensor"], root)


def current_bridge(kind):
    parts = reference(kind)["parts"]
    group = next(part["group"] for part in parts if "함교" in part["group"])
    return group, [part for part in parts if part["group"] == group]


def mast_face(root, p, side):
    # Fit a clipped radome and its frame to the slope of the stock mast's side panel.
    for name, width, height, depth, material in (
        ("Mast array frame", .66, .615, .019, p["gun"]),
        ("Mast array antenna", .55, .512, .034, p["array"]),
    ):
        w, h = width / 2, height / 2
        cut = .069
        outline = ((-w + cut, -h), (w - cut, -h), (w, -h + cut), (w, h - cut),
                   (w - cut, h), (-w + cut, h), (-w, h - cut), (-w, -h + cut))
        points = [(side * (.602 - .234 * z + depth), -.33 + y, 2.145 + z) for y, z in outline]
        panel(name, points if side == 1 else points[::-1], material, root)


def missile(root, tier):
    group, parts = current_bridge("Missile")
    pivot_height = 3.08
    # The stock navigation array is a separate exported renderer above the mast.
    # All other stock geometry, including the cabin and funnel, is preserved.
    def on_radar(part):
        anchor_z = xyz(part["anchor"])[2]
        return min(xyz(point)[2] - anchor_z for point in part["points"]) > 3.0

    radar_parts = [part for part in parts if on_radar(part)]
    assert len(radar_parts) == 1
    add_reference(root, [part for part in parts if part not in radar_parts],
                  {group: [("Original bridge body", (0, 0, 0), 1.0)]})
    add_reference(root, radar_parts, {group: [("Original navigation array", (0, 0, 0), 1.0)]})
    # Build the rest of the palette after importing the stock surfaces.
    p = palette("Missile")
    radar = empty("RadarPivot", (0, -.33, pivot_height), root)
    radar.rotation_euler.x = math.pi / 2
    array, = [obj for obj in root.children if obj.name.startswith("Original navigation array")]
    bpy.context.view_layer.update()
    world = array.matrix_world.copy()
    array.parent = radar
    array.matrix_world = world

    empty("DecoyLaunchPoint", (.77, -.76, 1.0), root)
    empty("FunnelTop", (0, -2.06, 2.23), root)
    empty("ForwardMarker", (0, 2.86, .25), root)
    for side in (-1, 1):
        mast_face(root, p, side)
        box("Navigation array end module", (side * .48, -.33, pivot_height), (.18, .165, .115),
            p["deck"], radar, .017)
        if tier == 3:
            box("Mast equipment bracket", (side * .394, -.81, 2.65), (.28, .39, .12), p["gun"], root, .02)
            box("Mast datalink pod", (side * .467, -.835, 2.805), (.242, .347, .237), p["deck"], root, .039)
            box("Mast datalink window", (side * .467, -1.01, 2.814), (.162, .017, .134),
                p["sensor"], root, .008)
    if tier == 3:
        box("Auxiliary mast array foot", (0, -.566, 2.816), (.32, .23, .15), p["deck"], root, .022)
        box("Auxiliary mast array", (0, -.599, 2.917), (.65, .122, .146), p["gun"], root, .025)
        box("Auxiliary array fascia", (0, -.664, 2.916), (.48, .016, .075), p["sensor"], root)


BUILDERS = {"Patrol": patrol, "Command": command, "Assault": assault}


def bridge(kind, tier):
    root = empty(f"MOD_Bridge_{kind}_T{tier}")
    if tier == 1:
        group, parts = current_bridge(kind)
        add_reference(root, parts, {group: [("Current bridge", (0, 0, 0), 1.0)]})
    elif kind == "Missile":
        missile(root, tier)
    else:
        p = palette(kind)
        pedestal(root, p)
        BUILDERS[kind](root, p, tier)
    bpy.context.view_layer.update()
    return root


def export(kind, tier):
    reset()
    root = bridge(kind, tier)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in model_objects(root):
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{root.name}.blend"))
    bpy.ops.export_scene.fbx(filepath=str(MODELS / f"{root.name}.fbx"), use_selection=True,
        object_types={"MESH", "EMPTY"}, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE", mesh_smooth_type="FACE", use_triangles=True,
        add_leaf_bones=False, bake_anim=False)


def label(value, position, size, material, font):
    curve = bpy.data.curves.new(value, "FONT")
    curve.body, curve.size, curve.align_x, curve.font = value, size, "CENTER", font
    curve.materials.append(material)
    obj = bpy.data.objects.new(value, curve)
    bpy.context.collection.objects.link(obj)
    obj.location = position


def render(kinds, filename):
    reset()
    scene = bpy.context.scene
    floor = mat("Preview floor", (.031, .063, .081), .05)
    grid = mat("Preview grid", (.125, .224, .256), .08)
    text = mat("Preview typography", (.89, .944, .96))
    font = bpy.data.fonts.load("C:/Windows/Fonts/malgun.ttf")
    box("Backdrop", (0, 0, -.125), (100, 100, .23), floor)
    single = len(kinds) == 1
    for row, kind in enumerate(kinds):
        y = (len(kinds) - 1 - 2 * row) * 2.14
        if not single:
            label(NAMES[kind][0], (-12.27, y - .43, .009), .57, text, font)
        for x, tier in zip((-7.17, .12, 7.41), (1, 2, 3)):
            root = bridge(kind, tier)
            root.location = (x, y, 0)
            root.rotation_euler.z = -.5 * math.pi - (.30 if single else .11)
            for dx in (-3, -1, 1, 3):
                box("2m division", (x + dx, y, .004), (.014, 2, .013), grid)
            for dy in (-1, 1):
                box("Grid edge", (x, y + dy, .004), (6, .014, .013), grid)
    header_y = 3.32 if single else 9.12
    for x, value in zip((-7.17, .12, 7.41), ("기존 함교", "2단계", "3단계")):
        label(value, (x, header_y, .009), .63, text, font)
    scene.world = bpy.data.worlds.new("Coastal studio")
    scene.world.color = (.23, .29, .33)
    bpy.ops.object.light_add(type="SUN", rotation=(.32, -.48, -.33))
    bpy.context.object.data.energy, bpy.context.object.data.angle = 2.1, .21
    bpy.ops.object.light_add(type="AREA", location=(0, -9, 13))
    lamp = bpy.context.object
    lamp.data.energy, lamp.data.size = 1700, 12
    lamp.rotation_euler = (-lamp.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.object.camera_add()
    scene.camera = bpy.context.object
    target = Vector((0 if single else -1.79, .52, .64))
    eye = Vector((0, -17, 28)) if single else Vector((0, -13, 29))
    scene.camera.location = target + eye
    scene.camera.rotation_euler = (-eye).to_track_quat("-Z", "Y").to_euler()
    scene.camera.data.type = "ORTHO"
    scene.camera.data.ortho_scale = 23.2 if single else 29.1
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 16
    scene.render.resolution_x, scene.render.resolution_y = (1500, 500) if single else (1750, 1240)
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(OUT / filename)
    bpy.ops.render.render(write_still=True)


def main():
    MODELS.mkdir(exist_ok=True)
    selected = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else NAMES
    for kind in selected:
        if kind not in NAMES:
            raise ValueError(f"Unknown ship class: {kind}")
        for tier in (2, 3):
            export(kind, tier)
        render([kind], f"COMPARE_{kind}.png")
    render(list(NAMES), "BRIDGE_LINEUP.png")


if __name__ == "__main__":
    main()
