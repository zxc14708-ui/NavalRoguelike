# Flag vs ship geometry overlap check.  blender -b --python flag_overlap.py -- <out_dir>
# A = Codex preview placement (hoist at mast top-0.12, flag hangs DOWN and aft, scale max(.65,min(1.5,L/15)), 1.6x1.0 nominal)
# B = plan spec (short staff above mast top, flag from top+0.12 up to top+0.12+H, W=clamp(.13L,.9,2.6), H=.625W)
import bpy, sys, json, math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = Path(sys.argv[sys.argv.index('--') + 1])
OUT.mkdir(parents=True, exist_ok=True)
ROOT = Path('C:/Users/최병욱/UnityProjects/NavalRoguelike/NavalRoguelike')
MODELS = ROOT / 'Assets/_Game/Art/Models'
SOCK = json.loads((ROOT / 'ArtSource/EnemyRegionLivery_v1/sockets.json').read_text(encoding='utf-8'))
ships = list(SOCK)
NU, NV = 32, 20

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def find_mast(meshes):
    return next((o for o in meshes if 'MastTrunk' in o.name or 'TaperedColumn' in o.name), None)

def flag_cells(hoist, W, H, down):
    """Grid of flag cells in plane x=hoist.x. Hoist edge at hoist.y, fly toward -y (aft).
    down=True: top edge at hoist.z, hangs to hoist.z-H. down=False: bottom edge at hoist.z, up to +H."""
    cells = []
    for i in range(NU):
        for j in range(NV):
            y0, y1 = hoist.y - W * i / NU, hoist.y - W * (i + 1) / NU
            if down: z0, z1 = hoist.z - H * j / NV, hoist.z - H * (j + 1) / NV
            else:    z0, z1 = hoist.z + H * j / NV, hoist.z + H * (j + 1) / NV
            cells.append([Vector((hoist.x, y0, z0)), Vector((hoist.x, y1, z0)), Vector((hoist.x, y1, z1)), Vector((hoist.x, y0, z1))])
    return cells

