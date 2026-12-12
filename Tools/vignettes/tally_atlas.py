"""Builds the chalk tally atlas T_ChalkTally.png (4 x 2 tiles of 512 px, white, the strokes in
alpha) from real strokes of the chalk mark atlas T_ChalkMarks.png (the shaft of its first arrow,
drawn for package S): pieces of the stroke are cut, feathered at a cut end, thinned and laid out
as tallies. Tiles 0-3 hold one to four strokes, tiles 4-7 four variants of a full five (four
upright, one across).

Usage: python Tools/vignettes/tally_atlas.py <T_ChalkMarks.png> <output.png>
"""
import random
import sys

import numpy as np
from PIL import Image

src = Image.open(sys.argv[1]).convert("RGBA")
shaft = src.crop((66, 236, 342, 300))  # natural tip on the left, cut before the head on the right


def stroke(rng, length, thickness=0.6):
    width = shaft.size[0]
    seg = int(min(width, rng.uniform(0.75, 1.0) * width))
    x0 = 0 if rng.random() < 0.5 else rng.randint(0, width - seg)
    piece = shaft.crop((x0, 0, x0 + seg, shaft.size[1]))
    a = np.asarray(piece).astype(np.float32)
    fade = np.ones(a.shape[1])
    k = 18
    if x0 > 0:
        fade[:k] = np.linspace(0, 1, k)
    fade[-k:] = np.minimum(fade[-k:], np.linspace(1, 0, k))
    a[..., 3] *= fade[None, :]
    piece = Image.fromarray(a.astype(np.uint8), "RGBA")
    return piece.resize((length, max(8, int(shaft.size[1] * length / seg * thickness))), Image.LANCZOS)


def tile(count, seed):
    rng = random.Random(seed)
    out = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    upright = min(count, 4)
    gap = 58
    x_start = 256 - gap * (upright - 1) / 2
    for i in range(upright):
        piece = stroke(rng, rng.randint(270, 315)).rotate(90 + rng.uniform(-5, 5), expand=True, resample=Image.BICUBIC)
        cx = x_start + i * gap + rng.uniform(-5, 5)
        cy = 256 + rng.uniform(-10, 10)
        out.alpha_composite(piece, (int(cx - piece.size[0] / 2), int(cy - piece.size[1] / 2)))
    if count >= 5:
        piece = stroke(rng, 380).rotate(rng.uniform(28, 36), expand=True, resample=Image.BICUBIC)
        out.alpha_composite(piece, (int(256 - piece.size[0] / 2), int(256 - piece.size[1] / 2 + rng.uniform(-8, 8))))
    return out


atlas = Image.new("RGBA", (2048, 1024), (0, 0, 0, 0))
for i, (count, seed) in enumerate([(1, 11), (2, 12), (3, 13), (4, 14), (5, 15), (5, 26), (5, 37), (5, 48)]):
    atlas.alpha_composite(tile(count, seed), ((i % 4) * 512, (i // 4) * 512))
pixels = np.asarray(atlas).copy()
pixels[..., :3] = 255
Image.fromarray(pixels, "RGBA").save(sys.argv[2])
