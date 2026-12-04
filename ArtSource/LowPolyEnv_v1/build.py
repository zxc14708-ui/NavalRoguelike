"""Build the A samples with Blender in background mode."""
import bpy
import json
import math
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parent
MODELS = OUT.parents[1] / 'Assets/_Game/Art/Models'
palette = {
    'ENV_Bark': (.42,.30,.20), 'MAT_IslandTree': (.22,.56,.30),
    'ENV_Moss': (.36,.66,.30), 'ENV_Coral': (.98,.70,.62),
    'ENV_Seabed': (.85,.80,.62), 'ENV_Concrete': (.74,.74,.70),
    'ENV_PipeSteel': (.62,.64,.62), 'Emergency Red': (.84,.20,.14),
    'Warning Yellow': (.97,.76,.20), 'Gunmetal': (.27,.31,.36),
}
palette.update({'ENV_Wood':(.62,.45,.29),'ENV_Roof':(.26,.55,.62),'ENV_Plaster':(.93,.89,.80),'Radar Glass':(.20,.34,.44),'ENV_Lamp':(1,.8,.35),'MAT_IslandSand':(.95,.84,.60),'ENV_Canvas':(.8,.74,.58),'MAT_IslandWhite':(.96,.95,.91)})
tau = math.tau

def finish(obj, name, material, weights=None):
    obj.name = name
    mat = bpy.data.materials.get(material) or bpy.data.materials.new(material)
    mat.diffuse_color = (*[(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4) for c in palette[material]], 1)
    obj.data.materials.append(mat)
    colors = obj.data.color_attributes.new(name='Wind', type='FLOAT_COLOR', domain='POINT')
    for i, color in enumerate(colors.data):
        color.color = (weights[i] if weights else 0, 0, 0, 1)
    return obj

def drum(name, mat, x,y,z, bottom, top, height, sides=12):
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=bottom, radius2=top,
        depth=height, location=(x,y,z+height/2))
    return finish(bpy.context.object,name,mat)

