# 해역별 적 표식 시안 — 문장을 갑판 대신 "선체 옆면 중간 + 마스트 깃발"에 (Blender 5.2, 백그라운드)
#   blender -b --factory-startup -P build_enemy_insignia.py -- <프로젝트 루트> <출력 폴더>
# 장면 · 함선 · 해역 도색은 build_enemy_paint.py의 앞부분(문장 절 전까지)을 그대로 쓴다.
# 규칙은 Docs/LOWPOLY_ENV_PLAN_2026-12-03.md 4-6:
#   게임 함선은 실제보다 작다(고속정 5.3m · 현대식 초계함 20m · 건현 0.3~1.3m) → 크기는 배에 비례:
#   문장: 상부 구조 옆벽(2026-12-04 사용자 결정 — 선체 옆면은 전투 줌에서 7~8px라 안 읽힘), 좌우 양쪽,
#         높이 = 벽 높이의 78%(최대 1.6m, 최소 0.4m — 못 넣으면 생략하고 깃발만)
#   깃발: 가장 높은 마스트 꼭대기, 폭 = 배 길이의 13%(0.9~2.6m), 높이 = 폭의 0.62,
#         바탕 = 상부 무늬색, 가운데 크림 문장, 깃대 쪽 20% = 적 붉은색, 선미 쪽으로 펄럭임
import os, sys
_HERE = os.path.dirname(os.path.abspath(__file__))
_src = open(os.path.join(_HERE, 'build_enemy_paint.py'), encoding='utf-8').read()
exec(_src.split('# ---------------------------------------------------------------- 문장')[0])

import bpy, bmesh, math, json
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from bpy_extras.object_utils import world_to_camera_view

ENEMY_RED = (0.80, 0.13, 0.10)
CREAM = (0.95, 0.86, 0.66)
UP = Vector((0, 0, 1))


# ---------------------------------------------------------------- 문장 모양(2D, +x = 선수 쪽, +y = 위)
def emblem_polys(kind, r):
    if kind == 'star':
        pts = []
        for i in range(10):
            a = math.pi / 2 + i * math.pi / 5
            rr = r if i % 2 == 0 else r * 0.45
            pts.append((math.cos(a) * rr, math.sin(a) * rr))
        return [pts]
    if kind == 'chevron':          # ≫ — 선수 쪽을 가리키는 겹화살
        polys = []
        t = r * 0.36
        for off in (-0.42 * r, 0.42 * r):
            polys.append([(off - 0.45 * r, r), (off - 0.45 * r + t, r), (off + 0.45 * r, 0),
                          (off - 0.45 * r + t, -r), (off - 0.45 * r, -r), (off + 0.45 * r - t, 0)])
        return polys
    if kind == 'ring':             # ⊕
        polys = []
        n = 16
        for i in range(n):
            a0, a1 = i / n * 2 * math.pi, (i + 1) / n * 2 * math.pi
            ro, ri = r, r * 0.68
            polys.append([(math.cos(a0) * ri, math.sin(a0) * ri), (math.cos(a0) * ro, math.sin(a0) * ro),
                          (math.cos(a1) * ro, math.sin(a1) * ro), (math.cos(a1) * ri, math.sin(a1) * ri)])
        s = r * 0.15
        polys.append([(-s, -r * 0.7), (s, -r * 0.7), (s, r * 0.7), (-s, r * 0.7)])
        polys.append([(-r * 0.7, -s), (-s, -s), (-s, s), (-r * 0.7, s)])
        polys.append([(s, -s), (r * 0.7, -s), (r * 0.7, s), (s, s)])
        return polys
    pts = []                       # gear — 톱니 8개
    teeth = 8
    for i in range(teeth * 4):
        a = i / (teeth * 4) * 2 * math.pi
        rr = r if (i % 4) in (1, 2) else r * 0.76
        pts.append((math.cos(a) * rr, math.sin(a) * rr))
    return [pts]


