"""Inspect the standalone FBXs after import and update the delivery manifest."""
import json
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import MODELS, OUT, SHIPS, reference, reset, xyz


def bounds(meshes):
    points = [obj.matrix_world @ Vector(corner) for obj in meshes for corner in obj.bound_box]
    return [[min(v[i] for v in points) for i in range(3)], [max(v[i] for v in points) for i in range(3)]]


def hull_size(bounds_pair):
    return [bounds_pair[1][1] - bounds_pair[0][1], bounds_pair[1][0] - bounds_pair[0][0]]


def inspect(kind, tier, previous):
    stem = f"SHIP_{kind}_T{tier}"
    reset()
    bpy.ops.import_scene.fbx(filepath=str(MODELS / f"{stem}.fbx"))
    bpy.context.view_layer.update()
    root, = [o for o in bpy.context.scene.objects if o.parent is None]
    assert root.name == stem and root.location.length < .001
    assert (root.scale - Vector((1, 1, 1))).length < .001
    meshes = [o for o in root.children_recursive if o.type == "MESH"]
    hull = bounds([bpy.data.objects["Hull and continuous deck"]])
    size = hull_size(hull)
    bow, stern, beam = SHIPS[kind][2][tier - 2]
    assert all(abs(measured - nominal) < .015 for measured, nominal in zip(size, (bow - stern, beam))), (stem, size)
    assert size[0] > previous[0] and size[1] > previous[1], (stem, size, previous)
    assert "Class bridge" in bpy.data.objects and bpy.data.objects["Class bridge"].parent == root
    assert hull[0][2] < -.90 < hull[1][2] and hull[1][1] > 0 > hull[0][1]
    extent = bounds(meshes)
    assert extent[1][1] <= hull[1][1] + .12 and extent[0][1] >= hull[0][1] - .12, (stem, extent, hull)
    count = sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons)
    assert count < 35000, (stem, count)
    print(f"PASS {stem}: {size[0]:.2f}×{size[1]:.2f} m hull, {count:,} triangles")
    return size, {"model": stem, "class": kind, "tier": tier, "length_m": round(size[0], 2),
                  "beam_m": round(size[1], 2), "triangles": count, "mesh_count": len(meshes)}


def main():
    result, originals = [], {}
    for kind in SHIPS:
        points = [xyz(v) for p in reference(kind)["parts"] if p["group"] == "HullRoot" for v in p["points"]]
        reference_size = [max(p[i] for p in points) - min(p[i] for p in points) for i in (1, 0)]
        originals[kind] = {"length_m": round(reference_size[0], 2), "beam_m": round(reference_size[1], 2)}
        for tier in (2, 3):
            reference_size, metrics = inspect(kind, tier, reference_size)
            result.append(metrics)
    (OUT / "manifest.json").write_text(json.dumps({
        "source_assemblies": "Assets/_Game/Prefabs/StartingShips/Assemblies/SHIP_*_Start.prefab",
        "blender_axes": {"forward": "+Y", "up": "+Z"},
        "waterline_m": -.9, "originals": originals, "models": result,
    }, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
