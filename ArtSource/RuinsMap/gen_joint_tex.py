# Tileable albedo of the stone base seen between the slabs (T_RuinsJoint_Albedo), 1024 px = 4 m = 4 cells.
# Run: blender -b --factory-startup --python gen_joint_tex.py
# Reference: the joint floor is the same stone as the slabs, a little darker and browner; moss only gathers where
# four slabs meet and in short stretches along a joint. uv = world xz / 4, so joints lie at (k + 0.5) m. Colours are sRGB albedo.
import bpy, numpy as np, os
N, M = 1024, 4.0
OUT = os.environ.get("RUINS_TEX_OUT", r"C:\Users\USER\Desktop\ljm\Minichess\MiniChess_unity\Assets\Art\Maps\RuinsMap\Floor\Textures")
STONE_D, STONE_L = np.array([0.335, 0.305, 0.285]), np.array([0.535, 0.490, 0.460])
MOSS_D, MOSS_L = np.array([0.190, 0.200, 0.095]), np.array([0.350, 0.360, 0.165])
rng = np.random.default_rng(20261225)
f = np.fft.fftfreq(N); FR = np.hypot(f[None, :], f[:, None]); FR[0, 0] = 1e-9
def noise(lo, hi, beta=1.0):
    band = ((FR >= 1 / hi) & (FR <= 1 / lo)) / FR ** beta
    r = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * band)); return (r - r.mean()) / r.std()
def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
m1 = (np.arange(N) + 0.5) / N * M
near = np.abs((m1 % 1.0) - 0.5)                          # distance to the nearest joint line, metres
corner = np.exp(-(np.hypot(near[None, :], near[:, None]) / 0.075) ** 2)
s = np.clip(0.52 + 0.17 * noise(20, 120) + 0.10 * noise(3, 14, 0.4), 0, 1)[..., None]
m = np.clip(0.45 + 0.16 * noise(3, 9, 0.3) + 0.18 * noise(12, 50), 0, 1)[..., None]
where = (0.85 * step(0.9, 1.7, noise(45, 260) + 0.35 * noise(4, 20, 0.7) + 1.25 * corner))[..., None]
rgb = (STONE_D + (STONE_L - STONE_D) * s) * (1 - where) + (MOSS_D + (MOSS_L - MOSS_D) * m) * where
img = bpy.data.images.new("j", N, N, alpha=True)
img.pixels.foreach_set(np.dstack([rgb, np.ones((N, N))]).astype(np.float32).ravel())
img.filepath_raw = os.path.join(OUT, "T_RuinsJoint_Albedo.png"); img.file_format = 'PNG'; img.save()
line = near < 0.03
print("DONE mean", rgb.mean((0, 1)).round(3), "moss on joints", round(float(where[line].mean()), 2))
