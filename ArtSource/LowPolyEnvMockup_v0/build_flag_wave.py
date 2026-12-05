# Flag wave preview using the same per-vertex formula a URP vertex shader would use.
# blender -b --python flag_wave.py -- <out_dir>
import bpy, sys, json, math
from pathlib import Path
from mathutils import Vector
OUT = Path(sys.argv[sys.argv.index('--') + 1]); OUT.mkdir(parents=True, exist_ok=True)
ROOT = Path('C:/Users/최병욱/UnityProjects/NavalRoguelike/NavalRoguelike')
LIV = ROOT / 'ArtSource/EnemyRegionLivery_v1'
SOCK = json.loads((LIV / 'sockets.json').read_text(encoding='utf-8'))
def B(v): return Vector((v[0], v[2], v[1]))
def srgb(h): return [((int(h[i:i+2], 16)/255 + .055)/1.055)**2.4 for i in (0, 2, 4)] + [1]
REG = sys.argv[-1]
COL = {'LIV_Field': {'Archipelago':'667347','Channel':'383B38','Open':'576375','Inland':'6B6B66'}[REG], 'Emergency Red': 'CC2119', 'LIV_Emblem': 'F2DBA8', 'Gunmetal': '454F5C'}

# Shader parameters (would be material properties)
AMP = 0.16      # sideways swing at the fly end, in flag widths
LIFT = 0.04     # small vertical ripple, in flag widths
WAVES = 1.3     # waves along the flag
SPEED = 1.6     # cycles per second
FPS, SECONDS = 24, 2.5

bpy.ops.wm.read_factory_settings(use_empty=True)
def imp(p):
    before = set(bpy.data.objects); bpy.ops.wm.fbx_import(filepath=str(p))
    return [o for o in bpy.data.objects if o not in before]
n = 'EnemyModernCorvette'; s = SOCK[n]
imp(ROOT / 'Assets/_Game/Art/Models' / (n + '.fbx'))
base = B(s['flag']['pos']); W = min(2.6, max(.9, .13 * s['length'])); H = .625 * W; bot = s['flag']['bottom']
pole = [o for o in imp(LIV / 'FLAG_Pole_Short.fbx') if o.type == 'MESH'][0]
bpy.context.view_layer.update()
pz = [(pole.matrix_world @ v.co).z for v in pole.data.vertices]
pole.location = base - Vector((0, 0, min(pz) - pole.location.z)); pole.scale.z *= (bot + H - base.z) / (max(pz) - min(pz))
fl = [o for o in imp(LIV / ('FLAG_Enemy_'+REG+'.fbx')) if o.type == 'MESH'][0]
for o in (pole, fl):
    for sl in o.material_slots:
        if sl.material:
            key = next((k for k in COL if sl.material.name.startswith(k)), None)
            if key: sl.material.diffuse_color = srgb(COL[key])
# bake flag transform into mesh so we can displace in world space
bpy.context.view_layer.update()
me = fl.data; mw = fl.matrix_world.copy()
for v in me.vertices: v.co = mw @ v.co
fl.matrix_world = Matrix = fl.matrix_world.__class__()
import bmesh
if '--bisect' in sys.argv:
    vv = [v.co for v in me.vertices]; y1 = max(v.y for v in vv); wid = y1 - min(v.y for v in vv)
    bm = bmesh.new(); bm.from_mesh(me)
    for e in (.32, .58, .84, 1.10, 1.35):
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, y1 - wid * e / 1.6, 0), plane_no=(0, 1, 0))
    bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free(); me.update()
    me.shade_flat() if hasattr(me, 'shade_flat') else [setattr(p, 'use_smooth', False) for p in me.polygons]
    print('tris after split', len(me.polygons))
vs = [v.co.copy() for v in me.vertices]
sx = W / (max(v.y for v in vs) - min(v.y for v in vs)); top = max(v.z for v in vs); hy = max(v.y for v in vs); cx = (max(v.x for v in vs) + min(v.x for v in vs)) / 2
rest = [Vector((base.x + (v.x - cx) * sx, base.y + (v.y - hy) * sx, bot + H + (v.z - top) * sx)) for v in vs]
# wind weight R from vertex colour (point domain)
R = [min(1, max(0, (base.y - p.y) / W)) for p in rest]
print('R range', min(R), max(R))

sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'
sh = sc.display.shading; sh.color_type = 'MATERIAL'; sh.light = 'STUDIO'; sh.show_shadows = False
sh.background_type = 'WORLD'; sc.world = bpy.data.worlds.new('W'); sc.world.color = (.12, .26, .29)
sc.render.resolution_x, sc.render.resolution_y = 720, 450
def cam_at(focus, d, dist):
    cd = bpy.data.cameras.new('c'); cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam)
    cam.location = focus + Vector(d).normalized() * dist
    cam.rotation_euler = (focus - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cd.sensor_fit = 'VERTICAL'; cd.angle_y = math.radians(45); return cam
views = {
    'close': cam_at(Vector((base.x, base.y - W * .45, bot + H * .5)), (1, -.35, .2), 5.2),
    'battle': cam_at(Vector((0, 0, 1.5)), (.6157, 0, .788), 34),   # battle pitch 52 deg, closer than 72m to see it
}
EDGES = [e / 1.6 for e in (0, .32, .58, .84, 1.10, 1.35, 1.60)]
INLAY = '--inlay' in sys.argv
def disp(r, t):
    ph = 2 * math.pi * (SPEED * t - WAVES * r)
    return Vector((AMP * W * r * math.sin(ph), 0, LIFT * W * r * math.sin(2 * ph + 1.0) - 0.05 * W * r * r))
for t_i in range(int(FPS * SECONDS)):
    t = t_i / FPS
    for i, v in enumerate(me.vertices):
        r = R[i]
        if INLAY:   # emblem shares the field's folds (emulates emblem cut into the field mesh)
            k = max(j for j in range(6) if EDGES[j] <= r + 1e-6); a, b = EDGES[k], EDGES[min(k + 1, 6)]
            f = 0 if b == a else (r - a) / (b - a)
            v.co = rest[i] + disp(a, t).lerp(disp(b, t), f)
        else:
            v.co = rest[i] + disp(r, t)
    me.update()
    for name, cam in views.items():
        if t_i == 0: me.shade_flat() if hasattr(me, 'shade_flat') else None
        sc.camera = cam; sc.render.filepath = str(OUT / f'{name}_{t_i:03d}.png'); bpy.ops.render.render(write_still=True)