def trim_polys(kind, r):
    """문장 뒤 테두리(해역 선체 무늬색) — 얼룩 무늬 위에서도 문장 외곽이 끊기지 않게."""
    if kind == 'ring':
        n = 16
        return [[(math.cos(i / n * 2 * math.pi) * r * 1.14, math.sin(i / n * 2 * math.pi) * r * 1.14) for i in range(n)]]
    out = []
    for poly in emblem_polys(kind, r):
        cx = sum(p[0] for p in poly) / len(poly); cy = sum(p[1] for p in poly) / len(poly)
        k = 1.22 if kind != 'chevron' else 1.32
        out.append([(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in poly])
    return out


INSIGNIA = []


def add_obj(name, verts, faces, mats, face_mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    for m in mats:
        me.materials.append(m)
    for p, mi in zip(me.polygons, face_mat):
        p.material_index = mi
        p.use_smooth = False
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    INSIGNIA.append(o)
    return o


def clear_insignia():
    for o in INSIGNIA:
        bpy.data.objects.remove(o, do_unlink=True)
    INSIGNIA.clear()


# ---------------------------------------------------------------- 함선 치수 · 자리(월드)
def measure(s):
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new()
    verts, hull_pts, keys = [], [], []   # keys: bm 면 순서대로 원래 재질 이름
    for o in s['meshes']:
        ev = o.evaluated_get(dg); me = ev.to_mesh(); me.transform(o.matrix_world)
        names = ORIG[o.name]
        for p in me.polygons:
            key = names[p.material_index].lower() if p.material_index < len(names) else ''
            if key in HULL_NAMES:
                hull_pts.extend(me.vertices[i].co.copy() for i in p.vertices)
            keys.append(key)
        verts.extend(v.co.copy() for v in me.vertices)
        bm.from_mesh(me); ev.to_mesh_clear()
    tree = BVHTree.FromBMesh(bm); bm.free()
    m = s['piv'].matrix_world
    fwd = (m.to_3x3() @ Vector((0, 1, 0))); fwd.z = 0; fwd.normalize()
    side = fwd.cross(UP).normalized()              # 우현
    o0 = s['loc']
    al = [(v - o0).dot(fwd) for v in verts]
    a_min, a_max = min(al), max(al)
    L = a_max - a_min
    mid = (a_min + a_max) / 2
    beam = max(abs((v - o0).dot(side)) for v in verts) * 2
    near = [v for v in hull_pts if abs((v - o0).dot(fwd) - mid) < 0.12 * L] or \
           [v for v in verts if abs((v - o0).dot(fwd) - mid) < 0.12 * L and abs((v - o0).dot(side)) > beam * 0.35]
    if not near:
        near = hull_pts or verts
    deck_edge = max(v.z for v in near)
    freeboard = deck_edge - max(0.0, min(v.z for v in near))
    # 건현을 광선으로 다시 잰다: 옆에서 수평 광선을 쏘아, 선체 폭(현측)에서 안쪽으로 크게 물러나는 높이 = 갑판 가장자리.
    # (선체 재질이 상부 구조 밑단까지 이어진 모델이 있어 재질만으로는 높게 잡힌다)
    base = o0 + fwd * mid
    def reach(z):
        org = Vector((base.x, base.y, z)) + side * (beam + 10)
        hit = tree.ray_cast(org, -side, beam + 20)
        return (hit[0] - base).dot(side) if hit[0] is not None else 0.0
    d0 = max(reach(0.08), reach(0.15))
    z = 0.1
    while z < deck_edge + 0.5 and reach(z) > d0 * 0.85:
        z += 0.03
    freeboard = min(freeboard, max(0.0, z - 0.03))
    top = max(v.z for v in verts)
    tops = [v for v in verts if v.z > top - 0.35]
    mast = sum(tops, Vector()) / len(tops)
    return dict(tree=tree, keys=keys, fwd=fwd, side=side, L=L, mid=mid, beam=beam, freeboard=freeboard, top=top, mast=mast)


WALL_KEYS = SUPER_NAMES | HULL_NAMES


def wall_scan(s, g, sd, along):
    """주어진 길이 위치에서 갑판 위 상부 구조 옆벽(수직 · 같은 깊이로 이어지는 면) 중 가장 높은 구간."""
    base = s['loc'] + g['fwd'] * along
    segs, cur, z = [], [], g['freeboard'] + 0.06
    while z < g['top']:
        org = Vector((base.x, base.y, z)) + sd * (g['beam'] + 10)
        loc, nrm, idx, _ = g['tree'].ray_cast(org, -sd, g['beam'] + 20)
        ok = loc is not None and g['keys'][idx] in WALL_KEYS and abs(nrm.dot(sd)) > 0.75
        if ok:
            d = (loc - base).dot(sd)
            if cur and abs(d - cur[0][1]) > 0.12:     # 깊이가 바뀌면(난간 → 벽 등) 새 구간
                segs.append(cur); cur = []
            cur.append((z, d, loc, nrm))
        elif cur:
            segs.append(cur); cur = []
        z += 0.04
    if cur:
        segs.append(cur)
    return max(segs, key=len) if segs else []


def place_super_emblem(s, g, lk, mats):
    """문장을 상부 구조 옆벽에 — 전투 줌에서 선체 옆면(7~8px)보다 크게 보인다."""
    sd = g['side']

    def ray_d(along, z):
        base = s['loc'] + g['fwd'] * along
        org = Vector((base.x, base.y, z)) + sd * (g['beam'] + 10)
        loc, nrm, idx, _ = g['tree'].ray_cast(org, -sd, g['beam'] + 20)
        if loc is None or g['keys'][idx] not in WALL_KEYS or abs(nrm.dot(sd)) < 0.75:
            return None
        return (loc - base).dot(sd)

    best = None
    step = 0.05
    for i in range(-9, 10):
        a0 = g['mid'] + i / 24 * g['L']
        run = wall_scan(s, g, sd, a0)
        if len(run) < 3:
            continue
        wall_h = run[-1][0] - run[0][0] + 0.04
        zc = (run[0][0] + run[-1][0]) / 2
        d0 = ray_d(a0, zc)
        if d0 is None:
            continue
        lo = hi = 0.0                                   # 같은 벽이 앞뒤로 얼마나 이어지나
        while hi < g['L'] * 0.5 and (lambda d: d is not None and abs(d - d0) < 0.12)(ray_d(a0 + hi + step, zc)):
            hi += step
        while lo < g['L'] * 0.5 and (lambda d: d is not None and abs(d - d0) < 0.12)(ray_d(a0 - lo - step, zc)):
            lo += step
        length = lo + hi
        size = min(1.6, wall_h * 0.78, length * 0.85)
        score = size - 0.1 * abs(i / 24)
        if best is None or score > best[0]:
            best = (score, size, a0 + (hi - lo) / 2, zc, wall_h, length)
    if best is None or best[1] < 0.4:
        return None
    _, h, along, zc, wall_h, length = best
    f = (along - g['mid']) / g['L']
    r = h / 2
    placed = []
    for sign in (1, -1):               # 우현 · 좌현(같은 자리를 거울로)
        sdd = sd * sign
        base = s['loc'] + g['fwd'] * along
        org = Vector((base.x, base.y, zc)) + sdd * (g['beam'] + 10)
        loc, nrm, idx, _ = g['tree'].ray_cast(org, -sdd, g['beam'] + 20)
        if loc is None:
            continue
        n = Vector((nrm.x, nrm.y, 0)).normalized() if Vector((nrm.x, nrm.y, 0)).length > 0.2 else sdd
        if n.dot(sdd) < 0:
            n = -n
        x_ax = (g['fwd'] - n * g['fwd'].dot(n)).normalized()
        y_ax = UP.copy()
        verts, faces, fm = [], [], []
        for polys, off, mi in ((trim_polys(lk['emblem'], r), 0.03, 1), (emblem_polys(lk['emblem'], r), 0.045, 0)):
            for poly in polys:
                i0 = len(verts)
                for x, y in poly:
                    verts.append(loc + x_ax * x + y_ax * y + n * off)
                faces.append(list(range(i0, i0 + len(poly)))); fm.append(mi)
        add_obj('SuperEmblem', verts, faces, mats, fm)
        if sign > 0:
            placed.append(loc)
    return dict(h=round(h, 2), wall_h=round(wall_h, 2), wall_len=round(length, 2), along_frac=round(f, 2), z=round(zc, 2), at=placed)


def flag_size(L):
    W = max(0.9, min(2.6, L * 0.13))
    return W, W * 0.62


def place_flag(s, g, lk, mats, phase):
    W, H = flag_size(g['L'])
    back = -g['fwd']
    # 마스트 꼭대기 위 짧은 깃대에 단다 — 마스트가 낮은 소형정은 아래로 늘어뜨리면 함교 속에 묻힌다
    hoist = Vector((g['mast'].x, g['mast'].y, g['top'] + H + 0.12))
    amp = 0.10 * W

    def P(u, v, off=0.0):
        w = amp * u * math.sin(2 * math.pi * (1.1 * u) + phase)
        return hoist + back * (u * W) - UP * (v * H) + g['side'] * (w + off)

    NU, NV = 10, 4
    verts, faces, fm = [], [], []
    for j in range(NV + 1):
        for i in range(NU + 1):
            verts.append(P(i / NU, j / NV))
    for j in range(NV):
        for i in range(NU):
            a = j * (NU + 1) + i
            faces.append([a, a + 1, a + NU + 2, a + NU + 1])
            fm.append(2 if i < 2 else 3)           # 깃대 쪽 20% 붉은 띠 / 바탕
    # 가운데 문장(앞뒤 양면) — +x(선수 쪽) = 깃대 쪽
    r = H * 0.55 / 2
    for off in (0.02, -0.02):
        for poly in emblem_polys(lk['emblem'], r):
            i0 = len(verts)
            for x, y in poly:
                u = 0.6 - x / W; v = 0.5 - y / H
                verts.append(P(u, v, off))
            faces.append(list(range(i0, i0 + len(poly)))); fm.append(0)
    add_obj('Flag', verts, faces, mats, fm)
    # 깃대(마스트 꼭대기에서 깃발 아래까지)
    t = 0.05
    a = hoist + UP * 0.10; b = Vector((hoist.x, hoist.y, g['top'] - 0.3))
    pv = [a + g['side'] * t + g['fwd'] * t, a - g['side'] * t + g['fwd'] * t, a - g['side'] * t - g['fwd'] * t, a + g['side'] * t - g['fwd'] * t]
    pv += [p - UP * (a.z - b.z) for p in pv]
    add_obj('FlagStaff', pv, [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], [mats[4]], [0, 0, 0, 0])
    return dict(w=W, h=H, at=hoist)


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDERED', path)


def px_size(points):
    vs = [world_to_camera_view(scene, cam, p) for p in points]
    xs = [v.x * scene.render.resolution_x for v in vs]; ys = [v.y * scene.render.resolution_y for v in vs]
    return round(max(xs) - min(xs)), round(max(ys) - min(ys))


# ---------------------------------------------------------------- 실행
GEO = [measure(s) for s in SHIPS]
report = {'ships': {s['name']: dict(label=s['label'], L=round(g['L'], 1), beam=round(g['beam'], 1),
                                     freeboard=round(g['freeboard'], 2), top=round(g['top'], 1))
                    for s, g in zip(SHIPS, GEO)}}
for key in ('archipelago', 'channel', 'open', 'inland'):
    lk = LOOKS[key]
    paint(key)
    clear_insignia()
    mats = [flat_mat('Emb_' + key, CREAM, 0.8), flat_mat('Trim_' + key, lk['hull2'], 0.8),
            flat_mat('FlagRed_' + key, ENEMY_RED, 0.8), flat_mat('FlagField_' + key, lk['sup2'], 0.8),
            flat_mat('Staff', GAME['Gunmetal'], 0.6)]
    per = {}
    for i, (s, g) in enumerate(zip(SHIPS, GEO)):
        he = place_super_emblem(s, g, lk, mats)
        fl = place_flag(s, g, lk, mats, phase=i * 1.3)
        per[s['name']] = dict(hull=he, flag=fl)
    # 1) 줄 세운 전체(시안 05와 같은 구도)
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    frame((-8, -4, 0), 62)
    render(f'{OUT}/I_{key}.png')
    labels = []
    for s in SHIPS + [dict(label='아군 기준(보급선)', loc=ALLY.location)]:
        v = world_to_camera_view(scene, cam, Vector(s['loc']) + Vector((0, 0, 6)))
        labels.append((s['label'], round(v.x * 1600), round((1 - v.y) * 900)))
    # 2) 실제 전투 화면 크기(1080p, 거리 72) — 픽셀 크기 측정
    scene.render.resolution_x, scene.render.resolution_y = 1920, 1080
    frame(SHIPS[5]['loc'] + Vector((-4, 2, 0)), 72)
    render(f'{OUT}/I_{key}_battle.png')
    px = {}
    for s, g in zip(SHIPS, GEO):
        d = per[s['name']]
        W, H = d['flag']['w'], d['flag']['h']
        a = d['flag']['at']
        fpx = px_size([a, a - g['fwd'] * W, a - UP * H, a - g['fwd'] * W - UP * H])
        hpx = None
        if d['hull'] and d['hull']['at']:
            c = d['hull']['at'][0]; hh = d['hull']['h']
            hpx = px_size([c + UP * hh / 2, c - UP * hh / 2, c + g['fwd'] * hh / 2, c - g['fwd'] * hh / 2])
        px[s['name']] = dict(flag_px=fpx, hull_px=hpx)
    anchor = world_to_camera_view(scene, cam, SHIPS[5]['loc'])
    # 3) 가까이: 현대식 초계함 · 미사일정
    scene.render.resolution_x, scene.render.resolution_y = 800, 450
    frame(SHIPS[5]['loc'] + Vector((0, 0, 1.5)), 26)
    render(f'{OUT}/I_{key}_close.png')
    frame(SHIPS[2]['loc'] + Vector((0, 0, 1.0)), 16)
    render(f'{OUT}/I_{key}_close_small.png')
    report[key] = dict(label=lk['label'], labels=labels, px=px,
                       battle_anchor=(round(anchor.x * 1920), round((1 - anchor.y) * 1080)),
                       hull_h={k: (v['hull']['h'] if v['hull'] else None) for k, v in per.items()},
                       flag={k: (v['flag']['w'], v['flag']['h']) for k, v in per.items()})
with open(f'{OUT}/I_report.json', 'w', encoding='utf-8') as f:
    json.dump(report, f, ensure_ascii=False, indent=1)
print('DONE')
