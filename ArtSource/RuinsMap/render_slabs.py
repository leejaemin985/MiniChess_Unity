import bpy, math
from mathutils import Vector, Euler

OUT = r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\ArtSource\RuinsMap\out"
sc = bpy.data.scenes["RS_Kit"]
cam = sc.camera
for cn in ("Kit", "Board", "Board3"):
    if cn in bpy.data.collections:
        bpy.data.collections[cn].hide_render = cn != "Board"
walls = [o for o in bpy.data.collections["Board"].objects if o.name.startswith("Wall_")]
for o in walls:
    o.hide_render = True
SHOTS = [
    ("k5_board_slabs", (3.0, 3.45, 0.0), 52, 0, 8.7, 50, 1080, 1000),
    ("k5_close_slabs", (3.0, 2.6, 0.0), 40, -22, 4.0, 50, 1400, 1000),
]
win = bpy.context.window_manager.windows[0]
for name, tgt, pitch, yaw, dist, fov, w, h in SHOTS:
    rot = Euler((math.radians(90 - pitch), 0.0, math.radians(yaw)), 'XYZ')
    cam.rotation_euler = rot
    cam.location = Vector(tgt) - (rot.to_matrix() @ Vector((0, 0, -1))) * dist
    cam.data.sensor_fit = 'HORIZONTAL'; cam.data.angle = math.radians(fov)
    sc.render.resolution_x = w; sc.render.resolution_y = h
    sc.render.filepath = OUT + "\\" + name + ".png"
    with bpy.context.temp_override(window=win, scene=sc):
        bpy.ops.render.render(write_still=True, scene=sc.name)
    print("rendered", name)
for o in walls:
    o.hide_render = False
