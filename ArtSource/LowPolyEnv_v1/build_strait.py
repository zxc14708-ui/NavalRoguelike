"""Build the strait shore kit in Blender world metres."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *

palette.update({'ENV_RockStrata':(.62,.58,.52),'MAT_IslandCliff':(.66,.58,.48),
                'ENV_Asphalt':(.36,.37,.38),'ENV_PineHighlight':(.20,.44,.28)})

def cliff(i):
    width=(8,10,12)[i]
    vertices=[]
    for row in range(4):
        for k in range(7):
            x=width*(k/6-.5)
            z=row*(1.4+i*.24)+(.24*math.sin(k*1.7+i) if row else 0)
            y=1.3-.54*row+.43*math.sin(k*1.4+row*.65+i)
            vertices.append((x,y,z))
    faces=[]
    for r in range(3):
        for k in range(6):
            a=7*r+k
            faces.extend([(a,a+7,a+8),(a,a+8,a+1)])
    o=mesh('Cliff','ENV_RockStrata',vertices,faces)
    for k in range(6):
        a=vertices[14+k];b=vertices[15+k]
        mesh('Stratum','MAT_IslandCliff',[a,b,(b[0],b[1]+.17,b[2]+.17),(a[0],a[1]+.17,a[2]+.17)],[(0,3,2,1)])

def pine(count):
    for j in range(count):
        x=(j%3-1)*2.3;y=(j//3-.25)*2.4+(j%2)*.75
        scale=1.055+.055*math.cos(j*3)
        drum('Trunk','ENV_Bark',x,y,0,.19,.15,3*scale,7)
        for k in range(3):
            radius=(1.25-.23*k)*scale
            z=(1.6+1.03*k)*scale
            verts=[(x+radius*math.cos(tau*h/7),y+radius*math.sin(tau*h/7),z) for h in range(7)]
            verts.append((x+.12,y,z+1.6*scale))
            mesh('Canopy','ENV_PineHighlight' if k%2 else 'MAT_IslandTree',verts,
                 [(h,(h+1)%7,7) for h in range(7)]+[tuple(reversed(range(7)))],[1]*7+[0])

def spit():
    vertices=[];faces=[]
    for j in range(10):
        y=-9+j*2
        w=.45+2.5*math.sin(math.pi*j/9)
        for k in range(8):
            a=tau*k/8
            vertices.append((w*math.cos(a)+.55*math.sin(j*.65), y, -.32+(1.1+.66*math.sin(j*.48))*math.sin(a)))
        if j:
            for k in range(8):
                a=(j-1)*8+k;b=(j-1)*8+(k+1)%8
                faces.extend([(a,b+8,b),(a,a+8,b+8)])
    faces.extend([tuple(range(8)),tuple(reversed(range(72,80)))])
    mesh('Rock','MAT_IslandCliff',vertices,faces)

def fort(ruin):
    box_piece('Footing','ENV_Concrete',(0,0,.24),(8,8,.48))
    for side in (-1,1):
        box_piece('Wall','ENV_RockStrata',(side*3.4,0,1.15 if ruin else 1.7),(.9,7,1.35 if ruin else 2.5))
    for j in range(4 if ruin else 7):
        x=j-3
        box_piece('Parapet','MAT_IslandCliff',(x,3.35,1 if ruin else 2.15),(.93,.9,1.2 if ruin else 3.4))
        if not ruin and j%2==0:box_piece('Merlon','ENV_RockStrata',(x,3.35,4.22),(.74,.9,.75))
    if ruin:
        for j in range(5):
            box_piece('Rubble','MAT_IslandCliff',(j*.8-1.6,1-j*.37,.64),(.66,.53,.42)).rotation_euler.z=j*.67

def channel(port):
    drum('Foot','ENV_Concrete',0,0,-.42,.44,.44,.6,8)
    color='MAT_IslandTree' if port else 'MAT_IslandWhite'
    drum('Post',color,0,0,.18,.29,.25,1.45,8)
    drum('Top',color,0,0,1.63,.42,.32 if port else .13,.43,8)
    drum('Lens','ENV_Lamp',0,0,2.06,.16,.16,.18,8)
    marker('LampPoint',(0,0,2.15))

def route(rail):
    box_piece('Bed','ENV_RockStrata' if rail else 'ENV_Asphalt',(0,0,.033),(2.3 if rail else 4,10,.066))
    if rail:
        for x in [-.62,.62]:box_piece('Rail','Gunmetal',(x,0,.17),(.11,10,.11))
        for j in range(10):box_piece('Sleeper','ENV_Wood',(0,j-4.5,.1),(1.9,.27,.1))
    else:
        for y in [-3.3,0,3.3]:box_piece('Stripe','MAT_IslandWhite',(0,y,.068),(.14,1.6,.004))
    marker('ShoreConnection',(0,-5,0))
    marker('Snap_Next',(0,5,0))

specs=[
    *[(f'NAT_CliffFace_{v}',lambda i=i:cliff(i),'L2','none') for i,v in enumerate('ABC')],
    ('NAT_PineCluster_S',lambda:pine(3),'L2','none'),
    ('NAT_PineCluster_M',lambda:pine(6),'L2','none'),
    ('NAT_FjordSpit',spit,'Terrain','solid'),
    ('MIL_OldFort',lambda:fort(False),'L2','none'),
    ('MIL_OldFort_Ruin',lambda:fort(True),'L2','none'),
    ('ENV_ChannelMarker_Port',lambda:channel(True),'L1','none'),
    ('ENV_ChannelMarker_Starboard',lambda:channel(False),'L1','none'),
    ('ENV_BankRoad',lambda:route(False),'L0','none'),
    ('ENV_BankRail',lambda:route(True),'L0','none'),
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
    assert tris<={'Terrain':2500,'L0':200,'L1':600,'L2':1500}[cls],(name,tris)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    empties=[o.name for o in obs if o.type=='EMPTY']
    records.append(dict(name=name,file=name+'.fbx',tris=tris,theme='D',heightClass=cls,
        bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),
        materials=sorted({m.name for o in parts for m in o.data.materials}),pivots=[],
        snaps=[n for n in empties if n.startswith('Snap_')],points=[n for n in empties if not n.startswith('Snap_')],
        collision=collision,notes='Dimensions in Unity axes, metres.'))
    preview(name,cls,box)
path=OUT/'manifest.json'
names={r['name'] for r in records}
path.write_text(json.dumps([r for r in json.loads(path.read_text()) if r['name'] not in names]+records,indent=2))


