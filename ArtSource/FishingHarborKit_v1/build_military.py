"""Build the compact naval landing, shore watch post and utility boat."""
from pathlib import Path
import json
import sys

import bpy

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / 'Stage4Ekranoplan_v1'))
from geometry import Mesh, PALETTE, hull, node

CONCRETE, DARK, WHITE = 'MAT_IslandCliff', 'MAT_IslandRock', 'MAT_IslandWhite'
GREEN, RED, RUST = 'MAT_IslandTree', 'MAT_IslandRed', 'MAT_IslandRust'
PALETTE.update({CONCRETE:(.42,.39,.34),DARK:(.33,.32,.30),WHITE:(.86,.86,.82),
                GREEN:(.10,.25,.12),RED:(.60,.13,.10),RUST:(.38,.21,.12),
                'MIL_HarborGlass':(.05,.13,.16),'MIL_HarborHull':(.32,.40,.42)})


def pier(m):
    m.box((0,0,.43),(5.40,9.60,.64),CONCRETE,bevel=.13)
    for y in (-4,-.7,2.7,4.1):
        for x in (-1.98,1.98):
            m.box((x,y,-.68),(.57,.62,2.55),DARK)
    for side in (-1,1):
        x=2.43*side
        m.box((2.53*side,.03,.76),(.29,9.42,.12),WHITE)
        for y in (-3.87,-1.4,1.5,3.78):
            m.box((2.7*side,y,.23),(.14,.72,.42),DARK,bevel=.045)
            m.tube((x,y,.76),(0,0,1),[(0,.13),(.23,.104),(.29,.16)],DARK,n=8)
    m.box((0,4.57,.762),(4.5,.32,.028),WHITE)
    m.box((-.47,0,.755),(.075,7.88,.014),WHITE)
    for y in (-1.82,1.83):
        m.box((0,y,.751),(5.0,.035,.018),DARK)
    for x in (-2.37,2.37):
        m.box((x,4.34,1.04),(.22,.20,.54),GREEN,bevel=.046)
        m.box((x,4.34,1.32),(.19,.17,.16),RED if x<0 else WHITE,bevel=.012)
    m.box((-1.6,2.14,.95),(.93,.65,.39),GREEN,bevel=.064)
    m.box((-1.76,2.88,.88),(.62,.54,.25),RUST,bevel=.031)


def post(m):
    glass='MIL_HarborGlass'
    m.box((0,0,.11),(2.35,1.83,.22),CONCRETE,bevel=.13)
    m.box((0,.02,.83),(1.98,1.48,1.23),GREEN,bevel=.095)
    m.box((0,0,1.65),(2.32,1.73,.27),DARK,bevel=.13)
    m.box((-.55,-.744,.92),(.51,.078,.94),DARK,bevel=.035)
    m.box((.46,-.751,1.14),(.73,.067,.39),glass,bevel=.049)
    m.box((.46,-.796,1.13),(.043,.022,.41),CONCRETE)
    for side in (-1,1):
        m.box((.99*side,.24,1.15),(.038,.69,.34),glass,bevel=.031)
    m.box((.80,.55,1.82),(.34,.30,.16),CONCRETE,bevel=.045)
    m.beam((.80,.55,1.83),(.80,.55,2.43),.058,DARK)
    m.beam((.62,.55,2.33),(1.00,.55,2.33),.036,DARK)
    m.box((-.69,-.73,1.47),(.16,.088,.13),WHITE)


def boat(m):
    hull(m,[(-2.72,.58,-.33,-.08,.37),(-2.18,.83,-.49,-.12,.41),
            (-.47,.92,-.51,-.09,.44),(1.35,.76,-.42,.005,.48),
            (2.55,.34,-.24,.08,.57),(2.90,.035,-.12,.12,.64)],
         deck=CONCRETE)
    m.colors = ['MIL_HarborHull' if v=='Enemy hull grey' else DARK if v=='Enemy Dark' else v for v in m.colors]
    m.box((0,.52,.72),(1.16,1.35,.57),'MIL_HarborHull',bevel=.12)
    m.box((0,.54,1.19),(1.13,1.27,.46),'MIL_HarborGlass',bevel=.12)
    m.box((0,.49,1.46),(1.27,1.39,.12),WHITE,bevel=.10)
    m.beam((.22,.46,1.51),(.22,.49,2.08),.058,DARK)
    m.box((0,-1.32,.54),(.76,.74,.20),GREEN,bevel=.075)
    m.box((-.72,-.58,.42),(.20,.51,.19),DARK,bevel=.02)
    m.box((.72,-.58,.42),(.20,.51,.19),DARK,bevel=.02)
    m.box((0,-2.36,.515),(.27,.26,.12),RED,bevel=.035)
    for side in (-1,1):
        m.beam((side*.6,1.12,.56),(side*.29,2.48,.65),.065,WHITE)


ASSETS = {
    'ENV_MilitaryIslandPier':(pier,{'ShoreConnection':(0,-4.8,.75),'PierEnd':(0,4.8,.75),
                                 'WatchBase':(-1.40,-2.72,.75),'ServiceBerth':(-4.31,.38,0)}),
    'MIL_HarborWatchPost':(post,{'GroundOrigin':(0,0,0)}),
    'ENV_MilitaryServiceBoat':(boat,{'WaterlineOrigin':(0,0,0)}),
}


def main():
    output = HERE/'MilitaryModels'
    output.mkdir(exist_ok=True)
    report = {}
    for name,(build,sockets) in ASSETS.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.unit_settings.system = 'METRIC'
        root = node(name,scene.collection)
        mesh = Mesh()
        build(mesh)
        art = mesh.object(name+'_Visual',scene.collection,root)
        for key,co in sockets.items():
            node(key,scene.collection,root,co)
        for material in art.data.materials:
            material.use_nodes = True
            shader = material.node_tree.nodes.get('Principled BSDF')
            shader.inputs['Base Color'].default_value = material.diffuse_color
            shader.inputs['Roughness'].default_value = .86
        triangles = sum(len(face.vertices)-2 for face in art.data.polygons)
        assert 0 < triangles < 1000, (name,triangles)
        report[name] = {'triangles':triangles,'sockets':sockets}
        bpy.ops.object.select_all(action='SELECT')
        bpy.ops.export_scene.fbx(filepath=str(output/(name+'.fbx')),use_selection=True,
            object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',
            global_scale=1,apply_scale_options='FBX_SCALE_UNITS',apply_unit_scale=True,
            bake_anim=False,add_leaf_bones=False,use_triangles=True,mesh_smooth_type='FACE')
    (output/'manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')


if __name__ == '__main__':
    main()
