"""Original meter-scale fishing harbor kit and three Blender layout scenes."""
from pathlib import Path
from math import atan2, cos, radians, sin, tau
import json
import random
import re
import sys

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / 'Stage4Ekranoplan_v1'))
from geometry import Mesh, PALETTE, node

CONCRETE, WET, COPING = 'ENV_Concrete', 'ENV_WetRock', 'Port_Coping'
TIMBER, DARKWOOD, MARK = 'ENV_Wood', 'ENV_Bark', 'Port_SafetyOchre'
METAL, ROPE, NET, FADED = 'Gunmetal', 'Port_Rope', 'Port_NetDeep', 'Port_NetFaded'
FLOAT, BLUE, SHEET = 'Port_Float', 'Port_DepotBlue', 'MAT_IslandWhite'
TIDE, WATER, FOAM = 'Port_Tide', 'Port_Water', 'Port_HarborRipple'
SHORE, EARTH, GRASS = 'MAT_IslandSand', 'MAT_IslandRock', 'MAT_IslandGrass'
PALETTE.update({
    CONCRETE: (.50, .52, .48), WET: (.16, .20, .20), COPING: (.60, .61, .56),
    TIMBER: (.42, .31, .20), DARKWOOD: (.24, .18, .12), MARK: (.72, .52, .22),
    METAL: (.045, .065, .07), ROPE: (.39, .31, .23), NET: (.10, .24, .16),
    FADED: (.18, .33, .24), FLOAT: (.76, .42, .17), BLUE: (.24, .38, .45),
    SHEET: (.86, .86, .82), TIDE: (.21, .49, .49), WATER: (.12, .41, .45),
    FOAM: (.66, .78, .77), SHORE: (.72, .64, .47), EARTH: (.33, .32, .30),
    GRASS: (.22, .36, .17), 'ENV_Moss': (.25, .38, .18), 'ENV_SandLight': (.77,.69,.52),
    'Port_CratePale': (.52, .37, .23), 'Port_NetPatch': (.26, .31, .20),
    'Port_MetalBlue': (.28, .43, .50),
})


def project_materials():
    colors = {}
    for folder in ('Assets/_Game/Resources/Islands','Assets/_Game/Art/Models/Materials/Environment'):
        for material_file in (REPO/folder).glob('*.mat'):
            match = re.search(r'_BaseColor: \{r: (.*?), g: (.*?), b: (.*?), a: (.*?)\}',
                              material_file.read_text(encoding='utf-8-sig'))
            if match:
                colors[material_file.stem] = tuple(float(x) for x in match.groups()[:3])
    return colors


GAME_COLORS = project_materials()
PALETTE.update(GAME_COLORS)


def hoop(mesh, center, axis, radius, thickness, color, n=12):
    half = thickness / 2
    mesh.tube(center, axis, [(-half, radius*.93), (-half, radius),
                             (half, radius), (half, radius*.75),
                             (-half, radius*.75)], color, n=n, hollow=True)


def bollard(mesh, x, y, z):
    mesh.box((x, y, z+.045), (.52, .40, .09), METAL, bevel=.06)
    mesh.tube((x,y,z), (0,0,1), [(.08,.098),(.36,.083),(.41,.119),(.46,.112)],
              METAL, n=8)
    mesh.beam((x-.175,y,z+.31), (x+.175,y,z+.31), .09, METAL)


