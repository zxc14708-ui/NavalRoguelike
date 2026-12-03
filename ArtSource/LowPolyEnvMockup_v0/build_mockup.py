# 로우폴리 환경 시안 렌더 (Blender 5.2, 백그라운드)
#   blender -b --factory-startup -P build_mockup.py -- <프로젝트 루트> <출력 폴더> [단계...]
# 게임 FBX(Resources/Environment, Art/Models)를 읽기만 한다. 원본은 고치지 않는다.
# 단계: current flat palette themes impact motion (생략 시 전부)
import bpy, bmesh, math, random, sys, os, re
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index('--') + 1:]
PROJ, OUT = ARGS[0], ARGS[1]
STEPS = ARGS[2:] or ['current', 'flat', 'palette', 'themes', 'impact', 'motion']
ENV = PROJ + '/Assets/_Game/Resources/Environment'
MOD = PROJ + '/Assets/_Game/Art/Models'
os.makedirs(OUT, exist_ok=True)
rng = random.Random(20261203)


def lin(c):
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c[:3]) + (1.0,)


# ---------------------------------------------------------------- 장면 초기화
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
LIB = bpy.data.collections.new('Lib')          # 한 번 읽은 FBX 원본(렌더 제외)
scene.collection.children.link(LIB)
WORLD = bpy.data.collections.new('World')
scene.collection.children.link(WORLD)
bpy.context.view_layer.layer_collection.children['Lib'].exclude = True

_lib = {}


def load(path):
    if path in _lib:
        return _lib[path]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        for c in list(o.users_collection):
            c.objects.unlink(o)
        LIB.objects.link(o)
    roots = [o for o in new if o.parent is None]
    root = roots[0]
    if len(roots) > 1:                      # 뿌리가 여럿이면 빈 객체로 묶는다
        root = bpy.data.objects.new(os.path.basename(path), None)
        LIB.objects.link(root)
        for r in roots:
            r.parent = root
    _lib[path] = root
    return root


def dup(src, parent=None, coll=WORLD):
    o = src.copy()
    coll.objects.link(o)
    if parent is not None:
        o.parent = parent
        o.matrix_parent_inverse = src.matrix_parent_inverse.copy()
    for c in src.children:
        dup(c, o, coll)
    return o


def place(rel, loc, yaw=0.0, scale=1.0, tilt=(0.0, 0.0)):
    src = load(rel if rel.startswith(PROJ) else (ENV + '/' + rel + '.fbx'))
    o = dup(src)
    base = src.matrix_world.copy()
    m = Matrix.Translation(Vector(loc)) @ Euler((tilt[0], tilt[1], yaw)).to_matrix().to_4x4() @ Matrix.Scale(scale, 4)
    o.matrix_world = m @ base
    return o


def tree(o):
    yield o
    for c in o.children:
        yield from tree(c)


def meshes(o):
    return [x for x in tree(o) if x.type == 'MESH']


