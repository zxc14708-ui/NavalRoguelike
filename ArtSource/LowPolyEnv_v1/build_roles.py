"""Generate the six base roles and their damage states from metres in Blender axes."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *

roles=['MIL_RoleRadar','MIL_RoleMissile','MIL_RoleHeli','MIL_RoleSupply','MIL_RoleFuel','MIL_SubPen']
props=['MIL_Sandbags','MIL_AlarmPole','MIL_CamoNet']
steel='ENV_PipeSteel'
dark='Gunmetal'
red='Emergency Red'
base='ENV_Concrete'

def block(pos,size,mat=steel):
    return box_piece('Panel',mat,pos,size)

def pivot(name,pos,obj):
    marker(name,pos)
    parent=bpy.context.object
    obj.parent=parent
    obj.location-=Vector(pos)

def fabric(positions,faces,weights):
    return mesh('Fabric','ENV_Canvas',positions,faces,weights)

def role(i,state):
    ruined=state=='_Ruin'
    if state=='_Debris':
        for k in range(6):
            a=tau*k/6
            obj=block((1.4*math.cos(a),1.4*math.sin(a),.32),(.85,.66,.56) if i==3 else (1.24,.47,.24),('ENV_Wood' if i==3 else steel) if k%2 else dark)
            obj.name=f'Debris_{k+1:02}'
            obj.rotation_euler=(.13*k,.2,a)
        return
    if i==5:
        for x in [-3.5,3.5]:
            block((x,0,.42),(1.3,11,1.64),base)
        block((0,-4.8,.42),(6,1.4,1.64),base)
        marker('ShoreConnection',(0,-5.5,0))
    else:
        block((0,0,.18),(10,8,.36),base)
    if ruined:
        if i==0:
            block((0,0,.88),(5,4,1),dark)
            block((1,.2,1.8),(5.5,.65,1.5),steel).rotation_euler.y=.23
        elif i==1:
            drum('Mound','ENV_Moss',0,0,.36,4,2.7,1.1,8)
            block((0,0,1.47),(3.8,3.4,.12),dark)
            block((0,-1.4,1.7),(3.7,1.4,.22),steel).rotation_euler.x=.28
        elif i==2:
            for x in [-1,1]:block((x,0,.4),(.46,3,.08),'MAT_IslandWhite')
            block((0,0,.4),(2,.46,.08),'MAT_IslandWhite')
            block((3.3,.5,.83),(2.3,4.1,.7),dark).rotation_euler.y=.14
        elif i==3:
            for k in range(3):
                block((k*2-2,k%2,.79),(2.5,1.4,.66),dark if k%2 else 'ENV_Wood').rotation_euler.z=.25*k
        elif i==4:
            for x,y in [(-2.8,1),(0,-.8),(2.8,1)]:
                drum('BurntTank',dark,x,y,.36,1.36,1.3,1.06)
                drum('Roof',steel,x+.18,y,1.44,1.28,.52,.23).rotation_euler.y=.24
        else:
            block((3.3,1,1.46),(1.2,3,.38),dark).rotation_euler.y=.2
    elif i==0:
        block((0,0,1.55),(5,4,2.4))
        block((0,0,2.9),(5.2,4.2,.4),red)
        drum('Tower',dark,0,0,3.1,.78,.48,5.1,8)
        panel=block((0,0,9),(6,.65,1.65),steel)
        pivot('Pivot_Radar',(0,0,8.2),panel)
    elif i==1:
        drum('Mound','ENV_Moss',0,0,.36,4,2.7,1.6,8)
        block((0,0,1.94),(4.7,3.8,.36),red)
        block((0,0,2.15),(3.8,3.3,.12),dark)
        block((0,0,2.14),(4.5,.45,.15),red)
        for side in [-1,1]:
            pos=(0,side*1.6,2.24)
            lid=block((0,pos[1],pos[2]+.82),(3.9,.26,1.65))
            pivot('Pivot_HatchL' if side<0 else 'Pivot_HatchR',pos,lid)
    elif i==2:
        for x in [-1,1]: block((x,0,.40),(.46,3,.08),'MAT_IslandWhite')
        block((0,0,.40),(2,.46,.08),'MAT_IslandWhite')
        block((3.4,.5,1.16),(2.2,4,1.6))
        block((3.4,.5,2.08),(2.4,4.2,.24),red)
        drum('Post',dark,-3,0,.36,.1,.1,2,6)
        fabric([(-3,0,2.3),(-3,0,1.9),(-1.8,.12,2.07)],[(0,1,2)],[0,0,1])
    elif i==3:
        for k,(x,y,z) in enumerate([(-2,-1,1),(-2,1,1),(-2,1,2.3)]):
            block((x,y,z),(3.4,1.45,1.25),red if k==2 else steel)
            for dx in [-1.2,-.6,0,.6,1.2]: block((x+dx,y-.74,z),(.1,.08,1.1),dark)
        for x in [.5,4]:
            for y in [-2,2]: block((x,y,2),(.24,.24,3.3),steel)
            block((x,0,3.65),(.28,4.3,.28),red)
        block((2.2,2,3.65),(3.8,.26,.26),red)
        block((2,-.4,.83),(1.3,1.5,.75),'Warning Yellow')
        for x in [1.75,2.65]:
            block((x,.52,1.19),(.14,.2,1.6),dark)
            block((x,1,.49),(.14,1,.19),dark)
    elif i==4:
        for x,y in [(-2.8,1),(0,-.8),(2.8,1)]:
            drum('Tank',steel,x,y,.36,1.36,1.36,2.7)
            drum('Roof',red,x,y,3.06,1.4,.57,.45)
            drum('Cap','Warning Yellow',x,y,3.51,.43,.43,.12)
        block((0,2.3,.7),(7,.32,.34),dark)
    else:
        block((3.5,1,2),(.6,.6,2),dark)
        block((2.3,1,3.18),(3,.72,.4),red)
        block((-3.5,0,1.32),(.58,9,.14),red)
    if not ruined:
        marker('TargetPoint',(3.5 if i==5 else 0,0,1.45))
        signal=[(2,1,3.16),(2.12,0,2.25),(3.4,1,2.25),
                (2.2,2,3.82),(0,-.8,3.68),(3.5,1,3.43)][i]
        marker('SignalPoint',signal)
    intact=[(1,1.5,3.18),(1,0,2.27),(3.4,.5,2.27),(2.2,2,3.86),(0,-.8,3.72),(3.5,1,3.45)]
    wreck=[(1,.2,2.66),(0,-1.4,1.92),(3.3,.5,1.25),(0,1,1.2),(0,-.8,1.79),(3.3,1,1.73)]
    point=(wreck if ruined else intact)[i]
    marker('SmokePoint',point)
    if i==4:
        for j,(x,y) in enumerate([(-2.8,1),(0,-.8),(2.8,1)]):
            marker('FirePoint' if j==0 else f'FirePoint_{j+1:02}',(x,y,point[2]))
    else:
        marker('FirePoint',(point[0]+.12,point[1],point[2]))

def prop(i):
    if i==0:
        for k in range(9):
            obj=block(((k%5)*.8-1.6+(k//5)*.4,0,.23+.36*(k//5)),(.86,.66,.45),'ENV_Canvas')
            bevel=obj.modifiers.new('Corners','BEVEL'); bevel.width=.12; bevel.segments=1
            bpy.context.view_layer.objects.active=obj; bpy.ops.object.modifier_apply(modifier=bevel.name)
    elif i==1:
        drum('Pole',dark,0,0,0,.18,.13,2.58,8)
        drum('Beacon',red,0,0,2.58,.25,.17,.42,8)
        marker('SignalPoint',(0,0,2.88))
    else:
        for x in [-2,2]:
            for y in [-1.5,1.5]: drum('Post',dark,x,y,0,.11,.09,2,6)
        fabric([(-2,-1.5,2),(2,-1.5,2),(2,1.5,2),(-2,1.5,2),(0,0,1.56)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4)],[0,0,0,0,1])

def export(name,i,state,cls):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    role(i,state) if name not in props else prop(i)
    moving=[o for o in bpy.context.scene.objects if o.parent]
    if state!='_Debris':
        bpy.ops.object.select_all(action='DESELECT')
        static=[o for o in bpy.context.scene.objects if o.type=='MESH' and o not in moving]
        for o in static:o.select_set(True)
        bpy.context.view_layer.objects.active=static[0]
        bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        bpy.context.object.name=name+'_Visual'
    obs=list(bpy.context.scene.objects)
    box=bounds(obs)
    parts=[o for o in obs if o.type=='MESH']
    tris=sum(len(p.vertices)-2 for o in parts for p in o.data.polygons)
    assert tris<=({'L3':3000,'L2':1500,'L1':600}[cls])
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    points=[o.name for o in obs if o.type=='EMPTY' and not o.name.startswith('Pivot_')]
    pivots=[dict(name=o.name,axis='Y' if i==0 else 'X') for o in obs if o.name.startswith('Pivot_')]
    record=dict(name=name,file=name+'.fbx',tris=tris,heightClass=cls,theme='C',bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),materials=sorted({m.name for o in parts for m in o.data.materials}),pivots=pivots,snaps=[],points=points,collision='none' if state=='_Debris' or name in props else 'solid',notes='Open dock, sea to Blender +Y.' if i==5 else '')
    preview(name,cls,box)
    return record

if __name__ == '__main__':
    records=json.loads((OUT/'manifest.json').read_text())
    new=[export(n+s,i,s,'L1' if s=='_Debris' else ('L3','L2','L1','L2','L2','L2')[i]) for i,n in enumerate(roles) for s in ('','_Ruin','_Debris')]
    new.extend(export(n,i,'','L2' if i==1 else 'L1') for i,n in enumerate(props))
    (OUT/'manifest.json').write_text(json.dumps([r for r in records if r['name'] not in {v['name'] for v in new}]+new,indent=2))

