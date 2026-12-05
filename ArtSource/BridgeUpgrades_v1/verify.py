"""Round-trip the FBXs and verify their fit in the existing three-cell block."""
import json
from pathlib import Path

import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
results = []
stages = {}
for path in sorted((OUT / "Models").glob("MOD_Bridge_*_T[23].fbx")):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    bpy.context.view_layer.update()
    root, = [obj for obj in bpy.context.scene.objects if obj.parent is None]
    kind, tier = path.stem.split("_")[-2:]
    assert root.name == path.stem and root.location.length < .001
    assert (root.scale - Vector((1, 1, 1))).length < .001
    meshes = [obj for obj in root.children_recursive if obj.type == "MESH"]
    geometry = [obj.matrix_world @ vertex.co for obj in meshes for vertex in obj.data.vertices]
    low, high = (tuple(op(p[i] for p in geometry) for i in range(3)) for op in (min, max))
    assert abs(low[2]) < .001, (path.name, low)
    width = high[0] - low[0]
    nominal_width = 1.902 if kind == "Missile" else 1.82
    assert max(abs(low[0]), abs(high[0])) < 1.0 and max(abs(low[1]), abs(high[1])) < 2.91
    assert abs(width - nominal_width) < .002 and abs((high[1] - low[1]) - 5.78) < .002
    for name in ("RadarPivot", "FunnelTop", "DecoyLaunchPoint", "ForwardMarker"):
        node = bpy.data.objects[name]
        assert node.type == "EMPTY" and node.parent == root, (path.name, name)
    radar = bpy.data.objects["RadarPivot"]
    assert radar.children and (radar.matrix_world.to_3x3() @ Vector((0, 1, 0))).normalized().z > .999
    assert bpy.data.objects["FunnelTop"].matrix_world.translation.y < 0
    assert bpy.data.objects["ForwardMarker"].matrix_world.translation.y > 0
    if kind == "Command":
        domes = sorted(tuple(obj.matrix_world.translation) for obj in meshes if obj.name.startswith("SATCOM dome"))
        assert len(domes) == 2 and all(1.40 < p[1] < 1.70 and p[2] > 2.33 for p in domes), (path.name, domes)
        if tier == "T2":
            roof_domes = domes
        else:
            assert all((Vector(a) - Vector(b)).length < .001 for a, b in zip(domes, roof_domes)), (path.name, domes, roof_domes)
    if kind == "Missile":
        assert bpy.data.objects["Original bridge body"].parent == root
        assert bpy.data.objects["Original navigation array"].parent == radar
        assert abs(radar.matrix_world.translation.y + .33) < .001
        faces = [obj for obj in meshes if obj.name.startswith("Mast array antenna")]
        assert len(faces) == 2 and all(obj.parent == root for obj in faces), (path.name, len(faces))
        if tier == "T3":
            pods = [obj for obj in meshes if obj.name.startswith("Mast datalink pod")]
            assert len(pods) == 2 and all(-1.1 < obj.matrix_world.translation.y < -.5 for obj in pods)
    triangles = sum(len(face.vertices) - 2 for mesh in meshes for face in mesh.data.polygons)
    assert triangles <= 2000, (path.name, triangles)
    if tier == "T2":
        stages[kind] = triangles
    else:
        assert triangles > stages[kind], (path.name, triangles, stages[kind])
    print(f"PASS {path.stem}: {width:.3f} × 5.78 × {high[2]:.2f} m, {triangles} tris", flush=True)
    results.append({"name": path.stem, "footprint_m": [round(width, 3), 5.78], "height_m": round(high[2], 3), "triangles": triangles})
assert len(results) == 8
(OUT / "manifest.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")