# ---------------------------------------------------------------- 섬과 땅 높이
def bvh_of(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    bm = bmesh.new()
    for o in objs:
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        me.transform(o.matrix_world)
        bm.from_mesh(me)
        e.to_mesh_clear()
    t = BVHTree.FromBMesh(bm)
    bm.free()
    return t


ISLANDS = []   # (이름, 루트, bvh, 해안선 반경 목록, 중심)


def add_island(rel, loc, yaw, scale=1.0, kind='base'):
    root = place(rel, loc, yaw, scale)
    bpy.context.view_layer.update()
    ms = meshes(root)
    t = bvh_of(ms)
    # 수면(z≈0) 해안선: 72방향의 최대 반경
    c = Vector((loc[0], loc[1], 0))
    rim = [0.0] * 72
    for o in ms:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            if -0.6 < w.z < 0.6:
                d = Vector((w.x - c.x, w.y - c.y))
                a = int((math.atan2(d.y, d.x) % (2 * math.pi)) / (2 * math.pi) * 72) % 72
                rim[a] = max(rim[a], d.length)
    for _ in range(3):                       # 빈 칸 채우고 부드럽게
        rim = [r if r > 0 else max(rim[(i - 1) % 72], rim[(i + 1) % 72]) for i, r in enumerate(rim)]
    rim = [(rim[(i - 1) % 72] + 2 * rim[i] + rim[(i + 1) % 72]) / 4 for i in range(72)]
    ISLANDS.append(dict(rel=rel, root=root, bvh=t, rim=rim, c=c, kind=kind))
    return ISLANDS[-1]


def ground(isl, x, y):
    hit = isl['bvh'].ray_cast(Vector((x, y, 50)), Vector((0, 0, -1)))
    if hit[0] is None:
        return None, None
    return hit[0].z, hit[1]


def spot(isl, x, y, minz=0.8, flat=0.96):
    z, n = ground(isl, x, y)
    if z is None or z < minz or n.z < flat:
        return None
    return Vector((x, y, z))


def scatter(isl, rel, count, rmin, rmax, minz, flat, scale=(1, 1), tries=200, avoid=None, name=None):
    out = []
    avoid = avoid if avoid is not None else []
    for _ in range(tries):
        if len(out) >= count:
            break
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(rmin, rmax)
        p = spot(isl, isl['c'].x + math.cos(a) * r, isl['c'].y + math.sin(a) * r, minz, flat)
        if p is None or any((p - q).length < d for q, d in avoid):
            continue
        o = place(rel, p, rng.uniform(0, 6.28), rng.uniform(*scale))
        avoid.append((p, 3.0))
        out.append(o)
    return out


# ---------------------------------------------------------------- 장면 조립
# 적 기지 섬(소형) — 화면 왼쪽 위
base = add_island('Military/MIL_Island_S', (-24, 20, 0), math.radians(15))
BASE_PROPS = {}
taken = []


def put(key, rel, x, y, yaw, minz=0.9, flat=0.95, scale=1.0, search=6.0):
    for k in range(40):
        dx, dy = (0, 0) if k == 0 else (rng.uniform(-search, search), rng.uniform(-search, search))
        p = spot(base, base['c'].x + x + dx, base['c'].y + y + dy, minz, flat)
        if p is None or any((p - q).length < d for q, d in taken):
            continue
        o = place(rel, p, yaw, scale)
        taken.append((p, 4.0))
        BASE_PROPS.setdefault(key, []).append(o)
        return o
    print('NO SPOT', key)


put('barracks', 'Military/MIL_Barracks', -4, 4, math.radians(15))
put('command', 'Military/MIL_CommandPost', 6, 6, math.radians(15))
put('radar', 'Military/MIL_Radar', 2, -3, 0)
put('fuel', 'Military/MIL_FuelTanks', -8, -4, math.radians(105))
put('fuel', 'Military/MIL_PipedTank', -12, 3, math.radians(15))
put('cont', 'Military/MIL_RibbedContainer', 10, -2, math.radians(15))
put('cont', 'Military/MIL_RibbedContainer', 12.6, -1.4, math.radians(15))
put('crates', 'Military/MIL_SupplyCrates', 8, -7, math.radians(40))
put('tower', 'Military/MIL_Watchtower', -12, -8, 0)
put('light', 'Military/MIL_LightPole', 0, 9, 0)
put('light', 'Military/MIL_LightPole', 4, -9, 0)
put('search', 'Military/MIL_Searchlight', 14, 6, math.radians(-60))
put('gen', 'Military/MIL_Generator', -2, 10, math.radians(15))
put('battery', 'Military/MIL_MissileBattery_2', 14, -10, math.radians(-30), minz=0.5, flat=0.9)
put('battery', 'Military/MIL_MissileBattery_2', -15, 10, math.radians(140), minz=0.5, flat=0.9)
# 기지 부두: 해안선에서 섬 바깥(화면 아래쪽)으로
pa = math.radians(-60)
pr = base['rim'][int((pa % (2 * math.pi)) / (2 * math.pi) * 72)]
pier_pos = base['c'] + Vector((math.cos(pa), math.sin(pa), 0)) * (pr + 2.5)
pier = place('Props/ENV_MilitaryIslandPier', (pier_pos.x, pier_pos.y, 0), pa - math.pi / 2)
place('Props/ENV_MilitaryServiceBoat', (pier_pos.x + 6, pier_pos.y - 2, 0), pa)

# 무인 모래섬 — 화면 오른쪽
islet = add_island('Nature/NAT_IsletBase', (30, -2, 0), math.radians(-20), 1.0, 'islet')
PALMS = scatter(islet, 'Nature/NAT_Palm_A', 3, 0, 8, 0.4, 0.8, (0.9, 1.2))
PALMS += scatter(islet, 'Nature/NAT_Palm_B', 2, 0, 10, 0.4, 0.8, (0.9, 1.1))
scatter(islet, 'Nature/NAT_CastawayTent', 1, 2, 6, 0.4, 0.85)
scatter(islet, 'Nature/NAT_CampfireCold', 1, 2, 7, 0.4, 0.85)
GRASS = scatter(islet, 'Nature/NAT_DuneGrass', 6, 3, 13, 0.25, 0.75)
scatter(islet, 'Nature/NAT_CoastalShrub', 3, 4, 12, 0.3, 0.75)
scatter(islet, 'Nature/NAT_Driftwood', 2, 9, 15, 0.05, 0.6)
ia = math.radians(200)
ir = islet['rim'][int((ia % (2 * math.pi)) / (2 * math.pi) * 72)]
wb = islet['c'] + Vector((math.cos(ia), math.sin(ia), 0)) * (ir - 0.5)
place('Nature/NAT_WreckBoat', (wb.x, wb.y, 0.05), ia + 0.4)
for k, a in enumerate((20, 95, 150, 260, 320)):
    a = math.radians(a)
    r = islet['rim'][int((a % (2 * math.pi)) / (2 * math.pi) * 72)]
    p = islet['c'] + Vector((math.cos(a), math.sin(a), 0)) * (r - 0.6)
    place('Nature/NAT_TidalLedges' if k % 2 else 'Nature/NAT_WaveBoulders', (p.x, p.y, 0), a, rng.uniform(0.8, 1.2))
# 온대 테마용 소나무(처음엔 숨김) — 야자수 자리에
PINES = []
for p in PALMS:
    q = place(MOD + '/Environment/Props/ENV_CoastalPine.fbx', p.matrix_world.translation, rng.uniform(0, 6.28), 1.0)
    PINES.append(q)

# 바위섬
rock1 = add_island('Nature/NAT_RockIslet', (6, 34, 0), 0.7, 1.4, 'rock')
rock2 = add_island('Nature/NAT_RockIslet', (56, 22, 0), 2.1, 1.0, 'rock')
place('Nature/NAT_RockShrub', (6, 34, 2.2), 0.3, 1.0)

# 소형 어선 · 부표
SKIFF = place('Props/ENV_CoastSkiff', (44, -14, 0), math.radians(40))
BUOYS = [place('DayNight/ENV_ChannelBuoy_Red', (-2, 2, 0), 0), place('DayNight/ENV_ChannelBuoy_Green', (12, -2, 0), 0)]

# 함선(크기 기준) — 화면 가운데 아래
SHIP = place(MOD + '/Coastal/ALLY_SupplyShip_Art.fbx', (2, -16, 0), math.radians(-70))
bpy.context.view_layer.update()

# ---------------------------------------------------------------- 바다 · 물빛 띠
def make_plane(name, size, z, sub=0):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0, 0, z))
    o = bpy.context.active_object
    o.name = name
    for c in list(o.users_collection):
        c.objects.unlink(o)
    WORLD.objects.link(o)
    return o


OCEAN = make_plane('Ocean', 1200, 0.0)


