"""Build the inland industrial asset set in Blender world metres."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *

palette.update({'ENV_PipeSteel':(.62,.64,.62),'ENV_Flare':(1,.62,.20),
                'ENV_Asphalt':(.36,.37,.38),'MAT_IslandRust':(.66,.36,.20)})

def pad(length,width):
    # Closed grid with consistent cells across the flat fill and vertical quay.
    nx,ny=round(length/2),round(width/2)
    verts=[(length*(i/nx-.5),width*(j/ny-.5),z)
           for z in (-.65,1.5) for j in range(ny+1) for i in range(nx+1)]
    stride=nx+1
    layer=stride*(ny+1)
    faces=[]
    for j in range(ny):
        for i in range(nx):
            k=j*stride+i
            face=(k,k+1,k+1+stride,k+stride)
            faces.extend([tuple(reversed(face)),tuple(v+layer for v in face)])
    perimeter=[*range(nx),*[j*stride+nx for j in range(ny)],
               *[ny*stride+i for i in range(nx,0,-1)],*[j*stride for j in range(ny,0,-1)]]
    for a,b in zip(perimeter,perimeter[1:]+perimeter[:1]):
        faces.append((a,b,b+layer,a+layer))
    obj=mesh('Pad','ENV_Concrete',verts,faces)
    sand=bpy.data.materials.new('MAT_IslandSand')
    sand.diffuse_color=(.89,.68,.32,1)
    obj.data.materials.append(sand)
    for f in obj.data.polygons:
        if f.index<nx*ny*2 and f.index%2:f.material_index=1

def refinery():
    for x in (-7,-1):
        for y in (-2,4):
            drum('TankBase','ENV_Concrete',x,y,0,2.45,2.45,.22)
            drum('Tank','ENV_PipeSteel',x,y,.22,2.2,2.2,3.05)
            drum('Roof','MAT_IslandWhite',x,y,3.27,2.2,1.66,.36)
            drum('Vent','Gunmetal',x,y,3.63,.31,.27,.3,6)
    for y in (-2,4):
        box_piece('Header','ENV_PipeSteel',(-3.9,y,1.15),(12,.42,.42))
    box_piece('Collector','ENV_PipeSteel',(2.1,.1,1.15),(.44,9,.44))
    box_piece('PumpHouse','ENV_Concrete',(5.4,3,1.25),(4.2,3.6,2.5))
    box_piece('Roof','ENV_Asphalt',(5.4,3,2.60),(4.5,3.9,.20))
    box_piece('FlareBase','ENV_Concrete',(6.5,-8,.24),(2.6,2.6,.48))
    drum('FlareStack','Gunmetal',6.5,-8,.48,.54,.26,10.5,8)
    drum('FlareTip','MAT_IslandRust',6.5,-8,10.98,.36,.36,.32,8)
    drum('Flare','ENV_Flare',6.5,-8,11.3,.28,0,.7,6)
    marker('FirePoint',(6.5,-8,12))

def seabed_pipe():
    pipe=drum('Pipe','ENV_PipeSteel',0,0,-7,.38,.38,12,8)
    pipe.location=(0,0,-1.3)
    pipe.rotation_euler.x=math.pi/2
    for y in (-5.65,0,5.65):
        joint=drum('Coupler','Gunmetal',0,y,-1.51,.51,.51,.42,8)
        joint.rotation_euler.x=math.pi/2
    drum('Valve','MAT_IslandRust',0,0,-1.28,.32,.42,.55,8)
    marker('Snap_Next',(0,6,-1.3))

def tanker():
    outline=[(-4.6,-30),(4.6,-30),(5.7,-22),(5.7,19),(3.8,26),(0,30),(-3.8,26),(-5.7,19),(-5.7,-22)]
    n=len(outline)
    verts=[(x*scale,y*length,z) for scale,length,z in [(.7,.94,-1.4),(1,1,.25),(1,1,2.05)] for x,y in outline]
    faces=[tuple(reversed(range(n))),tuple(range(2*n,3*n))]
    for layer in range(2):
        for i in range(n):
            a=layer*n+i;b=layer*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    mesh('Hull','ENV_PipeSteel',verts,faces)
    for x in (-2.4,2.4):
        box_piece('CargoPipe','MAT_IslandRust',(x,1,2.37),(.36,35,.36))
        for y in (-12,-4,4,12):
            drum('Hatch','ENV_Asphalt',x,y,2.06,.83,.83,.23,8)
    box_piece('AftBridge','MAT_IslandWhite',(0,-22,3.25),(7.8,7.2,2.4))
    box_piece('BridgeWindows','Radar Glass',(0,-18.36,3.85),(6.6,.09,.55))
    box_piece('BridgeRoof','ENV_Asphalt',(0,-22,4.53),(8.1,7.45,.18))
    drum('Exhaust','Gunmetal',2.9,-24.4,4.56,.41,.37,.4,8)
    # Lay the ship alongside an X-aligned quay, with its shore side at -Y.
    from mathutils import Matrix
    turn=Matrix.Rotation(-math.pi/2,4,'Z')
    bpy.context.view_layer.update()
    for obj in bpy.context.scene.objects:
        obj.matrix_world=turn@obj.matrix_world
    marker('ShoreConnection',(0,-5.7,0))

def buoy():
    drum('Float','Warning Yellow',0,0,-.37,.43,.7,.75,10)
    drum('Stripe','Gunmetal',0,0,.38,.57,.57,.3,10)
    drum('BeaconPost','Warning Yellow',0,0,.68,.4,.23,.72,8)
    drum('Lens','ENV_Lamp',0,0,1.4,.18,.18,.18,8)
    marker('LampPoint',(0,0,1.53))

def sandbar():
    verts=[(0,0,.08)]
    for ring in range(1,4):
        for k in range(18):
            a=tau*k/18
            r=7*ring/3*(.93+.07*math.sin(3*a))
            verts.append((r*math.cos(a),.84*r*math.sin(a),(.03,-.03,-.1)[ring-1]))
    faces=[(0,1+k,1+(k+1)%18) for k in range(18)]
    for ring in range(2):
        for k in range(18):
            a=1+ring*18+k;b=1+ring*18+(k+1)%18
            faces.append((a,a+18,b+18,b))
    o=mesh('Sandbar','ENV_Seabed',verts,faces)
    sand=bpy.data.materials.new('MAT_IslandSand')
    sand.diffuse_color=(.89,.68,.32,1)
    o.data.materials.append(sand)
    for face in o.data.polygons:
        face.material_index=int(face.index<36)

def boom():
    verts=[]
    for i in range(11):
        y=-10+2*i
        x=.57*math.sin(i*.52)
        verts.extend([(x-.11,y,-.16),(x+.11,y,.045)])
    mesh('Curtain','Gunmetal',verts,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(10)])
    for i in range(10):
        segment=box_piece('Float','MAT_IslandRust',(.57*math.sin((i+.5)*.52),-9+2*i,-.05),(.44,1.78,.26))
        segment.rotation_euler.z=-.14*math.cos((i+.5)*.52)

specs=[
    ('IND_ReclaimPad_S',lambda:pad(20,14),'Terrain','solid'),
    ('IND_ReclaimPad_M',lambda:pad(34,22),'Terrain','solid'),
    ('IND_RefineryShore',refinery,'L3','none'),
    ('IND_SeabedPipe',seabed_pipe,'L0','none'),
    ('IND_MooredTanker',tanker,'L2','solid'),
    ('IND_SandbarBuoy',buoy,'L1','none'),
    ('IND_Sandbar_LP',sandbar,'L0','none'),
    ('IND_OilBoom',boom,'L0','none'),
]
records=[]
for name,make,cls,collision in specs:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    make()
    join_static(name)
    obs=list(bpy.context.scene.objects)
    parts=[o for o in obs if o.type=='MESH']
    box=bounds(parts)
    tris=sum(len(p.vertices)-2 for o in parts for p in o.data.polygons)
    assert tris<={'Terrain':2500,'L0':200,'L1':600,'L2':1500,'L3':3000}[cls],(name,tris)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    empties=[o.name for o in obs if o.type=='EMPTY']
    records.append(dict(name=name,file=name+'.fbx',tris=tris,theme='E',heightClass=cls,
        bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),
        materials=sorted({m.name for o in parts for m in o.data.materials}),pivots=[],
        snaps=[n for n in empties if n.startswith('Snap_')],points=[n for n in empties if not n.startswith('Snap_')],
        collision=collision,notes='Dimensions in Unity axes, metres.'))
    preview(name,cls,box)
path=OUT/'manifest.json'
names={r['name'] for r in records}
(OUT/'manifest_inland_update.json').write_text(json.dumps([r for r in json.loads(path.read_text()) if r['name'] not in names]+records,indent=2))



