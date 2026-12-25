# Export the 15 kit slabs as one FBX each for Unity (Y-up, 1 unit = 1 m, no root rotation, vertex colours raw).
import bpy, os
DST = os.environ.get("RUINS_FBX_OUT") or r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\Assets\Art\Environment\Meshes\RuinsSlab"
os.makedirs(DST, exist_ok=True)
sc = bpy.data.scenes["RS_Kit"]; vl = sc.view_layers[0]
win = bpy.context.window_manager.windows[0]
names = [f"SM_RuinsSlab_{i:02d}" for i in range(1, 16)]
out = []
for n in names:
    ob = bpy.data.objects[n]
    ob.data.name = n
    loc = ob.location.copy()
    ob.location = (0, 0, 0)
    for o in vl.objects:
        o.select_set(False)
    ob.select_set(True); vl.objects.active = ob
    path = os.path.join(DST, n + ".fbx")
    with bpy.context.temp_override(window=win, scene=sc, view_layer=vl, active_object=ob, selected_objects=[ob]):
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
                                 mesh_smooth_type='OFF', use_tspace=False, colors_type='LINEAR', prioritize_active_color=True,
                                 axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                                 bake_space_transform=True, add_leaf_bones=False, bake_anim=False, use_custom_props=False,
                                 path_mode='AUTO', embed_textures=False)
    ob.location = loc
    me = ob.data
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    out.append(f"{n} v={len(me.vertices)} tris={sum(len(p.vertices) - 2 for p in me.polygons)} "
               f"x[{min(xs):.3f},{max(xs):.3f}] y[{min(ys):.3f},{max(ys):.3f}] z[{min(zs):.3f},{max(zs):.3f}] {os.path.getsize(path)//1024}KB")
print("\n".join(out))