def ring_mesh(name, isl, r0, r1, z, col_in, col_out, dash=0):
    """해안선 반경 × r0 ~ × r1 띠. 꼭짓점 색으로 안→밖 그라데이션."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    n = 72
    inner, outer = [], []
    for i in range(n):
        a = i / n * 2 * math.pi
        r = isl['rim'][i]
        d = Vector((math.cos(a), math.sin(a), 0))
        inner.append(bm.verts.new(isl['c'] + d * (r * r0[0] + r0[1]) + Vector((0, 0, z))))
        outer.append(bm.verts.new(isl['c'] + d * (r * r1[0] + r1[1]) + Vector((0, 0, z))))
    faces = []
    for i in range(n):
        if dash and (i // dash) % 2:
            continue
        j = (i + 1) % n
        faces.append(bm.faces.new((inner[i], outer[i], outer[j], inner[j])))
    layer = bm.loops.layers.float_color.new('Col')
    for f in faces:
        for lp in f.loops:
            lp[layer] = col_in if lp.vert in inner else col_out
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    WORLD.objects.link(o)
    return o


# ---------------------------------------------------------------- 재질
MATS = {}
GAME = {   # Unity .mat 기본색(sRGB)
    'MAT_IslandCliff': (0.42, 0.39, 0.34), 'MAT_IslandGrass': (0.22, 0.36, 0.17), 'MAT_IslandRed': (0.6, 0.13, 0.1),
    'MAT_IslandRock': (0.33, 0.32, 0.3), 'MAT_IslandRust': (0.38, 0.21, 0.12), 'MAT_IslandSand': (0.72, 0.64, 0.47),
    'MAT_IslandSeal': (0.27, 0.25, 0.23), 'MAT_IslandTree': (0.1, 0.25, 0.12), 'MAT_IslandWhite': (0.86, 0.86, 0.82),
    'ENV_Bark': (0.24, 0.18, 0.12), 'ENV_Concrete': (0.5, 0.52, 0.48), 'ENV_Foam': (0.77, 0.87, 0.85),
    'ENV_Lamp': (1, 0.73, 0.27), 'ENV_Moss': (0.25, 0.38, 0.18), 'ENV_PineHighlight': (0.2, 0.36, 0.2),
    'ENV_RockStrata': (0.46, 0.44, 0.4), 'ENV_RustLight': (0.52, 0.26, 0.11), 'ENV_SandLight': (0.77, 0.69, 0.52),
    'ENV_WetRock': (0.16, 0.2, 0.2), 'ENV_Wood': (0.42, 0.31, 0.2), 'Gunmetal': (0.19, 0.25, 0.29),
    'Radar Glass': (0.12, 0.2, 0.26), 'Warning Yellow': (0.85, 0.66, 0.12),
}
TERRAIN = dict(sand=(0.72, 0.64, 0.47), grass=(0.22, 0.36, 0.17), wet=(0.36, 0.32, 0.25), cliff=(0.42, 0.39, 0.34))
OCEAN_GAME = dict(deep=(0.12, 0.41, 0.45), shallow=(0.30, 0.62, 0.60))

# 제안 팔레트(군도 · 열대) — 밝고 채도 있게, 재질은 팔레트 칸으로 묶는다
THEMES = {
    'archipelago': dict(
        label='군도 · 열대',
        terrain=dict(wet=(0.80, 0.66, 0.45), sand=(0.95, 0.84, 0.60), grass=(0.47, 0.70, 0.31), grass2=(0.34, 0.58, 0.27), cliff=(0.66, 0.58, 0.48)),
        ocean=dict(deep=(0.10, 0.45, 0.58), mid=(0.16, 0.60, 0.66), shallow=(0.38, 0.82, 0.76), foam=(0.96, 0.99, 0.98)),
        leaf=(0.22, 0.56, 0.30), leaf2=(0.36, 0.66, 0.30), rock=(0.55, 0.53, 0.50), sky=(0.62, 0.80, 0.95), sun=(1.0, 0.95, 0.86),
        veg='palm'),
    'channel': dict(
        label='좁은 수로 · 온대 피오르',
        terrain=dict(wet=(0.42, 0.40, 0.34), sand=(0.66, 0.62, 0.52), grass=(0.36, 0.52, 0.30), grass2=(0.27, 0.42, 0.26), cliff=(0.50, 0.50, 0.48)),
        ocean=dict(deep=(0.12, 0.30, 0.34), mid=(0.18, 0.40, 0.42), shallow=(0.32, 0.55, 0.52), foam=(0.90, 0.94, 0.93)),
        leaf=(0.16, 0.36, 0.24), leaf2=(0.22, 0.44, 0.28), rock=(0.45, 0.46, 0.47), sky=(0.66, 0.74, 0.78), sun=(0.95, 0.95, 0.92),
        veg='pine'),
    'open': dict(
        label='개방해역 · 환초',
        terrain=dict(wet=(0.86, 0.80, 0.66), sand=(0.99, 0.95, 0.82), grass=(0.56, 0.74, 0.36), grass2=(0.45, 0.66, 0.32), cliff=(0.80, 0.74, 0.62)),
        ocean=dict(deep=(0.05, 0.28, 0.55), mid=(0.10, 0.48, 0.70), shallow=(0.42, 0.88, 0.84), foam=(1.0, 1.0, 1.0)),
        leaf=(0.25, 0.60, 0.32), leaf2=(0.40, 0.70, 0.32), rock=(0.70, 0.67, 0.62), sky=(0.55, 0.78, 0.98), sun=(1.0, 0.97, 0.90),
        veg='palm'),
    'inland': dict(
        label='내해 · 공업 지대',
        terrain=dict(wet=(0.34, 0.32, 0.30), sand=(0.55, 0.52, 0.46), grass=(0.42, 0.45, 0.30), grass2=(0.36, 0.38, 0.28), cliff=(0.44, 0.42, 0.40)),
        ocean=dict(deep=(0.10, 0.22, 0.25), mid=(0.15, 0.30, 0.31), shallow=(0.26, 0.40, 0.38), foam=(0.80, 0.82, 0.80)),
        leaf=(0.26, 0.32, 0.22), leaf2=(0.32, 0.36, 0.24), rock=(0.38, 0.37, 0.36), sky=(0.72, 0.70, 0.66), sun=(1.0, 0.86, 0.70),
        veg='none'),
}
PAL_FIXED = {   # 테마와 무관한 인공물 팔레트(sRGB)
    'concrete': (0.74, 0.74, 0.70), 'gunmetal': (0.27, 0.31, 0.36), 'red': (0.84, 0.20, 0.14), 'white': (0.96, 0.95, 0.91),
    'rust': (0.66, 0.36, 0.20), 'wood': (0.62, 0.45, 0.29), 'bark': (0.42, 0.30, 0.20), 'glass': (0.20, 0.34, 0.44),
    'yellow': (0.97, 0.76, 0.20), 'lamp': (1.0, 0.80, 0.35), 'orange': (0.94, 0.47, 0.16), 'navy': (0.30, 0.36, 0.42),
}


def key_of(name):
    return re.sub(r'\.\d+$', '', name)


def palette_slot(key, theme):
    t = THEMES[theme]
    k = key.lower()
    if 'grass' in k or 'moss' in k or 'pinehigh' in k:
        return t['leaf2'] if 'moss' in k or 'pine' in k else t['terrain']['grass']
    if 'tree' in k:
        return t['leaf']
    if 'sand' in k:
        return t['terrain']['sand']
    if 'cliff' in k or 'strata' in k:
        return t['terrain']['cliff']
    if 'rock' in k or 'seal' in k:
        return t['rock']
    if 'concrete' in k or 'grey' in k or 'gray' in k:
        return PAL_FIXED['concrete']
    if 'gunmetal' in k or 'steel' in k or 'dark' in k or 'black' in k:
        return PAL_FIXED['gunmetal']
    if 'red' in k or 'orange' in k and 'box' not in k:
        return PAL_FIXED['red']
    if 'box_orange' in k:
        return PAL_FIXED['orange']
    if 'white' in k or 'foam' in k:
        return PAL_FIXED['white']
    if 'rust' in k:
        return PAL_FIXED['rust']
    if 'wood' in k:
        return PAL_FIXED['wood']
    if 'bark' in k:
        return PAL_FIXED['bark']
    if 'glass' in k:
        return PAL_FIXED['glass']
    if 'yellow' in k:
        return PAL_FIXED['yellow']
    if 'lamp' in k:
        return PAL_FIXED['lamp']
    return None


def principled(name, color, rough=0.85, emit=None, attr=None, alpha=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes['Principled BSDF']
    bsdf.inputs['Base Color'].default_value = color
    bsdf.inputs['Roughness'].default_value = rough
    if 'Specular IOR Level' in bsdf.inputs:
        bsdf.inputs['Specular IOR Level'].default_value = 0.25
    if attr:
        a = nt.nodes.new('ShaderNodeVertexColor')
        a.layer_name = attr
        mul = nt.nodes.new('ShaderNodeMix')
        mul.data_type = 'RGBA'
        mul.blend_type = 'MULTIPLY'
        mul.inputs['Factor'].default_value = 1.0
        mul.inputs['A'].default_value = color
        nt.links.new(a.outputs['Color'], mul.inputs['B'])
        nt.links.new(mul.outputs['Result'], bsdf.inputs['Base Color'])
    if emit:
        bsdf.inputs['Emission Color'].default_value = emit[0]
        bsdf.inputs['Emission Strength'].default_value = emit[1]
    if alpha is not None:
        bsdf.inputs['Alpha'].default_value = alpha
        m.surface_render_method = 'BLENDED'
    return m


def terrain_smooth_mat(name, tc):
    """Unity NavalCoastalTerrain 흉내: 높이·경사로 젖은 모래 → 모래 → 바위 → 풀을 부드럽게 섞는다."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    bsdf = N['Principled BSDF']
    bsdf.inputs['Roughness'].default_value = 0.9
    geo = N.new('ShaderNodeNewGeometry')
    sep_p = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], sep_p.inputs[0])
    sep_n = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sep_n.inputs[0])

    def ss(src, a, b):
        mr = N.new('ShaderNodeMapRange'); mr.interpolation_type = 'SMOOTHSTEP'
        mr.inputs['From Min'].default_value = a; mr.inputs['From Max'].default_value = b
        L.new(src, mr.inputs['Value']); return mr.outputs['Result']

    def mix(fac, a, b):
        mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'
        L.new(fac, mx.inputs['Factor'])
        for sock, v in (('A', a), ('B', b)):
            if isinstance(v, tuple): mx.inputs[sock].default_value = v
            else: L.new(v, mx.inputs[sock])
        return mx.outputs['Result']

    dry = ss(sep_p.outputs['Z'], -0.89, -0.39)
    steep = ss(sep_n.outputs['Z'], 0.30, 0.66)
    inv = N.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0; L.new(steep, inv.inputs[1])
    exposed = N.new('ShaderNodeMath'); exposed.operation = 'MULTIPLY'; L.new(inv.outputs[0], exposed.inputs[0]); L.new(dry, exposed.inputs[1])
    cov_h = ss(sep_p.outputs['Z'], 0.24, 1.15)
    cov_n = ss(sep_n.outputs['Z'], 0.40, 0.75)
    cover = N.new('ShaderNodeMath'); cover.operation = 'MULTIPLY'; L.new(cov_h, cover.inputs[0]); L.new(cov_n, cover.inputs[1])
    sand = mix(dry, lin(tc['wet']), lin(tc['sand']))
    rock = mix(exposed.outputs[0], sand, lin(tc['cliff']))
    alb = mix(cover.outputs[0], rock, lin(tc['grass']))
    L.new(alb, bsdf.inputs['Base Color'])
    return m


