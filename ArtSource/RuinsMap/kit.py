# RS_Kit: step 2 board kit for the base map (A = one slab per cell, real cracks).
# Blender Z-up; a kit mesh is one cell: centre (0, 0), slab top at z = 0, footprint 0.94.
# Every kit piece is ONE mesh with the vertex colours StoneSurface reads:
#   R = edge wear, G = chipped / freshly broken stone, B = dirt (bottom of the sides + cavity), A = piece brightness.
# UV0 = box projection (top: x + 0.5, y + 0.5). Preview: 7x7 board laid out like RuinsMap (walls at the same cells).
import bpy, bmesh, math, random, time
from mathutils import Vector, Euler, Matrix, noise
from mathutils.bvhtree import BVHTree

T0 = time.time()
SC = "RS_Kit"
sc = bpy.data.scenes.get(SC) or bpy.data.scenes.new(SC)
for o in list(sc.collection.all_objects):
    bpy.data.objects.remove(o, do_unlink=True)
for c in list(sc.collection.children_recursive):
    bpy.data.collections.remove(c)
for me in list(bpy.data.meshes):
    if me.users == 0:
        bpy.data.meshes.remove(me)
vl = sc.view_layers[0]
sc.unit_settings.system = 'METRIC'

LIB = r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\ArtSource\RuinsMap\kitlib.py"
exec(compile(open(LIB, encoding="utf-8").read(), LIB, 'exec'), globals())
C_CUT = coll("Kit_Cutters")
C_WORK = coll("Kit_Work")
C_KIT = coll("Kit")
C_BOARD = coll("Board")

# ---------------------------------------------------------------- build kit
SLABS = [
    # Reference: almost every slab is intact; a few have a cut corner (chamfer) or one small nick (chip).
    ("SM_RuinsSlab_01", 'whole', 101, dict(chamfers=0, chips=0)),
    ("SM_RuinsSlab_02", 'whole', 102, dict(chamfers=1, chips=0)),
    ("SM_RuinsSlab_03", 'whole', 103, dict(chamfers=0, chips=1)),
    ("SM_RuinsSlab_04", 'whole', 104, dict(chamfers=0, chips=0)),
    ("SM_RuinsSlab_05", 'whole', 105, dict(chamfers=1, chips=0)),
    ("SM_RuinsSlab_06", 'whole', 106, dict(chamfers=1, chips=1)),
    ("SM_RuinsSlab_07", 'through', 107, dict(step=2)),
    ("SM_RuinsSlab_08", 'through', 108, dict(step=1)),
    ("SM_RuinsSlab_09", 'corner', 109, {}),
    ("SM_RuinsSlab_10", 'star', 110, {}),
    # Cracks that enter from an edge and die out inside (real grooves cut into the slab).
    ("SM_RuinsSlab_11", 'whole', 111, dict(chamfers=0, chips=0, cracks=[dict(e=0, t=0.30, length=0.62, fork=0.24, turn=-0.25)])),
    ("SM_RuinsSlab_12", 'whole', 112, dict(chamfers=0, chips=0, cracks=[dict(e=1, t=0.72, length=0.42, turn=0.35)])),
    ("SM_RuinsSlab_13", 'whole', 113, dict(chamfers=1, chips=0, cracks=[dict(e=2, t=0.22, length=0.50, fork=0.20, turn=-0.40),
                                                                        dict(e=0, t=0.80, length=0.20, w=0.012)])),
    ("SM_RuinsSlab_14", 'whole', 114, dict(chamfers=0, chips=1, cracks=[dict(e=3, t=0.45, length=0.72, fork=0.30, turn=-0.15)])),
    ("SM_RuinsSlab_15", 'whole', 115, dict(chamfers=0, chips=0, cracks=[dict(e=0, t=0.62, length=0.34, fork=0.16, turn=-0.5)])),
]
# Obstacles and pillars come from Meshy (the user's work); the trial blocks live in rs_obstacles_ref.blend.
OBSTACLES = []
kit = {}
for i, (name, kind, seed, kw) in enumerate(SLABS):
    ob = make_slab(name, kind, seed, **kw)
    ob.location = (-1.2 + i * 1.12, -2.6, 0.0)
    kit[name] = ob
for i, (name, seed, h) in enumerate(OBSTACLES):
    ob = make_obstacle(name, seed, h)
    ob.location = (0.3 + i * 1.7, -4.3, 0.0)
    kit[name] = ob
T_KIT = time.time() - T0

def label(text, loc):
    cu = bpy.data.curves.new("lbl_" + text, 'FONT'); cu.body = text; cu.size = 0.28; cu.align_x = 'CENTER'
    ob = bpy.data.objects.new("Label_" + text, cu); C_KIT.objects.link(ob)
    ob.location = loc; ob.data.materials.append(M_LABEL)

for i in range(len(SLABS)):
    label(f"{i + 1:02d}", (-1.2 + i * 1.12, -3.35, 0.0))