def mesh(name, mat, verts, faces, weights=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.update()
    obj = bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    return finish(obj,name,mat,weights)

def palm():
    for i in range(6):
        drum('Trunk','ENV_Bark',.045*i*i,0,.72*i,.32-.022*i,.29-.022*i,.76,8)
    for i in range(13):
        angle = i*2.4
        upper = i%2
        verts, weights, faces = [], [], []
        for j,(r,w,h) in enumerate([(0,.05,4.29),(.65,.33,4.90),(1.45,.48,4.78),(2.13,.36,4.34),(2.64,.025,3.82)]):
            r *= 1-.24*upper
            for side in [-1,0,1]:
                verts.append((1.12+r*math.cos(angle)-side*w*math.sin(angle),
                    r*math.sin(angle)+side*w*math.cos(angle),h+.44*upper*j/3+.13*(side==0)))
                weights.append(j/4)
            if j:
                for k in [0,1]:
                    a=3*(j-1)+k
                    faces.extend([(a,a+3,a+4),(a,a+4,a+1)])
        mesh('Frond','ENV_Moss' if upper else 'MAT_IslandTree',verts,faces,weights)

def coral(variant=0):
    count = 12
    radius = (3, 2.2, 3.5)[variant]
    rim = []
    for i in range(count):
        a = tau*i/count
        r = radius*(.9+.12*math.sin(3*a+variant)+.08*math.cos(5*a-variant))
        rim.append((r*math.cos(a),r*math.sin(a)*(.88+.05*variant),-1.05))
    mesh('Shelf','ENV_Seabed',rim+[(0,0,-1.2)],[(i,(i+1)%count,count) for i in range(count)])
    for i in range((5,3,5)[variant]):
        a=i*2.4+variant
        r=.48*radius*math.sqrt(i/(4+variant))
        x,y=r*math.cos(a),r*math.sin(a)
        drum('Stem','ENV_Coral',x,y,-1.15,.26,.20,.45,4)
        drum('Crown','ENV_Coral',x,y,-.76,.24,.58+.08*math.cos(i),.34-.035*(i%3),6)

def box_piece(name,material,position,size):
    bpy.ops.mesh.primitive_cube_add(size=1,location=position)
    obj=finish(bpy.context.object,name,material)
    obj.scale=size
    return obj

def marker(name,position):
    bpy.ops.object.empty_add(location=position)
    bpy.context.object.name=name

def village():
    marker('ShoreConnection',(0,-5,0))
    box_piece('Pier','ENV_Wood',(0,0,.85),(1.4,10,.32))
    for i,(x,y) in enumerate([(-2.3,-2.5),(2.3,.1),(-2.3,2.75)]):
        for dx in [-1,1]:
            for dy in [-.96,.96]:
                drum('Pile','ENV_Bark',x+dx,y+dy,-1,.16,.15,2,6)
        box_piece('Deck','ENV_Wood',(x,y,.86),(3.4,2.8,.3))
        box_piece('Walls','ENV_Plaster',(x,y,1.93),(2.5,2.05,1.85))
        box_piece('Door','ENV_Wood',(x+.45,y-1.04,1.75),(.65,.06,1.45))
        box_piece('Window','Radar Glass',(x-.58,y-1.04,2.05),(.72,.07,.62))
        verts=[(x+dx,y+dy,z) for dy in [-1.35,1.35] for dx,z in [(-1.55,2.78),(1.55,2.78),(0,3.85)]]
        mesh('Roof','ENV_Roof',verts,[(0,1,2),(5,4,3),(0,2,5,3),(2,1,4,5),(1,0,3,4)])
        drum('Lamp','ENV_Lamp',x,y-1.25,2.49,.15,.15,.22,6)
        marker('LampPoint' if i==0 else f'LampPoint_{i+1:02}',(x,y-1.25,2.6))

def island(radius):
    # Stitch rings with comparable tangential and radial edge spacing.
    verts=[(0,0,2.1)]
    faces=[]
    prev=[0]
    rings=round(radius/2)
    for j in range(1,rings+2):
        t=j/rings
        ring=[]
        n=6*j
        for i in range(n):
            a=tau*i/n
            r=radius*t*(1+.065*math.sin(3*a+radius)+.035*math.cos(5*a))
            z=2.1*(1-t*t)+.27*t*(1-t)*math.sin(4*a)
            ring.append(len(verts))
            verts.append((r*math.cos(a),r*.93*math.sin(a),z))
        if j==1:
            faces.extend((0,ring[i],ring[(i+1)%n]) for i in range(n))
        else:
            k=l=0
            while k<len(prev) or l<n:
                if (l+1)*len(prev)<=(k+1)*n and l<n:
                    faces.append((prev[k%len(prev)],ring[l%n],ring[(l+1)%n]))
                    l+=1
                else:
                    faces.append((prev[k%len(prev)],ring[l%n],prev[(k+1)%len(prev)]))
                    k+=1
        prev=ring
    land=mesh('Island','MAT_IslandSand',verts,faces)
    grass=bpy.data.materials.new('MAT_IslandGrass')
    grass.diffuse_color=(.18,.45,.08,1)
    land.data.materials.append(grass)
    for p in land.data.polygons:
        p.material_index=int(p.center.z>1.55)
    sv=[]; sf=[]
    for i in range(n):
        x,y,_=verts[prev[i]]
        for s,h in [(.95,-.65),(1.10+.035*math.sin(7*tau*i/n),-.91)]:
            sv.append((x*s,y*s,h))
        a=2*i; b=2*((i+1)%n)
        sf.append((a,a+1,b+1,b))
    shelf=mesh('Shelf','ENV_Seabed',sv,sf)
    coral_mat=bpy.data.materials.new('ENV_Coral')
    coral_mat.diffuse_color=(.94,.46,.35,1)
    shelf.data.materials.append(coral_mat)
    for p in shelf.data.polygons:
        p.material_index=int(math.sin(p.index*.72)>.25)

def ripple():
    # Shallow parallel ridges clipped to an oval footprint.
    verts=[]; faces=[]
    for j in range(11):
        y=(j-5)*.88
        w=math.sqrt(25-y*y)
        for i in range(7):
            x=w*(i/3-1)
            verts.append((x,y+.13*math.sin(x*.9),-.85+.14*(j%2)))
            if i and j:
                k=len(verts)-1
                faces.append((k-8,k-7,k,k-1))
    mesh('Ripple','ENV_Seabed',verts,faces)

def mangrove():
    for i in range(5):
        a=i*2.4
        x,y=math.cos(a)*.8,math.sin(a)*.8
        for j in range(3):
            ang=j*tau/3+a
            root=drum('Root','ENV_Bark',x+.2*math.cos(ang),y+.2*math.sin(ang),-.37,.11,.09,1.55,5)
            root.rotation_euler=(.42*math.sin(ang),-.42*math.cos(ang),0)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=(x,y,1.42+.1*math.cos(a)))
        crown=finish(bpy.context.object,'Leaves','ENV_Moss' if i%2 else 'MAT_IslandTree')
        crown.scale=(1,.85,.51)