def ocean_mat(name, deep, ripple=True):
    m = principled(name, lin(deep), rough=0.18)
    nt = m.node_tree
    if ripple:
        tex = nt.nodes.new('ShaderNodeTexNoise'); tex.inputs['Scale'].default_value = 0.35; tex.inputs['Detail'].default_value = 4
        bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.25
        nt.links.new(tex.outputs['Fac'], bump.inputs['Height'])
        nt.links.new(bump.outputs['Normal'], nt.nodes['Principled BSDF'].inputs['Normal'])
    return m


def vcol_mat(name, rough=0.3, emit=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    a = nt.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'Col'
    b = nt.nodes['Principled BSDF']
    nt.links.new(a.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = rough
    if emit:
        nt.links.new(a.outputs['Color'], b.inputs['Emission Color'])
        b.inputs['Emission Strength'].default_value = emit
    return m


# 원본 재질 이름 기억
ORIG = {}
for o in WORLD.all_objects:
    if o.type == 'MESH':
        ORIG[o.name] = [key_of(s.material.name) if s.material else '' for s in o.material_slots]
TERRAIN_OBJS = set()
for isl in (base, islet):
    for o in meshes(isl['root']):
        if any(k in ('MAT_IslandSand', 'MAT_IslandGrass') for k in ORIG.get(o.name, [])):
            TERRAIN_OBJS.add(o.name)
# 같은 FBX를 여러 번 놓았으면 메시가 공유된다 — 메시 단위로 한 번만 손질
ALL_MESH = {o.data for o in WORLD.all_objects if o.type == 'MESH'}


def clear_custom_normals():
    for o in WORLD.all_objects:
        if o.type == 'MESH' and o.data.has_custom_normals:
            bpy.context.view_layer.objects.active = o
            with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
                bpy.ops.mesh.customdata_custom_splitnormals_clear()


def face_colors(theme):
    """팔레트 안: 면마다 ±5% 명도 흔들림, 지형은 높이·경사로 띠를 나눠 면 단위 색."""
    t = THEMES[theme]['terrain']
    done = set()
    for o in WORLD.all_objects:
        if o.type != 'MESH' or o.data in done:
            continue
        me = o.data
        done.add(me)
        if 'Face' in me.color_attributes:
            me.color_attributes.remove(me.color_attributes['Face'])
        ca = me.color_attributes.new('Face', 'FLOAT_COLOR', 'CORNER')
        is_terrain = False
        mw = o.matrix_world
        nm = mw.to_3x3().inverted().transposed()
        for p in me.polygons:
            j = 0.93 + 0.12 * ((p.index * 2654435761) % 1000) / 1000.0
            if is_terrain:
                c = mw @ p.center
                n = (nm @ p.normal).normalized()
                wob = math.sin(c.x * 0.45) * math.cos(c.y * 0.38) * 0.18
                if n.z < 0.55:
                    col = t['cliff']
                elif c.z < -0.55 + wob:
                    col = t['wet']
                elif c.z < 0.55 + wob or n.z < 0.8:
                    col = t['sand']
                else:
                    col = t['grass'] if (math.sin(c.x * 0.21 + c.y * 0.17) + wob) > -0.35 else t['grass2']
                col = lin(col)
                col = (col[0] * j, col[1] * j, col[2] * j, 1)
            else:
                col = (j, j, j, 1)
            for li in p.loop_indices:
                ca.data[li].color = col


EXTRA = []   # 변형마다 새로 만드는 물체(물빛 띠, 항적 등)


def clear_extra():
    for o in EXTRA:
        bpy.data.objects.remove(o, do_unlink=True)
    EXTRA.clear()


def apply_materials(mode, theme='archipelago'):
    cache = {}
    for o in WORLD.all_objects:
        if o.type != 'MESH' or o.name not in ORIG:
            continue
        for i, key in enumerate(ORIG[o.name]):
            if i >= len(o.material_slots):
                continue
            o.material_slots[i].link = 'OBJECT'
            ck = (key, o.name in TERRAIN_OBJS)
            if ck not in cache:
                if mode in ('current', 'flat'):
                    if o.name in TERRAIN_OBJS and key in ('MAT_IslandSand', 'MAT_IslandGrass'):
                        cache[ck] = terrain_smooth_mat('T_' + mode, TERRAIN)
                    else:
                        src = bpy.data.materials.get(key)
                        base_c = GAME.get(key)
                        if base_c is None and src is not None and src.use_nodes and 'Principled BSDF' in src.node_tree.nodes:
                            cache[ck] = src
                        else:
                            cache[ck] = principled(f'{mode}_{key}', lin(base_c or (0.5, 0.5, 0.5)), 0.75)
                else:
                    if o.name in TERRAIN_OBJS and key in ('MAT_IslandSand', 'MAT_IslandGrass'):
                        cache[ck] = vcol_terrain(theme)
                    else:
                        c = palette_slot(key, theme)
                        if c is None:
                            src = bpy.data.materials.get(key)
                            if src is not None and src.use_nodes and 'Principled BSDF' in src.node_tree.nodes:
                                c0 = src.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value
                                cache[ck] = principled(f'P_{key}', tuple(c0), 0.85, attr='Face')
                                continue
                            c = (0.6, 0.6, 0.6)
                        emit = (lin(c), 3.0) if 'lamp' in key.lower() else None
                        cache[ck] = principled(f'P_{theme}_{key}', lin(c), 0.9, emit=emit, attr='Face')
            o.material_slots[i].material = cache[ck]


_vt = {}


def vcol_terrain(theme):
    """팔레트 지형: 면 법선(플랫) + 높이·경사를 픽셀마다 '딱 끊기는 띠'로 나눈다(게임 셰이더로 옮길 방식)."""
    if theme in _vt:
        return _vt[theme]
    t = THEMES[theme]['terrain']
    m = bpy.data.materials.new('PT_' + theme)
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    b = N['Principled BSDF']
    b.inputs['Roughness'].default_value = 0.95
    geo = N.new('ShaderNodeNewGeometry')
    sp = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], sp.inputs[0])
    sn = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sn.inputs[0])
    nz1 = N.new('ShaderNodeTexNoise'); nz1.inputs['Scale'].default_value = 0.18; nz1.inputs['Detail'].default_value = 1
    nz2 = N.new('ShaderNodeTexNoise'); nz2.inputs['Scale'].default_value = 0.07; nz2.inputs['Detail'].default_value = 0
    L.new(geo.outputs['Position'], nz1.inputs['Vector']); L.new(geo.outputs['Position'], nz2.inputs['Vector'])

    def math(op, a, bb):
        n = N.new('ShaderNodeMath'); n.operation = op
        for i, v in enumerate((a, bb)):
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L.new(v, n.inputs[i])
        return n.outputs[0]

    def mix(f, a, bb):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'
        L.new(f, n.inputs['Factor'])
        for sock, v in (('A', a), ('B', bb)):
            if isinstance(v, tuple): n.inputs[sock].default_value = v
            else: L.new(v, n.inputs[sock])
        return n.outputs['Result']

    wob = math('MULTIPLY', math('SUBTRACT', nz1.outputs['Fac'], 0.5), 0.9)
    h = math('ADD', sp.outputs['Z'], wob)
    grass_mask = math('MULTIPLY', math('GREATER_THAN', h, 0.42), math('GREATER_THAN', sn.outputs['Z'], 0.8))
    grass = mix(math('GREATER_THAN', nz2.outputs['Fac'], 0.53), lin(t['grass']), lin(t['grass2']))
    sand = mix(math('GREATER_THAN', h, -0.5), lin(t['wet']), lin(t['sand']))
    base_c = mix(grass_mask, sand, grass)
    out = mix(math('LESS_THAN', sn.outputs['Z'], 0.55), base_c, lin(t['cliff']))
    L.new(out, b.inputs['Base Color'])
    _vt[theme] = m
    return m


