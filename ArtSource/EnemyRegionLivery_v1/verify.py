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
        for material in ('LIV_Field','Emergency Red','LIV_Emblem'):
            normals=[p.normal.x for p in me.polygons if me.materials[p.material_index].name==material]
            assert min(normals)<-.99 and max(normals)>.99
    elif 'Pole' in record['name']: assert bpy.data.objects.get('FlagPoint')
    else: assert all(p.normal.x>.99 for p in me.polygons)
    print('Verified',record['name'])
s=json.loads((OUT/'sockets.json').read_text())
assert set(s)==set(ships) and all(r['freeboard']>0 and r['emblem']['normal'][0]>0 for r in s.values())
print('Verified sockets',len(s))
