"""Build attachable regional flags and hull badges. Work in Blender +Y bow, +Z up."""
import bpy, json, math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import tessellate_polygon

import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from surfaces import pole_base,clearance,wall
OUT=Path(__file__).resolve().parent
MODELS=OUT.parents[1]/'Assets/_Game/Art/Models'
ships='EnemyFastBoat EnemySuicideBoat EnemyUnmannedAttackCraft EnemyTorpedoBoat EnemyMissileBoat EnemyArtilleryBoat EnemyArmoredAssaultBoat EnemyRepairBoat EnemyMineLayer EnemyPccCorvette EnemyEwCorvette EnemyModernCorvette EnemyAirDefenseFrigate PatrolBoat_CoastalBoss EnemyHybridBoss'.split()
regions={'Archipelago':('667347','576338'),'Channel':('383B38','292B2B'),'Open':('576375','475466'),'Inland':('6B6B66','804A2B')}
tau=math.tau

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.preferences.filepaths.file_preview_type='NONE'

def mat(name,color):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name)
    srgb=[int(color[i:i+2],16)/255 for i in (0,2,4)]
    m.diffuse_color=(*[((v+.055)/1.055)**2.4 if v>.04045 else v/12.92 for v in srgb],1)
    return m

def mark(region):
    if region in ('Archipelago','Inland'):
        count=10 if region=='Archipelago' else 16
        return [[(math.cos(tau*i/count+math.pi/2)*r,math.sin(tau*i/count+math.pi/2)*r) for i in range(count) for r in [1 if i%2==0 else (.43 if count==10 else .74)]]]
    if region=='Channel':
        return [[(x+off,y) for x,y in [(-.72,-1),(.13,0),(-.72,1),(-.19,1),(.66,0),(-.19,-1)]] for off in [-.55,.55]]
    # Twelve outer corners; the central cross meets the inner rim.
    parts=[]
    for i in range(12):
        a,b=tau*i/12,tau*(i+1)/12
        parts.append([(r*math.cos(t),r*math.sin(t)) for r,t in [(1,a),(1,b),(.68,b),(.68,a)]])
    parts.extend([[(-.16,-.68),(.16,-.68),(.16,.68),(-.16,.68)], [(-.68,-.16),(-.16,-.16),(-.16,.16),(-.68,.16)],[(.16,-.16),(.68,-.16),(.68,.16),(.16,.16)]])
    return parts

def attachable(region,flag):
    name=('FLAG_Enemy_' if flag else 'EMB_Side_')+region
    verts=[];faces=[]; slots=[]
    def polygon(points,slot,side=1):
        offset=len(verts); verts.extend(points)
        for tri in tessellate_polygon([[Vector(v) for v in points]]):
            ids=[offset+i for i in tri]
            a,b,c=[Vector(verts[i]) for i in ids]
            if (b-a).cross(c-a).x*side<0:ids.reverse()
            faces.append(ids);slots.append(slot)
    if flag:
        edges=[0,.32,.58,.84,1.10,1.35,1.60]
        for side in [1,-1]:
            for i,(a,b) in enumerate(zip(edges,edges[1:])):
                for j in range(3):
                    polygon([(0,-u,-v/3) for u,v in [(a,j),(b,j),(b,j+1),(a,j+1)]],1 if i==0 else 0,side)
    for side in ([1,-1] if flag else [1]):
        for shape in mark(region):
            if flag:
                points=[(.93-u*.275,-.5+v*.275) for u,v in shape]
                for left,right in zip(edges,edges[1:]):
                    # Clip each triangle independently to preserve concave emblems.
                    for tri in tessellate_polygon([[Vector((u,v,0)) for u,v in points]]):
                        fragment=[points[i] for i in tri]
                        for edge,sign in [(left,1),(right,-1)]:
                            clipped=[]
                            for a,b in zip(fragment,fragment[1:]+fragment[:1]):
                                da=(a[0]-edge)*sign
                                db=(b[0]-edge)*sign
                                if da>=0:clipped.append(a)
                                if da*db<0:
                                    clipped.append((edge,a[1]+(b[1]-a[1])*da/(da-db)))
                            fragment=clipped
                        if len(fragment)>=3:
                            polygon([(.005*side,-u,v) for u,v in fragment],2,side)
            else:
                # Trim at the outside perimeter. Interior seams of the ring share trim faces.
                polygon([(0,u*.42,v*.42) for u,v in shape],2)
        if not flag:
            loops=mark(region) if region!='Open' else [[(math.cos(tau*i/12),math.sin(tau*i/12)) for i in range(12)]]
            for loop in loops:
                cx=sum(x for x,y in loop)/len(loop); cy=sum(y for x,y in loop)/len(loop)
                for i,p in enumerate(loop):
                    q=loop[(i+1)%len(loop)]
                    polygon([(0,cx*.42+(u-cx)*s,cy*.42+(v-cy)*s) for (u,v),s in [(p,.42),(q,.42),(q,.5),(p,.5)]],3)
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    obj=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(obj)
    for n,c in [('LIV_Field',regions[region][0]),('Emergency Red','D63324'),('LIV_Emblem','F2DBA8'),('LIV_Trim',regions[region][1])]:
        me.materials.append(mat(n,c))
    for p,s in zip(me.polygons,slots):p.material_index=s
    # Remove unused slots so mesh exports declare only materials they use.
    for i in reversed(range(4)):
        if i not in slots:me.materials.pop(index=i)
    attr=me.color_attributes.new(name='Wind',type='FLOAT_COLOR',domain='POINT')
    for col,v in zip(attr.data,verts):col.color=(max(0,min(1,-v[1]/1.6)) if flag else 0,0,0,1)
    return obj

