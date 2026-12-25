# Shared helpers for the RS_Kit board kit (exec'd by kit.py / walls.py into their globals).
# Caller sets: sc, vl, C_CUT, C_WORK, C_KIT before calling the builders; materials are created here.
import bpy, bmesh, math, random, time
from mathutils import Vector, Euler, Matrix, noise
from mathutils.bvhtree import BVHTree

def coll(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or sc.collection).children.link(c)
    return c

def coll_get(name):
    c = bpy.data.collections.get(name)
    if c is None or name not in [x.name for x in sc.collection.children_recursive]:
        c = coll(name)
    return c

def lin(hexs):
    hexs = hexs.lstrip('#')
    out = []
    for i in (0, 2, 4):
        c = int(hexs[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (out[0], out[1], out[2], 1.0)

def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- material (approximates StoneSurface's use of the vertex colours)
def S(coll_, ident):
    for s in coll_:
        if s.identifier == ident:
            return s
    raise KeyError(ident + " not in " + ",".join(x.identifier for x in coll_))

def mat_kit():
    m = bpy.data.materials.get("M_RS_KitStone") or bpy.data.materials.new("M_RS_KitStone")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear(); L = nt.links

    def put(sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            L.new(v, sock)
        else:
            sock.default_value = v

    def mix(a, b, f, blend='MIX'):
        n = nt.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = blend
        put(S(n.inputs, 'Factor_Float'), f); put(S(n.inputs, 'A_Color'), a); put(S(n.inputs, 'B_Color'), b)
        return S(n.outputs, 'Result_Color')

    def op(o, a, b, c=None):
        n = nt.nodes.new('ShaderNodeMath'); n.operation = o
        put(n.inputs[0], a); put(n.inputs[1], b)
        if c is not None:
            put(n.inputs[2], c)
        return n.outputs[0]

    def scale(c, k):
        n = nt.nodes.new('ShaderNodeVectorMath'); n.operation = 'SCALE'
        put(n.inputs[0], c); put(S(n.inputs, 'Scale'), k)
        return n.outputs[0]

    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled'); bsdf.inputs['Roughness'].default_value = 0.88
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3.0; nz.inputs['Detail'].default_value = 5.0
    L.new(geo.outputs['Position'], nz.inputs['Vector'])
    ramp = nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position = 0.35; ramp.color_ramp.elements[0].color = lin('#6F6862')
    ramp.color_ramp.elements[1].position = 0.70; ramp.color_ramp.elements[1].color = lin('#8E847B')
    L.new(nz.outputs['Fac'], ramp.inputs['Fac'])
    info = nt.nodes.new('ShaderNodeObjectInfo')
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = "Col"
    sep = nt.nodes.new('ShaderNodeSeparateColor'); L.new(vc.outputs['Color'], sep.inputs['Color'])
    R, G, B = sep.outputs['Red'], sep.outputs['Green'], sep.outputs['Blue']
    A = vc.outputs['Alpha']

    base = scale(ramp.outputs['Color'], op('MULTIPLY_ADD', info.outputs['Random'], 0.22, 0.89))   # per cell, like the shader's cell hash
    base = mix(base, scale(base, 1.15), op('MULTIPLY', R, 0.45))                                 # edge wear
    base = mix(base, lin('#776E66'), G)                                                           # fresh stone
    base = mix(base, scale(base, 0.45), op('MULTIPLY', op('MINIMUM', B, 1.0), 0.65))              # dirt
    base = scale(base, op('MULTIPLY_ADD', A, 0.25, 0.75))                                         # piece brightness
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = 0.12
    base = mix(base, ao.outputs['AO'], 0.35, 'MULTIPLY')
    L.new(base, bsdf.inputs['Base Color'])
    L.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m

def mat_flat(name, hexs, rough=0.95, emit=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = lin(hexs)
    bsdf.inputs['Roughness'].default_value = rough
    if emit > 0:
        bsdf.inputs['Emission Color'].default_value = lin(hexs)
        bsdf.inputs['Emission Strength'].default_value = emit
    return m

M_KIT = mat_kit()
M_MOSS = mat_flat("M_RS_MossBed", '#3B3F31')
M_LABEL = mat_flat("M_RS_Label", '#F2EEE6', 0.5, 1.5)

# ---------------------------------------------------------------- mesh helpers
def applied(ob):
    vl.update()
    dg = vl.depsgraph
    return bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)

def tri_count(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)

def prism(name, poly, z0, z1):
    cx = sum(p[0] for p in poly) / len(poly); cy = sum(p[1] for p in poly) / len(poly)
    bm = bmesh.new()
    vb = [bm.verts.new((x - cx, y - cy, z0)) for x, y in poly]
    vt = [bm.verts.new((x - cx, y - cy, z1)) for x, y in poly]
    bm.faces.new(vb[::-1]); bm.faces.new(vt)
    n = len(poly)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((vb[i], vb[j], vt[j], vt[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); C_WORK.objects.link(ob)
    ob.location = (cx, cy, 0.0)
    return ob

def box(name, size, loc, rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); C_WORK.objects.link(ob)
    ob.location = loc; ob.rotation_euler = rot
    return ob

def cutter(loc, s, rot):
    me = bpy.data.meshes.new("cut")
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector((s, s * random.uniform(0.7, 1.3), s)), verts=bm.verts)
    bm.to_mesh(me); bm.free()
    c = bpy.data.objects.new("cut", me); C_CUT.objects.link(c)
    c.location = loc; c.rotation_euler = rot
    c.display_type = 'WIRE'; c.hide_render = True
    return c

def finish_stone(ob, cutters=(), bevel=0.032, voxel=0.009, smooth_=(0.5, 2), disp=(0.006, 0.0035), tris=1600):
    """Chips (boolean) -> chunky bevel -> voxel remesh -> smooth -> noise along normals -> decimate."""
    for c in cutters:
        m = ob.modifiers.new("cut", 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.object = c; m.solver = 'EXACT'
    b = ob.modifiers.new("bev", 'BEVEL'); b.width = bevel; b.segments = 3; b.profile = 0.5
    b.limit_method = 'ANGLE'; b.angle_limit = math.radians(35); b.use_clamp_overlap = True
    r = ob.modifiers.new("rm", 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = voxel
    s = ob.modifiers.new("sm", 'SMOOTH'); s.factor = smooth_[0]; s.iterations = smooth_[1]
    me = applied(ob)
    old = ob.data; ob.modifiers.clear(); ob.data = me; bpy.data.meshes.remove(old)
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    off = Vector((random.uniform(0, 90), random.uniform(0, 90), random.uniform(0, 90)))
    loc = ob.location.copy()
    for v in bm.verts:
        p = v.co + loc
        d = noise.noise(p * 1.7 + off) * disp[0] + noise.noise(p * 7.5 + off) * disp[1]
        v.co += v.normal * d
    bm.to_mesh(me); bm.free()
    tc = tri_count(me)
    if tc > tris:
        dm = ob.modifiers.new("dec", 'DECIMATE'); dm.ratio = tris / tc
        me2 = applied(ob); ob.modifiers.clear(); ob.data = me2; bpy.data.meshes.remove(me)
    for c in cutters:
        bpy.data.objects.remove(c, do_unlink=True)
    return ob

def rock_cutter(loc, s, rot):
    """Faceted lump (jittered icosphere): a boolean bite with several sharp fracture planes."""
    me = bpy.data.meshes.new("cut")
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.5)
    off = Vector((random.uniform(0, 50), random.uniform(0, 50), random.uniform(0, 50)))
    for v in bm.verts:
        v.co *= 1.0 + 0.16 * noise.noise(v.co * 3.0 + off) + random.uniform(-0.05, 0.05)
    bmesh.ops.scale(bm, vec=Vector((s, s * random.uniform(0.7, 1.25), s * random.uniform(0.55, 0.85))), verts=bm.verts)
    bm.to_mesh(me); bm.free()
    c = bpy.data.objects.new("cut", me); C_CUT.objects.link(c)
    c.location = loc; c.rotation_euler = rot
    c.display_type = 'WIRE'; c.hide_render = True
    return c

def set_bevel_weights(ob, segs, crack_w=0.22):
    """Outer (worn) edges bevel fully; edges along a crack only a little, so a fresh break stays sharp."""
    me = ob.data; loc = ob.location
    bm = bmesh.new(); bm.from_mesh(me)
    lay = bm.edges.layers.float.get('bevel_weight_edge') or bm.edges.layers.float.new('bevel_weight_edge')
    crack_v = set()
    for e in bm.edges:
        a, b = e.verts
        if abs(a.co.z - b.co.z) < 1e-6:
            m = ((a.co.x + b.co.x) / 2 + loc.x, (a.co.y + b.co.y) / 2 + loc.y)
            c = bool(segs) and min(seg_dist(m, p, q) for p, q in segs) < 1e-4
            e[lay] = crack_w if c else SLAB_EDGE / SLAB_BEVEL
            if c:
                crack_v.update((round(v.co.x, 6), round(v.co.y, 6)) for v in (a, b))
    for e in bm.edges:
        a, b = e.verts
        if abs(a.co.z - b.co.z) >= 1e-6:
            e[lay] = crack_w if (round(a.co.x, 6), round(a.co.y, 6)) in crack_v else 1.0
    bm.to_mesh(me); bm.free()

def finish_slab(ob, poly, segs, chips, bevel, tris, voxel=0.008):
    """Slab piece: weighted bevel -> voxel remesh -> smooth -> surface noise + top undulation/dish -> decimate
    -> sharp faceted chips (boolean after the smoothing, so they stay crisp). Returns the chip face indices."""
    set_bevel_weights(ob, segs)
    b = ob.modifiers.new("bev", 'BEVEL'); b.width = bevel; b.segments = 3; b.profile = 0.5
    b.limit_method = 'WEIGHT'; b.use_clamp_overlap = True
    r = ob.modifiers.new("rm", 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = voxel
    s = ob.modifiers.new("sm", 'SMOOTH'); s.factor = 0.5; s.iterations = 2
    me = applied(ob)
    old = ob.data; ob.modifiers.clear(); ob.data = me; bpy.data.meshes.remove(old)
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    off = Vector((random.uniform(0, 90), random.uniform(0, 90), random.uniform(0, 90)))
    off2 = Vector((random.uniform(0, 90), random.uniform(0, 90), 0.0))
    loc = ob.location.copy()
    for v in bm.verts:
        p = v.co + loc
        n = v.normal.copy()
        v.co += n * (noise.noise(p * 1.7 + off) * 0.005 + noise.noise(p * 7.5 + off) * 0.003)
        up = smooth(0.55, 0.92, n.z)
        if up > 0.0:
            q = Vector((p.x, p.y, 0.0))
            dz = noise.noise(q * 1.8 + off2) * 0.006 + noise.noise(q * 5.5 + off2) * 0.002
            v.co.z += dz * up
    bm.to_mesh(me); bm.free()
    tc = tri_count(me)
    if tc > tris:
        dm = ob.modifiers.new("dec", 'DECIMATE'); dm.ratio = tris / tc
        me2 = applied(ob); ob.modifiers.clear(); ob.data = me2; bpy.data.meshes.remove(me)
    me = ob.data
    bvh = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    cuts = []
    n = len(poly); tries = 0
    while len(cuts) < chips and tries < 20:
        tries += 1
        e = random.randrange(n); a = poly[e]; bb = poly[(e + 1) % n]
        if math.hypot(bb[0] - a[0], bb[1] - a[1]) < 0.12:
            continue
        tt = random.uniform(0.05, 0.2)                     # small nicks near a corner, not bites mid-edge
        pt = lerp2(a, bb, tt if random.random() < 0.5 else 1.0 - tt)
        el = math.hypot(bb[0] - a[0], bb[1] - a[1]); nx, ny = (bb[1] - a[1]) / el, -(bb[0] - a[0]) / el   # outward for CCW
        cx, cy = sum(p[0] for p in poly) / n, sum(p[1] for p in poly) / n
        if (pt[0] + nx - cx) ** 2 + (pt[1] + ny - cy) ** 2 < (pt[0] - nx - cx) ** 2 + (pt[1] - ny - cy) ** 2:
            nx, ny = -nx, -ny
        k = random.uniform(0.0, 0.01)
        cuts.append(rock_cutter((pt[0] - nx * k, pt[1] - ny * k, random.uniform(0.005, 0.02)), random.uniform(0.08, 0.13),
                                (random.uniform(0, 3.1), random.uniform(0, 3.1), random.uniform(0, 3.1))))
    for c in cuts:
        m = ob.modifiers.new("cut", 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.object = c; m.solver = 'EXACT'
    if cuts:
        me2 = applied(ob); ob.modifiers.clear(); ob.data = me2; bpy.data.meshes.remove(me)
        for c in cuts:
            bpy.data.objects.remove(c, do_unlink=True)
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(me); bm.free(); me.update()
    chipf = set()
    if cuts:
        for p in me.polygons:
            hit = bvh.find_nearest(p.center)
            if hit[0] is not None and hit[3] > 0.0015:
                chipf.add(p.index)
    return chipf

def bake_transform(ob):
    """Move the object's transform into its mesh (world = cell-local coordinates)."""
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    ob.data.update()

# ---------------------------------------------------------------- 2D helpers
def lerp2(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)

def clampin(p, lim):
    return (max(-lim, min(lim, p[0])), max(-lim, min(lim, p[1])))

def seg_dist(p, a, b):
    ax, ay = b[0] - a[0], b[1] - a[1]
    l2 = ax * ax + ay * ay
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((p[0] - a[0]) * ax + (p[1] - a[1]) * ay) / l2))
    dx, dy = p[0] - (a[0] + ax * t), p[1] - (a[1] + ay * t)
    return math.hypot(dx, dy)

def inside(p, poly):
    c = False; n = len(poly)
    for i in range(n):
        a = poly[i]; b = poly[(i + 1) % n]
        if (a[1] > p[1]) != (b[1] > p[1]):
            x = a[0] + (p[1] - a[1]) * (b[0] - a[0]) / (b[1] - a[1])
            if p[0] < x:
                c = not c
    return c

def poly_area(p):
    return 0.5 * abs(sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p))))

# ---------------------------------------------------------------- slab pieces
H = 0.48            # footprint 0.96: narrow joints like the reference (was 0.47)
SLAB_T = 0.2
SLAB_BEVEL = 0.06   # radius of the corners seen from above
SLAB_EDGE = 0.03    # bevel of the top and bottom rim: tight like the reference, a wide one reads as part of the joint

def jag(C, P, lim):
    d = (P[0] - C[0], P[1] - C[1]); ln = math.hypot(*d) or 1.0
    perp = (-d[1] / ln, d[0] / ln)
    m = max(3, round(ln / 0.075))                            # short uneven steps, like a real break
    out = []; side = random.choice([-1, 1]); drift = 0.0
    for i in range(1, m + 1):
        b = lerp2(C, P, (i + random.uniform(-0.28, 0.28)) / (m + 1))
        side = -side if random.random() < 0.7 else side
        drift = drift * 0.6 + random.uniform(-0.014, 0.014)
        j = drift + side * random.uniform(0.004, 0.020)
        out.append(clampin((b[0] + perp[0] * j, b[1] + perp[1] * j), lim))
    return out

def star_split(sq, C, hits):
    """Split a CCW convex polygon by jagged rays from interior point C to boundary hits [(edge, t)] on distinct edges.
    Returns (regions, crack segments)."""
    n = len(sq)
    hs = sorted(hits, key=lambda e: e[0] + e[1])
    pts = [lerp2(sq[e], sq[(e + 1) % n], t) for e, t in hs]
    paths = [jag(C, P, H - 0.02) for P in pts]
    regions = []
    for k in range(len(hs)):
        e0 = hs[k][0]; k1 = (k + 1) % len(hs); e1 = hs[k1][0]
        poly = [pts[k]]
        i = (e0 + 1) % n
        while True:
            poly.append(sq[i])
            if i == e1:
                break
            i = (i + 1) % n
        poly.append(pts[k1]); poly += list(reversed(paths[k1])); poly.append(C); poly += paths[k]
        regions.append(poly)
    segs = []
    for k in range(len(hs)):
        ray = [C] + paths[k] + [pts[k]]
        segs += [(ray[i], ray[i + 1]) for i in range(len(ray) - 1)]
    return regions, segs

def chamfer_square(h, count):
    corners = [(-h, -h), (h, -h), (h, h), (-h, h)]
    knock = set(random.sample(range(4), count))
    poly = []
    for i, c in enumerate(corners):
        if i in knock:
            a = random.uniform(0.045, 0.095)
            prev = corners[i - 1]; nxt = corners[(i + 1) % 4]
            poly.append(lerp2(c, prev, a / (2 * h))); poly.append(lerp2(c, nxt, a / (2 * h)))
        else:
            poly.append(c)
    return poly

def top_chips(poly, count, ztop=0.0):
    cuts = []
    n = len(poly)
    tries = 0
    while len(cuts) < count and tries < 20:
        tries += 1
        e = random.randrange(n); a = poly[e]; b = poly[(e + 1) % n]
        if math.hypot(b[0] - a[0], b[1] - a[1]) < 0.12:
            continue
        p = lerp2(a, b, random.uniform(0.15, 0.85))
        s = random.uniform(0.08, 0.15)
        cuts.append(cutter((p[0], p[1], ztop + random.uniform(-0.005, 0.012)), s,
                           (random.uniform(0, 3.1), random.uniform(0, 3.1), random.uniform(0, 3.1))))
    return cuts

def paint_slab(ob, poly, segs, bright):
    """Vertex colours of a finished, untilted slab piece (poly and segs in cell-local xy)."""
    me = ob.data; loc = ob.location.copy()
    n = len(poly); cols = []
    for v in me.vertices:
        p = v.co + loc; nz = v.normal.z; q = (p.x, p.y)
        d_out = min(seg_dist(q, poly[i], poly[(i + 1) % n]) for i in range(n))
        depth = -p.z
        r_top = 1.0 - smooth(0.0, SLAB_EDGE * 1.6, d_out)
        r_side = 0.6 - 0.4 * max(0.0, min(1.0, depth / SLAB_T))
        R = r_side + (r_top - r_side) * smooth(0.15, 0.65, nz)
        G = 0.0
        if inside(q, poly):
            G = smooth(SLAB_BEVEL * 0.5, SLAB_BEVEL * 0.85, min(d_out, max(depth, 0.0), SLAB_T - depth))
        if segs and abs(nz) < 0.75:
            dc = min(seg_dist(q, a, b) for a, b in segs)
            G = max(G, 0.8 * (1.0 - smooth(0.006, 0.02, dc)))
        Bd = smooth(0.05, SLAB_T, depth) * (1.0 - smooth(0.4, 0.8, nz))
        cols.append([R, G, Bd, bright])
    return cols

def paint_box(ob, half, bright):
    """Vertex colours of a finished block in its own frame (mesh is centred on the box). B is filled in after baking."""
    hx, hy, hz = half; cols = []
    for v in ob.data.vertices:
        x, y, z = v.co
        d = sorted([hx - abs(x), hy - abs(y), hz - abs(z)])
        R = 1.0 - smooth(0.0, 0.05, max(d[1], 0.0))
        G = smooth(0.014, 0.03, d[0]) if d[0] > -0.004 else 0.0
        cols.append([R, G, 0.0, bright])
    return cols

# ---------------------------------------------------------------- ambient occlusion -> cavity
def hemi_dirs(n=16):
    out = []
    for i in range(n):
        u = (i + 0.5) / n; r = math.sqrt(u); ph = i * 2.399963
        out.append(Vector((r * math.cos(ph), r * math.sin(ph), math.sqrt(1 - u))))
    return out

DIRS = hemi_dirs()

def box_geo(cx, cy, sx, sy, z0, z1, base):
    v = [(cx + dx * sx / 2, cy + dy * sy / 2, z) for z in (z0, z1) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return [Vector(p) for p in v], [tuple(base + i for i in q) for q in f]

def cavity(verts, faces, normals, occluders, maxd):
    av = list(verts); af = list(faces)
    for ov, of in occluders:
        b = len(av); av += ov; af += [tuple(b + i for i in q) for q in of]
    bvh = BVHTree.FromPolygons(av, af)
    out = []
    for co, n in zip(verts, normals):
        q = n.to_track_quat('Z', 'Y')
        o = co + n * 0.003
        h = 0.0
        for d in DIRS:
            hit = bvh.ray_cast(o, q @ d, maxd)
            if hit[0] is not None:
                h += 1.0 - hit[3] / maxd * 0.6
        out.append(h / len(DIRS))
    return out

def neighbour_occluders():
    occ = []
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
        occ.append(box_geo(dx, dy, 2 * H, 2 * H, -SLAB_T, 0.0, 0))
    occ.append(box_geo(0, 0, 3.4, 3.4, -0.26, -0.045, 0))   # bed under the board
    return occ

def ground_occluders():
    return [box_geo(0, 0, 2.6, 2.6, -0.2, 0.0, 0)]

def join(name, parts, occluders, dirt_from_height=False, maxd=0.1):
    """parts: [(object, colours)] with transforms baked. Builds one mesh with Col (point colour) and UVMap, removes the parts."""
    verts, faces, cols, chip = [], [], [], {}                   # chip: face index -> class (F_CHIP, F_LIP, F_CRACK)
    for part in parts:
        ob, c = part[0], part[1]
        off = len(verts); foff = len(faces)
        verts += [v.co.copy() for v in ob.data.vertices]
        faces += [tuple(off + i for i in p.vertices) for p in ob.data.polygons]
        cols += c
        if len(part) > 2:
            fc = part[2] if isinstance(part[2], dict) else dict.fromkeys(part[2], F_CHIP)
            chip.update((foff + i, c_) for i, c_ in fc.items())
    for part in parts:
        ob = part[0]
        me = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces); me.update()
    me.polygons.foreach_set('use_smooth', [i not in chip for i in range(len(me.polygons))])
    me.update()
    normals = [v.normal.copy() for v in me.vertices]
    cav = cavity(verts, faces, normals, occluders, maxd)
    for i, c in enumerate(cols):
        b = c[2]
        if dirt_from_height:
            b = (1.0 - smooth(0.0, 0.28, verts[i].z)) * 0.8
        c[2] = max(b, smooth(0.12, 0.55, cav[i]) * 0.9)
    attr = me.color_attributes.new("Col", 'FLOAT_COLOR', 'CORNER')
    for poly in me.polygons:
        cls = chip.get(poly.index, 0)
        for li in poly.loop_indices:
            c = cols[me.loops[li].vertex_index]
            if cls == F_CHIP:
                c = (c[0], max(c[1], 0.9), c[2], c[3])
            elif cls == F_LIP:
                c = (1.0, 0.0, 0.0, c[3])                    # light broken lip beside the crack
            elif cls == F_CRACK:
                c = (0.0, 0.0, 1.0, 0.0)                     # inside of the crack: dirt, darkest piece brightness
            attr.data[li].color = c
    me.color_attributes.active_color = attr
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        nx, ny, nz = (abs(x) for x in poly.normal)
        for li in poly.loop_indices:
            co = verts[me.loops[li].vertex_index]
            if nz >= nx and nz >= ny:
                uvl.data[li].uv = (co.x + 0.5, co.y + 0.5)
            elif nx >= ny:
                uvl.data[li].uv = (co.y + 0.5, co.z)
            else:
                uvl.data[li].uv = (co.x + 0.5, co.z)
    me.materials.append(M_KIT)
    ob = bpy.data.objects.new(name, me); C_KIT.objects.link(ob)
    # Face-area weighted normals: the big flat top keeps a flat normal right up to the bevel (no pillow gradient
    # across the large decimated triangles); chip faces are flat-shaded, so their rims stay sharp.
    wn = ob.modifiers.new("wn", 'WEIGHTED_NORMAL'); wn.mode = 'FACE_AREA'; wn.weight = 50; wn.keep_sharp = True
    me2 = applied(ob); ob.modifiers.clear(); ob.data = me2
    bpy.data.meshes.remove(me); me2.name = name
    return ob

# ---------------------------------------------------------------- cracks cut into a slab (real grooves, not texture)
F_CHIP, F_LIP, F_CRACK = 1, 2, 3        # face classes, carried through the booleans as material slots
CLASS_MATS = [bpy.data.materials.get(n) or bpy.data.materials.new(n) for n in ("RS_c0", "RS_c1", "RS_c2", "RS_c3")]

def crack_walk(p, ang, length, w):
    """Jagged tapering polyline from p: [(x, y, width)]."""
    pts = [(p[0], p[1], w)]; run = 0.0; side = random.choice([-1, 1]); a = ang
    while run < length:
        s = random.uniform(0.028, 0.075); side = -side if random.random() < 0.75 else side
        a2 = a + side * random.uniform(0.08, 0.50)
        p = (p[0] + s * math.cos(a2), p[1] + s * math.sin(a2)); run += s
        a += random.uniform(-0.10, 0.10)
        pts.append((p[0], p[1], max(0.0045, w * (1 - min(1.0, run / length)) ** 0.6)))
    return pts

def edge_crack(e, t, length, w=0.016, fork=0.0, turn=0.0):
    """A crack that enters from slab edge e (0 = -y, 1 = +x, 2 = +y, 3 = -x) at t and dies out inside; optional fork."""
    sq = [(-H, -H), (H, -H), (H, H), (-H, H)]
    q = lerp2(sq[e], sq[(e + 1) % 4], t); inw = math.pi / 2 + e * math.pi / 2
    d = (math.cos(inw), math.sin(inw))
    start = (q[0] - d[0] * 0.03, q[1] - d[1] * 0.03)
    main = crack_walk((q[0] + d[0] * 0.012, q[1] + d[1] * 0.012), inw + turn, length, w)
    out = [[(start[0], start[1], w * 1.25)] + main]
    if fork > 0:
        i = max(2, int(len(main) * random.uniform(0.35, 0.55)))
        a, b = main[i - 1], main[i]
        ang = math.atan2(b[1] - a[1], b[0] - a[0]) + random.choice([-1, 1]) * random.uniform(0.7, 1.1)
        out.append(crack_walk((b[0], b[1]), ang, fork, b[2] * 0.85))
    return out

def loft(sections, cls):
    """Closed mesh through equal-sized cross sections, every face tagged with a class."""
    n = len(sections[0]); bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in s] for s in sections]
    for a, b in zip(vs, vs[1:]):
        for i in range(n):
            j = (i + 1) % n
            q = (a[i], a[j], b[j], b[i])
            bm.faces.new(q[:3]); bm.faces.new((q[0], q[2], q[3]))
    bm.faces.new(vs[0][::-1]); bm.faces.new(vs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.material_index = cls
    me = bpy.data.meshes.new("crk"); bm.to_mesh(me); bm.free()
    for m in CLASS_MATS:
        me.materials.append(m)
    ob = bpy.data.objects.new("crk", me); C_CUT.objects.link(ob); ob.hide_render = True
    return ob

def cut_ok(me, before):
    """The cut mesh is closed, lost only a little volume and has not grown (no leftover cutter)."""
    bm = bmesh.new(); bm.from_mesh(me)
    closed = all(len(e.link_faces) == 2 for e in bm.edges); bm.free()
    def ext(m, f):
        return [f(v.co[i] for v in m.vertices) for i in range(3)]
    same = all(abs(a - b) < 0.004 for f in (min, max) for a, b in zip(ext(me, f), ext(before, f)))
    return closed and same and 0.96 < mesh_volume(me) / mesh_volume(before) < 0.9999

def mesh_volume(me):
    bm = bmesh.new(); bm.from_mesh(me); v = bm.calc_volume(); bm.free()
    return v

def cut_cracks(ob, chipf, lines):
    """Cut each line twice: a shallow uneven V (the light broken lip), then a steep narrow slot (the dark crack).
    Returns {face index: class}. The object's location is the only transform at this point."""
    me = ob.data; loc = ob.location.copy()
    me.materials.clear()
    for m in CLASS_MATS:
        me.materials.append(m)
    for p in me.polygons:
        p.material_index = F_CHIP if p.index in chipf else 0
    bvh = BVHTree.FromPolygons([v.co + loc for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    lips, slots = [], []
    for ln in lines:
        zs = []
        for x, y, w in ln:
            hit = bvh.ray_cast(Vector((x, y, 0.5)), Vector((0, 0, -1)))
            zs.append(hit[0].z if hit[0] is not None else -SLAB_BEVEL)
        ls, ss = [], []; total = max(1, len(ln) - 1)
        for i, (x, y, w) in enumerate(ln):
            a = ln[max(0, i - 1)]; b = ln[min(len(ln) - 1, i + 1)]
            dx, dy = b[0] - a[0], b[1] - a[1]; l = math.hypot(dx, dy); nx, ny = -dy / l, dx / l
            z = zs[i]; fade = 1 - i / total; hw = w / 2
            hw *= random.uniform(0.75, 1.3)
            left = hw + (0.003 + 0.008 * random.random() ** 2) * fade + 0.001
            right = hw + (0.003 + 0.008 * random.random() ** 2) * fade + 0.001
            dep = 0.55 * (left + right) / 2
            up = 0.012; k = 1 + up / dep
            P = lambda o, zz: Vector((x + nx * o, y + ny * o, zz))
            ls.append([P(-right * k, z + up), P(left * k, z + up), P(0, z - dep)])
            deep = 0.014 + 0.07 * fade if i else 0.12
            ss.append([P(-hw, z + 0.03), P(hw, z + 0.03), P(hw * 0.45, z - deep), P(-hw * 0.45, z - deep)])
        lips.append(loft(ls, F_LIP)); slots.append(loft(ss, F_CRACK))
    for c in lips + slots:
        c.location = -loc
        c.data.transform(Matrix.Translation(-loc)); c.location = loc      # same local frame as the piece
        m = ob.modifiers.new("crk", 'BOOLEAN'); m.operation = 'DIFFERENCE'; m.object = c; m.solver = 'EXACT'; m.use_self = True
    me2 = applied(ob); ob.modifiers.clear(); ob.data = me2; bpy.data.meshes.remove(me)
    for c in lips + slots:
        bpy.data.objects.remove(c, do_unlink=True)
    bm = bmesh.new(); bm.from_mesh(me2)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3], quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(me2); bm.free(); me2.update()
    return {p.index: p.material_index for p in me2.polygons if p.material_index}

# ---------------------------------------------------------------- slab variants
def make_slab(name, kind, seed, chamfers=1, chips=2, step=2, cracks=()):
    random.seed(seed)
    parts = []
    if kind == 'whole':
        poly = chamfer_square(H, chamfers)
        ob = prism(name + "_p", poly, -SLAB_T, 0.0)
        chipf = finish_slab(ob, poly, [], chips, SLAB_BEVEL, 1600)
        if cracks:
            # The boolean can fail and leave only a fragment: check the result, redraw the cracks and cut again.
            keep = ob.data.copy()
            for _ in range(40):
                classes = cut_cracks(ob, chipf, [l for c in cracks for l in edge_crack(**c)])
                if cut_ok(ob.data, keep) and F_CRACK in classes.values():
                    break
                bad = ob.data; ob.data = keep.copy(); bpy.data.meshes.remove(bad)
            else:
                raise RuntimeError(name + ": crack boolean failed")
            bpy.data.meshes.remove(keep); chipf = classes
        cols = paint_slab(ob, poly, [], random.uniform(0.93, 1.0))
        bake_transform(ob)
        mz = max(v.co.z for v in ob.data.vertices)
        ob.data.transform(Matrix.Translation((0, 0, 0.003 - mz)))
        parts.append((ob, cols, chipf))
    else:
        sq = [(-H, -H), (H, -H), (H, H), (-H, H)]
        if kind == 'through':
            e0 = random.randrange(4); e1 = (e0 + step) % 4
            C = (random.uniform(-0.12, 0.12), random.uniform(-0.12, 0.12))
            hits = [(e0, random.uniform(0.3, 0.7)), (e1, random.uniform(0.3, 0.7))]
        elif kind == 'corner':
            e0 = random.randrange(4); e1 = (e0 + 1) % 4
            C = (sq[e1][0] * 0.5, sq[e1][1] * 0.5)
            hits = [(e0, random.uniform(0.55, 0.78)), (e1, random.uniform(0.22, 0.45))]
        else:
            es = random.sample(range(4), 3)
            C = (random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15))
            hits = [(e, random.uniform(0.3, 0.7)) for e in es]
        regions, segs = star_split(sq, C, hits)
        for i, r in enumerate(regions):
            ob = prism(f"{name}_p{i}", r, -SLAB_T, 0.0)
            small = poly_area(r) < 0.12
            chipf = finish_slab(ob, r, segs, 1 if random.random() < 0.2 else 0, SLAB_BEVEL * 0.85, 1000 if small else 1400)
            cols = paint_slab(ob, r, segs, random.uniform(0.82, 1.0))
            v = Vector((ob.location.x - C[0], ob.location.y - C[1], 0))
            if v.length > 1e-4:
                v.normalize()
            ob.location += v * random.uniform(0.004, 0.007)       # a crack, not rubble: pieces barely apart
            k = 1.6 if small else 1.0
            ob.rotation_euler = (math.radians(random.uniform(-0.6, 0.6) * k), math.radians(random.uniform(-0.6, 0.6) * k),
                                 math.radians(random.uniform(-0.8, 0.8)))
            bake_transform(ob)
            mz = max(vv.co.z for vv in ob.data.vertices)
            ob.data.transform(Matrix.Translation((0, 0, -0.001 - mz - random.uniform(0.0, 0.004) * k)))
            parts.append((ob, cols, chipf))
    return join(name, parts, neighbour_occluders())

# ---------------------------------------------------------------- obstacle variants (ruined wall block)
def make_obstacle(name, seed, height=0.9, foot=0.85):
    random.seed(seed)
    parts = []
    hf = foot / 2
    hs = [0.27] + [random.uniform(0.19, 0.24) for _ in range(3)]
    k = height / sum(hs); hs = [v * k for v in hs]
    ang = random.uniform(0, math.tau); dx, dy = math.cos(ang), math.sin(ang)
    noff = Vector((random.uniform(0, 50), random.uniform(0, 50), 0))
    jt = 0.011
    z = 0.0
    removed = []

    def add(ob, half, bright):
        cols = paint_box(ob, half, bright)
        bake_transform(ob)
        parts.append((ob, cols))

    for c, h in enumerate(hs):
        lim = hf - 0.012 * c
        along_x = (c % 2 == 0)
        edges = [-lim]
        while edges[-1] < lim - 0.001:
            ln = random.uniform(0.22, 0.48)
            if lim - (edges[-1] + ln) < 0.16:
                ln = lim - edges[-1]
            edges.append(min(lim, edges[-1] + ln))
        r = random.uniform(-0.08, 0.08)
        rows = [(-lim, lim)] if (c % 2 == 1 and random.random() < 0.5) else [(-lim, r), (r, lim)]
        for i in range(len(edges) - 1):
            for (b0, b1) in rows:
                a0, a1 = edges[i], edges[i + 1]
                x0, x1, y0, y1 = (a0, a1, b0, b1) if along_x else (b0, b1, a0, a1)
                mx, my = (x0 + x1) / 2, (y0 + y1) / 2
                t = ((mx * dx + my * dy) / hf + 1) / 2
                zc = height * (1.0 - 0.5 * t) + 0.07 * noise.noise(Vector((mx * 4, my * 4, 0)) + noff)
                if c > 0 and z + h > zc + 0.03:
                    removed.append((x1 - x0, y1 - y0, h))
                    continue
                sx = x1 - x0 - jt * 2 + random.uniform(-0.015, 0.008)
                sy = y1 - y0 - jt * 2 + random.uniform(-0.015, 0.008)
                sz = h - jt + random.uniform(-0.02, 0.0)
                loc = (mx + random.uniform(-0.008, 0.008), my + random.uniform(-0.008, 0.008), z + sz / 2)
                ob = box(f"{name}_c{c}_{i}", (sx, sy, sz), loc)
                cuts = []
                for _ in range(random.randint(1, 3)):
                    cuts.append(cutter((loc[0] + random.choice([-1, 1]) * sx / 2, loc[1] + random.choice([-1, 1]) * sy / 2,
                                        loc[2] + random.choice([-1, 1]) * sz / 2), random.uniform(0.05, 0.11),
                                       (random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3))))
                finish_stone(ob, cuts, bevel=0.026, voxel=0.007, disp=(0.005, 0.003), tris=450)
                ob.rotation_euler = (math.radians(random.uniform(-1.2, 1.2)), math.radians(random.uniform(-1.2, 1.2)),
                                     math.radians(random.uniform(-2.0, 2.0)))
                add(ob, (sx / 2, sy / 2, sz / 2), random.uniform(0.8, 1.0))
        z += h
    removed.sort(key=lambda v: -v[0] * v[1])
    for i, (sx, sy, h) in enumerate(removed[:2]):
        a = ang + random.uniform(-0.6, 0.6); d = hf - 0.05
        size = (min(sx, 0.34) * 0.85, min(sy, 0.34) * 0.85, h * 0.85)
        ob = box(f"{name}_fallen{i}", size, (math.cos(a) * d, math.sin(a) * d, h * 0.3),
                 (math.radians(random.uniform(-18, 18)), math.radians(random.uniform(-18, 18)), random.uniform(0, 3)))
        finish_stone(ob, [], bevel=0.026, voxel=0.007, disp=(0.005, 0.003), tris=380)
        add(ob, (size[0] / 2, size[1] / 2, size[2] / 2), random.uniform(0.75, 0.95))
    for i in range(7):
        a = ang + random.uniform(-1.4, 1.4); d = hf + random.uniform(-0.04, 0.03)
        s = random.uniform(0.045, 0.1)
        size = (s, s * random.uniform(0.6, 1.2), s * random.uniform(0.5, 0.9))
        ob = box(f"{name}_rubble{i}", size, (math.cos(a) * d, math.sin(a) * d, s * 0.15),
                 (random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3)))
        finish_stone(ob, [], bevel=0.018, voxel=0.005, disp=(0.004, 0.002), tris=120)
        add(ob, (size[0] / 2, size[1] / 2, size[2] / 2), random.uniform(0.75, 0.95))
    return join(name, parts, ground_occluders(), dirt_from_height=True, maxd=0.12)