def quay(mesh):
    # Seamless X repeat. Sea is on -Y. Unobstructed paved handling lane.
    mesh.box((0,0,-.87), (12,5.6,2.86), WET)
    mesh.box((0,.03,.59), (12,5.55,.62), CONCRETE)
    mesh.box((0,-2.66,.935), (12,.34,.16), COPING)
    mesh.box((0,2.55,.94), (12,.14,.19), COPING)
    for x in (-4.4,0,4.4):
        bollard(mesh,x,-2.43,1.01)
        mesh.box((x,-2.43,.903), (1.24,1.02,.025), MARK, bevel=.03)
    for x in (-4.45,-2.22,0,2.22,4.45):
        mesh.box((x,-2.83,.05), (.42,.18,1.04), CONCRETE)
        hoop(mesh,(x,-2.99,.19),(0,1,0),.23,.16,METAL,n=10)
    for x in (-3.05,3.05):
        mesh.box((x,-.05,.906), (.035,4.63,.014), WET)
    mesh.box((0,1.66,.907), (12,.075,.016), COPING)
    for x in (-3.24,-2.99,-2.74):
        mesh.box((x,.66,.91), (.13,.42,.02), METAL)
    for side in (-1,1):
        x = side*5.47
        mesh.beam((x,-2.96,-.55),(x,-2.96,.86),.056,METAL)
        for z in (-.43,-.12,.19,.50,.81):
            mesh.beam((x,-2.98,z),(x+side*.32,-2.98,z),.038,METAL)
        mesh.beam((x+side*.32,-2.96,-.55),(x+side*.32,-2.96,.86),.056,METAL)


def pier(mesh):
    for x in (-1.2,1.2):
        for y in (-1,-3.3,-5.6,-7.4):
            mesh.box((x,y,-.91),(.39,.45,2.93),WET,bevel=.046)
    mesh.box((0,-3.8,.52),(3.5,7.9,.45),CONCRETE,bevel=.08)
    for x in (-1.60,1.60):
        mesh.box((x,-3.8,.77),(.21,7.65,.16),COPING)
        for y in (-1.36,-4,-6.63):
            bollard(mesh,x*.88,y,.75)
            hoop(mesh,(x*1.14,y,.37),(1,0,0),.19,.13,METAL,n=10)
    mesh.box((0,-7.56,.76),(3.19,.39,.14),MARK)
    mesh.box((.05,-.09,.686),(3.35,.64,.18),COPING,bevel=.04)


def slip(mesh):
    def slope(y):
        return .78 + (y-.35)*.239
    mesh.loft([[(-1.92,.35,-1.43), (1.92,.35,-1.43), (1.92,-7.15,-1.43), (-1.92,-7.15,-1.43)],
               [(-1.92,.35,slope(.35)), (1.92,.35,slope(.35)), (1.92,-7.15,slope(-7.15)),
                (-1.92,-7.15,slope(-7.15))]], CONCRETE)
    for x in (-1.5,1.5):
        mesh.beam((x,.32,.80),(x,-6.98,-.93),.095,MARK)
    for i in range(13):
        y = -.3-i*.49
        mesh.beam((-1.17,y,slope(y)),(1.17,y,slope(y)),.043,WET,depth=.035)
    for x in (-2.01,2.01):
        mesh.beam((x,.3,.90),(x,-4.65,-.29),.28,COPING,depth=.20)


def net_heap(mesh):
    rng = random.Random(417)
    def thread(p,q):
        offset = Vector((q[1]-p[1],p[0]-q[0],0)).normalized() * .011
        a,b = Vector(p),Vector(q)
        mesh.add([tuple(a-offset),tuple(b-offset),tuple(b+offset),tuple(a+offset)],[(0,1,2,3)],FADED)
    # A flattened skirt plus three irregular piles. Thin threads follow the exposed folds.
    for index, (cx,cy,rx,ry,h) in enumerate(((-.62,.08,.77,.56,.39),(.32,.21,.75,.66,.56),
            (.71,-.36,.58,.45,.29),(-.18,-.51,.68,.32,.22))):
        profile = ((0,.76),(.11,1),(h*.58,.85),(h,.40),(h+.02,.15))
        radii = [rng.uniform(.82,1.14) for _ in range(11)]
        rings = [[(cx+cos(i*tau/11)*rx*r*radii[i],cy+sin(i*tau/11)*ry*r*radii[i],
                   z+(rng.random()-.5)*.075*(z>0)) for i in range(11)] for z,r in profile]
        mesh.loft(rings,NET,bands=[NET,NET,FADED,NET,FADED,NET,'Port_NetPatch',NET,NET,FADED,NET])
        for i in range(0,11,2):
            contacts = [rings[k][(i+k)%11] for k in (1,2,3,4)]
            for p,q in zip(contacts,contacts[1:]):
                thread((p[0],p[1],p[2]+.025),(q[0],q[1],q[2]+.025))
        for i in range(11):
            p = rings[2][i]
            q = rings[2][(i+1)%11]
            thread((p[0],p[1],p[2]+.025),(q[0],q[1],q[2]+.025))
        for i in (1,4,7):
            x,y,z = rings[(i+index)%2+2][i]
            mesh.tube((x,y,z+.025),(cos(i),sin(i),.15),[(0,.031),(.027,.063),(.13,.058),(.16,.029)],
                      FLOAT if i==4 or index==2 else COPING,n=7)
    last = (-1.44,.26,.044)
    for i in range(1,13):
        angle = i*.44
        next_p = (-1.54+cos(angle)*.21,.01+sin(angle)*.3,.046)
        mesh.beam(last,next_p,.029,ROPE)
        last = next_p


