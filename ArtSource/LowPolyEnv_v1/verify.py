import bpy, json
from pathlib import Path
out=Path(__file__).resolve().parent
def verify_harbor_clearance(record, parts):
    from math import hypot
    circles=[(16,16,12),(-32,14,7),(-12,26,7),(38,30,7),(-84.2,2.2,4),(84.2,2.2,4)]
    reserved=[(-26,-18,0,38)]
    if record['name'].endswith('Cargo'):
        reserved.append((49,67,0,45))

    def clearance(x0,x1,y0,y1):
        for x,y,radius in circles:
            assert hypot(max(x0-x,x-x1,0),max(y0-y,y-y1,0))>=radius+4-.001,(record['name'],x,y)
        for a,b,c,d in reserved:
            assert hypot(max(a-x1,x0-b,0),max(c-y1,y0-d,0))>=4-.001,(record['name'],a,b,c,d)
        assert all(hypot(x,y-66)<=116 for x in (x0,x1) for y in (y0,y1)),record['name']

    for obj in parts:
        if obj.parent:
            assert all(abs(v-1)<.001 for v in obj.scale),obj.name
        verts=[obj.matrix_world@v.co for v in obj.data.vertices]
        for f in obj.data.polygons:
            points=[verts[k] for k in f.vertices]
            ymax=max(p.y for p in points)
            if ymax>.001:
                clearance(min(p.x for p in points),max(p.x for p in points),max(0,min(p.y for p in points)),ymax)
    for box in record['collision']:
        x,_,y=box['center']
        sx,_,sy=box['size']
        if y+sy/2>.001:
            clearance(x-sx/2,x+sx/2,max(0,y-sy/2),y+sy/2)
    if record['name'].endswith('Fuel'):
        from mathutils import Vector
        snap=bpy.data.objects['Snap_Tanker'].matrix_world
        assert (snap.to_3x3()@Vector((0,-1,0))).normalized().x<-.999
        x,y,_=snap.translation
        clearance(x-5.7,x+5.7,y-30,y+30)
        assert x-5.7>61.5 and y-30>12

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
    assert {o.name for o in objs if o.type=='EMPTY'}==set(record['points']) | set(record['snaps']) | {p['name'] for p in record['pivots']}
    expected = 6 if record['name'].endswith('_Debris') else 2 if record['name'].startswith(('NAT_AtollIsle','NAT_AtollRing')) else 1
    if record['theme']=='G':
        verify_harbor_clearance(record,parts)
        statics=[o for o in parts if not o.parent]
        assert len(statics)==len({o.data.materials[0].name for o in statics})
        assert len(parts)-len(statics)==len(record['pivots'])
        assert abs(record['bounds']['x']-200)<.001
        assert record['collision'] and all(min(b['size'])>0 for b in record['collision'])
        assert all(p.y < -12 or p.z<=2.501 for p in pts)
    else:
        assert len(parts)==expected+len(record['pivots']), (record['name'], len(parts))
    if record['name'].startswith(('NAT_AtollIsle','NAT_AtollRing')):
        assert any(o.name=='Shelf' for o in parts)
    if record['name']=='NAT_StiltVillage':
        assert bpy.data.objects['ShoreConnection'].location.y < 0
    for obj in parts:
        values=[c.color[0] for c in obj.data.color_attributes[0].data]
        assert min(values)==0 and max(values)==int(record['name'] in ('NAT_Palm_LP','ENV_FishingSkiff_LP','MIL_RoleHeli','MIL_CamoNet','NAT_PineCluster_S','NAT_PineCluster_M') or record['name']=='NAT_AtollRing_L' and obj.name!='Shelf')
    if record['theme']=='D':
        ceiling={'Terrain':3,'L0':.3,'L1':2.5,'L2':6}[record['heightClass']]
        assert max(p.z for p in pts)<=ceiling,(record['name'],ceiling)
        if record['name'].startswith('ENV_Bank'):
            assert abs(bpy.data.objects['Snap_Next'].location.y-5)<.001
            assert abs(bpy.data.objects['ShoreConnection'].location.y+5)<.001
        if record['name'].startswith('ENV_ChannelMarker'):
            assert bpy.data.objects['LampPoint'].location.z>2
    if 'SignalPoint' in record['points'] and record['name']!='MIL_AlarmPole':
        from mathutils.bvhtree import BVHTree
        verts,faces=[],[]
        for obj in parts:
            offset=len(verts)
            verts.extend(obj.matrix_world@v.co for v in obj.data.vertices)
            faces.extend([offset+i for i in f.vertices] for f in obj.data.polygons)
        tree=BVHTree.FromPolygons(verts,faces)
        signal=bpy.data.objects['SignalPoint'].matrix_world.translation
        assert tree.find_nearest(signal)[3]<=.15,record['name']
        if record['name'] in ('MIL_RoleRadar','MIL_RoleHeli'):
            for key in ('FirePoint','SmokePoint'):
                point=bpy.data.objects[key].matrix_world.translation
                assert tree.ray_cast(point,(0,0,1))[0] is None,(record['name'],key)
                assert tree.ray_cast(point,(0,0,-1),.3)[0] is not None,(record['name'],key)
    if record['theme']=='E':
        assert max(p.z for p in pts)<={'Terrain':1.501,'L0':.101,'L1':2.5,'L2':5,'L3':12.001}[record['heightClass']]
        if record['name']=='IND_MooredTanker':
            assert abs(record['bounds']['x']-60)<.001 and record['collision']=='solid'
            assert bpy.data.objects['ShoreConnection'].location.y<0
        if record['name']=='IND_RefineryShore':
            assert abs(bpy.data.objects['FirePoint'].location.z-12)<.001
        if record['name']=='IND_SeabedPipe':
            assert abs(bpy.data.objects['Snap_Next'].location.y-6)<.001
    if record['name']=='IND_OilBoom':
        assert 'MAT_IslandRust' in record['materials'] and 'Warning Yellow' not in record['materials']
    if record['name']=='ENV_DebrisField':
        bright=sum(f.area for o in parts for f in o.data.polygons
                   if o.data.materials[f.material_index].name in ('ENV_Canvas','MAT_IslandWhite'))
        assert bright/sum(f.area for o in parts for f in o.data.polygons)>=.6
    if record['theme']=='F':
        ceiling={'Terrain':5,'L0':.1,'L1':2}[record['heightClass']]
        assert max(p.z for p in pts)<=ceiling+.001
        if record['name']=='ENV_DriftingBuoy_Weather':
            assert bpy.data.objects['LampPoint'].location.z>1.8
        if record['name']=='NAT_AtollRing_L':
            assert record['collision']=='solid' and 88<record['bounds']['x']<94
    print('Verified',record['name'])









