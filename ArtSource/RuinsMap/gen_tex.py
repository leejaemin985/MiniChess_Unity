# Tileable stone texture set for StoneSurface (T_RuinsStone_*), 1024 px.
# Run without touching an open Blender:  blender -b --python gen_tex.py   (or: node bl.js gen_tex.py)
# Optional environment variable RUINS_TEX_OUT: write somewhere else than Assets/Art/Maps/RuinsMap/Floor/Textures.
#
# The shader samples uv * _Tiling (0.7) with top uv = cell-local metres, so one tile = 1.43 m and a slab shows about 700 px.
# In the game a cell is only ~140 px on screen: the stone reads through smooth faces, cracks cut into the mesh and the light rim on the slab edge
# (vertex colour R x _EdgeColor in the material), not through fine roughness.
#   Albedo (sRGB): light warm grey with soft painted patches. Cracks are geometry, not texture.
#   Normal (OpenGL, +Y = +v): soft waviness, chips.
#   Mask (linear): R = unused (0; was drawn cracks), G = cavity, B = smoothness / chip variation,
#                  A = moss blotches (same value distribution as the old T_Stone_Mask).
import bpy, numpy as np, os

N = 1024
SEED = 20261226
TEX = r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\Assets\Art\Maps\RuinsMap\Floor\Textures"
OUT = os.environ.get("RUINS_TEX_OUT", TEX)
BASE = np.array([0.610, 0.565, 0.532])      # mean stone colour (sRGB)
rng = np.random.default_rng(SEED)

def load(name):
    im = bpy.data.images.load(os.path.join(TEX, name), check_existing=False)
    a = np.array(im.pixels[:], dtype=np.float32).reshape(im.size[1], im.size[0], 4)
    bpy.data.images.remove(im)
    return a

old_msk = load("T_Stone_Mask.png")

fx = np.fft.fftfreq(N)
FR = np.sqrt(fx[None, :] ** 2 + fx[:, None] ** 2); FR[0, 0] = 1e-9
yy, xx = np.meshgrid(np.arange(N, dtype=np.float64), np.arange(N, dtype=np.float64), indexing='ij')

def fbm(wl_min, wl_max, beta=1.0):
    """Periodic band-limited noise, wavelengths in px, std 1."""
    F = np.fft.fft2(rng.standard_normal((N, N)))
    lo, hi = 1.0 / wl_max, 1.0 / wl_min
    band = np.exp(-(np.log(FR / np.clip(FR, lo, hi))) ** 2 / 0.08)
    amp = FR ** (-beta) * band; amp[0, 0] = 0.0
    r = np.real(np.fft.ifft2(F * amp)); r -= r.mean(); r /= r.std() + 1e-12
    return r

def blur(a, s):
    return np.real(np.fft.ifft2(np.fft.fft2(a) * np.exp(-2 * (np.pi * FR * s) ** 2)))

def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def match(src, ref):
    q = np.sort(ref.ravel()); ranks = np.argsort(np.argsort(src.ravel()))
    return np.interp(ranks / (src.size - 1) * (q.size - 1), np.arange(q.size), q).reshape(src.shape)

def voronoi(count, warp, wl):
    """Periodic warped Voronoi: nearest two distances, index of the nearest point and the offset to it."""
    x = xx + warp * fbm(*wl); y = yy + warp * fbm(*wl)
    g = int(round(np.sqrt(count))); c = N / g
    py = (np.arange(g)[:, None] + rng.uniform(0.1, 0.9, (g, g))) * c
    px = (np.arange(g)[None, :] + rng.uniform(0.1, 0.9, (g, g))) * c
    d1 = np.full((N, N), 1e9); d2 = np.full((N, N), 1e9); idx = np.zeros((N, N), int); ox = np.zeros((N, N)); oy = np.zeros((N, N))
    for k, (a, b) in enumerate(zip(py.ravel(), px.ravel())):
        dy = (y - a + N / 2) % N - N / 2; dx = (x - b + N / 2) % N - N / 2
        d = np.hypot(dx, dy); near = d < d1
        d2 = np.where(near, d1, np.minimum(d2, d)); d1 = np.where(near, d, d1)
        idx = np.where(near, k, idx); ox = np.where(near, dx, ox); oy = np.where(near, dy, oy)
    return d1, d2, idx, ox, oy, g * g

ii = np.minimum(np.arange(N), N - np.arange(N)).astype(np.float64)
D = np.sqrt(ii[:, None] ** 2 + ii[None, :] ** 2)

