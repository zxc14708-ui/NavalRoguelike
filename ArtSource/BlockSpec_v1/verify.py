"""Round-trip FBX checks and manifest for the Unity handoff."""
import json
import math
import sys
from pathlib import Path

from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build import BRANCHES, MODELS, OUT, PROJECT, SOURCES, load, reset, stem

PALETTE = {"Naval Blue Grey", "Deck Grey", "Nonslip deck", "Gunmetal", "Sensor Glass", "Radar Glass",
           "Warning Yellow", "Sam Blue", "Medical White"}
ROLES = {"AP": "Warning Yellow", "PD": "Sam Blue", "Rapid": "Warning Yellow",
         "Precision": "Medical White", "AA": "Sam Blue", "HE": "Warning Yellow",
         "Heavy": "Medical White", "Cluster": "Warning Yellow"}
MOUNTS = {"Autocannon": "ModuleDeck", "Gun76": "ModuleDeck", "Nobong": "DeckAdapter", "Vls": "VLSDeckFlange"}


def read(path):
    reset()
    root = load(path)
    objects = {obj.name: obj for obj in [root, *root.children_recursive]}
    return root, objects


def triangles(objects):
    return sum(len(p.vertices) - 2 for o in objects if o.type == "MESH" for p in o.data.polygons)


def bounds(meshes):
    corners = [obj.matrix_world @ v.co for obj in meshes if obj.type == "MESH" for v in obj.data.vertices]
    return tuple(tuple(op(v[i] for v in corners) for i in range(3)) for op in (min, max))


def equal(a, b, message, tolerance=.001):
    assert max(abs(x - y) for x, y in zip(a, b)) <= tolerance, (message, tuple(a), tuple(b))


def check(weapon, branch, reference):
    name = stem(weapon, branch)
    root, objects = read(MODELS / f"{name}.fbx")
    meshes = [obj for obj in objects.values() if obj.type == "MESH"]
    chosen = {material.name for obj in meshes for material in obj.data.materials}
    assert chosen <= PALETTE, (name, sorted(chosen - PALETTE))
    assert ROLES[branch] in chosen, (name, "branch mark")
    equal(root.scale, (1, 1, 1), "root scale")
    equal(root.location, (0, 0, 0), "root position")
    assert root.name == name and all(obj.type in {"MESH", "EMPTY"} for obj in objects.values())
    geometry = bounds(meshes)
    assert abs(geometry[0][2]) < .002, (name, geometry)
    assert geometry[1][2] <= reference["bounds"][1][2] + .301, (name, geometry, reference["bounds"])
    tris = triangles(meshes)
    assert tris <= math.floor(reference["triangles"] * 1.3), (name, tris, reference["triangles"])
    base = objects["FixedLauncherHousing" if weapon == "Vls" else "FixedBase"]
    footprint = bounds([base])
    for edge, expected in zip(footprint, reference["base"]):
        equal(edge[:2], expected[:2], f"{name} original footprint")
    assert all(abs(c) <= 1.001 for edge in footprint for c in edge[:2])
    actual = {}
    for node, old in reference["nodes"].items():
        obj = objects[node]
        position = obj.matrix_world.translation
        parent_name = obj.parent.name if obj.parent != root else "$root"
        assert parent_name == old["parent"], (name, node, parent_name, old["parent"])
        if node == "Muzzle" and weapon in {"Autocannon", "Gun76"}:
            equal((position.x, position.z), (old["position"][0], old["position"][2]), f"{name} muzzle axis")
            end = max(
                (mesh.matrix_world @ vertex.co).y
                for mesh in obj.parent.children_recursive if mesh.type == "MESH" for vertex in mesh.data.vertices
            )
            assert 0.0 <= position.y - end <= .12, (name, "muzzle ahead of bore", end, position)
        else:
            equal(position, old["position"], f"{name} {node}")
        for row, expected in zip(obj.matrix_world.to_3x3(), old["basis"]):
            equal(row, expected, f"{name} {node} basis")
        actual[node] = {"parent": parent_name, "position_blender": [round(float(v), 4) for v in position]}
        if node.startswith("VLSHatch_"):
            assert obj.type == "MESH" and obj.parent == root
            edges = bounds([obj])
            for edge, expected in zip(edges, old["bounds"]):
                equal(edge, expected, f"{name} hinge/cell bounds", .0012)
        if node.startswith("HatchWarning_"):
            assert obj.type == "MESH" and obj.parent == root
            assert obj.data.materials[0].name == ROLES[branch]
    for mount, parent, local_direction, world_direction in (
            [("BarrelSpin", "ElevationPivot", Vector((0, 0, 1)), Vector((0, 1, 0)))] if branch == "PD"
            else [("RadarPivot", "TurretPivot", Vector((0, 1, 0)), Vector((0, 0, 1)))] if branch == "AA"
            else []):
        obj = objects[mount]
        assert obj.type == "EMPTY" and obj.parent.name == parent
        assert len([child for child in obj.children if child.type == "MESH"]) == 1
        assert (obj.matrix_world.to_3x3() @ local_direction).normalized().dot(world_direction) > .999
        actual[mount] = {"parent": parent, "position_blender": [round(float(v), 4) for v in obj.matrix_world.translation]}
    return {"model": name, "source": SOURCES[weapon], "role_material": ROLES[branch],
            "triangles": tris, "reference_triangles": reference["triangles"],
            "bounds_blender_m": [[round(v, 4) for v in edge] for edge in geometry],
            "base_footprint_m": [round(footprint[1][i] - footprint[0][i], 4) for i in range(2)],
            "materials": sorted(chosen), "nodes": actual}


def source_spec(weapon):
    root, objects = read(PROJECT / SOURCES[weapon])
    nodes = ["TurretPivot", "ElevationPivot", "Muzzle"]
    if weapon == "Nobong":
        nodes.extend(("Barrel", "Muzzle_01", "Muzzle_02"))
    if weapon == "Vls":
        nodes = [f"{prefix}_{i:02}" for prefix in ("VLSHatch", "HatchWarning", "LaunchPoint") for i in range(1, 9)]
    data = {}
    for node in nodes:
        obj = objects[node]
        data[node] = {
            "position": tuple(obj.matrix_world.translation),
            "basis": tuple(tuple(row) for row in obj.matrix_world.to_3x3()),
            "parent": obj.parent.name if obj.parent != root else "$root",
            "bounds": bounds([obj]) if obj.type == "MESH" else None,
        }
    return {"triangles": triangles(objects.values()), "bounds": bounds(objects.values()),
            "base": bounds([objects[MOUNTS[weapon]]]), "nodes": data}


def main():
    inspected = []
    for weapon, branches in BRANCHES.items():
        reference = source_spec(weapon)
        for (branch, _) in branches:
            row = check(weapon, branch, reference)
            inspected.append(row)
            print(f"PASS {row['model']} {row['triangles']}/{row['reference_triangles']} tris, "
                  f"footprint {row['base_footprint_m']}", flush=True)
    manifest = {
        "format": "FBX",
        "units": "metres",
        "blender_axes": {"forward": "+Y", "up": "+Z"},
        "fbx_scale_mode": "FBX_SCALE_NONE",
        "models": inspected,
    }
    (OUT / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
