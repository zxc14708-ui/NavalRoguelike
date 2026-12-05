import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build import *
records=json.loads((OUT/'manifest.json').read_text())
assert len(records)==9
for record in records:
    reset();bpy.ops.wm.fbx_import(filepath=str(OUT/record['file']))
    obj=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    me=obj.data
    assert sum(len(p.vertices)-2 for p in me.polygons)==record['tris']
    wind=[v.color[0] for v in me.color_attributes[0].data]
    assert min(wind)==0 and max(wind)==int(record['windR'])
    if record['windR']:
        assert len(me.polygons)<=260
        for face in me.polygons:
            if me.materials[face.material_index].name!='LIV_Emblem':continue
            distances=[-(obj.matrix_world@me.vertices[i].co).y for i in face.vertices]
            assert not any(min(distances)<edge-.0001 and max(distances)>edge+.0001
                           for edge in (.32,.58,.84,1.10,1.35))
        for material in ('LIV_Field','Emergency Red','LIV_Emblem'):
            normals=[p.normal.x for p in me.polygons if me.materials[p.material_index].name==material]
            assert min(normals)<-.99 and max(normals)>.99
    elif 'Pole' in record['name']: assert bpy.data.objects.get('FlagPoint')
    else: assert all(p.normal.x>.99 for p in me.polygons)
    print('Verified',record['name'])
s=json.loads((OUT/'sockets.json').read_text())
from surfaces import surface,swept
assert set(s)==set(ships)
for name,record in s.items():
    reset()
    meshes=[o for o in import_ship(name) if o.type=='MESH']
    tree,_=surface(meshes)
    x,_,y=record['flag']['pos']
    width=max(.9,min(2.6,.13*record['length']))
    bottom=record['flag']['bottom']
    # Grid overlap against triangles plus swept circular radar envelopes.
    verts=[(x,y-width*i/32,bottom+width*.625*j/20) for i in range(33) for j in range(21)]
    cells=[(k,k+21,k+22,k+1) for i in range(32) for j in range(20) for k in [i*21+j]]
    flag=BVHTree.FromPolygons(verts,cells)
    assert not flag.overlap(tree),name
    for center,r,top in swept(meshes):
        dx=center.x-x;dy=max(y-width-center.y,0,center.y-y)
        assert dx*dx+dy*dy>r*r or bottom>top,name
    # Any enclosed part of the grid would also have ship geometry overhead.
    for i in range(33):
        hit=tree.ray_cast((x,y-width*i/32,bottom),(0,0,1))[0]
        assert hit is None,name
    emblem=record['emblem']
    if emblem:
        assert .4<=emblem['size']<=1.6 and emblem['pos'][1]>record['freeboard']
        assert emblem['normal'][0]>.75
    print('Verified placement',name,'0/640')
