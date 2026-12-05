"""Build the open-sea asset set in Blender world metres."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *

palette.update({'MAT_IslandRust':(.66,.36,.20),'ENV_PipeSteel':(.62,.64,.62)})

def atoll():
    n=120
    verts=[]
    for radius,height in [(35,-.55),(36.4,0),(38.3,1.5),(40.5,1.8),(42.7,.95),(44.2,0),(45.4,-.65)]:
        for i in range(n):
            a=tau*i/n
            r=radius+.65*math.sin(3*a)+.36*math.sin(7*a)
            verts.append((r*math.cos(a),r*math.sin(a),height))
    faces=[]
    for j in range(6):
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n
            faces.extend([(a,a+n,b+n),(a,b+n,b)])
    for i in range(n):
        k=(i+1)%n
        faces.extend([(6*n+i,i,k),(6*n+i,k,6*n+k)])
    mesh('Ring','MAT_IslandSand',verts,faces)
    shelf=[(0,0,-.72)]+[(36*math.cos(tau*i/n),36*math.sin(tau*i/n),-.72) for i in range(n)]
    mesh('Shelf','ENV_Seabed',shelf,[(0,i+1,(i+1)%n+1) for i in range(n)])
    for angle in (4.72,3.38,5.75):
        before=set(bpy.data.objects)
        palm()
        offset=Vector((39.7*math.cos(angle),39.7*math.sin(angle),1.55))
        for obj in set(bpy.data.objects)-before:
            obj.location=offset+obj.location*.50
            obj.scale*=.50

def sandbank():
    n=18
    verts=[(0,0,.09)]
    for radius,z in [(.55,.04),(1,-.10)]:
        for i in range(n):
            a=tau*i/n
            verts.append((radius*10*math.cos(a),radius*(2.8*math.sin(a)+.47*math.sin(2*a)),z))
    faces=[(0,i+1,(i+1)%n+1) for i in range(n)]
    faces.extend((i+1,i+n+1,(i+1)%n+n+1,(i+1)%n+1) for i in range(n))
    mesh('Sandbank','ENV_Seabed',verts,faces)

def drift():
    for i,(x,y) in enumerate([(-4.3,.6),(-1.8,2.6),(.9,-2.4),(4,-1.2),(1.7,1.9)]):
        obj=box_piece('Batten','ENV_Wood' if i==0 else ('ENV_Canvas' if i%2 else 'MAT_IslandWhite'),(x,y,.023),(1.15,.34,.10))
        obj.rotation_euler.z=i*1.18
    drum('Barrel','MAT_IslandWhite',-1,-1.2,-.21,.38,.34,.30,7)
    for x in [-.19,.19]:
        box_piece('Vest','MAT_IslandRust',(3+x,1.2,.038),(.33,.58,.10))
    box_piece('VestBack','MAT_IslandRust',(3,1.38,.038),(.6,.22,.10))

def weather():
    drum('Float','MAT_IslandWhite',0,0,-.24,.42,.72,.61,10)
    drum('Collar','ENV_Roof',0,0,.37,.66,.53,.21,10)
    for i in range(3):
        a=tau*i/3
        drum('Strut','ENV_PipeSteel',.29*math.cos(a),.29*math.sin(a),.58,.065,.065,.85,6)
    drum('Instrument','ENV_Roof',0,0,1.43,.39,.33,.23,8)
    drum('Beacon','ENV_Lamp',0,0,1.66,.17,.17,.34,8)
    marker('LampPoint',(0,0,1.94))

specs=[
    ('NAT_AtollRing_L',atoll,'Terrain','solid'),
    ('NAT_Sandbank_Open',sandbank,'L0','none'),
    ('ENV_DebrisField',drift,'L0','none'),
    ('ENV_DriftingBuoy_Weather',weather,'L1','none'),
]
records=[]
for name,make,cls,collision in specs:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    make()
    join_static('NAT_AtollIsle_L' if make==atoll else name)
    bpy.context.object.name=name+'_Visual'
    obs=list(bpy.context.scene.objects)
    parts=[o for o in obs if o.type=='MESH']
    box=bounds(parts)
    tris=sum(len(p.vertices)-2 for o in parts for p in o.data.polygons)
    assert tris<={'Terrain':6000,'L0':200,'L1':600,'L2':1500,'L3':3000}[cls],(name,tris)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    empties=[o.name for o in obs if o.type=='EMPTY']
    records.append(dict(name=name,file=name+'.fbx',tris=tris,theme='F',heightClass=cls,
        bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),
        materials=sorted({m.name for o in parts for m in o.data.materials}),pivots=[],
        snaps=[n for n in empties if n.startswith('Snap_')],points=[n for n in empties if not n.startswith('Snap_')],
        collision=collision,notes='Solid lagoon footprint. Shelf is underwater art only.' if make==atoll else 'Dimensions in Unity axes, metres.'))
    preview(name,cls,box)
path=OUT/'manifest.json'
names={r['name'] for r in records}
(OUT/'manifest_open_update.json').write_text(json.dumps([r for r in json.loads(path.read_text()) if r['name'] not in names]+records,indent=2))