def skiff():
    outline=[(0,-2),(.56,-1.4),(.73,.55),(.42,1.65),(0,2),(-.42,1.65),(-.73,.55),(-.56,-1.4)]
    verts=[(x*s,y*s,z) for s,z in [(.66,-.3),(1,.44),(.83,.44),(.66,.03)] for x,y in outline]
    faces=[tuple(reversed(range(8))),tuple(range(24,32))]
    for j in range(3):
        for i in range(8):
            a=j*8+i;b=j*8+(i+1)%8
            faces.append((a,b,b+8,a+8))
    mesh('Hull','ENV_Wood',verts,faces)
    for y in [-.85,.6]:
        box_piece('Bench','ENV_Plaster',(0,y,.36),(1.12,.28,.12))
    mesh('Net','ENV_Canvas',[(.3,-.55,.45),(.68,-.55,.47),(.77,-.55,-.02),(.32,.36,.45),(.70,.36,.47),(.78,.36,-.04)],[(0,1,4,3),(1,2,5,4)],[0,.25,1,0,.25,1])

def trap():
    verts=[];faces=[]
    for i in range(8):
        a=tau*i/8
        for r in [3.96,4.04]:
            verts.append((r*math.cos(a),r*math.sin(a),-.06))
        j=2*i;k=2*((i+1)%8)
        faces.append((j,j+1,k+1,k))
        drum('Float','MAT_IslandWhite',4*math.cos(a),4*math.sin(a),-.12,.18,.2,.20,6)
    mesh('Line','ENV_Canvas',verts,faces)

def join_static(name):
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and not (name.startswith('NAT_Atoll') and o.name=='Shelf')]
    if name.endswith('_Debris'):
        return
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active=meshes[0]
    bpy.ops.object.join()
    obj=bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    obj.name=name+'_Visual'

def tank(ruin=False):
    drum('Plinth','ENV_Concrete',0,0,0,1.58,1.58,.24)
    drum('Shell','Gunmetal' if ruin else 'ENV_PipeSteel',0,0,.24,1.48,1.46,1.02 if ruin else 2.40)
    if ruin:
        panel=drum('BuckledRoof','Gunmetal',.26,0,1.27,1.15,.48,.34,9)
        panel.rotation_euler.y=.39
    else:
        drum('Band','Emergency Red',0,0,2.64,1.49,1.35,.53)
        drum('Roof','Emergency Red',0,0,3.17,1.35,.47,.22)
        drum('HazardCap','Warning Yellow',0,0,3.39,.46,.46,.11,8)
    for name,x in [('FirePoint',.38),('SmokePoint',-.38)]:
        bpy.ops.object.empty_add(location=(x,0,1.6 if ruin else 3.5))
        bpy.context.object.name=name

def debris():
    for i in range(6):
        a=tau*i/6
        obj=drum(f'Debris_{i+1:02}','Gunmetal' if i%2 else 'ENV_PipeSteel',
            .87*math.cos(a),.87*math.sin(a),.13,.54,.31,.33,5)
        obj.scale.y=.53
        obj.rotation_euler=(.21,.18,a)

def coords(objects):
    bpy.context.view_layer.update()
    return [o.matrix_world @ v.co for o in objects if o.type=='MESH' for v in o.data.vertices]

def bounds(objects):
    pts=coords(objects)
    return [[min(p[i] for p in pts),max(p[i] for p in pts)] for i in range(3)]

def reference(path,x,y,length):
    bpy.ops.wm.fbx_import(filepath=str(path))
    obs=list(bpy.context.selected_objects)
    box=bounds(obs)
    scale=length/max(b-a for a,b in box)
    offset=Vector((x-scale*sum(box[0])/2,y-scale*sum(box[1])/2,-scale*box[2][0]-.15))
    for o in obs:
        if not o.parent:
            o.location=o.location*scale+offset
            o.scale*=scale
    return obs