def crate(mesh, center, dims, yaw, pale=False):
    size_x,size_y,size_z = dims
    cos_yaw,sin_yaw = cos(yaw),sin(yaw)
    def board(x,y,z,dx,dy,dz,mat):
        px = center[0]+x*cos_yaw-y*sin_yaw
        py = center[1]+x*sin_yaw+y*cos_yaw
        mesh.box((px,py,center[2]+z),(dx,dy,dz),mat,yaw=yaw,bevel=.011 if dx*dy>.1 else 0)
    color = 'Port_CratePale' if pale else TIMBER
    board(0,0,.045,size_x,size_y,.09,DARKWOOD)
    for i in range(3):
        z = .121 + i*(size_z-.10)/3
        depth = (size_z-.10)/3-.019
        for side in (-1,1):
            board(0,side*(size_y/2-.045),z,size_x,.078,depth,color)
            board(side*(size_x/2-.047),0,z,.078,size_y-.160,depth,color)
    for sx in (-1,1):
        for sy in (-1,1):
            board(sx*(size_x/2-.091),sy*(size_y/2-.085),size_z*.51,.092,.091,size_z,DARKWOOD)
    if pale:
        for i in range(4):
            board(0,(-.375+.25*i)*size_y,size_z,size_x,size_y*.232,.047,color)


def crates(mesh):
    crate(mesh,(-.54,.25,0),(1.13,.74,.43),.07,True)
    crate(mesh,(-.49,.21,.46),(.88,.61,.37),-.16)
    crate(mesh,(.47,-.21,0),(1.04,.67,.38),.26)
    crate(mesh,(.89,.51,0),(.85,.57,.32),-.19,True)


def traps(mesh):
    for x,y,z in ((-.37,.07,0),(.37,-.12,0),(-.28,.04,.36)):
        for offset in (-.29,0,.29):
            hoop(mesh,(x+offset,y+offset*.12,z+.23),(1,.12,0),.23,.043,ROPE,n=9)
        hoop(mesh,(x+.18,y+.02,z+.23),(1,.12,0),.125,.038,NET,n=8)
        for a in range(9):
            angle = a*tau/9
            h = z+.23+.209*sin(angle)
            t = y+.209*cos(angle)
            mesh.beam((x-.29,t-.035,h),(x+.29,t+.035,h),.025,FADED)
            next_angle = (a+1)*tau/9
            mesh.beam((x-.25,t-.030,h),(x+.25,y+.03+.209*cos(next_angle),z+.23+.209*sin(next_angle)),.013,NET)


