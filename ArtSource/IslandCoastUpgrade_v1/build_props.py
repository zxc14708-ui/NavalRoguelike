"""Build original low-poly props for the coastal settlement pass."""
from pathlib import Path
import math
import sys

import bpy

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / 'Stage4Ekranoplan_v1'))
from geometry import Mesh, PALETTE, node

ENV = HERE.parents[1] / 'Assets/_Game/Resources/Environment'
ROCK, CLIFF, SAND = 'MAT_IslandRock', 'MAT_IslandCliff', 'MAT_IslandSand'
WHITE, RED, RUST = 'MAT_IslandWhite', 'MAT_IslandRed', 'MAT_IslandRust'
GREEN, GRASS = 'MAT_IslandTree', 'MAT_IslandGrass'
PALETTE.update({ROCK:(.23,.27,.29), CLIFF:(.32,.35,.33), SAND:(.66,.56,.38),
                WHITE:(.87,.85,.72), RED:(.55,.12,.06), RUST:(.36,.20,.10),
                GREEN:(.20,.29,.19), GRASS:(.34,.41,.24)})


def skiff(mesh):
    hull = [(-.54,-1.82),(.54,-1.82),(.72,-.95),(.69,.65),(.43,1.45),
            (0,1.95),(-.43,1.45),(-.69,.65),(-.72,-.95)]
    mesh.loft([[(x*f,y,z) for x,y in hull] for f,z in ((.54,-.29),(.91,-.04),(1,.26))],
              RED, bands=[RED]*len(hull))
    mesh.prism([(x*.87,y*.92) for x,y in hull], .25,.29, WHITE)
    for sign in (-1,1):
        for a,b in zip(hull,hull[1:]+hull[:1]):
            if sign*a[0] >= 0 and sign*b[0] >= 0:
                mesh.beam((*a,.31),(*b,.31),.09,RUST)
    for y,w in ((-1.22,1.05),(-.15,1.23),(.86,.93)):
        mesh.box((0,y,.41),(w,.24,.10),RUST,bevel=.03)
    mesh.box((0,-1.76,.41),(.37,.46,.33),CLIFF,bevel=.08)
    mesh.box((.24,.5,.40),(.39,.43,.23),GREEN,bevel=.04)
    mesh.box((-.23,-.61,.39),(.41,.50,.19),SAND,bevel=.09)


def fish_yard(mesh):
    for x in (-1.25,1.25):
        for y in (-.65,.65):
            mesh.box((x,y,.86),(.13,.13,1.72),RUST)
    for x in (-1.25,1.25):
        mesh.beam((x,-.75,1.70),(x,.75,1.55),.13,RUST)
    mesh.box((0,0,1.69),(2.9,1.74,.10),RED,bevel=.10)
    for x,y,n in ((-.64,.21,2),(.18,.08,1),(.85,-.61,1),(-.95,-.84,1)):
        for tier in range(n):
            mesh.box((x,y,.14+tier*.26),(.56,.42,.26),SAND if x<0 else GRASS,bevel=.03)
            mesh.box((x,y,.275+tier*.26),(.51,.37,.04),RUST,bevel=.03)
    mesh.box((.63,.41,.38),(.91,.50,.12),RUST)
    for x in (.29,.97):
        mesh.box((x,.41,.17),(.09,.27,.34),RUST)


def shore_stones(mesh):
    for i,(x,y,r) in enumerate(((-.65,.15,.37),(.19,-.38,.26),(.46,.25,.44),(.04,.65,.18))):
        outline=[(x+r*math.cos(k*math.tau/6+i),y+r*.77*math.sin(k*math.tau/6+i)) for k in range(6)]
        mesh.loft([[(x+(u-x)*f,y+(v-y)*f,z) for u,v in outline]
                   for f,z in ((.70,-.13),(1,r*.35),(.48,r*.77))], ROCK)
        mesh.colors[-1] = CLIFF


def service_station(mesh):
    mesh.box((0,0,.10),(2.8,1.9,.20),CLIFF,bevel=.13)
    mesh.box((-.42,0,.66),(1.47,1.21,1.03),GREEN,bevel=.10)
    mesh.box((-.42,0,1.22),(1.63,1.37,.10),CLIFF,bevel=.10)
    for x in (-.86,-.65,-.44,-.23):
        mesh.box((x,-.62,.74),(.09,.045,.38),ROCK)
    mesh.box((.76,.14,.47),(.53,.59,.54),SAND,bevel=.08)
    mesh.box((.76,-.31,.35),(.54,.34,.29),RUST,bevel=.06)
    mesh.beam((-.90,.41,1.17),(-.90,.41,1.54),.12,ROCK)


def export(folder, name, model):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    root = node(name, scene.collection)
    mesh = Mesh()
    model(mesh)
    obj = mesh.object(name + '_Visual', scene.collection, root)
    triangles = sum(len(face.vertices)-2 for face in obj.data.polygons)
    assert 0 < triangles <= 700, (name, triangles)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(ENV / folder / (name + '.fbx')), use_selection=True,
        object_types={'MESH','EMPTY'}, axis_forward='-Z', axis_up='Y',
        global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
        bake_anim=False, mesh_smooth_type='FACE', use_triangles=True, add_leaf_bones=False)
    print(f'{name}: {triangles} triangles', flush=True)


if __name__ == '__main__':
    export('Props', 'ENV_CoastSkiff', skiff)
    export('Props', 'ENV_FishingWorkyard', fish_yard)
    export('Nature', 'NAT_ShoreStones', shore_stones)
    export('Military', 'MIL_ServiceStation', service_station)