for i in range(len(OBSTACLES)):
    label(f"W{i + 1}", (0.3 + i * 1.7, -5.0, 0.0))

# ---------------------------------------------------------------- 7x7 preview board (RuinsMap layout: walls at the same cells)
WALLS = {(3, 2): 0, (0, 3): 1, (6, 3): 2, (3, 4): 3}
rb = random.Random(7)
cells = [(x, y) for y in range(7) for x in range(7)]
free = [c for c in cells if c not in WALLS]
# About a third of the slabs is cracked: 6 split through, 11 with a crack from the edge. Never two split ones side by side.
CAPTURE = (3, 3)
pool = [c for c in free if c != CAPTURE]; rb.shuffle(pool)
broken = {}
def far(c, kinds, d):
    return all(max(abs(c[0] - o[0]), abs(c[1] - o[1])) > d for o, v in broken.items() if v in kinds)
for v in [6, 7, 8, 9, 8, 6]:
    c = next(c for c in pool if c not in broken and far(c, (6, 7, 8, 9), 1)); broken[c] = v
for v in [10, 11, 12, 13, 14, 10, 11, 12, 13, 14, 11]:
    c = next(c for c in pool if c not in broken and far(c, (v,), 2)); broken[c] = v
assign = {}
for (x, y) in cells:
    if (x, y) in broken:
        assign[(x, y)] = broken[(x, y)]
        continue
    near = {assign.get((x - 1, y)), assign.get((x, y - 1))}
    assign[(x, y)] = rb.choice([v for v in range(6) if v not in near])
for (x, y) in cells:
    me = kit[SLABS[assign[(x, y)]][0]].data
    ob = bpy.data.objects.new(f"Cell_{x}{y}", me); C_BOARD.objects.link(ob)
    ob.location = (x, y, rb.uniform(-0.006, 0.002))
    ob.rotation_euler = (math.radians(rb.uniform(-0.5, 0.5)), math.radians(rb.uniform(-0.5, 0.5)),
                         math.radians(rb.randrange(4) * 90 + rb.uniform(-0.8, 0.8)))
    if (x, y) in WALLS and OBSTACLES:
        w = bpy.data.objects.new(f"Wall_{x}{y}", kit[OBSTACLES[WALLS[(x, y)]][0]].data); C_BOARD.objects.link(w)
        w.location = (x, y, 0.0)
        w.rotation_euler = (0, 0, math.radians(rb.randrange(4) * 90))
bed = bpy.data.meshes.new("RS_Bed")
bv, bf = box_geo(3, 3, 7.1, 7.1, -0.11, -0.06, 0)
bed.from_pydata(bv, [], bf); bed.materials.append(M_MOSS)
bo = bpy.data.objects.new("RS_Bed", bed); C_BOARD.objects.link(bo)

C_WORK.hide_render = True; C_CUT.hide_render = True

# ---------------------------------------------------------------- light, world, camera (neutral; lighting comes last)
sun_d = bpy.data.lights.get("RS_KitSun") or bpy.data.lights.new("RS_KitSun", 'SUN')
sun_d.energy = 4.2; sun_d.angle = math.radians(3.0); sun_d.color = (1.0, 0.96, 0.9)
sun = bpy.data.objects.new("RS_KitSun", sun_d); sc.collection.objects.link(sun)
sun.rotation_euler = Vector((0.55, 0.45, -0.70)).normalized().to_track_quat('-Z', 'Y').to_euler()
w = bpy.data.worlds.get("RS_World") or bpy.data.worlds.new("RS_World")
w.use_nodes = True
bg = w.node_tree.nodes.get('Background')
bg.inputs['Color'].default_value = (0.50, 0.57, 0.68, 1.0); bg.inputs['Strength'].default_value = 0.55
sc.world = w
sc.render.engine = 'BLENDER_EEVEE'
try:
    sc.eevee.taa_render_samples = 64
    sc.eevee.use_raytracing = True
    sc.eevee.use_shadows = True
except Exception as e:
    print("eevee opt", e)
sc.view_settings.view_transform = 'AgX'
cam_d = bpy.data.cameras.get("RS_KitCam") or bpy.data.cameras.new("RS_KitCam")
cam = bpy.data.objects.new("RS_KitCam", cam_d); sc.collection.objects.link(cam)
sc.camera = cam
win = next(iter(bpy.context.window_manager.windows), None)     # None when run with blender -b
if win:
    win.scene = sc
for area in (win.screen.areas if win else ()):
    if area.type == 'VIEW_3D':
        area.spaces.active.shading.type = 'MATERIAL'

rep = []
for name, ob in kit.items():
    rep.append(f"{name}:{tri_count(ob.data)}")
print("kit", round(T_KIT, 1), "s total", round(time.time() - T0, 1), "s")
print(" ".join(rep))
print("board tris", sum(tri_count(o.data) for o in C_BOARD.objects if o.type == 'MESH'))
