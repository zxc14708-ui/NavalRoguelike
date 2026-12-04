import bpy, json
from pathlib import Path
out=Path(__file__).resolve().parent
for record in json.loads((out/'manifest.json').read_text()).copy():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(out/record['file']))
    objs=list(bpy.context.scene.objects)
    parts=[o for o in objs if o.type=='MESH']
    pts=[o.matrix_world @ v.co for o in parts for v in o.data.vertices]
    for i,axis in enumerate('xzy'):
        size=max(p[i] for p in pts)-min(p[i] for p in pts)
        assert abs(size-record['bounds'][axis])<.001,(record['name'],axis,size)
    assert sum(len(p.vertices)-2 for o in parts for p in o.data.polygons)==record['tris']
    assert {m.name for o in parts for m in o.data.materials}==set(record['materials'])
    assert {o.name for o in objs if o.type=='EMPTY'}==set(record['points']) | {p['name'] for p in record['pivots']}
    expected = 6 if record['name'].endswith('_Debris') else 2 if record['heightClass']=='Terrain' else 1
    assert len(parts)==expected+len(record['pivots']), (record['name'], len(parts))
    if record['heightClass']=='Terrain':
        assert any(o.name=='Shelf' for o in parts)
    if record['name']=='NAT_StiltVillage':
        assert bpy.data.objects['ShoreConnection'].location.y < 0
    for obj in parts:
        values=[c.color[0] for c in obj.data.color_attributes[0].data]
        assert min(values)==0 and max(values)==int(record['name'] in ('NAT_Palm_LP','ENV_FishingSkiff_LP','MIL_RoleHeli','MIL_CamoNet'))
    print('Verified',record['name'])


