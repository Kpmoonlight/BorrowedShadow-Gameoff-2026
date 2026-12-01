"""Shared pieces for the title / level-select / win-transition mockups (built from the game's own art)."""
import json
import math
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = r"D:\BorrowedShadow"
STRIP = Image.open(ROOT + r"\ArtReview\StripColour\PaperCut\paper_G.png").convert("RGBA")
BOX = STRIP.getbbox()                                   # (15, 211, 2158, 520)
ROLL = Image.open(ROOT + r"\ArtReview\StripColour\scroll_C.png").convert("RGBA")
ROLL = ROLL.crop(ROLL.getbbox())
MK = ROOT + r"\ArtSource\Markers"
SLIP = Image.open(MK + r"\slip.png").convert("RGBA")
SLIP_CUR = Image.open(MK + r"\slip_current.png").convert("RGBA")
TICK = Image.open(MK + r"\tick.png").convert("RGBA")
FOOT = Image.open(MK + r"\footprint.png").convert("RGBA")
DOT = Image.open(MK + r"\hop_dot.png").convert("RGBA")
BG = (24, 36, 33)
CREAM = (242, 233, 212)
INK = (62, 46, 36)
HAND = "C:/Windows/Fonts/segoeprb.ttf"
SERIF = "C:/Windows/Fonts/georgia.ttf"
SERIF_I = "C:/Windows/Fonts/georgiai.ttf"
SANS = "C:/Windows/Fonts/segoeui.ttf"
YAHEI = "C:/Windows/Fonts/msyh.ttc"

ROOMS = ["Shadow Steps", "The Rope", "Dusk", "Wait for the Sun", "The Curtain",
         "The Right Hour", "Over the Wardrobe", "Let It Fall", "Two Ropes", "The Blinds",
         "Over and Under", "Curtain Call", "The Highest Window", "Both Sides", "Home"]
# where the roll stops once k rooms are cleared (strip x): just past room k+1's thing
EDGES = [192, 262, 486, 604, 700, 812, 990, 1094, 1224, 1428, 1530, 1652, 1862, 2094, 2158]
# each room's slip (strip x, y, tilt) and where the kid stands at that station (strip x, feet y)
SLIPS = [(140, 400, -6), (238, 444, 5), (430, 428, -3), (462, 378, 4), (690, 440, -4),
         (770, 384, 5), (815, 330, -5), (1040, 432, 4), (1212, 352, -4), (1445, 300, 5),
         (1395, 404, -3), (1578, 432, 4), (1770, 398, -4), (1995, 408, 3), (2028, 452, -5)]
STAND = [(100, 425), (205, 490), (350, 490), (515, 405), (690, 490),
         (725, 490), (825, 490), (1040, 490), (1170, 490), (1340, 432),
         (1460, 432), (1612, 490), (1765, 490), (1995, 490), (2060, 490)]
FLOOR = 490


def font(path, size):
    return ImageFont.truetype(path, size)


# ---------- the kid, as the game draws it: body frame + eyes + the safety pin ----------

KID_DIR = ROOT + r"\Assets\Art\Characters\ShadowKid"
KID = json.load(open(KID_DIR + r"\kid.json", encoding="utf-8"))
PIN = Image.open(ROOT + r"\Assets\Resources\KidPin.png").convert("RGBA")


def kid(frame="kid_idle_01", expr="open", facing=1, pin_angle=0.0):
    """RGBA image of the kid at the game's frame resolution, and its feet point (x, y) in that image."""
    names = KID["frames"]
    i = names.index(frame + ".png")
    body = Image.open(KID_DIR + "\\" + frame + ".png").convert("RGBA")
    ppu = KID["pixelsPerUnit"]
    w, h = body.size
    feet = (KID["pivot"][0] * w, (1 - KID["pivot"][1]) * h)
    hd = KID["heads"][i]
    cx, cy, r = feet[0] + hd["x"] * ppu, feet[1] - hd["y"] * ppu, hd["r"] * ppu
    pad = int(r * 2)
    im = Image.new("RGBA", (w + pad * 2, h + pad), (0, 0, 0, 0))
    im.alpha_composite(body, (pad, pad))
    cx, cy = cx + pad, cy + pad
    feet = (feet[0] + pad, feet[1] + pad)
    face = KID["face"]
    eye = Image.open(KID_DIR + ("\\kid_eye_happy.png" if expr == "happy" else "\\kid_eye.png")).convert("RGBA")
    for key, wmul in (("nearEye", 1.0), ("farEye", face["farEyeWidth"])):
        ex, ey = face[key]
        ew = face["eyeSize"][0] * r * wmul * (1.55 if expr == "happy" else 1)
        eh = face["eyeSize"][1] * r * (0.62 if expr == "happy" else 1)
        e = eye.resize((max(2, int(ew)), max(2, int(eh))), Image.LANCZOS)
        lift = 0.06 * r if expr == "happy" else 0
        im.alpha_composite(e, (int(cx + ex * r - e.width / 2), int(cy - ey * r - lift - e.height / 2)))
    # the pin hangs from its clasp
    pw = 1.022 * r
    p = PIN.resize((int(pw), int(pw * PIN.height / PIN.width)), Image.LANCZOS)
    px, py = 0.198 * p.width, (1 - 0.793) * p.height
    if pin_angle:
        big = Image.new("RGBA", (p.width * 3, p.height * 3), (0, 0, 0, 0))
        big.alpha_composite(p, (p.width + 0, p.height + 0))
        p = big.rotate(pin_angle, center=(p.width + px, p.height + py), resample=Image.BICUBIC)
        px, py = p.width / 3 + px, p.height / 3 + py
    ax, ay = cx - 0.42 * r, cy + 1.02 * r
    im.alpha_composite(p, (int(ax - px), int(ay - py)))
    if facing < 0:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
        feet = (im.width - feet[0], feet[1])
    return im, feet


