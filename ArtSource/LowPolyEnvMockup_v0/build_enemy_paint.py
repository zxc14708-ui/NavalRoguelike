# 해역별 적 도색 시안 (Blender 5.2, 백그라운드)
#   blender -b --factory-startup -P build_enemy_paint.py -- <프로젝트 루트> <출력 폴더>
# 게임 적 FBX(Art/Models/Enemy*.fbx)를 읽기만 한다. 고정: 적갈색 갑판(EnemyPaint.Deck) · 무장 · 붉은 포인트.
# 해역마다 바뀌는 것: 선체 옆면 · 상부 구조 색, 무늬(모델 좌표 기반 — 게임에서는 셰이더 단계), 갑판 문장 모양.
import bpy, bmesh, math, sys, os, re, json
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index('--') + 1:]
PROJ, OUT = ARGS[0], ARGS[1]
MOD = PROJ + '/Assets/_Game/Art/Models'
os.makedirs(OUT, exist_ok=True)


def lin(c):
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c[:3]) + (1.0,)


def luma(c):   # sRGB 입력 → 상대 휘도(0~1)
    l = lin(c)
    return 0.2126 * l[0] + 0.7152 * l[1] + 0.0722 * l[2]


# 게임 재질 색(Unity .mat, sRGB)
GAME = {
    'Enemy hull grey': (0.12, 0.19, 0.22), 'Enemy superstructure grey': (0.80, 0.80, 0.80), 'Enemy weapon dark': (0.025, 0.04, 0.045),
    'Enemy bridge glass': (0.10, 0.16, 0.20), 'Enemy sensor cyan': (0.20, 0.70, 0.80), 'Stealth deck': (0.07, 0.11, 0.12),
    'Deck Grey': (0.28, 0.33, 0.35), 'Naval Blue Grey': (0.12, 0.20, 0.27), 'Medical White': (0.82, 0.86, 0.84),
    'Warning red': (0.70, 0.04, 0.015), 'Warning Yellow': (0.95, 0.56, 0.04), 'Missile body': (0.22, 0.25, 0.24),
    'Deck Marking White': (0.82, 0.84, 0.84), 'Sensor Glass': (0.04, 0.38, 0.48), 'Radar Glass': (0.04, 0.38, 0.48),
    'Gunmetal': (0.035, 0.05, 0.06),
}
DECK = (0.64, 0.29, 0.22)            # EnemyPaint.Deck — 모든 해역 고정
DECK_NAMES = {'stealth deck', 'deck grey'}
HULL_NAMES = {'enemy hull grey'}
SUPER_NAMES = {'enemy superstructure grey', 'naval blue grey'}

LOOKS = {
    'current': dict(label='지금(모든 해역 같음)', water=(0.12, 0.41, 0.45), hull=None, sup=None, pattern=None, emblem=None),
    'archipelago': dict(label='군도 — 연안 매복 함대', water=(0.16, 0.60, 0.66), hull=(0.15, 0.25, 0.23), hull2=(0.34, 0.39, 0.22),
                        sup=(0.30, 0.37, 0.32), sup2=(0.40, 0.45, 0.28), pattern='bands', emblem='star', emblem_col=(0.95, 0.86, 0.66)),
    'channel': dict(label='좁은 수로 — 수로 경비대', water=(0.18, 0.40, 0.42), hull=(0.56, 0.59, 0.55), hull2=(0.16, 0.17, 0.17),
                    sup=(0.64, 0.66, 0.62), sup2=(0.22, 0.23, 0.22), pattern='disruptive', emblem='chevron', emblem_col=(0.95, 0.86, 0.66)),
    'open': dict(label='개방해역 — 원양 정규 함대', water=(0.10, 0.48, 0.70), hull=(0.74, 0.78, 0.82), hull2=(0.28, 0.33, 0.40),
                 sup=(0.80, 0.83, 0.86), sup2=(0.34, 0.39, 0.46), pattern='dazzle', emblem='ring', emblem_col=(0.95, 0.86, 0.66)),
    'inland': dict(label='내해 — 개조선 섞인 공업 세력', water=(0.15, 0.30, 0.31), hull=(0.68, 0.60, 0.46), hull2=(0.50, 0.29, 0.17),
                   sup=(0.62, 0.60, 0.55), sup2=(0.42, 0.42, 0.40), pattern='patches', emblem='gear', emblem_col=(0.95, 0.86, 0.66)),
}

# ---------------------------------------------------------------- 장면
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
    try:
        scene.render.engine = eng
        break
    except Exception:
        pass