def shed(mesh):
    for x in (-2.12,2.12):
        for y in (-1.19,1.19):
            mesh.box((x,y,1.17),(.16,.19,2.34),METAL)
    mesh.box((0,1.20,1.02),(4.31,.13,2.04),SHEET)
    for x in (-2.11,2.11):
        mesh.box((x,.59,1.04),(.11,1.21,2.07),SHEET)
    mesh.loft([[(-2.46,-1.50,2.27),(2.46,-1.50,2.27),(2.46,1.43,2.60),(-2.46,1.43,2.60)],
               [(-2.46,-1.50,2.38),(2.46,-1.50,2.38),(2.46,1.43,2.71),(-2.46,1.43,2.71)]],BLUE)
    for i in range(17):
        x = -2.35+i*.29
        mesh.beam((x,-1.51,2.40),(x,1.42,2.73),.050,PALETTE_BLUE)
    for x in (-1.57,.55):
        mesh.box((x,.52,.77),(1.18,.67,.15),DARKWOOD,bevel=.04)
        for dx in (-.46,.46):
            mesh.box((x+dx,.54,.36),(.12,.46,.72),METAL)
    mesh.box((.42,-1.45,2.13),(1.32,.15,.24),SHEET,bevel=.035)
    for x in (.08,.37,.66):
        mesh.box((x,-1.54,2.13),(.17,.04,.036),BLUE)


PALETTE_BLUE = 'Port_MetalBlue'
ASSETS = {
    'ENV_FishQuay_12m': (quay, {'ShoreConnection':(0,2.8,.90),'Join_Left':(-6,0,0),
        'Join_Right':(6,0,0),'Mooring_01':(-4.4,-2.43,1.3),'Mooring_02':(0,-2.43,1.3),
        'Mooring_03':(4.4,-2.43,1.3)}),
    'ENV_FishPier_8m': (pier, {'ShoreConnection':(0,0,.76),'PierEnd':(0,-7.74,.76),
        'Mooring_Left':(-1.4,-4,.91),'Mooring_Right':(1.4,-4,.91)}),
    'ENV_FishSlipway': (slip, {'ShoreConnection':(0,.35,.78),'SlipEnd':(0,-7.15,-1.01)}),
    'ENV_DiscardedFishingNets': (net_heap, {'GroundOrigin':(0,0,0)}),
    'ENV_TimberFishCrates': (crates, {'GroundOrigin':(0,0,0)}),
    'ENV_StackedFishTraps': (traps, {'GroundOrigin':(0,0,0)}),
    'ENV_FishLandingShed': (shed, {'GroundOrigin':(0,0,0),'WorkEntrance':(0,-1.26,0)}),
}


