# Cultist robe textures (1K), composed from CC0 scans; no paint, only tinting and blending of scans.
#   blender -b --factory-startup --python cultist_textures.py -- <out_dir> [<scan_cache_dir>]
# Sources (downloaded into the cache if missing): Poly Haven "caban" (heavy napped wool),
# "rough_linen" (pale linen) and "hessian_230" (coarse jute, the weave of the detail maps), all CC0, 1K;
# the project's Poly Haven "brown_mud_03" for mud at the hem and the project's CC0 blood stains
# (Screaming Brain Studios, Resources/Blood/blood_drops.png) for dried blood at the hem and the cuffs.
#
# UV convention shared with cultist_robe.py: v = rest height / 2.1 m, so mud and dust sit by height;
# u wraps (every texture is periodic in u, and every 512 px block is periodic in v as well, which the
# sleeves and the rope use). v > 0.955 is the robe's dark inside (inner shells of skirt, sleeves, hood).
# The sleeves run along u from 0.6 to the cuff (u 0.82..0.89, v 0.39..0.92); the leader's mantle is
# v 0.51..0.73 with its lower edge at the bottom.
#
# Byte images keep the values written, so they are sRGB: the robe colours below are linear albedo
# and are encoded before saving (the first robes wrote dark sRGB values, about 1 % linear albedo,
# so under the lamp only the grey specular showed).
import bpy, sys, os, math, urllib.request
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
CACHE = argv[1] if len(argv) > 1 else os.path.join(os.environ.get("TEMP", "/tmp"), "cultist_scans")
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MUD = os.path.join(ROOT, "Assets/_Project/Textures/Ground/brown_mud_03/brown_mud_03_diff_2k.jpg")
STAINS = os.path.join(ROOT, "Assets/_Project/Resources/Blood/blood_drops.png")
SIZE, HEIGHT = 1024, 2.1
os.makedirs(OUT, exist_ok=True); os.makedirs(CACHE, exist_ok=True)

def fetch(asset, kind):
    path = os.path.join(CACHE, f"{asset}_{kind}_1k.jpg")
    if not os.path.exists(path):
        url = f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{asset}/{asset}_{kind}_1k.jpg"
        req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0 (asset-fetch)"})
        with urllib.request.urlopen(req) as r, open(path, "wb") as f: f.write(r.read())
    return path

def load(path, size, linear=False, alpha=False):
    img = bpy.data.images.load(path)
    if linear: img.colorspace_settings.name = 'Non-Color'
    img.scale(size, size)
    a = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(a)
    bpy.data.images.remove(img)
    return a.reshape(size, size, 4)[:, :, :4 if alpha else 3]

def tile(a, n): return np.tile(a, (n, n, 1) if a.ndim == 3 else (n, n))
def lum(c): return c[..., 0] * .3 + c[..., 1] * .59 + c[..., 2] * .11
def norm(x): return (x - x.mean()) / (x.std() + 1e-6)
def blur(x, sigma):  # periodic gaussian through FFT, keeps the tile seamless
    n = x.shape[0]; f = np.fft.fftfreq(n)
    g = np.exp(-2 * (math.pi * sigma) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(x) * g))
def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

def srgb(c):
    c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
def lin(c):
    c = np.clip(c, 0, 1); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)

def save(rgb, name, linear=False, jpg=True, alpha=None):
    img = bpy.data.images.new(name, SIZE, SIZE, alpha=alpha is not None, float_buffer=False)
    if linear: img.colorspace_settings.name = 'Non-Color'
    px = np.ones((SIZE, SIZE, 4), np.float32); px[:, :, :3] = np.clip(rgb, 0, 1)
    if alpha is not None: px[:, :, 3] = np.clip(alpha, 0, 1)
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

u = ((np.arange(SIZE) + .5) / SIZE)[None, :]
v = z / HEIGHT
rng = np.random.default_rng(1913)

def wrap_d(a, b):  # shortest distance on the wrapped u axis
    d = np.abs(a - b); return np.minimum(d, 1 - d)