def export(name,obj,flag=False):
    bpy.context.view_layer.update()
    pts=[obj.matrix_world@v.co for v in obj.data.vertices]
    tri=sum(len(p.vertices)-2 for p in obj.data.polygons)
    assert tri<=(260 if flag else 40 if 'Pole' in name else 80),(name,tri)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
    bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
    return dict(name=name,file=name+'.fbx',theme=name.rsplit('_',1)[-1],tris=tri,bounds={a:round(max(p[i] for p in pts)-min(p[i] for p in pts),4) for a,i in [('x',0),('y',2),('z',1)]},heightClass='L1',materials=[m.name for m in obj.data.materials],pivots=[],snaps=[],points=['FlagPoint'] if 'Pole' in name else [],collision='none',notes='Metres in Unity axes.',windR=flag)

def xyz(v):return [round(v[i],4) for i in (0,2,1)]
def import_ship(n):
    bpy.ops.wm.fbx_import(filepath=str(MODELS/(n+'.fbx')))
    return list(bpy.context.selected_objects)
def placement(n,objects):
    meshes=[o for o in objects if o.type=='MESH']
    hull=next((o for o in meshes if any(k in o.name for k in ('ContinuousHull','HardChineShell','Hull_Mesh'))),None)
    if hull is None:hull=next(o for o in meshes if o.name==n+'_Visual')
    vs=[hull.matrix_world@v.co for v in hull.data.vertices]
    polys=[list(p.vertices) for p in hull.data.polygons]
    tree=BVHTree.FromPolygons(vs,polys)
    mid=(max(v.y for v in vs)+min(v.y for v in vs))/2
    length=max(v.y for v in vs)-min(v.y for v in vs)
    beam=max(v.x for v in vs)
    # Probe the deck edge directly, outside the superstructure.
    deck=None
    for fraction in [.80,.72,.65,.55]:
        deck=tree.ray_cast((beam*fraction,mid,100),(0,0,-1))[0]
        if deck is not None and deck.z>0:break
    if deck is None:raise ValueError(n+' missing deck')
    side,normal,*_=tree.ray_cast((beam+5,mid,deck.z*.5),(-1,0,0))
    if side is None:raise ValueError(n+' missing side')
    if normal.x<0:normal=-normal
    side+=normal*.02
    mast=next((o for o in meshes if 'MastTrunk' in o.name or 'TaperedColumn' in o.name),None)
    radar=next((o for o in objects if o.name=='RadarPivot'),None)
    stern=tree.ray_cast((0,mid-.34*length,100),(0,0,-1))[0]
    flag=pole_base(objects,mast,radar,stern)
    width=max(.9,min(2.6,.13*length))
    return dict(length=round(length,4),freeboard=round(deck.z,4),
                flag=dict(pos=xyz(flag),mast=bool(mast or radar),bottom=clearance(meshes,flag,width)),
                emblem=wall(meshes,deck.z,length,mid),notes='Metres in Unity axes.')

if __name__=='__main__':
    records=[]
    for region in regions:
        for flag in (True,False):
            reset();obj=attachable(region,flag);records.append(export(obj.name,obj,flag))
    reset();bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.045,depth=1.2,location=(0,0,.6))
    pole=bpy.context.object;pole.name='FLAG_Pole_Short';pole.data.materials.append(mat('Gunmetal','454F5C'))
    bpy.ops.object.transform_apply(location=True,rotation=False,scale=False)
    attr=pole.data.color_attributes.new(name='Wind',type='FLOAT_COLOR',domain='POINT')
    for c in attr.data:c.color=(0,0,0,1)
    bpy.ops.object.empty_add(location=(0,0,1.2));bpy.context.object.name='FlagPoint'
    records.append(export(pole.name,pole))
    (OUT/'manifest.json').write_text(json.dumps(records,indent=2))
    sockets={}
    for n in ships:
        reset();sockets[n]=placement(n,import_ship(n))
    (OUT/'sockets.json').write_text(json.dumps(sockets,indent=2))