def preview(name,cls,box):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_WORKBENCH'
    shade=scene.display.shading
    shade.color_type='MATERIAL'
    shade.show_cavity=True
    shade.cavity_type='WORLD'
    shade.background_type='WORLD'
    scene.world=bpy.data.worlds.new('Backdrop')
    scene.world.color=(.12,.34,.38)
    scene.render.resolution_x,scene.render.resolution_y=1280,720
    scene.render.resolution_percentage=100
    bpy.ops.object.camera_add()
    cam=bpy.context.object
    scene.camera=cam
    def shot(suffix,target,direction,dist):
        target=Vector(target)
        cam.location=target+Vector(direction).normalized()*dist
        cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
        cam.data.sensor_fit='VERTICAL'
        cam.data.angle_y=math.radians(45)
        scene.render.filepath=str(OUT/f'{name}_{suffix}.png')
        bpy.ops.render.render(write_still=True)
    shot('detail',(0,0,sum(box[2])/2),(1,-1,.8),max(10,1.65*max(b-a for a,b in box)))
    reference(MODELS/'Coastal/ALLY_SupplyShip_Art.fbx',box[0][0]-10,0,16)
    pitch=math.radians(52)
    direction=(0,-math.cos(pitch),math.sin(pitch))
    shot('battle',(0,0,0),direction,72)
    if cls in ('L2','L3','Terrain'):
        for gap in [2,6,12]:
            boats=reference(MODELS/'EnemyFastBoat.fbx',0,0,5)
            near=bounds(boats)[1][0]
            for o in boats:
                if not o.parent:
                    o.location.y+=box[1][1]+gap-near
            shot(f'visibility_{gap}m',(0,0,0),direction,72)
            for o in boats:
                bpy.data.objects.remove(o,do_unlink=True)

if __name__ == '__main__':
    records=[]
    for name,build,cls,theme in [
        ('NAT_Palm_LP',palm,'L2','B'),('NAT_CoralPatch_A',coral,'L0','B'),
        ('MIL_FuelTank_LP',tank,'L2','C'),('MIL_FuelTank_LP_Ruin',lambda:tank(True),'L2','C'),
        ('MIL_FuelTank_LP_Debris',debris,'L1','C'),
        ('NAT_AtollIsle_S',lambda:island(12),'Terrain','B'),('NAT_AtollIsle_M',lambda:island(20),'Terrain','B'),
        ('NAT_StiltVillage',village,'L2','B'),('NAT_CoralPatch_B',lambda:coral(1),'L0','B'),
        ('NAT_CoralPatch_C',lambda:coral(2),'L0','B'),('NAT_SandRipple',ripple,'L0','B'),
        ('NAT_Mangrove',mangrove,'L1','B'),('ENV_FishingSkiff_LP',skiff,'L1','B'),('ENV_FishTrap',trap,'L0','B')]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.preferences.filepaths.save_version=0
        bpy.context.preferences.filepaths.file_preview_type='NONE'
        build()
        join_static(name)
        obs=list(bpy.context.scene.objects)
        parts=[o for o in obs if o.type=='MESH']
        box=bounds(parts)
        tris=sum(len(p.vertices)-2 for o in parts for p in o.data.polygons)
        assert tris<=({'L0':200,'L1':600,'L2':1500,'Terrain':2500 if name.endswith('_S') else 4000}[cls])
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(name+'.blend')))
        bpy.ops.export_scene.fbx(filepath=str(OUT/(name+'.fbx')),axis_forward='-Z',axis_up='Y',
            apply_scale_options='FBX_SCALE_NONE',bake_anim=False,colors_type='LINEAR',use_triangles=True)
        records.append(dict(name=name,file=name+'.fbx',tris=tris,heightClass=cls,theme=theme,
            bounds=dict(zip('xyz',[round(b-a,3) for a,b in [box[0],box[2],box[1]]])),
            materials=sorted({m.name for o in parts for m in o.data.materials}),pivots=[],snaps=[],
            points=[o.name for o in obs if o.type=='EMPTY'],collision='solid' if (name.startswith('MIL') and build!=debris) or cls=='Terrain' or build==village else 'none',
            notes='Shelf has no collision.' if cls=='Terrain' else 'Dimensions in Unity axes, metres.'))
        preview(name,cls,box)
    existing = json.loads((OUT/'manifest.json').read_text()) if (OUT/'manifest.json').exists() else []
    records += [r for r in existing if r['name'] not in {v['name'] for v in records}]
    (OUT/'manifest.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