# Dried blood: the CC0 stains stamped where the hands and the hem would have touched it, a stain
# atlas of 2 x 2 cells, each turned and scaled; u wraps.
atlas = load(STAINS, 1024, alpha=True)[..., 3]
def stamps(n, at, size, strength=1.0):
    m = np.zeros((SIZE, SIZE), np.float32)
    for _ in range(n):
        cu, cv = at(); s = size(); ang = rng.uniform(0, 2 * math.pi); cell = rng.integers(4)
        cx, cy = cell % 2, cell // 2; r = int(s * .75) + 2
        x0, y0 = int(cu * SIZE), int(cv * SIZE)
        ys = np.arange(max(0, y0 - r), min(SIZE, y0 + r)); xs = np.arange(x0 - r, x0 + r)
        if len(ys) == 0: continue
        X, Y = np.meshgrid(xs, ys)
        dx, dy = (X - cu * SIZE) / s, (Y - cv * SIZE) / s
        tx = dx * math.cos(ang) - dy * math.sin(ang) + .5; ty = dx * math.sin(ang) + dy * math.cos(ang) + .5
        inside = (tx >= 0) & (tx < 1) & (ty >= 0) & (ty < 1)
        ax = np.clip((cx + np.clip(tx, 0, .999)) * 512, 0, 1023).astype(int)
        ay = np.clip((cy + np.clip(ty, 0, .999)) * 512, 0, 1023).astype(int)
        a = np.where(inside, atlas[ay, ax], 0) * strength * rng.uniform(.6, 1.0)
        m[Y, X % SIZE] = np.maximum(m[Y, X % SIZE], a)
    return m

hem_blood = stamps(16, lambda: (rng.uniform(0, 1), rng.uniform(.01, .17)), lambda: rng.uniform(60, 150))
hem_blood = np.maximum(hem_blood, stamps(26, lambda: (rng.uniform(0, 1), rng.uniform(.05, .33)), lambda: rng.uniform(14, 40), .9))
hem_blood *= smooth(.36, .12, v)
cuff_blood = stamps(18, lambda: (rng.uniform(.80, .89), rng.uniform(.40, .92)), lambda: rng.uniform(40, 95))
cuff_blood = np.maximum(cuff_blood, stamps(20, lambda: (rng.uniform(.74, .89), rng.uniform(.40, .92)), lambda: rng.uniform(12, 30), .85))
cuff_blood *= smooth(.72, .80, u) * smooth(.91, .885, u) * smooth(.37, .42, v) * smooth(.95, .92, v)
blood = np.clip(np.maximum(hem_blood, cuff_blood) * np.clip(.8 + .25 * breakup, 0, 1.2), 0, 1)
blood = np.where(blood > .12, blood, blood * smooth(.0, .12, blood))  # no faint wash, only stains
blood *= (1 - inside)
halo = np.clip(blur(blood, 4) * 1.6 - blood, 0, .5)  # the edge of a soaked stain, a little darker
fab = tile(norm(lum(load(fetch("caban", "diff"), 256))), 4)

def robe(name, base, fade, hem, dust):
    # linear albedo throughout, encoded to sRGB on save
    col = np.array(base)[None, None, :] * (1 + .22 * np.clip(fab, -2.5, 2.5)[..., None])
    col *= (1 + .18 * wear)[..., None]
    # faded, sun-and-smoke worn dye: toward a dull grey-brown of the same lightness
    grey = lum(col)[..., None] * np.array([1.2, .97, .82])[None, None, :]
    f = (fade * np.clip(.55 + .45 * wear, 0, 1))[..., None]
    col = col * (1 - f) + grey * f
    # dust of the corridors, thicker toward the hem: paler than the dye
    d = (dust * (1 - smooth(0.0, 0.75, z)) ** 1.5 * np.clip(.7 + .3 * breakup, 0, 1.3))[..., None]
    col = col * (1 - d) + np.array([.085, .07, .055])[None, None, :] * d
    # caked mud: a ragged band at the hem, splashes above it
    top = hem + .05 * breakup + .03 * wear
    m = smooth(top, top - .09, z) * .92
    splash = smooth(.9, 1.6, breakup) * smooth(hem + .32, hem, z) * .7
    m = np.clip(np.maximum(m, splash), 0, 1)
    col = col * (1 - m[..., None]) + lin(mud) * .45 * m[..., None]
    # dried blood, almost black, soaked into the cloth (darker at the soaked edge)
    b = blood[..., None]
    col *= (1 - .35 * halo)[..., None]
    col = col * (1 - b) + np.array([.012, .0021, .0019])[None, None, :] * (1 + .25 * np.clip(fab, -2, 2))[..., None] * b
    col *= (1 - .86 * inside)[..., None]
    save(srgb(col), name)
    return m

mud0 = robe("T_CultistRobe0", base=(.075, .014, .011), fade=.22, hem=.3, dust=.26)   # deep oxblood, weathered
mud1 = robe("T_CultistRobe1", base=(.028, .024, .021), fade=.42, hem=.38, dust=.4)   # near-black, older and muddier