def water(mode, theme='archipelago'):
    clear_extra()
    if mode in ('current', 'flat'):
        OCEAN.data.materials.clear(); OCEAN.data.materials.append(ocean_mat('Ocean_' + mode, OCEAN_GAME['deep']))
        sm = vcol_mat('Shallow_' + mode, rough=0.18)
        for isl in ISLANDS:
            r = ring_mesh('shallow', isl, (1.0, -1.0), (1.0, 6.0), 0.01, lin(OCEAN_GAME['shallow']), lin(OCEAN_GAME['deep']))
            r.data.materials.append(sm); EXTRA.append(r)
    else:
        oc = THEMES[theme]['ocean']
        OCEAN.data.materials.clear(); OCEAN.data.materials.append(ocean_mat('Ocean_P_' + theme, oc['mid'], ripple=False))
        flatm = vcol_mat('Band_' + theme, rough=0.35)
        foamm = vcol_mat('Foam_' + theme, rough=0.6, emit=0.15)
        for isl in ISLANDS:
            big = 1.0 if isl['kind'] != 'rock' else 0.6
            for (a, b, c) in (((1.0, -1.0), (1.0, 4.0 * big), oc['shallow']), ((1.0, 4.0 * big), (1.0, 9.0 * big), lerp3(oc['shallow'], oc['mid'], 0.5))):
                r = ring_mesh('band', isl, a, b, 0.01, lin(c), lin(c)); r.data.materials.append(flatm); EXTRA.append(r)
            f = ring_mesh('foam', isl, (1.0, -0.4), (1.0, 0.9), 0.03, lin(oc['foam']), lin(oc['foam']))
            f.data.materials.append(foamm); EXTRA.append(f)
            f2 = ring_mesh('foam2', isl, (1.0, 2.2 * big), (1.0, 2.7 * big), 0.03, lin(oc['foam']), lin(oc['foam']), dash=3)
            f2.data.materials.append(foamm); EXTRA.append(f2)
        # 깊은 물 얼룩(단계 색) — 큰 다각형 몇 장
        dm = vcol_mat('Deep_' + theme, rough=0.35)
        rr = random.Random(7)
        for k in range(14):
            cx, cy = rr.uniform(-90, 90), rr.uniform(-80, 60)
            if any((Vector((cx, cy, 0)) - i['c']).length < max(i['rim']) + 16 for i in ISLANDS):
                continue
            me = bpy.data.meshes.new('deep'); bm = bmesh.new()
            n = rr.randint(5, 7); rad = rr.uniform(6, 12)
            vs = [bm.verts.new((cx + math.cos(i / n * 6.283 + rr.uniform(-.2, .2)) * rad * rr.uniform(.7, 1.2),
                                cy + math.sin(i / n * 6.283 + rr.uniform(-.2, .2)) * rad * rr.uniform(.6, 1.0), 0.005)) for i in range(n)]
            f = bm.faces.new(vs); lay = bm.loops.layers.float_color.new('Col')
            for lp in f.loops: lp[lay] = lin(lerp3(oc['mid'], oc['deep'], 0.45))
            bm.to_mesh(me); bm.free()
            o = bpy.data.objects.new('deep', me); WORLD.objects.link(o); me.materials.append(dm); EXTRA.append(o)
        # 함선 항적(V자 흰 띠)
        wake(oc['foam'], foamm)


