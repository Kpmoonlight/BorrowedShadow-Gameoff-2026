#!/usr/bin/env python3
"""
Placeholder textures for the furniture materials (Assets/Art/Textures/T_*.png).

Every texture is tileable and covers 1 m x 1 m of surface (screen panels and the floor are the exceptions,
see BRIEF below). Teammates paint over these: save your painting with the SAME file name and Unity picks
it up. This script never overwrites an existing file, so painted textures are safe; pass --force to
regenerate the placeholders anyway.
"""
import math
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parent.parent / "Assets" / "Art" / "Textures"
S = 256  # placeholder size; final paintings can be 1024

# name: (what it is used on, base colour)
BRIEF = {
    "T_WoodLight": ("crate planks, table, plank, light trims - grain runs left-right", (196, 150, 98)),
    "T_WoodDark": ("crate posts, bed frame, headboard, screen frames, wardrobe crown", (122, 84, 60)),
    "T_PaintBlue": ("bookshelf (painted wood)", (110, 146, 170)),
    "T_PaintGreen": ("wardrobe (painted wood), the little plant", (128, 160, 120)),
    "T_PaintPlum": ("tall cabinet (painted wood)", (150, 112, 146)),
    "T_PaintRed": ("pull-rope handle - must stay clearly red", (206, 74, 58)),
    "T_FabricCream": ("mattress, pillow", (236, 228, 212)),
    "T_FabricRose": ("blanket", (214, 128, 120)),
    "T_Curtain": ("curtain cloth", (74, 96, 150)),
    "T_BookCloth": ("book covers (tinted three colours in Unity, so paint it light/neutral)", (232, 226, 214)),
    "T_Rope": ("ropes and tassels", (214, 190, 142)),
    "T_Brass": ("knobs, jar, curtain rod", (210, 170, 96)),
    "T_ScreenPanel": ("folding-screen paper: ONE panel, not tiled (portrait, 1 : 10 tall)", (238, 226, 198)),
    "T_FloorBoards": ("floor - 1 m x 1 m, boards run toward the wall (vertical in the image)", (140, 100, 72)),
    "T_WallPlaster": ("the shadow wall - keep it mid-tone and LOW contrast (shadows are the gameplay)", (190, 172, 146)),
}


def tile_noise(x, y, seed, octaves=4):
    """Tileable value made of sines with whole-number frequencies (wraps at S)."""
    rng = random.Random(seed)
    v = 0.0
    amp = 1.0
    for o in range(octaves):
        fx, fy = rng.randint(1, 3) * (2 ** o), rng.randint(1, 3) * (2 ** o)
        px, py = rng.uniform(0, 6.28), rng.uniform(0, 6.28)
        v += amp * math.sin(2 * math.pi * fx * x / S + px) * math.sin(2 * math.pi * fy * y / S + py)
        amp *= 0.5
    return v


def shade(c, k):
    return tuple(max(0, min(255, int(ch * k))) for ch in c)


def wood(base, seed, rings=14):
    im = Image.new("RGB", (S, S))
    px = im.load()
    rng = random.Random(seed)
    phase = [rng.uniform(0, 6.28) for _ in range(4)]
    for y in range(S):
        for x in range(S):
            warp = 6 * math.sin(2 * math.pi * x / S + phase[0]) + 3 * math.sin(2 * math.pi * 3 * x / S + phase[1])
            g = math.sin(2 * math.pi * rings * (y + warp) / S + phase[2])
            n = tile_noise(x, y, seed, 3) * 0.04
            px[x, y] = shade(base, 1.0 + 0.07 * g + n)
    # plank seams every quarter metre
    d = ImageDraw.Draw(im)
    for k in range(4):
        yy = k * S // 4
        d.line([(0, yy), (S, yy)], fill=shade(base, 0.72), width=2)
    return im.filter(ImageFilter.GaussianBlur(0.6))


