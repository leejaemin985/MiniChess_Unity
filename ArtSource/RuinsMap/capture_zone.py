# Capture zone for RuinsMap: light meshes and textures from the two Meshy exports (stone base, crystal star).
# Run once per part: blender -b --factory-startup --python capture_zone.py -- base   (then: -- star)
# Meshes: 1 unit = 1 m, pivot on the axis, y = 0 at the pivot of the Meshy base / the middle plane of the star.
#   base: 0.96 m across; disc top +0.016, ring top +0.036, corner ornaments +0.063.   star: lies flat, 0.51 m across.
# Textures: base albedo graded from dark purple to the colour of the slabs (T_RuinsStone), 1024; star albedo 512.
import bpy, os, sys, math, numpy as np
from mathutils import Matrix
ROOT = r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\Assets\Art"
PART = sys.argv[sys.argv.index("--") + 1]
NAME = {"base": "Meshy_AI_Runic_Stone_Arena_20261225_texture", "star": "Meshy_AI_Frostbound_Star_Compass_20261225_texture"}[PART]
SRC = os.path.join(ROOT, NAME + "_fbx", NAME + "_fbx", NAME)
OUT = "SM_CaptureZone_" + PART.capitalize()
GAIN = np.array([1.38, 1.50, 1.38])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC + ".fbx")
ob = next(o for o in bpy.data.objects if o.type == 'MESH'); me = ob.data
m = ob.matrix_world.copy(); ob.parent = None
if PART == "base":
    m = Matrix.Scale(0.96 / 1.907, 4) @ m
else:
    m = Matrix.Scale(0.27, 4) @ Matrix.Rotation(-math.pi / 2, 4, 'X') @ m          # stand -> lie, front up
me.transform(m); ob.matrix_world = Matrix.Identity(4)
import bmesh
bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
hidden = [f for f in bm.faces if f.normal.z < -0.6]                                # undersides are never seen
print("PX", PART, "faces", len(bm.faces), "hidden", len(hidden)); bm.free()
me.materials.clear(); ob.name = me.name = OUT
for o in list(bpy.data.objects):
    if o != ob: bpy.data.objects.remove(o)
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, "Environment", "Meshes", OUT + ".fbx"), use_selection=True, object_types={'MESH'},
    mesh_smooth_type='OFF', use_tspace=False, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    bake_space_transform=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
v = np.array([x.co for x in me.vertices]); print("PX", OUT, v.min(0).round(3), v.max(0).round(3), len(me.polygons))

def tex(suffix, size, out, grade=False, raw=False):
    im = bpy.data.images.load(SRC + suffix + ".png", check_existing=False)
    if raw: im.colorspace_settings.name = 'Non-Color'
    im.scale(size, size)
    if grade:
        a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(-1, 4)
        c = a[:, :3] * GAIN; k = 0.7
        a[:, :3] = np.where(c > k, k + (1 - k) * (1 - np.exp(-(c - k) / (1 - k))), c)        # soft shoulder for the light rims
        im.pixels.foreach_set(a.ravel())
    im.filepath_raw = os.path.join(ROOT, "Environment", "Textures", out + ".png"); im.file_format = 'PNG'; im.save(); print("PX", out)
if PART == "base":
    tex("", 1024, "T_CaptureZone_Base_Albedo", grade=True); tex("_normal", 1024, "T_CaptureZone_Base_Normal", raw=True)
else:
    tex("", 512, "T_CaptureZone_Star_Albedo")
