"""Bake the paper HUD pieces into Assets/Resources/Hud (entry note, keycaps, pause card, time arch, polaroid).
Shapes follow the approved ChatGPT renders (ArtReview/HUD); the art team can paint over these files 1:1."""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Hud")
os.makedirs(OUT, exist_ok=True)
random.seed(3)
PAPER = (246, 238, 218, 255)
INK = (92, 64, 44, 255)


def ragged(w, h, fill, jitter=2.5, step=6):
    """A sheet with a slightly torn edge (used nine-sliced, so only the border matters)."""
    big = 4
    im = Image.new("RGBA", (w * big, h * big), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pts = []
    for x in range(0, w + 1, step):
        pts.append((x * big, random.uniform(0, jitter) * big))
    for y in range(0, h + 1, step):
        pts.append((w * big - random.uniform(0, jitter) * big, y * big))
    for x in range(w, -1, -step):
        pts.append((x * big, h * big - random.uniform(0, jitter) * big))
    for y in range(h, -1, -step):
        pts.append((random.uniform(0, jitter) * big, y * big))
    d.polygon(pts, fill=fill)
    return im.resize((w, h), Image.LANCZOS)


# paper: cream sheet for notes and the pause card (nine-slice border 24)
p = ragged(160, 160, PAPER)
d = ImageDraw.Draw(p)
d.line([(8, 154), (152, 154)], fill=(222, 208, 180, 255), width=2)
p.save(os.path.join(OUT, "paper.png"))

# aged photo paper for the polaroid (nine-slice border 24)
ragged(160, 160, (238, 229, 208, 255), jitter=1.0).save(os.path.join(OUT, "photo.png"))

# push pin
pin = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
d = ImageDraw.Draw(pin)
d.ellipse([14, 18, 52, 56], fill=(40, 20, 14, 90))
d.ellipse([10, 10, 48, 48], fill=(196, 58, 46, 255), outline=(120, 34, 28, 255), width=2)
d.ellipse([18, 16, 30, 28], fill=(244, 150, 130, 255))
pin.filter(ImageFilter.SMOOTH).save(os.path.join(OUT, "pin.png"))

# keycap: cream face over a darker lip (nine-slice border 26)
k = Image.new("RGBA", (96, 104), (0, 0, 0, 0))
d = ImageDraw.Draw(k)
d.rounded_rectangle([3, 10, 93, 100], radius=16, fill=(170, 140, 104, 255))
d.rounded_rectangle([3, 3, 93, 92], radius=16, fill=PAPER, outline=INK, width=3)
k.save(os.path.join(OUT, "keycap.png"))

# washi tape
t = Image.new("RGBA", (120, 40), (0, 0, 0, 0))
d = ImageDraw.Draw(t)
d.polygon([(4, 3), (116, 0), (118, 37), (2, 40)], fill=(228, 214, 168, 200))
for x in range(10, 116, 14):
    d.line([(x, 2), (x - 6, 38)], fill=(238, 226, 186, 120), width=3)
t.save(os.path.join(OUT, "tape.png"))

# paper-cut sun: pale yellow with a brown outline, tinted per time of day in the game
S = 256
sun = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(sun)
pts = []
for i in range(28):
    a = i / 28 * 2 * math.pi
    r = S * (0.47 if i % 2 == 0 else 0.36)
    pts.append((S / 2 + r * math.cos(a), S / 2 + r * math.sin(a)))
d.polygon(pts, fill=(255, 232, 150, 255), outline=(120, 74, 40, 255))
d.line(pts + [pts[0]], fill=(120, 74, 40, 255), width=5)
d.ellipse([S * .2, S * .2, S * .8, S * .8], fill=(255, 240, 175, 255))
sun.resize((128, 128), Image.LANCZOS).save(os.path.join(OUT, "sun.png"))

# the arch: a bent cream strip with five punched holes and red pins at its feet.
# Geometry (pixels in arch.png, 600 x 330): centre (300, 300), middle radius 236, band 58 wide;
# holes at 168, 129, 90, 51, 12 degrees (counter-clockwise from the right). The game uses the same numbers.
AW, AH, CX, CY, R, BAND = 600, 330, 300, 300, 236, 58
big = 3
a = Image.new("RGBA", (AW * big, AH * big), (0, 0, 0, 0))
d = ImageDraw.Draw(a)
outer = [(CX + (R + BAND / 2) * math.cos(math.radians(t)), CY - (R + BAND / 2) * math.sin(math.radians(t))) for t in range(0, 181, 2)]
inner = [(CX + (R - BAND / 2) * math.cos(math.radians(t)), CY - (R - BAND / 2) * math.sin(math.radians(t))) for t in range(180, -1, -2)]
poly = [(x * big, y * big) for x, y in outer + inner]
d.polygon(poly, fill=(250, 243, 228, 255))
d.line(poly + [poly[0]], fill=INK, width=4 * big)
for t in (168, 129, 90, 51, 12):
    x, y = CX + R * math.cos(math.radians(t)), CY - R * math.sin(math.radians(t))
    r = 11
    d.ellipse([(x - r) * big, (y - r) * big, (x + r) * big, (y + r) * big], fill=(214, 200, 178, 255), outline=INK, width=3 * big)
a = a.resize((AW, AH), Image.LANCZOS)
for side in (-1, 1):
    x, y = CX + side * R, CY + 4
    a.alpha_composite(pin.resize((34, 34), Image.LANCZOS), (int(x - 17), int(y - 17)))
a.save(os.path.join(OUT, "arch.png"))

# wooden clothes peg
g = Image.new("RGBA", (48, 120), (0, 0, 0, 0))
d = ImageDraw.Draw(g)
d.rounded_rectangle([8, 4, 40, 116], radius=10, fill=(196, 150, 100, 255), outline=(120, 84, 52, 255), width=3)
d.line([(24, 10), (24, 110)], fill=(120, 84, 52, 255), width=3)
d.rectangle([4, 50, 44, 60], fill=(160, 160, 160, 255), outline=(100, 100, 100, 255), width=2)
g.save(os.path.join(OUT, "peg.png"))

# doodled star
st = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
d = ImageDraw.Draw(st)
pts = []
for i in range(10):
    ang = -math.pi / 2 + i * math.pi / 5
    r = 28 if i % 2 == 0 else 12
    pts.append((32 + r * math.cos(ang), 33 + r * math.sin(ang)))
d.line(pts + [pts[0]], fill=INK, width=4, joint="curve")
st.save(os.path.join(OUT, "star.png"))

# soft round glow (fairy-light bulbs, highlights)
gl = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
d = ImageDraw.Draw(gl)
for r in range(32, 0, -1):
    a_ = int(255 * (1 - r / 32) ** 2)
    d.ellipse([32 - r, 32 - r, 32 + r, 32 + r], fill=(255, 255, 255, a_))
gl.save(os.path.join(OUT, "glow.png"))
print("ok")