def kid_scaled(height_px, **kw):
    im, feet = kid(**kw)
    s = height_px / (0.95 * KID["pixelsPerUnit"])
    im2 = im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))), Image.LANCZOS)
    return im2, (feet[0] * s, feet[1] * s)


def put_kid(canvas, x, y, height_px, **kw):
    im, feet = kid_scaled(height_px, **kw)
    canvas.alpha_composite(im, (int(x - feet[0]), int(y - feet[1])))


# ---------- the scroll ----------

class View:
    """The strip seen on screen: strip point (sx, sy) -> screen (x, y)."""

    def __init__(self, k, left, top):
        self.k, self.left, self.top = k, left, top

    def S(self, sx, sy):
        return self.k * (sx - self.left), self.top + self.k * (sy - BOX[1])


def draw_scroll(canvas, view, edge, roll_fat=1.0, glow=0.9, open_from=None):
    """Paper from the strip's left end up to x = edge, the roll sitting on the edge, warm light under the roll."""
    k = view.k
    x0, y0, x1, y1 = BOX
    edge = min(edge, x1)
    start = max(x0, int(view.left) - 2)
    paper = STRIP.crop((start, y0, edge, y1)).copy()
    # the paper curls into the roll over its last few pixels
    curve = 22
    px = paper.load()
    for x in range(max(0, paper.width - curve), paper.width):
        kk = 1 - 0.30 * ((x - (paper.width - curve)) / curve) ** 2
        for y in range(paper.height):
            r, g, b, a = px[x, y]
            if a:
                px[x, y] = (int(r * kk), int(g * kk), int(b * kk), a)
    pw, ph = int(paper.width * k), int(paper.height * k)
    big = paper.resize((pw, ph), Image.LANCZOS)
    X, Y = view.S(start, y0)
    # shadow under the paper
    sh = Image.new("L", canvas.size, 0)
    ImageDraw.Draw(sh).rectangle([X + 8, Y + 14, X + pw + 8, Y + ph + 12], fill=150)
    canvas.paste((0, 0, 0), (0, 0), sh.filter(ImageFilter.GaussianBlur(14)))
    canvas.alpha_composite(big, (int(X), int(Y)))
    if edge >= x1:
        return
    # warm light leaking from under the roll (home is in there)
    ex, _ = view.S(edge, y0)
    if glow > 0:
        g = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        gd = ImageDraw.Draw(g)
        gd.ellipse([ex - 140 * k / 2.2, Y + ph * 0.45, ex + 20 * k / 2.2, Y + ph * 1.04], fill=(255, 196, 112, int(190 * glow)))
        g = g.filter(ImageFilter.GaussianBlur(36 * k / 2.2))
        canvas.alpha_composite(g)
    # the roll
    rh = int(ph * 1.06)
    rw = int(ROLL.width * rh / ROLL.height * 1.25 * roll_fat)
    r = ROLL.resize((max(4, rw), rh), Image.LANCZOS)
    rx, ry = int(ex - rw * 0.35), int(Y + (ph - rh) / 2)
    sh = Image.new("L", canvas.size, 0)
    ImageDraw.Draw(sh).rounded_rectangle([rx + 8, ry + 12, rx + rw + 10, ry + rh + 12], radius=rw // 2, fill=170)
    canvas.paste((0, 0, 0), (0, 0), sh.filter(ImageFilter.GaussianBlur(12)))
    canvas.alpha_composite(r, (rx, ry))
    # a thin line of warm light along the roll's lower seam
    if glow > 0:
        g = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
        ImageDraw.Draw(g).line([(rx + rw * 0.16, ry + rh * 0.62), (rx + rw * 0.12, ry + rh * 0.95)], fill=(255, 214, 140, int(200 * glow)), width=max(2, int(4 * k / 2.2)))
        canvas.alpha_composite(g.filter(ImageFilter.GaussianBlur(3)))


def scaled(im, width):
    im = im.crop(im.getbbox())
    return im.resize((max(1, int(width)), max(1, int(im.height * width / im.width))), Image.LANCZOS)


def slip(canvas, xy, num, state, angle=0, k=2.2, lifted=False):
    s_ = k / 2.4
    w = (92 if state == "current" else 78) * s_
    s = scaled(SLIP_CUR if state == "current" else SLIP, w)
    c = Image.new("RGBA", (int(200 * s_), int(200 * s_)), (0, 0, 0, 0))
    cc = c.width / 2
    c.alpha_composite(s, (int(cc - s.width / 2), int(cc - s.height / 2)))
    d = ImageDraw.Draw(c)
    f = font(HAND, int((32 if state == "current" else 27) * s_))
    if num is not None:
        d.text((cc - (5 * s_ if state == "done" else 0), cc + s.height * .08), "%02d" % num, font=f,
               fill=(INK if state == "current" else (112, 94, 78)) + (255,), anchor="mm")
    if state == "done":
        t = scaled(TICK, 34 * s_)
        c.alpha_composite(t, (int(cc + s.width / 2 - 26 * s_), int(cc - s.height / 2 + 4 * s_)))
    c = c.rotate(angle, resample=Image.BICUBIC)
    a = c.split()[3]
    off = (6, 11) if lifted else (3, 4)
    sh = Image.new("RGBA", c.size, (30, 20, 15, 0))
    sh.putalpha(a.filter(ImageFilter.GaussianBlur(5 if lifted else 2.5)).point(lambda v: int(v * (.45 if lifted else .3))))
    x, y = xy
    if lifted:
        y -= 8
    canvas.alpha_composite(sh, (int(x - cc + off[0]), int(y - cc + off[1])))
    canvas.alpha_composite(c, (int(x - cc), int(y - cc)))


def glow(canvas, xy, r, colour, strength):
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    x, y = xy
    ImageDraw.Draw(layer).ellipse([x - r, y - r, x + r, y + r], fill=tuple(colour) + (int(150 * strength),))
    canvas.alpha_composite(layer.filter(ImageFilter.GaussianBlur(r * .4)))


def walk(canvas, view, a, b, step=12):
    """Footprints along the floor from strip point a to b (strip px)."""
    fs = scaled(FOOT, 19 * view.k / 2.4)
    fs.putalpha(fs.split()[3].point(lambda v: int(v * .62)))
    (xa, ya), (xb, yb) = view.S(*a), view.S(*b)
    L = math.hypot(xb - xa, yb - ya)
    n = max(1, int(L // (step * view.k)))
    for i in range(n + 1):
        t = i / n
        x, y = xa + (xb - xa) * t, ya + (yb - ya) * t + (4 if i % 2 else -4) * view.k / 2.4
        canvas.alpha_composite(fs, (int(x - fs.width / 2), int(y - fs.height / 2)))


def hop(canvas, view, a, b, height):
    ds = scaled(DOT, 8 * view.k / 2.4)
    ds.putalpha(ds.split()[3].point(lambda v: int(v * .7)))
    (xa, ya), (xb, yb) = view.S(*a), view.S(*b)
    for i in range(1, 9):
        t = i / 9
        x = xa + (xb - xa) * t
        y = ya + (yb - ya) * t - 4 * height * view.k * t * (1 - t)
        canvas.alpha_composite(ds, (int(x - ds.width / 2), int(y - ds.height / 2)))


def trail(canvas, view, upto):
    """The kid's route from station 1 to station `upto` (1-based): walks on the floor, hops where it climbs."""
    pts = STAND[:upto]
    for i in range(1, len(pts)):
        (x0, y0), (x1, y1) = pts[i - 1], pts[i]
        if abs(y0 - y1) < 2 and y0 == FLOOR:
            walk(canvas, view, (x0 + 10, y0 + 2), (x1 - 10, y1 + 2))
        else:
            # down/up between a ledge and the floor, with a short walk on the floor between
            if y0 != FLOOR:
                hop(canvas, view, (x0 + 12, y0), (x0 + 50, FLOOR + 2), 20)
                x0 = x0 + 50
            if y1 != FLOOR:
                walk(canvas, view, (x0 + 10, FLOOR + 2), (x1 - 55, FLOOR + 2))
                hop(canvas, view, (x1 - 45, FLOOR + 2), (x1 - 10, y1), 26)
            else:
                walk(canvas, view, (x0 + 10, FLOOR + 2), (x1 - 10, y1 + 2))


def label_panel(canvas, xy, title, sub, k=1.0):
    d = ImageDraw.Draw(canvas)
    f1, f2 = font(SERIF, int(26 * k)), font(YAHEI, int(17 * k))
    x, y = xy
    w = max(d.textlength(title, font=f1), d.textlength(sub, font=f2)) + 28 * k
    h = 78 * k
    box = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(box).rounded_rectangle([x, y, x + w, y + h], radius=8, fill=(250, 243, 226, 236), outline=(120, 96, 72, 255), width=2)
    canvas.alpha_composite(box)
    d.text((x + 14 * k, y + 10 * k), title, font=f1, fill=INK)
    d.text((x + 14 * k, y + 46 * k), sub, font=f2, fill=(120, 100, 82))
