"""Builds Assets/_Project/VFX/Resources/shift_dust_2x2.png, the stone dust of the Shift.

Source: four frames of Unity Labs "WispySmoke02" (CC0), already in the project as
Textures/Weather/T_SmokeWisp_8x8.png. Each frame is enlarged to 256 px, blurred so its
self-shadowed clumps (which read as bushes) melt into a soft cloud, and laid on white:
the colour comes from the material tint and the scene's light, the frame gives only the
shape (alpha). A radial falloff makes sure no edge of the card ever shows.

Run from the project root: python Tools/vfx/shift_dust.py
"""
from PIL import Image, ImageFilter, ImageChops
import math

SOURCE = "Assets/_Project/Textures/Weather/T_SmokeWisp_8x8.png"
TARGET = "Assets/_Project/VFX/Resources/shift_dust_2x2.png"
FRAMES = (3, 21, 38, 55)
TILE = 256


def falloff(size):
    mask = Image.new("L", (size, size))
    px = mask.load()
    c = (size - 1) / 2.0
    for y in range(size):
        for x in range(size):
            r = math.hypot(x - c, y - c) / c
            t = min(max((1.0 - r) / 0.5, 0.0), 1.0)  # 1 inside half the radius, 0 at the edge
            px[x, y] = int(255 * t * t * (3 - 2 * t))
    return mask


def main():
    sheet = Image.open(SOURCE).convert("RGBA")
    cell = sheet.width // 8
    edge = falloff(TILE)
    atlas = Image.new("RGBA", (TILE * 2, TILE * 2), (255, 255, 255, 0))
    for slot, frame in enumerate(FRAMES):
        fx, fy = frame % 8, frame // 8
        tile = sheet.crop((fx * cell, fy * cell, (fx + 1) * cell, (fy + 1) * cell)).resize((TILE, TILE), Image.LANCZOS)
        alpha = tile.getchannel("A").filter(ImageFilter.GaussianBlur(6))
        alpha = ImageChops.multiply(alpha, edge)
        peak = max(alpha.getextrema()[1], 1)
        alpha = alpha.point(lambda v: min(255, int(255 * (v / peak) ** 1.25)))
        # A faint trace of the source's light and dark keeps some depth, never darker than 85 %.
        shade = tile.convert("L").filter(ImageFilter.GaussianBlur(4))
        lo, hi = shade.getextrema()
        shade = shade.point(lambda v: int(217 + 38 * (v - lo) / max(hi - lo, 1)))
        out = Image.merge("RGBA", (shade, shade, shade, alpha))
        atlas.paste(out, ((slot % 2) * TILE, (slot // 2) * TILE))
    atlas.save(TARGET)
    print("wrote", TARGET)


if __name__ == "__main__":
    main()