def lerp3(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def wake(foam, mat, ship=None, phase=0.0):
    ship = ship or SHIP
    m = ship.matrix_world
    fwd = (m.to_3x3() @ Vector((0, 1, 0))).normalized()
    fwd = Vector((fwd.x, fwd.y, 0)).normalized()
    side = Vector((-fwd.y, fwd.x, 0))
    p0 = Vector((m.translation.x, m.translation.y, 0)) + fwd * (-9.0)
    me = bpy.data.meshes.new('wake'); bm = bmesh.new(); lay = bm.loops.layers.float_color.new('Col')
    for s in (-1, 1):
        for k in range(6):
            kk = k + phase
            a = p0 - fwd * (kk * 4.2) + side * s * (1.6 + kk * 1.15)
            b = p0 - fwd * (kk * 4.2 + 2.6) + side * s * (1.6 + kk * 1.15 + 0.7)
            w = 0.32 * (1 - kk / 7)
            vs = [bm.verts.new(a + Vector((0, 0, 0.04))), bm.verts.new(b + Vector((0, 0, 0.04))),
                  bm.verts.new(b + side * s * w + Vector((0, 0, 0.04))), bm.verts.new(a + side * s * w + Vector((0, 0, 0.04)))]
            f = bm.faces.new(vs)
            for lp in f.loops: lp[lay] = lin(foam)
    # 선미 뒤 흰 물길
    for k in range(5):
        c = p0 - fwd * ((k + phase) * 3.4 + 1)
        w = 0.9 - k * 0.14
        vs = [bm.verts.new(c + side * w + Vector((0, 0, .035))), bm.verts.new(c - side * w + Vector((0, 0, .035))),
              bm.verts.new(c - fwd * 1.6 - side * w * .8 + Vector((0, 0, .035))), bm.verts.new(c - fwd * 1.6 + side * w * .8 + Vector((0, 0, .035)))]
        f = bm.faces.new(vs)
        for lp in f.loops: lp[lay] = lin(foam)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new('wake', me); WORLD.objects.link(o); me.materials.append(mat); EXTRA.append(o)


# ---------------------------------------------------------------- 빛 · 카메라 · 렌더
for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
    try:
        scene.render.engine = eng
        break
    except Exception:
        pass
scene.eevee.taa_render_samples = 48
try:
    scene.eevee.use_shadows = True
    scene.eevee.use_raytracing = False
except Exception:
    pass
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.render.film_transparent = False

world = bpy.data.worlds.new('Sky'); scene.world = world; world.use_nodes = True
bg = world.node_tree.nodes['Background']

sun_data = bpy.data.lights.new('Sun', 'SUN'); sun = bpy.data.objects.new('Sun', sun_data); WORLD.objects.link(sun)
sun.rotation_euler = Euler((math.radians(42), 0, math.radians(-35)))
sun_data.angle = math.radians(2.5)

cam_data = bpy.data.cameras.new('Cam'); cam = bpy.data.objects.new('Cam', cam_data); WORLD.objects.link(cam); scene.camera = cam
cam_data.sensor_fit = 'VERTICAL'; cam_data.angle_y = math.radians(45); cam_data.clip_end = 2000


def frame(focus=Vector((6, 6, 0)), dist=88, pitch=52, yaw=-18):
    cam.rotation_euler = Euler((math.radians(90 - pitch), 0, math.radians(yaw)))
    bpy.context.view_layer.update()
    fwd = cam.matrix_world.to_3x3() @ Vector((0, 0, -1))
    cam.location = focus - fwd * dist


def light(mode, theme='archipelago'):
    if mode in ('current', 'flat'):
        sun_data.energy = 3.6; sun_data.color = (1.0, 0.97, 0.92)
        bg.inputs['Color'].default_value = lin((0.70, 0.80, 0.90)); bg.inputs['Strength'].default_value = 0.55
    else:
        t = THEMES[theme]
        sun_data.energy = 3.4; sun_data.color = t['sun']
        bg.inputs['Color'].default_value = lin(t['sky']); bg.inputs['Strength'].default_value = 0.75


def veg(theme):
    v = THEMES[theme]['veg']
    for p in PALMS:
        for x in tree(p): x.hide_render = v != 'palm'
    for p in PINES:
        for x in tree(p): x.hide_render = v != 'pine'
    for g in GRASS:
        for x in tree(g): x.hide_render = v == 'none'


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDERED', path)


frame()
veg('archipelago')

if 'current' in STEPS:
    apply_materials('current'); water('current'); light('current')
    render(OUT + '/A_current.png')

clear_custom_normals()
for me in ALL_MESH:
    for p in me.polygons:
        p.use_smooth = False

if 'flat' in STEPS:
    apply_materials('flat'); water('flat'); light('flat')
    render(OUT + '/B_flat.png')

face_colors('archipelago')
if 'palette' in STEPS:
    apply_materials('palette', 'archipelago'); water('palette', 'archipelago'); light('palette', 'archipelago')
    render(OUT + '/C_flat_palette.png')

# ---------------------------------------------------------------- 해역 테마
OIL = None
if 'themes' in STEPS:
    scene.render.resolution_x, scene.render.resolution_y = 960, 540
    OIL = place('Stage4/ENV_OilPlatform_S', (52, 40, 0), 0.4, 1.0)
    for th in ('archipelago', 'channel', 'open', 'inland'):
        for x in tree(OIL): x.hide_render = th != 'inland'
        face_colors(th)
        apply_materials('palette', th); water('palette', th); light('palette', th); veg(th)
        render(OUT + f'/T_{th}.png')
    for x in tree(OIL): x.hide_render = True
    face_colors('archipelago'); veg('archipelago')
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900

# ---------------------------------------------------------------- 상호작용(파괴 · 반응) 장면
def blob(name, loc, r, color, emit=0.0, sub=1, squash=1.0, alpha=None):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=loc)
    o = bpy.context.active_object; o.name = name
    for c in list(o.users_collection): c.objects.unlink(o)
    WORLD.objects.link(o)
    o.scale.z = squash
    o.rotation_euler = Euler((rng.uniform(0, 3), rng.uniform(0, 3), rng.uniform(0, 3)))
    for p in o.data.polygons: p.use_smooth = False
    m = principled(name + '_m', lin(color), 0.9, emit=(lin(color), emit) if emit else None, alpha=alpha)
    o.data.materials.append(m)
    EXTRA2.append(o)
    return o