# specular (sRGB) and smoothness (alpha): wool is matte and dull (F0 about 0.02), dried blood a stiff
# crust with a faint sheen, mud matt; shared by both robes (same stains, the muddier hem of the two)
mudm = np.maximum(mud0, mud1)
spec = .02 * (1 - blood) * (1 - .3 * mudm) + .035 * blood
gloss = (.16 + .04 * np.clip(fab, -2, 2)) * (1 - mudm * .5) * (1 - blood) + (.42 + .06 * breakup) * blood
gloss *= (1 - inside)
save(np.repeat(srgb(spec)[..., None], 3, 2), "T_CultistRobe_SpecGloss", jpg=False, alpha=np.clip(gloss, 0, 1))

# base normal: the caban nap at the robe's scale, brought back to a readable strength (the 256 px
# scan averages most of it away), and flattened where the blood dried into a crust
def strengthen(n, k, flat=None):
    xy = (n[..., :2] - .5) * 2 * k
    if flat is not None: xy *= (1 - .7 * flat)[..., None]
    zz = np.sqrt(np.clip(1 - (xy ** 2).sum(-1), 0, 1))
    out = np.concatenate([xy, zz[..., None]], -1); out /= np.linalg.norm(out, axis=-1, keepdims=True)
    return out[..., :2] * .5 + .5, out[..., 2] * .5 + .5
nrm = tile(load(fetch("caban", "nor_gl"), 256, True), 4)
nxy, nz = strengthen(nrm, 4.0, blood)
nrm = np.concatenate([nxy, nz[..., None]], -1)
nrm = nrm * (1 - inside[..., None]) + np.array([.5, .5, 1.])[None, None, :] * inside[..., None]
save(nrm, "T_CultistRobe_Normal", linear=True, jpg=False)

# the weave, as URP detail maps tiled 8 times (a 27 cm scan over 2.1 m of UV, its own scale; even so
# the sleeves' half-tile seam in v still meets): detail albedo is linear and multiplied by 2 in the
# shader, so 0.5 leaves the colour alone; the coarse jute's threads darken the gaps between them
hes = load(fetch("hessian_230", "diff"), SIZE)
weave = np.clip(norm(lum(hes)), -2.5, 2.5)
save(np.repeat((.5 + .11 * weave)[..., None], 3, 2), "T_CultistCloth_Detail", linear=True, jpg=False)
hn = load(fetch("hessian_230", "nor_gl"), SIZE, True)
hxy, hz = strengthen(hn, 1.0)
save(np.concatenate([hxy, hz[..., None]], -1), "T_CultistCloth_DetailNormal", linear=True, jpg=False)

# the leader's pale undyed shoulder cloth and the hemp rope belt (sRGB values as before; the material
# lifts it with a tint of 1.5); soot at the lower edge and a few dried drops where the hands rested
lin_scan = load(fetch("rough_linen", "diff"), 256)
linL = tile(norm(lum(lin_scan)), 4)
col = np.array([.60, .555, .47])[None, None, :] * (1 + .16 * np.clip(linL, -2.5, 2.5)[..., None])
col *= (1 + .14 * wear)[..., None]
grime = np.clip(.25 + .2 * breakup + .25 * smooth(1.45, 1.1, z), 0, .7)
edge = smooth(.60, .52, v) * np.clip(.55 + .35 * breakup, 0, 1)  # the lower edge dragged through soot and mud
grime = np.clip(grime + .45 * edge, 0, .9)[..., None]
col = col * (1 - grime) + np.array([.16, .13, .1])[None, None, :] * grime
drops = stamps(22, lambda: (rng.uniform(0, 1), rng.uniform(.51, .62)), lambda: rng.uniform(12, 34))
drops = np.maximum(drops, stamps(5, lambda: (rng.uniform(0, 1), rng.uniform(.51, .56)), lambda: rng.uniform(45, 80)))
drops = np.where(drops > .12, drops, 0) * smooth(.66, .58, v)
col = col * (1 - drops[..., None]) + np.array([.11, .025, .022])[None, None, :] * drops[..., None]
save(col, "T_CultistMantle")
mspec = .022 * (1 - drops) + .035 * drops
mgloss = (.2 + .04 * linL) * (1 - .5 * edge) * (1 - drops) + .42 * drops
save(np.repeat(srgb(mspec)[..., None], 3, 2), "T_CultistMantle_SpecGloss", jpg=False, alpha=np.clip(mgloss, 0, 1))
mn = tile(load(fetch("rough_linen", "nor_gl"), 256, True), 4)
mxy, mz = strengthen(mn, 3.0, drops)
save(np.concatenate([mxy, mz[..., None]], -1), "T_CultistMantle_Normal", linear=True, jpg=False)
