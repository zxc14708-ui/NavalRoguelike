# Independent recheck of EnemyRegionLivery_v1 (fix round).  blender -b --python recheck_h.py -- <out_dir>
import bpy, sys, json, math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = Path(sys.argv[sys.argv.index('--') + 1]); OUT.mkdir(parents=True, exist_ok=True)
ROOT = Path('C:/Users/최병욱/UnityProjects/NavalRoguelike/NavalRoguelike')
LIV = ROOT / 'ArtSource/EnemyRegionLivery_v1'
MODELS = ROOT / 'Assets/_Game/Art/Models'
SOCK = json.loads((LIV / 'sockets.json').read_text(encoding='utf-8'))

def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def B(v): return Vector((v[0], v[2], v[1]))  # Unity (x,y,z) -> Blender (x,z,y) as Codex local()

def ship_tree(objs):
    vs, fs, owner = [], [], []
    for o in objs:
        k = len(vs); vs += [o.matrix_world @ v.co for v in o.data.vertices]
        for p in o.data.polygons: fs.append([k + i for i in p.vertices]); owner.append(o.name)
    return BVHTree.FromPolygons(vs, fs), owner, vs

def radars(objs):
    out = []
    for o in objs:
        chain = []; p = o
        while p: chain.append(p); p = p.parent
        piv = next((p for p in chain if 'radarpivot' in p.name.lower()), None)
        if not piv and not any(k in o.name.lower() for k in ('rotatingscanner', 'scannerface', 'aesa', 'searchradar', 'radarbearing')): continue
        pts = [o.matrix_world @ v.co for v in o.data.vertices]
        c = piv.matrix_world.translation if piv else sum(pts, Vector()) / len(pts)
        out.append((o.name, c, max(math.hypot(q.x - c.x, q.y - c.y) for q in pts), min(q.z for q in pts), max(q.z for q in pts)))
    return out

rep = {}
for n, s in SOCK.items():
    reset()
    bpy.ops.wm.fbx_import(filepath=str(MODELS / (n + '.fbx')))
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and len(o.data.polygons)]
    bpy.context.view_layer.update()
    tree, owner, allv = ship_tree(objs)
    r = {}
    # ---- flag: game rule
    base = B(s['flag']['pos']); W = min(2.6, max(0.9, 0.13 * s['length'])); H = 0.625 * W; bot = s['flag']['bottom']
    NU, NV = 32, 20
    verts = [Vector((base.x, base.y - W * i / NU, bot + H * j / NV)) for i in range(NU + 1) for j in range(NV + 1)]
    faces = [(i * (NV + 1) + j, (i + 1) * (NV + 1) + j, (i + 1) * (NV + 1) + j + 1, i * (NV + 1) + j + 1) for i in range(NU) for j in range(NV)]
    fb = BVHTree.FromPolygons(verts, faces)
    pairs = fb.overlap(tree)
    hit_objs = sorted({owner[b] for _, b in pairs})
    # anything overhead of flag bottom inside the flag footprint column?
    over = [owner[tree.ray_cast(Vector((base.x + dx, base.y - W * i / NU, bot)), Vector((0, 0, 1)))[2]]
            for i in range(NU + 1) for dx in (-0.3, 0, 0.3)
            if tree.ray_cast(Vector((base.x + dx, base.y - W * i / NU, bot)), Vector((0, 0, 1)))[0] is not None]
    # radar sweep vs flag rectangle (and vs staff)
    sweep_hits = []
    for name, c, rad, zlo, zhi in radars(objs):
        dy = max(base.y - W - c.y, 0, c.y - base.y); dx = abs(c.x - base.x)
        if dx * dx + dy * dy <= rad * rad and zhi >= bot: sweep_hits.append(name)
    # staff: from base up to bot+H; does it pass through anything above base (other than its own mast)?
    staff_hit = None
    h = tree.ray_cast(base + Vector((0, 0, 0.03)), Vector((0, 0, 1)), bot + H - base.z)
    if h[0] is not None: staff_hit = (owner[h[2]], round(h[0].z, 2))
    # staff vs radar sweep (staff stands at base x,y; a radar centred there spins round it)
    staff_sweep = [name for name, c, rad, zlo, zhi in radars(objs) if math.hypot(c.x - base.x, c.y - base.y) <= rad + 0.05 and zhi > base.z]
    # highest point near base vs base
    near_top = max(v.z for v in allv if abs(v.x - base.x) < 0.25 and abs(v.y - base.y) < 0.25)
    r['flag'] = dict(W=round(W, 2), H=round(H, 2), base_z=round(base.z, 2), bottom=bot, top=round(bot + H, 2), staff=round(bot + H - base.z, 2),
                     overlap_objs=hit_objs, overhead=sorted(set(over)), sweep=sweep_hits, staff_hit=staff_hit, staff_in_sweep=staff_sweep,
                     near_base_top=round(near_top, 2))
    # ---- emblem
    e = s['emblem']
    if e:
        p = B(e['pos']); nrm = B(e['normal']).normalized(); sz = e['size']
        up = Vector((0, 0, 1)); up = (up - nrm * up.dot(nrm)).normalized(); side = nrm.cross(up).normalized()
        G = 9; on_wall = 0; occl = []; gaps = 0
        for i in range(G):
            for j in range(G):
                u = (i / (G - 1) - .5) * sz * .9; v = (j / (G - 1) - .5) * sz * .9
                q = p + side * u + up * v
                back = tree.ray_cast(q + nrm * 0.01, -nrm, 0.12)
                if back[0] is not None and back[1].dot(nrm) > 0.9: on_wall += 1
                else: gaps += 1
                fw = tree.ray_cast(q + nrm * 0.03, nrm, 6)
                if fw[0] is not None: occl.append(owner[fw[2]])
                # battle-camera direction: from above-side (pitch 52 deg) when ship beam faces camera
                cam = (nrm * math.cos(math.radians(52)) + Vector((0, 0, math.sin(math.radians(52))))).normalized()
                fc = tree.ray_cast(q + nrm * 0.03, cam, 30)
                if fc[0] is not None: occl.append('cam:' + owner[fc[2]])
        wall_obj = tree.ray_cast(p + nrm * 0.01, -nrm, 0.2)
        r['emblem'] = dict(size=sz, z=round(p.z, 2), x=round(p.x, 2), y=round(p.y, 2), wall=owner[wall_obj[2]] if wall_obj[0] is not None else None,
                           on_wall_pct=round(100 * on_wall / G / G), occluders=sorted({(o, occl.count(o)) for o in occl}, key=lambda t: -t[1])[:4])
    else:
        r['emblem'] = None
    # superstructure-ish height above deck at mid for null cases: tallest box wall seen from +X
    rep[n] = r
    print('DONE', n)
(OUT / 'recheck.json').write_text(json.dumps(rep, indent=1, ensure_ascii=False), encoding='utf-8')