def cone(name, apex, direction, length, radius, color, alpha):
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=radius, radius2=0.15, depth=length)
    o = bpy.context.active_object; o.name = name
    for c in list(o.users_collection): c.objects.unlink(o)
    WORLD.objects.link(o)
    d = direction.normalized()
    q = Vector((0, 0, -1)).rotation_difference(d)   # 원뿔 -Z 끝이 넓은 쪽
    o.rotation_euler = q.to_euler()
    o.location = apex + d * (length / 2)
    for p in o.data.polygons: p.use_smooth = False
    m = principled(name + '_m', lin(color), 0.5, emit=(lin(color), 2.0), alpha=alpha)
    o.data.materials.append(m)
    EXTRA2.append(o)
    return o


EXTRA2 = []
LABELS = {}


def project(p):
    from bpy_extras.object_utils import world_to_camera_view
    v = world_to_camera_view(scene, cam, Vector(p))
    return (v.x * scene.render.resolution_x, (1 - v.y) * scene.render.resolution_y)


if 'impact' in STEPS:
    apply_materials('palette', 'archipelago'); water('palette', 'archipelago'); light('palette', 'archipelago')
    # ① 유류탱크 피격 → 불길 + 연기 기둥(바람 방향으로 눕는다)
    ft = BASE_PROPS['fuel'][0]
    fp = ft.matrix_world.translation.copy()
    for x in tree(ft): x.hide_render = True
    blob('scorch', fp + Vector((0, 0, 0.02)), 4.2, (0.10, 0.09, 0.08), squash=0.02, sub=1)
    for k in range(7):
        blob('fire', fp + Vector((rng.uniform(-1.6, 1.6), rng.uniform(-1.2, 1.2), 0.6 + rng.uniform(0, 1.4))), rng.uniform(0.7, 1.3), (1.0, 0.55 if k % 2 else 0.78, 0.12), emit=6.0)
    wind = Vector((2.2, 1.2, 0)).normalized()
    for k in range(9):
        h = 2.5 + k * 1.6
        blob('smoke', fp + wind * (k * 1.1) + Vector((rng.uniform(-.5, .5), rng.uniform(-.5, .5), h)), 1.1 + k * 0.28,
             (0.22, 0.21, 0.21) if k < 5 else (0.40, 0.39, 0.38))
    LABELS['1'] = (fp + Vector((0, 0, 3)), '유류탱크 유폭 → 주변 포대 피해')
    # ② 컨테이너 날아감 · 보급 상자 흩어짐 → 회수 보상
    c2 = BASE_PROPS['cont'][1]
    c2.matrix_world = Matrix.Translation(Vector((3.0, -2.2, 0.4))) @ c2.matrix_world @ Matrix.Rotation(0.5, 4, 'X')
    cp = c2.matrix_world.translation
    for k in range(6):
        blob('crate', cp + Vector((rng.uniform(-4, 4), rng.uniform(-4, 1), 0.9)), 0.45, (0.62, 0.45, 0.29), sub=0)
    LABELS['2'] = (cp + Vector((0, 0, 1.5)), '보급 창고 파괴 → 수리·자원 회수')
    # ③ 레이더 기지 정지 — 레이더 꺾이고 연기
    rd = BASE_PROPS['radar'][0]
    rp = rd.matrix_world.translation.copy()
    rd.matrix_world = Matrix.Translation(rp) @ Matrix.Rotation(0.55, 4, 'Y') @ Matrix.Translation(-rp) @ rd.matrix_world
    for k in range(4):
        blob('rsmoke', rp + Vector((k * 0.7, k * 0.4, 3 + k * 1.3)), 0.6 + k * 0.2, (0.30, 0.29, 0.29))
    LABELS['3'] = (rp + Vector((0, 0, 5)), '레이더 기지 파괴 → 적 탐지·증원 감소')
    # ④ 탐조등이 기함을 추적 + 경광등
    sl = BASE_PROPS['search'][0]
    sp = sl.matrix_world.translation + Vector((0, 0, 2.6))
    cone('beam', sp, (SHIP.matrix_world.translation + Vector((0, 0, 2))) - sp, ((SHIP.matrix_world.translation - sp).length) * 0.98, 3.2, (1.0, 0.95, 0.75), 0.18)
    for o in BASE_PROPS['light']:
        p = o.matrix_world.translation
        blob('alarm', p + Vector((0, 0, 6.4)), 0.45, (1.0, 0.12, 0.08), emit=12.0, sub=1)
    LABELS['4'] = (sp, '기지 경보: 탐조등 추적 · 경광등 · 포대 해치 열림')
    # ⑤ 빗나간 포탄 → 물기둥 · 섬 착탄 흙먼지
    sh = SHIP.matrix_world.translation
    for (dx, dy) in ((-7, 8), (9, 6)):
        for k in range(5):
            blob('splash', sh + Vector((dx + rng.uniform(-.6, .6), dy + rng.uniform(-.6, .6), 0.8 + k * 0.9)), 1.0 - k * 0.13, (0.95, 0.98, 0.98), sub=1)
    LABELS['5'] = (sh + Vector((-7, 8, 5)), '빗나간 탄 물기둥')
    # ⑥ 모래섬: 야자수 쓰러짐 · 불붙음, 새 떼가 날아오름
    palm = PALMS[0]
    pp = palm.matrix_world.translation.copy()
    palm.matrix_world = Matrix.Translation(pp) @ Matrix.Rotation(1.25, 4, 'X') @ Matrix.Translation(-pp) @ palm.matrix_world
    blob('dirt', pp + Vector((0, 0, 0.1)), 2.0, (0.42, 0.33, 0.22), squash=0.05)
    for k in range(3):
        blob('pfire', pp + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.6)), 0.6, (1.0, 0.6, 0.15), emit=5.0)
    for k in range(11):
        b = pp + Vector((rng.uniform(-6, 8), rng.uniform(-3, 7), rng.uniform(7, 13)))
        me = bpy.data.meshes.new('bird'); bm = bmesh.new()
        s = rng.uniform(0.5, 0.8)
        vs = [bm.verts.new(b + Vector((-s, 0, 0.25 * s))), bm.verts.new(b + Vector((0, 0.25 * s, 0))), bm.verts.new(b + Vector((s, 0, 0.25 * s))), bm.verts.new(b + Vector((0, -0.4 * s, 0)))]
        bm.faces.new((vs[0], vs[1], vs[3])); bm.faces.new((vs[1], vs[2], vs[3]))
        bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new('bird', me); WORLD.objects.link(o)
        me.materials.append(principled('bird_m', lin((0.97, 0.97, 0.95)), 0.8)); EXTRA2.append(o)
    LABELS['6'] = (pp + Vector((0, 0, 9)), '착탄 → 나무 쓰러짐 · 새 떼 이륙')
    render(OUT + '/D_interaction_raw.png')
    with open(OUT + '/D_labels.txt', 'w', encoding='utf-8') as f:
        for k, (p, txt) in LABELS.items():
            x, y = project(p)
            f.write(f'{k}\t{x:.0f}\t{y:.0f}\t{txt}\n')
    for o in EXTRA2:
        bpy.data.objects.remove(o, do_unlink=True)
    EXTRA2.clear()