def paint(base, seed):
    im = Image.new("RGB", (S, S))
    px = im.load()
    for y in range(S):
        for x in range(S):
            n = tile_noise(x, y, seed, 4)
            stroke = 0.03 * math.sin(2 * math.pi * 6 * y / S + 2 * math.sin(2 * math.pi * x / S))
            px[x, y] = shade(base, 1.0 + 0.05 * n + stroke)
    return im


def fabric(base, seed, stripes=0):
    im = Image.new("RGB", (S, S))
    px = im.load()
    for y in range(S):
        for x in range(S):
            weave = 0.03 * ((x // 2 + y // 2) % 2)
            n = tile_noise(x, y, seed, 3) * 0.05
            st = 0.06 * math.sin(2 * math.pi * stripes * x / S) if stripes else 0
            px[x, y] = shade(base, 0.98 + weave + n + st)
    return im


def rope(base, seed):
    im = Image.new("RGB", (S, S))
    px = im.load()
    for y in range(S):
        for x in range(S):
            twist = math.sin(2 * math.pi * 8 * (x + y) / S)
            px[x, y] = shade(base, 1.0 + 0.12 * twist + 0.04 * tile_noise(x, y, seed, 2))
    return im


def floor(base, seed):
    im = wood(base, seed, rings=10).rotate(90)
    d = ImageDraw.Draw(im)
    rng = random.Random(seed)
    for k in range(5):  # five boards per metre, seams running toward the wall
        x = k * S // 5
        d.line([(x, 0), (x, S)], fill=shade(base, 0.62), width=2)
        cut = rng.randint(20, S - 20)
        d.line([(x, cut), (x + S // 5, cut)], fill=shade(base, 0.7), width=2)
    return im


def plaster(base, seed):
    im = Image.new("RGB", (S, S))
    px = im.load()
    for y in range(S):
        for x in range(S):
            px[x, y] = shade(base, 1.0 + 0.025 * tile_noise(x, y, seed, 5))
    return im


def screen_panel(base, seed):
    w, h = 128, 1280
    im = Image.new("RGB", (w, h), base)
    d = ImageDraw.Draw(im)
    ink = shade(base, 0.7)
    # a soft spiral cloud and a sun, as a placeholder for the real motif
    for cy in (380, 900):
        for k in range(3):
            r = 34 - k * 9
            d.arc([w / 2 - r, cy - r, w / 2 + r, cy + r], 180, 360 + k * 40, fill=ink, width=3)
    d.ellipse([w / 2 - 22, 160, w / 2 + 22, 204], outline=ink, width=3)
    return im


def brass(base, seed):
    im = paint(base, seed)
    d = ImageDraw.Draw(im)
    for k in range(6):
        y = k * S // 6 + 10
        d.line([(0, y), (S, y + 6)], fill=shade(base, 1.15), width=3)
    return im


MAKERS = {
    "T_WoodLight": wood, "T_WoodDark": wood, "T_PaintBlue": paint, "T_PaintGreen": paint,
    "T_PaintPlum": paint, "T_PaintRed": paint, "T_FabricCream": fabric,
    "T_FabricRose": lambda b, s: fabric(b, s, stripes=4), "T_Curtain": lambda b, s: fabric(b, s, stripes=8),
    "T_BookCloth": fabric, "T_Rope": rope, "T_Brass": brass, "T_ScreenPanel": screen_panel,
    "T_FloorBoards": floor, "T_WallPlaster": plaster,
}


def main():
    force = "--force" in sys.argv
    OUT.mkdir(parents=True, exist_ok=True)
    for i, (name, (use, color)) in enumerate(BRIEF.items()):
        path = OUT / f"{name}.png"
        if path.exists() and not force:
            print(f"keep  {name}.png (already there)")
            continue
        MAKERS[name](color, i * 17 + 3).save(path)
        print(f"made  {name}.png   - {use}")


if __name__ == "__main__":
    main()
