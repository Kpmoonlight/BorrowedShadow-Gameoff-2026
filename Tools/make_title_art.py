"""Title page pieces until the painted ones arrive (ChatGPT asset sheet B): a desk lamp seen at eye level with its
shade turned up toward the wall on the right, and the kid as a plain silhouette (its wall shadow has no eyes or pin)."""
import os
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(__file__), "..")
OUT = os.path.join(ROOT, "Assets", "Resources", "Title")
os.makedirs(OUT, exist_ok=True)

# the kid's silhouette: alpha of the idle frame, painted white (the game tints it)
kid = Image.open(os.path.join(ROOT, "Assets", "Resources", "Scroll", "kid_idle_01.png")).convert("RGBA")
sil = Image.new("RGBA", kid.size, (255, 255, 255, 0))
sil.putalpha(kid.split()[3])
sil.save(os.path.join(OUT, "kid_silhouette.png"))

# lamp, drawn 4x and scaled down: oval foot, slim stand, an elbow, a cone shade opening to the upper right
S = 4
W, H = 240, 340
im = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
INK = (52, 44, 38, 255)
SAGE = (70, 92, 78, 255)
SAGE_D = (52, 70, 60, 255)
BRASS = (190, 150, 82, 255)
LINING = (250, 214, 140, 255)


def P(*pts):
    return [(x * S, y * S) for x, y in pts]


d.ellipse(P((28, 300), (150, 334)), fill=SAGE_D, outline=INK, width=3 * S)            # foot
d.ellipse(P((40, 302), (138, 322)), fill=SAGE)
d.rectangle(P((84, 150), (94, 310)), fill=SAGE, outline=INK, width=2 * S)              # stand
d.ellipse(P((80, 138), (98, 156)), fill=BRASS, outline=INK, width=2 * S)                # elbow
d.polygon(P((86, 146), (132, 98), (140, 106), (94, 154)), fill=SAGE, outline=INK)     # arm
d.line(P((86, 146), (132, 98)), fill=INK, width=2 * S)
d.line(P((94, 154), (140, 106)), fill=INK, width=2 * S)
d.ellipse(P((128, 94), (144, 110)), fill=BRASS, outline=INK, width=2 * S)               # joint
# the shade: a cone whose wide mouth faces up and to the right
d.polygon(P((122, 92), (150, 118), (226, 40), (178, 4)), fill=SAGE, outline=INK)
d.line(P((122, 92), (178, 4)), fill=INK, width=3 * S)
d.line(P((150, 118), (226, 40)), fill=INK, width=3 * S)
d.ellipse(P((172, 0), (232, 46)), fill=LINING, outline=INK, width=3 * S)               # lit lining in the mouth
d.ellipse(P((188, 12), (216, 34)), fill=(255, 244, 210, 255))
im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, "lamp.png"))
print("ok")