scene.eevee.taa_render_samples = 48
scene.view_settings.view_transform = 'Standard'
scene.render.resolution_x, scene.render.resolution_y = 1600, 900

world = bpy.data.worlds.new('Sky'); scene.world = world; world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs['Color'].default_value = lin((0.66, 0.80, 0.92)); bg.inputs['Strength'].default_value = 0.7
sun_d = bpy.data.lights.new('Sun', 'SUN'); sun = bpy.data.objects.new('Sun', sun_d); scene.collection.objects.link(sun)
sun.rotation_euler = Euler((math.radians(42), 0, math.radians(-35))); sun_d.energy = 3.4; sun_d.angle = math.radians(2.5)
sun_d.color = (1.0, 0.96, 0.9)
cam_d = bpy.data.cameras.new('Cam'); cam = bpy.data.objects.new('Cam', cam_d); scene.collection.objects.link(cam); scene.camera = cam
cam_d.sensor_fit = 'VERTICAL'; cam_d.angle_y = math.radians(45); cam_d.clip_end = 2000


def frame(focus, dist=72, pitch=52):
    cam.rotation_euler = Euler((math.radians(90 - pitch), 0, 0))
    bpy.context.view_layer.update()
    fwd = cam.matrix_world.to_3x3() @ Vector((0, 0, -1))
    cam.location = Vector(focus) - fwd * dist


bpy.ops.mesh.primitive_plane_add(size=1500)
OCEAN = bpy.context.active_object
ocean_mat = bpy.data.materials.new('Ocean'); ocean_mat.use_nodes = True
ob = ocean_mat.node_tree.nodes['Principled BSDF']; ob.inputs['Roughness'].default_value = 0.35
OCEAN.data.materials.append(ocean_mat)


def load(path, loc, yaw):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    piv = bpy.data.objects.new(os.path.basename(path), None); scene.collection.objects.link(piv)
    for r in roots:
        r.parent = piv
    piv.location = loc; piv.rotation_euler = Euler((0, 0, yaw))
    bpy.context.view_layer.update()
    for o in new:
        if o.type == 'MESH':
            for p in o.data.polygons:
                p.use_smooth = False
    return piv, [o for o in new if o.type == 'MESH']


# 2줄 × 3척 + 아군 기준
LINEUP = [('EnemyFastBoat', '고속정'), ('EnemyTorpedoBoat', '어뢰정'), ('EnemyMissileBoat', '미사일정'),
          ('EnemyPccCorvette', '초계함'), ('EnemyAirDefenseFrigate', '방공 호위함'), ('EnemyModernCorvette', '현대식 초계함')]
SHIPS = []
yaw = math.radians(-90 + 18)   # 뱃머리(+Y)를 동쪽에서 조금 북쪽으로 — 갑판과 옆면이 함께 보이게
for i, (n, label) in enumerate(LINEUP):
    col, row = i % 3, i // 3
    loc = (-20 + col * 22, 8 - row * 18, 0)
    piv, ms = load(f'{MOD}/{n}.fbx', loc, yaw)
    SHIPS.append(dict(name=n, label=label, piv=piv, meshes=ms, loc=Vector(loc)))
ALLY, ALLY_MS = load(f'{MOD}/Coastal/ALLY_SupplyShip_Art.fbx', (-40, -1, 0), yaw)

ORIG = {}
for o in [m for s in SHIPS for m in s['meshes']] + ALLY_MS:
    ORIG[o.name] = [re.sub(r'\.\d+$', '', s.material.name) if s.material else '' for s in o.material_slots]


