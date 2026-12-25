# Unity mesh and textures from a Meshy original that already has a game-ready triangle count.
# Run once per part: blender -b --factory-startup --python meshy_part.py -- Edge_Low
# Reads Meshy/{name}/{name}.fbx, .png, _normal.png, _roughness.png; the part before "_" is the folder under Assets/Art/Maps/RuinsMap.
# Mesh: Meshy size kept, pivot at the bottom centre, no embedded textures, one material slot M_{name}. Textures: 1024 px.
import bpy, os, sys, numpy as np
from mathutils import Matrix
HERE = os.path.dirname(os.path.abspath(__file__))
NAME = sys.argv[sys.argv.index("--") + 1]
SRC = os.path.join(HERE, "Meshy", NAME, NAME)
DST = os.environ.get("RUINS_PART_OUT") or os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Maps", "RuinsMap", NAME.split("_")[0]))
for d in ("Meshes", "Textures"): os.makedirs(os.path.join(DST, d), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC + ".fbx")
ob = next(o for o in bpy.data.objects if o.type == 'MESH'); me = ob.data
m = ob.matrix_world.copy(); ob.parent = None; me.transform(m); ob.matrix_world = Matrix.Identity(4)
v = np.array([x.co for x in me.vertices]); lo, hi = v.min(0), v.max(0)
me.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
for o in list(bpy.data.objects):
    if o != ob: bpy.data.objects.remove(o)
me.materials.clear(); me.materials.append(bpy.data.materials.new("M_" + NAME)); ob.name = me.name = "SM_" + NAME
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(DST, "Meshes", "SM_" + NAME + ".fbx"), use_selection=True, object_types={'MESH'},
    mesh_smooth_type='OFF', use_tspace=False, axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    bake_space_transform=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False)
me.calc_loop_triangles(); print("PX", NAME, "size", (hi - lo).round(3), "tris", len(me.loop_triangles))

for suffix, out in (("", "Albedo"), ("_normal", "Normal"), ("_roughness", "Roughness")):
    im = bpy.data.images.load(SRC + suffix + ".png", check_existing=False)
    if suffix: im.colorspace_settings.name = 'Non-Color'
    print("PX", out, tuple(im.size)); im.scale(1024, 1024)
    im.filepath_raw = os.path.join(DST, "Textures", "T_%s_%s.png" % (NAME, out)); im.file_format = 'PNG'; im.save()
