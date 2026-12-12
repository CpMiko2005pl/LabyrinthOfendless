"""Dark red robes of the Cultists, made from the Hunters' outfit maps (gpt1, package O).

Each Hunter outfit (Models/Characters/Resources/People/Hunter0..3.jpg, 1K, on the
peasant UV layout) keeps its weave, folds, seams and dirt as luminance; the colour is
replaced by one of four dark reds (oxblood, wine, rust, brick) and painted over with
soft blotches of darker dye and soot so no two robes are the same red. Dark parts
(boots, belts) stay nearly black. Output: Assets/_Project/Textures/Cultists/Cultist0..3.jpg.

python Tools/cultists/make_robes.py
"""
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SOURCE = os.path.join(ROOT, "Assets", "_Project", "Models", "Characters", "Resources", "People")
OUT = os.path.join(ROOT, "Assets", "_Project", "Textures", "Cultists")

# Mean colour of the robe in sRGB 0-255, per variant.
REDS = [
    (82, 17, 16),   # oxblood
    (74, 14, 22),   # wine
    (92, 26, 15),   # rust
    (86, 20, 17),   # brick
]


def to_linear(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055) * 255.0


def blotches(size, seed, scale, blur):
    rng = np.random.default_rng(seed)
    small = rng.random((max(2, size // scale), max(2, size // scale))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    img = img.filter(ImageFilter.GaussianBlur(blur))
    return np.asarray(img).astype(np.float32) / 255.0


def make(index):
    src = Image.open(os.path.join(SOURCE, f"Hunter{index}.jpg")).convert("RGB")
    rgb = to_linear(np.asarray(src).astype(np.float32))
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    mean = float(np.mean(lum))
    # relative brightness: the weave and folds of the source; boots and belts stay dark
    rel = np.clip(lum / max(mean, 1e-4), 0.0, 3.0) ** 0.9
    red = to_linear(np.array(REDS[index], dtype=np.float32))
    size = rgb.shape[0]
    # darker dye pooled in large patches, soot in smaller ones, a faint lighter fade
    dye = blotches(size, 101 + index, 48, 18)
    soot = blotches(size, 211 + index, 20, 6)
    fade = blotches(size, 307 + index, 64, 24)
    shade = (1.0 - 0.35 * np.clip((dye - 0.45) * 2.2, 0, 1)) * (1.0 - 0.3 * np.clip((soot - 0.62) * 3.0, 0, 1))
    shade *= 1.0 + 0.18 * np.clip((fade - 0.55) * 2.5, 0, 1)
    out = rel[..., None] * red[None, None, :] * shade[..., None]
    # soot is grey-brown, not red: pull the darkest soot toward a neutral
    neutral = np.repeat(out.mean(axis=2, keepdims=True), 3, axis=2)
    soot_mix = 0.35 * np.clip((soot - 0.7) * 3.0, 0, 1)[..., None]
    out = out * (1 - soot_mix) + neutral * soot_mix
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, f"Cultist{index}.jpg")
    Image.fromarray(to_srgb(out).astype(np.uint8)).save(path, quality=92)
    print(path, tuple(int(v) for v in to_srgb(out).reshape(-1, 3).mean(axis=0)))


if __name__ == "__main__":
    for i in range(4):
        make(i)
