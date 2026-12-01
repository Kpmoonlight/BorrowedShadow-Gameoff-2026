"""Bake the level-select scroll pieces into Assets/Resources/Scroll: the paper strip, the roll, the station
# NOTE: Resources/Scroll/paper.png is now the 3x upscaled strip (ArtSource/Scroll/paper_x3.png); this script writes the old low-res one.
slips and marks, and the kid's idle/walk frames with eyes and safety pin, all with the feet at one spot."""
import sys
sys.path.insert(0, sys.argv[1] if len(sys.argv) > 1 else __import__("os").path.dirname(__file__))  # folder holding mock_common.py
from mock_common import *

OUT = ROOT + r"\Assets\Resources\Scroll"
STRIP.crop(BOX).save(OUT + r"\paper.png")
ROLL.save(OUT + r"\roll.png")
for name, im in (("slip", SLIP), ("slip_current", SLIP_CUR), ("tick", TICK), ("footprint", FOOT), ("hop_dot", DOT)):
    im.crop(im.getbbox()).save(OUT + "\%s.png" % name)

H = 260                                   # kid height in the baked frames
CW, CH, FX, FY = 300, 330, 150, 312       # canvas, feet point
frames = ["kid_idle_%02d" % i for i in range(1, 6)] + ["kid_walk_%02d" % i for i in range(1, 11)]
for f in frames:
    for expr in ("open", "happy"):
        im, (fx, fy) = kid_scaled(H, frame=f, expr=expr)
        c = Image.new("RGBA", (CW, CH), (0, 0, 0, 0))
        c.alpha_composite(im, (int(round(FX - fx)), int(round(FY - fy))))
        bb = im.getbbox()
        assert FX - fx + bb[0] >= 0 and FX - fx + bb[2] <= CW and FY - fy + bb[1] >= 0, (f, bb, fx, fy)
        c.save(OUT + "\%s%s.png" % (f.replace("kid_", "kid_"), "" if expr == "open" else "_happy"))
print("ok", BOX, ROLL.size)