def pits(count, radius, dmin, dmax, where):
    imp = np.zeros((N, N)); idx = rng.integers(0, N, size=(count * 4, 2))
    idx = idx[where[idx[:, 0], idx[:, 1]] > rng.uniform(0, 1, count * 4)][:count]
    np.add.at(imp, (idx[:, 0], idx[:, 1]), rng.uniform(dmin, dmax, size=len(idx)))
    k = np.clip(1.0 - (D / radius) ** 2, 0.0, None) ** 1.2
    return np.real(np.fft.ifft2(np.fft.fft2(imp) * np.fft.fft2(k)))

# ---------------------------------------------------------------- height (px units: slope 1 = 45 degrees)
# Reference (TILE DETAIL): the face is worn smooth, with a few bold cracks and small chipped flakes; no overall roughness.
grain = fbm(1.8, 5, 0.3)
swell = fbm(60, 260, 1.4)                                       # very soft waviness
where = smoothstep(0.55, 1.05, fbm(110, 340, 1.3))              # the few places where chips and cracks gather
layer = fbm(70, 260, 1.4) + 0.06 * fbm(12, 40, 0.9)
chipm = smoothstep(0.62, 0.66, layer) * where                   # thin flakes broken off the face
hair = np.zeros((N, N))                                         # no drawn cracks: they are cut into the slab meshes (kitlib.cut_cracks)
pit = pits(70, 4.0, 0.5, 1.2, 0.1 + 0.9 * where) + pits(12, 8.0, 0.8, 1.6, where)
h = 0.9 * swell + 0.05 * grain - 2.6 * blur(chipm, 0.9) - 4.0 * blur(hair, 1.0) - pit

gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
nrm = np.dstack([-gx, -gy, np.ones_like(h)])                    # rows run +v (Blender pixels start at the bottom)
nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)

# ---------------------------------------------------------------- albedo: soft painted patches, light lips beside cracks and chips
def brush(lo, hi):                                              # patches with a soft but visible edge, like brush strokes
    f = fbm(lo, hi, 1.3) + 0.12 * fbm(8, 30, 0.9)
    return 0.5 * np.tanh(2.2 * f) + 0.5 * np.tanh(5.0 * (f - 0.7))
p1 = brush(120, 420); p2 = brush(50, 170); mott = fbm(10, 45, 0.9)
crackd = blur(hair, 0.7); chipd = blur(chipm, 0.7)
lip = np.clip(blur(hair, 4.0) * 1.9 - 2.2 * crackd, 0, 1) + np.clip(blur(chipm, 3.0) - chipd, 0, 1) * 1.1
lip = np.clip(lip, 0, 1)
v = 1.0 + 0.065 * p1 + 0.045 * p2 + 0.018 * mott + 0.008 * grain
v *= (1 + 0.30 * lip) * (1 + 0.07 * chipd) * (1 - 0.62 * crackd) * (1 - 0.22 * np.clip(pit, 0, 1))
v /= v.mean()
hue = np.clip(0.7 * p2 + 0.5 * np.tanh(fbm(140, 520, 1.2)), -1, 1)   # tan <-> mauve grey
tint = np.dstack([1 + 0.010 * hue, 1 - 0.003 * hue, 1 - 0.020 * hue - 0.10 * crackd])
alb = np.clip(BASE * v[..., None] * tint, 0.0, 1.0)
rec = crackd; patch = p1

# ---------------------------------------------------------------- mask (linear)
cav = np.clip(0.75 * crackd + 0.2 * chipd + 0.4 * np.clip(pit, 0, 1), 0, 1)
smo = match(0.8 * lip + 0.35 * fbm(8, 60, 0.8) + 0.4 * patch - 1.5 * cav, old_msk[..., 2])
moss = match(fbm(35, 320, 1.0) , old_msk[..., 3])
crack = np.zeros((N, N))
msk = np.dstack([crack, cav, smo, moss])

# ---------------------------------------------------------------- save
def save(name, rgba, noncolor):
    img = bpy.data.images.new(name + "_out", N, N, alpha=True)
    img.colorspace_settings.name = 'Non-Color' if noncolor else 'sRGB'
    img.alpha_mode = 'CHANNEL_PACKED'
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = os.path.join(OUT, name + ".png"); img.file_format = 'PNG'
    img.save(); bpy.data.images.remove(img)

one = np.ones((N, N, 1))
save("T_RuinsStone_Albedo", np.concatenate([alb, one], axis=2), False)
save("T_RuinsStone_Normal", np.concatenate([nrm * 0.5 + 0.5, one], axis=2), True)
save("T_RuinsStone_Mask", msk, True)
print("DONE albedo mean", alb.mean(axis=(0, 1)).round(3), "std", round(float(alb.std(axis=(0, 1)).mean()), 3),
      "mask means", msk.mean(axis=(0, 1)).round(3), "old", old_msk.mean(axis=(0, 1)).round(3), "normal z", round(float(nrm[..., 2].mean()), 3))
