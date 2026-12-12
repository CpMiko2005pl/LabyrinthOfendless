# Cultist robe textures (1K), composed from CC0 scans; no paint, only tinting and blending of scans.
#   blender -b --factory-startup --python cultist_textures.py -- <out_dir> [<scan_cache_dir>]
# Sources (downloaded into the cache if missing): Poly Haven "caban" (heavy napped wool) and
# "rough_linen" (pale linen), both CC0, 1K; the project's Poly Haven "brown_mud_03" for mud at the hem.
#
# UV convention shared with cultist_robe.py: v = rest height / 2.1 m, so mud and dust sit by height;
# u wraps (every texture is periodic in u, and every 512 px block is periodic in v as well, which the
# sleeves and the rope use). v > 0.955 is the robe's dark inside (inner shells of skirt, sleeves, hood).
import bpy, sys, os, math, urllib.request
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
CACHE = argv[1] if len(argv) > 1 else os.path.join(os.environ.get("TEMP", "/tmp"), "cultist_scans")
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MUD = os.path.join(ROOT, "Assets/_Project/Textures/Ground/brown_mud_03/brown_mud_03_diff_2k.jpg")
SIZE, HEIGHT = 1024, 2.1
os.makedirs(OUT, exist_ok=True); os.makedirs(CACHE, exist_ok=True)

def fetch(asset, kind):
    path = os.path.join(CACHE, f"{asset}_{kind}_1k.jpg")
    if not os.path.exists(path):
        url = f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{asset}/{asset}_{kind}_1k.jpg"
        req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 (asset-fetch)"})
        with urllib.request.urlopen(req) as r, open(path, "wb") as f: f.write(r.read())
    return path

def load(path, size, linear=False):
    img = bpy.data.images.load(path)
    if linear: img.colorspace_settings.name = 'Non-Color'
    img.scale(size, size)
    a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(size, size, 4)[:, :, :3]

def tile(a, n): return np.tile(a, (n, n, 1) if a.ndim == 3 else (n, n))
def lum(c): return c[..., 0] * .3 + c[..., 1] * .59 + c[..., 2] * .11
def norm(x): return (x - x.mean()) / (x.std() + 1e-6)
def blur(x, sigma):  # periodic gaussian through FFT, keeps the tile seamless
    n = x.shape[0]; f = np.fft.fftfreq(n)
    g = np.exp(-2 * (math.pi * sigma) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(x) * g))
def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

def save(rgb, name, linear=False, jpg=True):
    img = bpy.data.images.new(name, SIZE, SIZE, alpha=False, float_buffer=False)
    if linear: img.colorspace_settings.name = 'Non-Color'
    px = np.ones((SIZE, SIZE, 4), np.float32); px[:, :, :3] = np.clip(rgb, 0, 1)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = os.path.join(OUT, name + (".jpg" if jpg else ".png"))
    img.file_format = 'JPEG' if jpg else 'PNG'
    if jpg: bpy.context.scene.render.image_settings.quality = 92
    img.save(); print("SAVED", img.filepath_raw)

# rows bottom-up, as Blender stores them: z of each row in metres
z = ((np.arange(SIZE) + .5) / SIZE * HEIGHT)[:, None]
inside = smooth(0.950, 0.958, (np.arange(SIZE)[:, None] + .5) / SIZE)

# low-frequency wear and fine breakup from the mud scan's luminance, periodic at 512 px
mud512 = load(MUD, 512)
mudL = norm(lum(mud512))
wear = tile(norm(blur(mudL, 46)), 2)
breakup = tile(norm(blur(mudL, 6)), 2)
mud = tile(mud512, 2)

def robe(name, base, fade, hem, dust):
    fab = tile(norm(lum(load(fetch("caban", "diff"), 256))), 4)
    col = np.array(base)[None, None, :] * (1 + .20 * np.clip(fab, -2.5, 2.5)[..., None])
    col *= (1 + .16 * wear)[..., None]
    # faded, sun-and-smoke worn dye: toward a dull grey-brown of the same lightness
    grey = lum(col)[..., None] * np.array([1.15, .98, .88])[None, None, :]
    f = (fade * np.clip(.55 + .45 * wear, 0, 1))[..., None]
    col = col * (1 - f) + grey * f
    # dust of the corridors, thicker toward the hem
    d = (dust * (1 - smooth(0.0, 0.75, z)) ** 1.5 * np.clip(.7 + .3 * breakup, 0, 1.3))[..., None]
    col = col * (1 - d) + np.array([.17, .14, .11])[None, None, :] * d
    # caked mud: a ragged band at the hem, splashes above it
    top = hem + .05 * breakup + .03 * wear
    m = smooth(top, top - .09, z) * .92
    splash = smooth(.9, 1.6, breakup) * smooth(hem + .32, hem, z) * .7
    m = np.clip(np.maximum(m, splash), 0, 1)[..., None]
    col = col * (1 - m) + (mud * .22 + np.array([.025, .018, .012])[None, None, :]) * m
    col *= (1 - .86 * inside)[..., None]
    save(col, name)

robe("T_CultistRobe0", base=(.105, .02, .017), fade=.22, hem=.3, dust=.26)   # deep oxblood, weathered
robe("T_CultistRobe1", base=(.045, .036, .033), fade=.42, hem=.38, dust=.4)  # near-black, older and muddier

nrm = tile(load(fetch("caban", "nor_gl"), 256, True), 4)
nrm = nrm * (1 - inside[..., None]) + np.array([.5, .5, 1.])[None, None, :] * inside[..., None]
save(nrm, "T_CultistRobe_Normal", linear=True, jpg=False)

# the leader's pale undyed shoulder cloth and the hemp rope belt
lin = load(fetch("rough_linen", "diff"), 256)
linL = tile(norm(lum(lin)), 4)
col = np.array([.60, .555, .47])[None, None, :] * (1 + .16 * np.clip(linL, -2.5, 2.5)[..., None])
col *= (1 + .14 * wear)[..., None]
grime = np.clip(.25 + .2 * breakup + .25 * smooth(1.45, 1.1, z), 0, .7)[..., None]  # soot and sweat, dirtier at the lower edge
col = col * (1 - grime) + np.array([.16, .13, .1])[None, None, :] * grime
save(col, "T_CultistMantle")
save(tile(load(fetch("rough_linen", "nor_gl"), 256, True), 4), "T_CultistMantle_Normal", linear=True, jpg=False)
