"""Render fitted markings and measured sockets on original ship geometry."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *
from mathutils import Quaternion
sockets=json.loads((OUT/'sockets.json').read_text())
def local(v):return Vector((v[0],v[2],v[1]))
def shot(name,focus,direction,distance,width=1280):
    scene=bpy.context.scene
    scene.render.engine='BLENDER_WORKBENCH'
    shade=scene.display.shading;shade.color_type='MATERIAL';shade.light='STUDIO';shade.show_shadows=False
    shade.background_type='WORLD';scene.world=bpy.data.worlds.new('Sea');scene.world.color=(.12,.26,.29)
    if name=='silhouettes':
        shade.light='FLAT';scene.world.color=(0,0,0);scene.view_settings.view_transform='Standard'
    scene.render.resolution_x=width;scene.render.resolution_y=int(width*9/16);scene.render.resolution_percentage=100
    bpy.ops.object.camera_add();cam=bpy.context.object
    cam.location=Vector(focus)+Vector(direction).normalized()*distance
    cam.rotation_euler=(Vector(focus)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.sensor_fit='VERTICAL';cam.data.angle_y=math.radians(45);scene.camera=cam
    scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam,do_unlink=True)
def fit(obj,center,scale,parent,normal=None):
    obj.location=center;obj.scale=(scale,)*3;obj.parent=parent
    if normal is not None:obj.rotation_euler=Vector((1,0,0)).rotation_difference(normal).to_euler()
def load_ship(n,pos,region=None):
    obs=import_ship(n)
    bpy.ops.object.empty_add();root=bpy.context.object
    for o in obs:
        if not o.parent:o.parent=root
    root.location=pos
    if region:
        hull,upper={'Archipelago':('26403B','4D5E52'),'Channel':('8F968C','A3A89E'),'Open':('BDC7D1','CCD4DB'),'Inland':('AD9975','9E998C')}[region]
        for obj in obs:
            if obj.type!='MESH':continue
            for slot in obj.material_slots:
                if not slot.material:continue
                nmat=slot.material.name.lower()
                c=hull if 'hull grey' in nmat else upper if 'superstructure grey' in nmat else None
                if c:slot.material=mat(region+c,c)
    return root
def dot(pos,rad,color,parent):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=rad,location=pos)
    obj=bpy.context.object;obj.data.materials.append(mat(color,color));obj.parent=parent

for region in regions:
    reset()
    for n,pos in [('EnemyModernCorvette',(0,0,0)),('EnemyFastBoat',(-7,-7,0))]:
        root=load_ship(n,pos,region);s=sockets[n]
        scale=max(.9,min(2.6,.13*s['length']))/1.6
        base=local(s['flag']['pos']);top=base.copy();top.z=s['flag']['bottom']+scale
        bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=.045,depth=top.z-base.z,location=(base+top)/2)
        pole=bpy.context.object;pole.parent=root;pole.data.materials.append(mat('Gunmetal','454F5C'))
        obj=attachable(region,True);fit(obj,top,scale,root)
        if s['emblem']:
            for sign in [1,-1]:
                p=local(s['emblem']['pos']);normal=local(s['emblem']['normal']);p.x*=sign;normal.x*=sign
                fit(attachable(region,False),p,s['emblem']['size'],root,normal)
    shot(region+'_battle',(0,0,0),(.615,0,.788),72)
    shot(region+'_close',(0,0,1),(.95,-.13,.3),17)
for n in ships:
    reset();root=load_ship(n,(0,0,0));s=sockets[n]
    for key,color in [('flag','FFE644'),('emblem','00E7FF')]:
        if s[key]:dot(local(s[key]['pos']),s['length']*.026,color,root)
    shot(n+'_sockets',(0,0,.07*s['length']),(1,-.09,.33),s['length']*.88,640)
reset()
for i,region in enumerate(regions):
    obj=attachable(region,False)
    white=mat('White','FFFFFF')
    for slot in obj.material_slots:slot.material=white
    obj.location.y=(i-1.5)*1.45
shot('silhouettes',(0,0,0),(1,0,0),4.35)