def flat_mat(name, c, rough=0.75, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = lin(c); b.inputs['Roughness'].default_value = rough
    if 'Specular IOR Level' in b.inputs: b.inputs['Specular IOR Level'].default_value = 0.3
    if emit:
        b.inputs['Emission Color'].default_value = lin(c); b.inputs['Emission Strength'].default_value = emit
    return m


def pattern_mat(name, c1, c2, kind):
    """모델(월드) 좌표 기반 2색 무늬 — UV 없이. 게임에서는 Naval/LowPoly 셰이더의 무늬 모드로 옮긴다."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links
    b = N['Principled BSDF']; b.inputs['Roughness'].default_value = 0.75
    tc = N.new('ShaderNodeNewGeometry')   # 월드 위치(m) — FBX 객체 배율(0.01)에 영향받지 않게
    ramp = N.new('ShaderNodeValToRGB'); ramp.color_ramp.interpolation = 'CONSTANT'
    ramp.color_ramp.elements[0].color = lin(c1); ramp.color_ramp.elements[1].color = lin(c2)
    if kind == 'bands':          # 길이 방향을 끊는 굵은 띠(물결)
        t = N.new('ShaderNodeTexWave'); t.wave_type = 'BANDS'; t.bands_direction = 'X'
        t.inputs['Scale'].default_value = 0.09; t.inputs['Distortion'].default_value = 6; t.inputs['Detail'].default_value = 1
        ramp.color_ramp.elements[1].position = 0.62
        src = t.outputs['Fac']
    elif kind == 'disruptive':   # 굵은 얼룩
        t = N.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value = 0.22; t.inputs['Detail'].default_value = 1.5
        ramp.color_ramp.elements[1].position = 0.56
        src = t.outputs['Fac']
    elif kind == 'dazzle':       # 대각선 착시 무늬
        vr = N.new('ShaderNodeVectorRotate'); vr.rotation_type = 'Z_AXIS'; vr.inputs['Angle'].default_value = math.radians(35)
        L.new(tc.outputs['Position'], vr.inputs['Vector'])
        t = N.new('ShaderNodeTexWave'); t.wave_type = 'BANDS'; t.bands_direction = 'X'; t.wave_profile = 'SAW'
        t.inputs['Scale'].default_value = 0.11; t.inputs['Distortion'].default_value = 0.0
        L.new(vr.outputs['Vector'], t.inputs['Vector'])
        ramp.color_ramp.elements[1].position = 0.55
        src = t.outputs['Fac']
    else:                        # patches — 덧댄 판 · 녹
        t = N.new('ShaderNodeTexVoronoi'); t.inputs['Scale'].default_value = 0.35
        ramp.color_ramp.elements[1].position = 0.72
        src = t.outputs['Distance']
    if kind != 'dazzle':
        L.new(tc.outputs['Position'], t.inputs['Vector'])
    L.new(src, ramp.inputs['Fac'])
    L.new(ramp.outputs['Color'], b.inputs['Base Color'])
    return m


def paint(look_key):
    lk = LOOKS[look_key]
    ocean_mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = lin(lk['water'])
    cache = {}
    deck = flat_mat('Deck', DECK, 0.85)
    for o in [m for s in SHIPS for m in s['meshes']]:
        for i, key in enumerate(ORIG[o.name]):
            k = key.lower()
            if k in DECK_NAMES:
                mat = deck
            elif lk['hull'] and k in HULL_NAMES:
                mat = cache.setdefault('hull', pattern_mat('Hull_' + look_key, lk['hull'], lk['hull2'], lk['pattern']))
            elif lk['sup'] and k in SUPER_NAMES:
                mat = cache.setdefault('sup', pattern_mat('Sup_' + look_key, lk['sup'], lk['sup2'], lk['pattern']))
            else:
                mat = cache.setdefault(key, flat_mat('G_' + key, GAME.get(key, (0.5, 0.5, 0.5))))
            o.material_slots[i].link = 'OBJECT'
            o.material_slots[i].material = mat
    for o in ALLY_MS:      # 아군: 원래 게임 색
        for i, key in enumerate(ORIG[o.name]):
            src = bpy.data.materials.get(key)
            o.material_slots[i].link = 'OBJECT'
            o.material_slots[i].material = src if src is not None else cache.setdefault(key, flat_mat('G_' + key, GAME.get(key, (0.6, 0.62, 0.64))))


# ---------------------------------------------------------------- 문장(갑판 위, 위에서 보이는 평면)
def emblem_shape(kind, r):
    pts = []
    if kind == 'star':
        for i in range(10):
            a = math.pi / 2 + i * math.pi / 5
            rr = r if i % 2 == 0 else r * 0.42
            pts.append((math.cos(a) * rr, math.sin(a) * rr))
        return [pts]
    if kind == 'chevron':
        polys = []
        for off in (0.0, -0.75 * r):
            w, t = r, r * 0.38
            polys.append([(-w, off - 0.2 * r), (0, off + 0.55 * r), (w, off - 0.2 * r), (w, off - 0.2 * r - t), (0, off + 0.55 * r - t), (-w, off - 0.2 * r - t)])
        return polys
    if kind == 'ring':
        polys = []
        n = 16
        for i in range(n):
            a0, a1 = i / n * 2 * math.pi, (i + 1) / n * 2 * math.pi
            ro, ri = r, r * 0.66
            polys.append([(math.cos(a0) * ri, math.sin(a0) * ri), (math.cos(a0) * ro, math.sin(a0) * ro), (math.cos(a1) * ro, math.sin(a1) * ro), (math.cos(a1) * ri, math.sin(a1) * ri)])
        s = r * 0.16
        polys.append([(-s, -r * 0.6), (s, -r * 0.6), (s, r * 0.6), (-s, r * 0.6)])
        polys.append([(-r * 0.6, -s), (r * 0.6, -s), (r * 0.6, s), (-r * 0.6, s)])
        return polys
    # gear
    teeth = 8
    for i in range(teeth * 4):
        a = i / (teeth * 4) * 2 * math.pi
        rr = r if (i % 4) in (1, 2) else r * 0.74
        pts.append((math.cos(a) * rr, math.sin(a) * rr))
    return [pts]


EMBLEMS = []


def place_emblems(kind, col):
    for o in EMBLEMS:
        bpy.data.objects.remove(o, do_unlink=True)
    EMBLEMS.clear()
    if kind is None:
        return
    mat = flat_mat('Emblem_' + kind, col, 0.8)
    dg = bpy.context.evaluated_depsgraph_get()
    for s in SHIPS:
        bm = bmesh.new()
        for o in s['meshes']:
            me = o.evaluated_get(dg).to_mesh(); me.transform(o.matrix_world); bm.from_mesh(me); o.evaluated_get(dg).to_mesh_clear()
        t = BVHTree.FromBMesh(bm); bm.free()
        m = s['piv'].matrix_world
        fwd = (m.to_3x3() @ Vector((0, 1, 0))).normalized()
        L = max(o.dimensions.y for o in s['meshes'])
        best = None
        for f in (0.30, 0.25, 0.35, 0.20, 0.40, 0.15):   # 앞갑판에서 가장 낮은(= 갑판) 자리
            p = s['loc'] + fwd * (L * f)
            hit = t.ray_cast(Vector((p.x, p.y, 30)), Vector((0, 0, -1)))
            if hit[0] is not None and (best is None or hit[0].z < best[0].z - 0.05):
                best = hit
        if best is None:
            continue
        beam = max(1.2, min(3.0, max(o.dimensions.x for o in s['meshes'])))
        r = beam * 0.30
        me = bpy.data.meshes.new('emblem'); bmm = bmesh.new()
        for poly in emblem_shape(kind, r):
            vs = [bmm.verts.new((x, y, 0)) for x, y in poly]
            bmm.faces.new(vs)
        bmm.to_mesh(me); bmm.free()
        e = bpy.data.objects.new('emblem', me); scene.collection.objects.link(e)
        yaw = math.atan2(fwd.y, fwd.x) - math.pi / 2
        e.matrix_world = Matrix.Translation(best[0] + Vector((0, 0, 0.03))) @ Euler((0, 0, yaw)).to_matrix().to_4x4()
        me.materials.append(mat)
        EMBLEMS.append(e)


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDERED', path)


from bpy_extras.object_utils import world_to_camera_view
report = {}
for key in ('current', 'archipelago', 'channel', 'open', 'inland'):
    lk = LOOKS[key]
    paint(key)
    place_emblems(lk['emblem'], lk.get('emblem_col'))
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    frame((-8, -4, 0), 62)
    render(f'{OUT}/E_{key}.png')
    # 라벨 위치(함선 위)
    labels = []
    for s in SHIPS + [dict(label='아군 기준(보급선)', loc=ALLY.location)]:
        v = world_to_camera_view(scene, cam, Vector(s['loc']) + Vector((0, 0, 6)))
        labels.append((s['label'], round(v.x * 1600), round((1 - v.y) * 900)))
    # 근접(현대식 초계함)
    scene.render.resolution_x, scene.render.resolution_y = 800, 450
    frame(SHIPS[5]['loc'] + Vector((0, 0, 1)), 26)
    render(f'{OUT}/E_{key}_close.png')
    hull = lk['hull'] or GAME['Enemy hull grey']
    sup = lk['sup'] or GAME['Enemy superstructure grey']
    lw = luma(lk['water'])
    report[key] = dict(label=lk['label'], labels=labels,
                       hull_vs_water=round(abs(luma(hull) - lw) / max(luma(hull), lw), 2),
                       deck_vs_water=round(abs(luma(DECK) - lw) / max(luma(DECK), lw), 2))
with open(f'{OUT}/E_report.json', 'w', encoding='utf-8') as f:
    json.dump(report, f, ensure_ascii=False, indent=1)
print('DONE')