# ---------------------------------------------------------------- 움직임 루프(프레임별 렌더 → GIF)
if 'motion' in STEPS:
    import importlib
    # 상호작용 단계에서 옮긴 물체를 되돌리기 어렵기 때문에 motion은 따로 실행하는 것을 권장
    apply_materials('palette', 'archipelago'); light('palette', 'archipelago')
    scene.render.resolution_x, scene.render.resolution_y = 960, 540
    scene.eevee.taa_render_samples = 24
    frame(focus=Vector((10, 2, 0)), dist=70, yaw=-18)
    rest = {}
    movers = PALMS + GRASS + [SKIFF] + BUOYS + [SHIP] + BASE_PROPS.get('search', []) + BASE_PROPS.get('radar', [])
    for o in movers:
        rest[o.name] = o.matrix_world.copy()
    radar_pivot = [x for r in BASE_PROPS.get('radar', []) for x in tree(r) if 'RadarPivot' in x.name]
    pivot_rest = {x.name: x.matrix_basis.copy() for x in radar_pivot}
    battery_pivots = [x for b in BASE_PROPS.get('battery', []) for x in tree(b) if 'TurretPivot' in x.name]
    bat_rest = {x.name: x.matrix_basis.copy() for x in battery_pivots}
    gulls = []
    for k in range(5):
        me = bpy.data.meshes.new('gull'); bm = bmesh.new(); s = 0.7
        vs = [bm.verts.new((-s, 0, 0.25 * s)), bm.verts.new((0, 0.25 * s, 0)), bm.verts.new((s, 0, 0.25 * s)), bm.verts.new((0, -0.4 * s, 0))]
        bm.faces.new((vs[0], vs[1], vs[3])); bm.faces.new((vs[1], vs[2], vs[3])); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new('gull', me); WORLD.objects.link(o)
        me.materials.append(principled('gull_m', lin((0.97, 0.97, 0.95)), 0.8)); gulls.append(o)
    N = 36
    oc = THEMES['archipelago']['ocean']
    for f in range(N):
        t = f / N * 2 * math.pi
        for p in PALMS:
            m = rest[p.name]; pos = m.translation
            ang = math.sin(t * 2 + pos.x * 0.3) * 0.07 + 0.04
            p.matrix_world = Matrix.Translation(pos) @ Matrix.Rotation(ang, 4, Vector((0.48, -0.88, 0))) @ Matrix.Translation(-pos) @ m
        for g in GRASS:
            m = rest[g.name]; pos = m.translation
            ang = math.sin(t * 3 + pos.y * 0.5) * 0.12
            g.matrix_world = Matrix.Translation(pos) @ Matrix.Rotation(ang, 4, Vector((0.48, -0.88, 0))) @ Matrix.Translation(-pos) @ m
        for x in radar_pivot:
            x.matrix_basis = pivot_rest[x.name] @ Matrix.Rotation(t * 2, 4, 'Z')
        for x in battery_pivots:
            x.matrix_basis = bat_rest[x.name] @ Matrix.Rotation(math.sin(t) * 0.6, 4, 'Z')
        for s in BASE_PROPS.get('search', []):
            m = rest[s.name]; pos = m.translation
            s.matrix_world = Matrix.Translation(pos) @ Matrix.Rotation(math.sin(t) * 0.6, 4, 'Z') @ Matrix.Translation(-pos) @ m
        for b in BUOYS + [SKIFF]:
            m = rest[b.name]
            b.matrix_world = Matrix.Translation((0, 0, math.sin(t * 2 + m.translation.x) * 0.15)) @ m @ Matrix.Rotation(math.sin(t * 2 + 1) * 0.06, 4, 'X')
        m = rest[SKIFF.name]
        sc = rest[SKIFF.name].translation
        SKIFF.matrix_world = Matrix.Translation(sc + Vector((math.cos(t) * 4, math.sin(t) * 2.5, 0))) @ Matrix.Rotation(t + math.pi, 4, 'Z') @ Matrix.Translation(-sc) @ SKIFF.matrix_world
        m = rest[SHIP.name]
        fwd = (m.to_3x3() @ Vector((0, 1, 0))); fwd = Vector((fwd.x, fwd.y, 0)).normalized()
        SHIP.matrix_world = Matrix.Translation(Vector((0, 0, math.sin(t * 2) * 0.12))) @ m @ Matrix.Rotation(math.sin(t) * 0.025, 4, 'Y')
        for k, gobj in enumerate(gulls):
            a = t + k * 1.25
            c = islet['c'] + Vector((0, 0, 11 + k * 0.6))
            gobj.location = c + Vector((math.cos(a) * 9, math.sin(a) * 6, 0))
            gobj.rotation_euler = Euler((0, math.sin(a * 2) * 0.4, a + math.pi / 2))
            gobj.scale = (1, 1, 1 + 0.6 * math.sin(t * 8 + k))
        # 해안 포말선이 밀려왔다 빠진다
        clear_extra()
        flatm = vcol_mat('Band_m', rough=0.35); foamm = vcol_mat('Foam_m', rough=0.6, emit=0.15)
        OCEAN.data.materials.clear(); OCEAN.data.materials.append(ocean_mat('Ocean_m', oc['mid'], ripple=False))
        for isl in ISLANDS:
            big = 1.0 if isl['kind'] != 'rock' else 0.6
            for (a0, b0, c0) in (((1.0, -1.0), (1.0, 4.0 * big), oc['shallow']), ((1.0, 4.0 * big), (1.0, 9.0 * big), lerp3(oc['shallow'], oc['mid'], 0.5))):
                r = ring_mesh('band', isl, a0, b0, 0.01, lin(c0), lin(c0)); r.data.materials.append(flatm); EXTRA.append(r)
            ph = (math.sin(t * 2) + 1) / 2
            fo = ring_mesh('foam', isl, (1.0, -0.4), (1.0, 0.9), 0.03, lin(oc['foam']), lin(oc['foam'])); fo.data.materials.append(foamm); EXTRA.append(fo)
            f2 = ring_mesh('foam2', isl, (1.0, (1.4 + 1.8 * ph) * big), (1.0, (1.8 + 2.0 * ph) * big), 0.03, lin(oc['foam']), lin(lerp3(oc['foam'], oc['shallow'], ph)), dash=3)
            f2.data.materials.append(foamm); EXTRA.append(f2)
        wake(oc['foam'], foamm, phase=(f % 12) / 12.0)
        render(OUT + f'/motion/f{f:02d}.png')
print('DONE')
