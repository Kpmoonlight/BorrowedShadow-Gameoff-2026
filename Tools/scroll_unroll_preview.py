"""
Preview of the room-select scroll: the coloured strip unrolls a little further each time a room is cleared.

    python Tools/scroll_unroll_preview.py [A|B|C]

Reads   ArtReview/StripColour/strip_<P>.png, scroll_<P>.png   (made by colour_strip.py)
Writes  ArtReview/StripColour/unroll_<P>.gif         the whole game: 0 -> 15 rooms cleared
        ArtReview/StripColour/unroll_steps_<P>.png   a few of the states, stacked
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIR = os.path.join(ROOT, "ArtReview", "StripColour")

ROOMS = ["Shadow Steps", "The Rope", "Dusk", "Wait for the Sun", "The Curtain",
         "The Right Hour", "Over the Wardrobe", "Let It Fall", "Two Ropes", "The Blinds",
         "Over and Under", "Curtain Call", "The Highest Window", "Both Sides", "Home"]
# Each room's thing on the strip, left to right: the books, the rope under the shelf, the sunbeams, the clock,
# the curtain, the sundial, the wardrobe, the fold-down table, the two rings, the blind, the ruler bridge,
# the curtain cord, the highest window, the two shutters, and the peeled corner with the house.
# EDGES[k] = how far the strip is open (strip_lineart.png x) once k rooms are cleared: up to room k+1's thing.
EDGES = [192, 262, 486, 604, 700, 812, 990, 1094, 1224, 1428, 1530, 1652, 1862, 2094]

BG = (28, 44, 40)
SCALE = 0.62


def load(p):
    strip = Image.open(os.path.join(DIR, "strip_%s.png" % p)).convert("RGBA")
    box = strip.getbbox()
    roll = Image.open(os.path.join(DIR, "scroll_%s.png" % p)).convert("RGBA")
    roll = roll.crop(roll.getbbox())
    return strip, box, roll


def state(strip, box, roll, edge, progress, caption, font):
    """One picture of the scroll open up to x = edge (strip pixels)."""
    x0, y0, x1, y1 = box
    ph = y1 - y0
    margin_x, top, bottom = 40, 70, 40
    W = (x1 - x0) + 2 * margin_x + 60
    H = ph + top + bottom
    canvas = Image.new("RGBA", (W, H), BG + (255,))

    # paper, cut at the edge, curving away into the roll over its last few pixels
    edge = min(edge, x1)
    paper = strip.crop((x0, y0, edge, y1))
    curve = 22
    px = paper.load()
    for x in range(max(0, paper.width - curve), paper.width):
        k = 1 - 0.28 * ((x - (paper.width - curve)) / curve) ** 2
        for y in range(paper.height):
            r, g, b, a = px[x, y]
            if a:
                px[x, y] = (int(r * k), int(g * k), int(b * k), a)

    # the roll: fat at the start, thinner as the paper comes off it
    rh = int(ph * 1.05)
    rw = int(roll.width * rh / roll.height * (1.35 - 0.5 * progress))
    r = roll.resize((max(4, rw), rh), Image.LANCZOS)
    rx = margin_x + paper.width - int(rw * 0.35)
    ry = top + (ph - rh) // 2

    # soft shadow under both
    shadow = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(shadow)
    sd.rectangle([margin_x + 6, top + 10, margin_x + paper.width + 6, top + ph + 8], fill=150)
    sd.rounded_rectangle([rx + 6, ry + 10, rx + rw + 8, ry + rh + 10], radius=rw // 2, fill=170)
    shadow = shadow.filter(ImageFilter.GaussianBlur(9))
    canvas.paste((0, 0, 0, 255), (0, 0), shadow)

    canvas.alpha_composite(paper, (margin_x, top))
    canvas.alpha_composite(r, (rx, ry))
    ImageDraw.Draw(canvas).text((margin_x, 18), caption, fill=(240, 230, 208), font=font)
    return canvas


def ease(t):
    return 1 - (1 - t) ** 3


def main():
    p = sys.argv[1] if len(sys.argv) > 1 else "C"
    strip, box, roll = load(p)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 30)
    x_full = box[2]
    stops = EDGES + [x_full]

    def caption(k):
        if k >= 15:
            return "15 / 15 全部通关 · 卷轴全开"
        return "已通关 %d / 15 · 下一关：%d %s" % (k, k + 1, ROOMS[k])

    def frame(edge, k):
        prog = (edge - stops[0]) / (x_full - stops[0])
        im = state(strip, box, roll, int(edge), prog, caption(k), font)
        return im.resize((int(im.width * SCALE), int(im.height * SCALE)), Image.LANCZOS)

    frames, ms = [], []
    frames.append(frame(stops[0], 0))
    ms.append(900)
    for k in range(1, len(stops)):
        a, b = stops[k - 1], stops[k]
        for i in range(1, 9):
            frames.append(frame(a + (b - a) * ease(i / 8), k))
            ms.append(45)
        ms[-1] = 650
    frames.append(frame(x_full, 15))     # the last room cleared: same picture, new words
    ms.append(2200)
    pal =[f.convert("RGB").convert("P", palette=Image.ADAPTIVE, colors=128) for f in frames]
    pal[0].save(os.path.join(DIR, "unroll_%s.gif" % p), save_all=True, append_images=pal[1:],
                duration=ms, loop=0, optimize=True)

    # a few states stacked, for a closer look
    picks = [0, 3, 7, 11, 15]
    shots = []
    for k in picks:
        e = stops[min(k, len(stops) - 1)]
        shots.append(state(strip, box, roll, e, (e - stops[0]) / (x_full - stops[0]), caption(k), font))
    sheet = Image.new("RGB", (shots[0].width, sum(s.height for s in shots)), BG)
    y = 0
    for s in shots:
        sheet.paste(s.convert("RGB"), (0, y))
        y += s.height
    sheet.save(os.path.join(DIR, "unroll_steps_%s.png" % p))
    print("frames", len(frames), "gif", os.path.getsize(os.path.join(DIR, "unroll_%s.gif" % p)) // 1024, "KB")


if __name__ == "__main__":
    main()
