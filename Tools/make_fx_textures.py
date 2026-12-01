#!/usr/bin/env python3
"""Small effect textures: a soft glow dot, a paper star, and a placeholder rug (teammates may repaint the rug)."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
FX = ROOT / "Assets" / "Art" / "FX"
TEX = ROOT / "Assets" / "Art" / "Textures"


def soft_dot(size=128):
    im = Image.new("RGBA", (size, size))
    px = im.load()
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            d = math.hypot(x - c, y - c) / c
            a = max(0.0, 1 - d) ** 2.2
            px[x, y] = (255, 255, 255, int(255 * a))
    return im


def star(size=128):
    big = size * 4
    im = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    c = big / 2
    pts = []
    for k in range(10):
        r = big * (0.46 if k % 2 == 0 else 0.2)
        a = -math.pi / 2 + k * math.pi / 5
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=(255, 246, 222, 255))
    # a soft inner crease, like folded paper
    for k in range(0, 10, 2):
        d.line([(c, c), pts[k]], fill=(235, 214, 176, 255), width=big // 60)
    im = im.filter(ImageFilter.GaussianBlur(big / 220))
    return im.resize((size, size), Image.LANCZOS)


def rug(w=512, h=256):
    im = Image.new("RGB", (w, h), (196, 120, 96))
    d = ImageDraw.Draw(im)
    cream, rose, ink, gold = (240, 222, 196), (176, 92, 82), (120, 64, 70), (226, 176, 104)
    d.rectangle([10, 10, w - 11, h - 11], outline=cream, width=10)
    d.rectangle([28, 28, w - 29, h - 29], outline=gold, width=4)
    for x in range(40, w - 40, 22):  # little woven diamonds along the border
        d.polygon([(x, 18), (x + 6, 12), (x + 12, 18), (x + 6, 24)], fill=ink)
        d.polygon([(x, h - 18), (x + 6, h - 24), (x + 12, h - 18), (x + 6, h - 12)], fill=ink)
    cx, cy = w / 2, h / 2
    for k, col in enumerate((cream, gold, rose, cream)):
        rx, ry = 150 - k * 30, 80 - k * 16
        d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], outline=col, width=6)
    d.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=gold)
    # fringe on the short ends
    for y in range(14, h - 14, 8):
        d.line([(0, y), (8, y)], fill=cream, width=3)
        d.line([(w - 9, y), (w - 1, y)], fill=cream, width=3)
    return im.filter(ImageFilter.GaussianBlur(0.7))


def main():
    force = "--force" in sys.argv
    FX.mkdir(parents=True, exist_ok=True)
    TEX.mkdir(parents=True, exist_ok=True)
    for path, make in ((FX / "T_SoftDot.png", soft_dot), (FX / "T_Star.png", star), (TEX / "T_Rug.png", rug)):
        if path.exists() and not force:
            print("keep", path.name)
            continue
        make().save(path)
        print("made", path.name)


if __name__ == "__main__":
    main()