def check(objs, cells):
    verts, faces = [], []
    for c in cells:
        k = len(verts); verts += c; faces += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    fb = BVHTree.FromPolygons(verts, faces)
    hit_cells, names = set(), {}
    deepest = None
    for o in objs:
        ws = [o.matrix_world @ v.co for v in o.data.vertices]
        if not ws: continue
        ob = BVHTree.FromPolygons(ws, [list(p.vertices) for p in o.data.polygons])
        pairs = fb.overlap(ob)
        # inside test: cell centre lies between an outward +X face and outward -X face of this object
        for ci, c in enumerate(cells):
            hitp = any(f // 2 == ci for f, _ in pairs)
            ctr = sum(c, Vector()) / 4
            inside = False
            if not hitp:
                hp = ob.ray_cast(ctr, Vector((1, 0, 0)), 30)
                hn = ob.ray_cast(ctr, Vector((-1, 0, 0)), 30)
                if hp[0] is not None and hn[0] is not None and hp[1].x > 0.3 and hn[1].x < -0.3:
                    up = ob.ray_cast(ctr, Vector((0, 0, 1)), 30)
                    inside = up[0] is not None and up[1].z > 0.3
            if hitp or inside:
                hit_cells.add(ci); names[o.name] = names.get(o.name, 0) + 1
    return hit_cells, names

def render_pair(n, objs, mast_top, A, B, path):
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    sh = scene.display.shading; sh.color_type = 'MATERIAL'; sh.light = 'STUDIO'; sh.show_shadows = False
    sh.background_type = 'WORLD'; scene.world = bpy.data.worlds.new('Sea'); scene.world.color = (.12, .26, .29)
    scene.render.resolution_x, scene.render.resolution_y = 900, 560
    mats = {}
    def m(name, col):
        if name not in mats:
            mm = bpy.data.materials.new(name); mm.diffuse_color = (*col, 1); mats[name] = mm
        return mats[name]
    made = []
    for key, (cells, hits) in (('A', A), ('B', B)):
        verts, faces = [], []
        for c in cells:
            k = len(verts); verts += c; faces += [(k, k + 1, k + 2, k + 3)]
        me = bpy.data.meshes.new('F' + key); me.from_pydata([tuple(v) for v in verts], [], faces); me.update()
        ob = bpy.data.objects.new('F' + key, me); bpy.context.collection.objects.link(ob)
        me.materials.append(m('ok' + key, (.36, .45, .20) if key == 'A' else (.25, .45, .75)))
        me.materials.append(m('hit', (1.0, .05, .05)))
        for i, p in enumerate(me.polygons): p.material_index = 1 if i in hits else 0
        ob.hide_render = True; made.append(ob)
    ys = [v.y for o in objs for v in [o.matrix_world @ vv.co for vv in o.data.vertices]]
    L = max(ys) - min(ys)
    focus = Vector((0, (made[0].data.vertices[0].co.y + max(ys)) * 0.5 * 0 + (made[0].data.vertices[0].co.y), mast_top - 0.3))
    for idx, key in enumerate(('A', 'B')):
        for o in made: o.hide_render = (o.name != 'F' + key)
        cam_d = bpy.data.cameras.new('c'); cam = bpy.data.objects.new('c', cam_d); bpy.context.collection.objects.link(cam)
        dist = max(4.5, L * 0.55)
        cam.location = focus + Vector((1, -0.05, 0.12)).normalized() * dist
        cam.rotation_euler = (focus - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam_d.sensor_fit = 'VERTICAL'; cam_d.angle_y = math.radians(45); scene.camera = cam
        scene.render.filepath = str(path).replace('.png', f'_{key}.png'); bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(cam, do_unlink=True)

report = {}
for n in ships:
    reset()
    bpy.ops.wm.fbx_import(filepath=str(MODELS / (n + '.fbx')))
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and len(o.data.polygons)]
    bpy.context.view_layer.update()
    allv = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    L = max(v.y for v in allv) - min(v.y for v in allv)
    zmax_obj = max(objs, key=lambda o: max((o.matrix_world @ v.co).z for v in o.data.vertices))
    zmax = max((zmax_obj.matrix_world @ v.co).z for v in zmax_obj.data.vertices)
    mast = find_mast(objs)
    s = SOCK[n]
    fp = Vector((s['flag']['pos'][0], s['flag']['pos'][2], s['flag']['pos'][1]))  # Unity->Blender as Codex local()
    if mast:
        mv = [mast.matrix_world @ v.co for v in mast.data.vertices]
        top = max(mv, key=lambda p: p.z)
        mtop = top.z; mxy = (sum(p.x for p in mv) / len(mv), top.y)
    else:
        mtop = fp.z + 0.16; mxy = (fp.x, fp.y)
    # A: Codex preview
    sA = max(.65, min(1.5, s['length'] / 15))
    cellsA = flag_cells(fp, 1.6 * sA, 1.0 * sA, True)
    hA, nA = check(objs, cellsA)
    # B: plan spec, staff above mast top
    W = min(2.6, max(0.9, 0.13 * s['length'])); H = 0.625 * W
    hoistB = Vector((fp.x, fp.y, mtop + 0.12))
    cellsB = flag_cells(hoistB, W, H, False)
    hB, nB = check(objs, cellsB)
    # C: clearance from everything under the flag column (+0.5m fore of hoist to fly end, |dx|<=0.9), radar sweep included
    col = [v for v in allv if fp.y - W - 0.1 <= v.y <= fp.y + 0.5 and abs(v.x - fp.x) <= 0.9]
    radar_r = 0
    for o in objs:
        if any(k in o.name for k in ('Radar', 'Scanner', 'AESA')):
            ov = [o.matrix_world @ v.co for v in o.data.vertices]
            cx = sum(p.x for p in ov) / len(ov); cy = sum(p.y for p in ov) / len(ov)
            if abs(cy - fp.y) < 1.0:
                radar_r = max(radar_r, max(math.hypot(p.x - cx, p.y - cy) for p in ov))
                col += [Vector((fp.x, cy - radar_r, max(p.z for p in ov)))]
    ctop = max(v.z for v in col)
    hoistC = Vector((fp.x, fp.y, ctop + 0.12))
    cellsC = flag_cells(hoistC, W, H, False)
    hC, nC = check(objs, cellsC)
    # B': same staff, but the flag hangs from staff top -> bottom edge at mtop+0.12 (identical to B); also check fly reach vs ship stern
    report[n] = dict(
        length=round(L, 2), mast=mast.name if mast else None, mast_top=round(mtop, 2), mast_x=round(mxy[0], 2),
        socket_flag=[round(fp.x, 2), round(fp.y, 2), round(fp.z, 2)], highest=zmax_obj.name, highest_z=round(zmax, 2),
        A=dict(size=[round(1.6 * sA, 2), round(sA, 2)], hit_pct=round(100 * len(hA) / len(cellsA), 1),
               objects=sorted(nA.items(), key=lambda kv: -kv[1])[:5]),
        B=dict(size=[round(W, 2), round(H, 2)], hit_pct=round(100 * len(hB) / len(cellsB), 1),
               objects=sorted(nB.items(), key=lambda kv: -kv[1])[:5]),
        C=dict(staff_base=round(fp.z, 2), clear_top=round(ctop, 2), flag_bottom=round(ctop + 0.12, 2), flag_top=round(ctop + 0.12 + H, 2),
               staff_len=round(ctop + 0.12 + H - fp.z, 2), radar_r=round(radar_r, 2), hit_pct=round(100 * len(hC) / len(cellsC), 1),
               objects=sorted(nC.items(), key=lambda kv: -kv[1])[:5]))
    render_pair(n, objs, mtop, (cellsA, hA), (cellsC, hC), OUT / f'{n}.png')
    print('DONE', n, report[n]['A']['hit_pct'], report[n]['B']['hit_pct'], report[n]['C']['hit_pct'])
(OUT / 'flag_overlap.json').write_text(json.dumps(report, indent=1, ensure_ascii=False), encoding='utf-8')