def export_models(scene):
    models = HERE/'Models'
    models.mkdir(exist_ok=True)
    library, manifest = {}, {}
    for name,(build,sockets) in ASSETS.items():
        collection = bpy.data.collections.new(name)
        scene.collection.children.link(collection)
        root = node(name,collection)
        mesh = Mesh()
        build(mesh)
        visual = mesh.object(name+'_Visual',collection,root)
        for socket,coord in sockets.items():
            node(socket,collection,root,coord)
        tris = sum(len(face.vertices)-2 for face in visual.data.polygons)
        assert 0 < tris <= 2000, (name,tris)
        axes = list(zip(*mesh.vertices))
        limits = [[round(min(a),3),round(max(a),3)] for a in axes]
        manifest[name] = {'triangles':tris, 'bounds_xyz_m':limits,
                          'materials': sorted(set(mesh.colors)), 'sockets_blender_xyz_m':sockets}
        for mat in visual.data.materials:
            mat.use_nodes = True
            material_shader = mat.node_tree.nodes.get('Principled BSDF')
            material_shader.inputs['Base Color'].default_value = mat.diffuse_color
            material_shader.inputs['Roughness'].default_value = .83
        bpy.ops.object.select_all(action='DESELECT')
        for obj in collection.objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = root
        # Blender uses global names. Export the exact socket names even when
        # the same ShoreConnection is present in all three infrastructure assets.
        original_names = {obj:obj.name for obj in bpy.data.objects}
        for i,obj in enumerate(original_names):
            obj.name = f'__export_{i}'
        for obj in collection.objects:
            obj.name = obj['part_name']
        try:
            bpy.ops.export_scene.fbx(filepath=str(models/(name+'.fbx')),use_selection=True,
                object_types={'EMPTY','MESH'},axis_forward='-Z',axis_up='Y',
                global_scale=1,apply_scale_options='FBX_SCALE_UNITS',apply_unit_scale=True,
                bake_anim=False,add_leaf_bones=False,use_triangles=True,mesh_smooth_type='FACE')
        finally:
            for i,obj in enumerate(original_names):
                obj.name = f'__restore_{i}'
            for obj,old_name in original_names.items():
                obj.name = old_name
        library[name] = collection
    (HERE/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    return library


def import_reference(key, path, scene):
    bpy.context.window.scene = scene
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    imported = set(bpy.data.objects) - before
    collection = bpy.data.collections.new(key)
    for obj in imported:
        for previous in list(obj.users_collection):
            previous.objects.unlink(obj)
        collection.objects.link(obj)
        if obj.type != 'MESH':
            continue
        for mat in obj.data.materials:
            shader = mat.node_tree.nodes.get('Principled BSDF') if mat.use_nodes else None
            name = re.sub(r'\.\d{3}$','',mat.name)
            if name in PALETTE:
                mat.diffuse_color = (*PALETTE[name],1)
                if shader:
                    shader.inputs['Base Color'].default_value = mat.diffuse_color
                    shader.inputs['Roughness'].default_value = .85
            elif shader is not None:
                mat.diffuse_color = shader.inputs['Base Color'].default_value
    return collection


def instance(scene, library, name, at, angle=0, scale=1):
    obj = bpy.data.objects.new(name,None)
    obj.instance_type = 'COLLECTION'
    obj.instance_collection = library[name]
    obj.location = at
    obj.rotation_euler.z = angle
    obj.scale = (scale,)*3
    scene.collection.objects.link(obj)
    return obj


def wall_between(scene, library, start, direction, length=12):
    dx,dy = Vector(direction).normalized()
    angle = atan2(-dx,dy)
    wall = instance(scene,library,'Existing breakwater',
        (start[0]+length*.5*dx,start[1]+length*.5*dy,0), angle)
    wall.scale.y = length / 12
    return wall


def rope_line(mesh, start, end):
    a,b = Vector(start),Vector(end)
    last = a
    for i in range(1,8):
        t = i/7
        p = a.lerp(b,t)
        p.z -= sin(t*3.14159265)*.11
        mesh.beam(last,p,.053,ROPE)
        last = p


def make_island(scene, layout, library):
    front = {
        'A':[(-19,1.3),(-15,.1),(-12,.45),(-8,.35),(-3,.25),(4,.28),(11,.4),(15,.6),(19,2.7)],
        'B':[(-20,1.2),(-16,-.4),(-13,.48),(-9,.45),(-3,.4),(4,.35),(11,.55),(15,.8),(19,2.3)],
        'C':[(-20,-1.2),(-16,-3.1),(-12,-.9),(-8,1.06),(-4,.58),(4,.52),(8,.22),(12,.65),(17,1.8)],
    }[layout]
    outline = front+[(21,6.1),(17,10.7),(11,13.2),(3,14.7),(-5,13.5),(-14,11.2),(-20,8.9),(-23,5.0)]
    # The apron defines the straight shore. Round the raw corners beyond it.
    outline = [tuple(Vector(p).lerp(Vector(q),t)) for p,q in zip(outline,outline[1:]+outline[:1]) for t in (.12,.88)]
    shell = Mesh()
    profile = [(-1.3,1.00),(.03,1.00),(.30,.990),(.61,.958),(.83,.91)]
    rng = random.Random(832+ord(layout))
    shell.loft([[(x*f,(y-4)*f+4,z) for x,y in outline] for z,f in profile],EARTH,
               bands=[rng.choice((SHORE,SHORE,'ENV_SandLight',EARTH)) for _ in outline])
    for segment in range(len(outline)):
        shell.colors[segment] = WET
    shell.colors[-1] = GRASS
    shell.object('Coastal ground',scene.collection,None)

    slope = Mesh()
    for cx,cy,rx,ry,height in [(-12,6.7,6.8,4.2,1.48),(-1,8.1,7.4,4.4,1.42),(9,7.7,7.5,4.3,1.80)]:
        stretch = [rng.uniform(.85,1.13) for _ in range(16)]
        slope.loft([[(cx+rx*r*stretch[k]*cos(k*tau/16),cy+ry*r*stretch[k]*sin(k*tau/16),z)
                       for k in range(16)] for z,r in ((.82,1),(1.30,.70),(height+.66,.21))],
                    GRASS,bands=[rng.choice((GRASS,GRASS,'ENV_Moss')) for _ in range(16)])
    slope.object('Low coastal hills',scene.collection,None)
    rocks = Mesh()
    for x,y in ((-20,1.6),(-18,.3),(-16,-.1),(18,2.12),(20,3.85),(-20,6),(17.9,6.8),
                (-15,-2.05),(-12.8,-1.2)):
        if layout != 'C' and y < .05:
            continue
        for _ in range(rng.randint(2,4)):
            rx,ry,z = x+rng.uniform(-1,1), y+rng.uniform(-.6,.6),rng.uniform(.36,1.1)
            edges=[rng.uniform(.66,1.26) for _ in range(6)]
            rings = [[(rx+cos(k*tau/6)*z*d*edges[k],ry+sin(k*tau/6)*z*d*.69*edges[k],level)
                    for k in range(6)] for d,level in ((.71,-.35),(1,z*.49),(.55,z*.92))]
            rocks.loft(rings,EARTH,bands=[EARTH,SHORE,EARTH,EARTH,WET,EARTH])
    rocks.object('Shore and rubble',scene.collection,None)
    bpy.context.view_layer.update()
    layer = bpy.context.evaluated_depsgraph_get()
    for x,y,s in [(-16,5.1,.69),(-14.8,6.9,.78),(-11.6,6.55,.83),(-9,8.35,.59),
                    (1.5,9.8,.74),(4.8,8.8,.67),(10.4,9.1,.83),(13.3,6.6,.73),
                    (15.5,5.9,.63),(17.1,6.1,.59),(-17.9,3.29,.68)]:
        found, p, *_ = scene.ray_cast(layer, Vector((x,y,12)),Vector((0,0,-1)),distance=11.5)
        if found:
            instance(scene,library,'Existing coastal pine',(x,y,p.z-.10),rng.uniform(-tau,tau),s)

    shallows = Mesh()
    reference = Vector((0,4))
    for inner,outer,color in ((1.00,1.076,TIDE),(1.00,1.012,FOAM)):
        for i,p in enumerate(outline):
            if color == FOAM and rng.random() < .23:
                continue
            q = outline[(i+1)%len(outline)]
            def weighted(point,factor):
                pos = reference + (Vector(point)-reference)*factor
                return (pos.x,pos.y,-.004 if color==TIDE else -.001)
            shallows.add([weighted(p,inner),weighted(q,inner),weighted(q,outer),weighted(p,outer)],
                         [(0,3,2,1)],color)
    shallows.object('Preview shallows and foam',scene.collection,None)


def water_scene(scene, seed):
    mesh = Mesh()
    mesh.box((0,0,-.165),(130,125,.30),WATER)
    mesh.object('Harbor water at Z zero',scene.collection,None)
    water = Mesh()
    rng = random.Random(seed)
    for _ in range(76):
        x,y = rng.uniform(-29,29), rng.uniform(-22,2)
        width = rng.uniform(.42,2.45)
        width *= 1.5 if y < -17 else 1
        color = TIDE
        water.prism([(x-width*.5,y),(x+width*.38,y-.023),
                     (x+width*.5,y+.05),(x-width*.27,y+.082)],-.013,-.005,color)
    water.object('Streaks on the water',scene.collection,None)


def make_concept(layout, title, scene, lib):
    scene.name = title
    make_island(scene,layout,lib)
    water_scene(scene,613+ord(layout))
    apron = Mesh()
    breadth = 24 if layout != 'C' else 12
    apron.box((0,.90,.865),(breadth,5.3,.081),CONCRETE)
    apron.box((0,3.57,.908),(breadth,.32,.039),COPING)
    for x in range(-int(breadth/2)+1,int(breadth/2),2):
        apron.box((x,-.6,.91),(1.01,.064,.014),COPING)
    apron.object('Working lane and hardstand',scene.collection,None)
    quays = (-6,6) if layout != 'C' else (0,)
    for x in quays:
        instance(scene,lib,'ENV_FishQuay_12m',(x,-2.28,0))
    shed_positions = {'A':[(-7.7,1.62,0),(6.4,2.08,.02)], 'B':[(5,1.7,0)], 'C':[(-3.6,1.62,-.04)]}[layout]
    for x,y,angle in shed_positions:
        instance(scene,lib,'ENV_FishLandingShed',(x,y,.908),angle)
    if layout == 'A':
        wall_between(scene,lib,(-15,.86),(.02,-1))
        wall_between(scene,lib,(14,1.29),(.18,-.98))
        boats = [(-7.0,-7.38,2.74,.67),(-1.3,-7.17,-3.02,.63),(4.33,-7.55,3.18,.67),
                 (9.28,-6.81,3.30,.60)]
        cargo = [(-3.7,1.76,.91,'net'),(-1.38,1.51,.91,'crate'),(9.09,1.45,.91,'crate'),
                 (-10.4,1.69,.91,'trap'),(9.33,-.22,.91,'net'),(-3.6,-.12,.91,'trap')]
    elif layout == 'B':
        wall_between(scene,lib,(-13,1), (0,-1))
        wall_between(scene,lib,(-13.30,-10.80),(1,0),length=6)
        # Keep the mouth open: no finger pier in this layout and berths against the quay.
        boats = [(-3.8,-7.27,2.95,.65),(1.4,-7.46,3.22,.66),(5.7,-7.27,3.08,.67),(9.9,-7.41,3.30,.63)]
        cargo = [(-2.65,1.1,.91,'crate'),(-7.8,1.5,.91,'net'),(1.0,1.72,.91,'trap'),
                 (-10.3,1.68,.91,'crate'),(8.1,2.06,.91,'crate'),(7.9,-.28,.91,'net')]
    else:
        wall_between(scene,lib,(12.4,.83),(.045,-.999))
        instance(scene,lib,'ENV_FishSlipway',(7.89,.08,0),-.11)
        # The slipway crest joins a paved staging pad just above its top.
        landing=Mesh()
        landing.box((7.76,1.98,.59),(3.83,3.34,.30),CONCRETE,bevel=.07)
        landing.object('Slip staging pad',scene.collection,None)
        boats = [(-2.67,-6.58,2.95,.62),(2.38,-6.97,3.27,.66),(7,-7.94,2.63,.58)]
        cargo = [(2.8,1.57,.91,'net'),(4.88,1.77,.91,'crate'),(-.54,1.84,.91,'trap'),
                 (3.65,-.37,.91,'trap'),(-4.55,-.33,.91,'crate'),(8.8,3.52,.83,'trap')]
    lines = Mesh()
    for i,(x,y,angle,scale) in enumerate(boats):
        fishing = 'Existing fishing boat' if i % 3 != 2 else 'Existing work skiff'
        # The skiff already has the compressed scale used in the game.
        instance(scene,lib,fishing,(x,y,.014),angle,scale if i%3!=2 else 1)
        if layout == 'C' and i==2:
            continue
        else:
            to = (x,-4.66,1.28)
            from_ = (x+.28,y+1.66,.46)
        rope_line(lines,from_,to)
    lines.object('Mooring lines',scene.collection,None)
    prop_name = {'net':'ENV_DiscardedFishingNets','crate':'ENV_TimberFishCrates','trap':'ENV_StackedFishTraps'}
    for i,(x,y,z,kind) in enumerate(cargo):
        instance(scene,lib,prop_name[kind],(x,y,z),.09+(-1)**i*.17,.88+.12*(i%3))


def setup_camera(scene, filename, lens, target, position):
    cam_data = bpy.data.cameras.new(scene.name+' camera')
    cam = bpy.data.objects.new(cam_data.name,cam_data)
    scene.collection.objects.link(cam)
    cam.location = position
    cam.rotation_euler = (Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = lens
    scene.camera = cam
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x,scene.render.resolution_y = 1536, 1024
    scene.render.resolution_percentage=100
    scene.view_settings.view_transform='Standard'
    shading = scene.display.shading
    shading.color_type = 'MATERIAL'
    shading.light = 'STUDIO'
    shading.show_shadows = True
    shading.studio_light = 'outdoor.sl'
    shading.show_specular_highlight = False
    shading.show_cavity = True
    shading.cavity_type = 'WORLD'
    shading.cavity_ridge_factor = .24
    shading.cavity_valley_factor = .43
    shading.show_object_outline = False
    shading.background_type = 'WORLD'
    scene.world = bpy.data.worlds.new(scene.name+' background')
    scene.world.color = (.031,.072,.084)
    scene.render.filepath = str(HERE/'Preview'/filename)


def add_props_scene(lib):
    scene = bpy.data.scenes.new('D  Harbor props')
    for name,x,y,angle in [('ENV_DiscardedFishingNets',-3.7,2.80,-.29),('ENV_TimberFishCrates',-.14,2.88,.21),
                            ('ENV_StackedFishTraps',3.28,2.89,-.2),('ENV_FishLandingShed',.62,-1.97,.12)]:
        instance(scene,lib,name,(x,y,0),angle)
    floor = Mesh()
    floor.box((0,0,-.12),(30,26,.20),CONCRETE)
    floor.object('Neutral review floor',scene.collection,None)
    setup_camera(scene,'D_Props.png',12.4,(0,.55,.25),(2.6,-10.0,16))
    return scene


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    library_scene = bpy.context.scene
    library_scene.name = 'Asset library  |  ready to link'
    library_scene.unit_settings.system = 'METRIC'
    (HERE/'Preview').mkdir(exist_ok=True)
    lib = export_models(library_scene)
    source = REPO/'Assets/_Game/Art/Models/Environment/Props'
    lib['Existing breakwater'] = import_reference('Existing breakwater',source/'ENV_Breakwater.fbx',library_scene)
    lib['Existing fishing boat'] = import_reference('Existing fishing boat',source/'ENV_FishingBoat.fbx',library_scene)
    lib['Existing coastal pine'] = import_reference('Existing coastal pine',source/'ENV_CoastalPine.fbx',library_scene)
    skiff = REPO/'Assets/_Game/Resources/Environment/Props/ENV_CoastSkiff.fbx'
    lib['Existing work skiff'] = import_reference('Existing work skiff',skiff,library_scene)
    # The library objects retain origins in their own collections. A display instance
    # of each module provides an uncluttered viewport when inspecting the library.
    for i,name in enumerate(ASSETS):
        collection = lib[name]
        library_scene.collection.children.unlink(collection)
        instance(library_scene,lib,name,((i%3-1)*15,10-(i//3)*15,0))
    layouts = []
    for label,title,filename,focus,camera,width in [
        ('A','A  Working waterfront','A_Working_Waterfront.png',(0,0,.4),(23,-31,30),48),
        ('B','B  Sheltered fishing basin','B_Sheltered_Basin.png',(0,-1,.45),(24,-34,37),48),
        ('C','C  Small repair cove','C_Repair_Cove.png',(0,0,.35),(25,-30,34),47),
    ]:
        scene = bpy.data.scenes.new(title)
        scene.unit_settings.system = 'METRIC'
        bpy.context.window.scene = scene
        make_concept(label,title,scene,lib)
        setup_camera(scene,filename,width,focus,camera)
        layouts.append(scene)
    layouts.append(add_props_scene(lib))
    bpy.context.window.scene = layouts[0]
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            area.spaces.active.region_3d.view_perspective = 'CAMERA'
            area.spaces.active.shading.color_type = 'MATERIAL'
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'FishingHarbor_Layouts.blend'))
    for scene in layouts:
        bpy.context.window.scene = scene
        bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    main()
