"""Generate three interchangeable 200 m quay facility layouts."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *

palette.update({'ENV_Asphalt':(.36,.37,.38),'MAT_IslandRust':(.66,.36,.20)})
steel='ENV_PipeSteel'
dark='Gunmetal'
red='Emergency Red'
concrete='ENV_Concrete'

def layout(kind):
    boxes=[]
    def block(name,mat,x,y,z,w,d,h,solid=False):
        obj=box_piece(name,mat,(x,y,z),(w,d,h))
        if solid:
            boxes.append(dict(name=name,center=[x,z,y],size=[w,h,d]))
        return obj
    def tank(x,y):
        drum('Footing',concrete,x,y,0,5.1,5.1,.32)
        drum('Shell',steel,x,y,.32,4.8,4.8,4.3,12)
        drum('Roof',red,x,y,4.62,4.8,3.8,.65,12)
        boxes.append(dict(name='Tank',center=[x,2.3,y],size=[8,4.6,8]))
    marker('ShoreConnection',(0,0,0))
    block('Apron','ENV_Asphalt',0,-6,.02,200,10,.04)
    for x in range(-96,97,8):
        block('EdgeStripe','MAT_IslandWhite',x,-1.25,.05,4.4,.18,.04)
    for x in range(-95,96,10):
        drum('Bollard',dark,x,-.65,0,.37,.32,.74,6)
    if kind=='Cargo':
        for i,x in enumerate((-52,51)):
            for dx in (-4,4):
                for dy in (-3,3):
                    block('CraneLeg',steel,x+dx,-23+dy,3.7,.9,.9,7.4,True)
            block('Gantry',red,x,-23,7.6,9,7,.7)
            marker('Pivot_Boom' if i==0 else 'Pivot_Boom_02',(x,-20,7.9))
            pivot_obj=bpy.context.object
            boom=block('Boom',steel,x,-16.6,7.9,1.3,6.8,.7)
            boom.parent=pivot_obj
            boom.location-=Vector((x,-20,7.9))
            bpy.context.view_layer.objects.active=boom
            bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
        for i,x in enumerate(range(-88,89,8)):
            if min(abs(x+52),abs(x-51))<9:continue
            for j in range(2):
                color=(steel,'MAT_IslandRust','ENV_Roof')[(i+j)%3]
                block('Container',color,x,-29-3.6*j,1.2,6.1,2.55,2.4,True)
                if (i+j)%3==0:block('StackedContainer',color,x,-29-3.6*j,3.6,6.1,2.55,2.4,True)
    elif kind=='SubBase':
        for x in (-60,58):
            # Open docks use only side-wall colliders, leaving the berths free.
            for dx in (-5,5):
                block('DockWall',concrete,x+dx,6,.55,1.8,13,1.8,True)
                block('WallStripe',red,x+dx,6,1.48,1,11,.08)
            block('BackWall',concrete,x,-.7,.55,11.8,1.5,1.8,True)
        for x in (-69,0,69):
            block('Stores',concrete,x,-25,2.25,16,10,4.5,True)
            block('StoresRoof',red,x,-25,4.68,16.5,10.5,.35)
            block('Door',dark,x,-19.94,1.51,4,.1,3)
        for x in (-60,58):
            for dx in (-7,-3.5,0,3.5,7):
                drum('Float','MAT_IslandWhite',x+dx,19.5,-.22,.38,.41,.31,8)
            block('FloatLine',steel,x,19.5,-.2,14,.1,.1)
    else:
        for x in (-76,-61,-46,-31,31,46,61,76):
            tank(x,-22)
        for x in (-81,-39,0,39,81):
            block('PipePillar',concrete,x,-16,1.7,.8,.8,3.4,True)
        for y in (-16.5,-15.5):
            block('PipeBridge',steel,0,y,3.58,168,.55,.49)
        block('LandingPier',concrete,58,15,.45,7,30,1.24,True)
        for y in (5,12,19,26):
            drum('BerthBollard',dark,60.85,y,1.07,.35,.28,.5,8)
        marker('Snap_Tanker',(67.75,44,0))
        # Turn the tanker shore-side attachment (local -Y) toward the pier (-X).
        bpy.context.object.rotation_euler.z=-math.pi/2
    return boxes

def combine():
    static=[o for o in bpy.context.scene.objects if o.type=='MESH' and not o.parent]
    # Each piece starts with one material. Keep one renderer per material.
    groups={}
    for obj in static:
        groups.setdefault(obj.data.materials[0].name,[]).append(obj)
    for material,group in sorted(groups.items()):
        bpy.ops.object.select_all(action='DESELECT')
        for obj in group:obj.select_set(True)
        bpy.context.view_layer.objects.active=group[0]
        if len(group)>1:bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        bpy.context.object.name='Static_'+material.replace(' ','_')

def export(kind):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.file_preview_type='NONE'
    name='HBR_Layout_'+kind
    collision=layout(kind)
    combine()
    objs=list(bpy.context.scene.objects)
    parts=[o for o in objs if o.type=='MESH']
    box=bounds(parts)
    assert abs(box[0][1]-box[0][0]-200)<.001
    for obj in parts:
        for v in obj.data.vertices:
            p=obj.matrix_world@v.co
            assert p.y < -12 or p.z<=2.501,(name,obj.name,p)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    record=dict(name=name,file=name+'.fbx',theme='G',heightClass='Layout',
        tris=sum(len(p.vertices)-2 for o in parts for p in o.data.polygons),
        bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),
        materials=sorted({m.name for o in parts for m in o.data.materials}),
        points=['ShoreConnection'],snaps=['Snap_Tanker'] if kind=='Fuel' else [],
        pivots=[dict(name=o.name,axis='X') for o in objs if o.name.startswith('Pivot_')],
        collision=collision,notes='Unity-axis box centers and sizes in metres. Quay edge at origin. Blender +Y faces water. Snap_Tanker locates the tanker root.')
    preview(name,'Layout',box)
    return record

records=[export(kind) for kind in ('Cargo','SubBase','Fuel')]
names={r['name'] for r in records}
previous=json.loads((OUT/'manifest.json').read_text())
(OUT/'manifest_harbor_update.json').write_text(json.dumps([r for r in previous if r['name'] not in names]+records,indent=2))
