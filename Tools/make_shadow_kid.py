"""
Turns the artist's shadow-kid frames into game sprites, finds the head in every frame,
draws the eye shapes the game lays over the head, and stitches a small mark onto the cape.

    python Tools/make_shadow_kid.py [folder with 站立N.PNG / 走姿N.PNG] [--mark button|patch|none]
      (with no folder it reads idle_N.png / walk_N.png from ArtSource/ShadowKid)

Writes:
    ArtSource/ShadowKid/idle_N.png, walk_N.png   untouched copies of the artist's frames
    Assets/Art/Characters/ShadowKid/*.png        cropped, recoloured, 1/4 size frames + eye shapes
    Assets/Art/Characters/ShadowKid/kid.json     pivot, pixels-per-unit and the head circle per frame
    ArtReview/ShadowKid/*                        contact sheet, expressions, cape marks, animated previews
"""
import json
import math
import os
import shutil
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC_COPY = os.path.join(ROOT, "ArtSource", "ShadowKid")
OUT = os.path.join(ROOT, "Assets", "Art", "Characters", "ShadowKid")
REVIEW = os.path.join(ROOT, "ArtReview", "ShadowKid")

IDLE, WALK = 5, 10
CROP = (416, 160, 1536, 1864)      # common box around every frame (source pixels)
SCALE = 4                          # game frames are 1/4 of the source
BASELINE = 1818                    # feet line in the source frames
WORLD_HEIGHT = 0.95                # idle kid, feet to top of head, in world units

BODY = (5, 5, 8)                   # ShadowPlayer material colour (0.02, 0.02, 0.03)
CREAM = (242, 237, 217)            # ShadowEye material colour (0.95, 0.93, 0.85)
PATCH = (62, 54, 66)               # a worn, lighter cloth sewn onto the cape

# Face layout in head-radius units, x towards where the kid faces, y up.
FACE = {
    "nearEye": [0.20, -0.10],
    "farEye": [0.64, -0.06],
    "eyeSize": [0.27, 0.42],       # width, height of the near eye
    "farEyeWidth": 0.78,           # the far eye is turned away a little
}

# Eye shapes (all cream, transparent around), canvas sizes in pixels.
EYE_CANVAS = (64, 96)
HAPPY_CANVAS = (96, 64)


def gather(src):
    names = {}
    for f in os.listdir(src):
        stem, ext = os.path.splitext(f)
        if ext.lower() != ".png":
            continue
        num = "".join(c for c in stem if c.isdigit())
        if not num:
            continue
        if stem.startswith("站立") or stem.startswith("idle"):
            names[("idle", int(num))] = os.path.join(src, f)
        elif stem.startswith("走姿") or stem.startswith("walk"):
            names[("walk", int(num))] = os.path.join(src, f)
    frames = [("idle", i) for i in range(1, IDLE + 1)] + [("walk", i) for i in range(1, WALK + 1)]
    missing = [f for f in frames if f not in names]
    if missing:
        sys.exit("missing frames: %s" % missing)
    return [(k, names[k]) for k in frames]


class Mask:
    def __init__(self, im):
        self.lum = im.convert("L").load()
        self.a = im.getchannel("A").load()
        self.w, self.h = im.size

    def dark(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h and self.a[x, y] > 128 and self.lum[x, y] < 100

    def solid(self, x, y):
        return 0 <= x < self.w and 0 <= y < self.h and self.a[x, y] > 200

    def light_inside(self, x, y):
        return self.solid(x, y) and self.lum[x, y] >= 90

    def span(self, y, x0):
        """Solid run on row y that contains x0 (or None)."""
        if not self.solid(x0, y):
            return None
        l = r = x0
        while self.solid(l - 1, y):
            l -= 1
        while self.solid(r + 1, y):
            r += 1
        return l, r


def fit_circle(pts):
    # Kasa fit: x^2 + y^2 + D x + E y + F = 0, least squares.
    sxx = sxy = syy = sx = sy = n = 0.0
    sxz = syz = sz = 0.0
    for x, y in pts:
        z = x * x + y * y
        sxx += x * x; sxy += x * y; syy += y * y
        sx += x; sy += y; n += 1
        sxz += x * z; syz += y * z; sz += z
    D, E, F = solve3([[sxx, sxy, sx], [sxy, syy, sy], [sx, sy, n]], [-sxz, -syz, -sz])
    cx, cy = -D / 2, -E / 2
    return cx, cy, math.sqrt(cx * cx + cy * cy - F)


def solve3(m, v):
    a = [row[:] + [v[i]] for i, row in enumerate(m)]
    for c in range(3):
        p = max(range(c, 3), key=lambda r: abs(a[r][c]))
        a[c], a[p] = a[p], a[c]
        for r in range(3):
            if r != c:
                f = a[r][c] / a[c][c]
                for k in range(c, 4):
                    a[r][k] -= f * a[c][k]
    return [a[i][3] / a[i][i] for i in range(3)]


def find_head(mask):
    dark, w, h = mask.dark, mask.w, mask.h
    top = next(y for y in range(h) if any(dark(x, y) for x in range(0, w, 2)))
    # the head is the widest thing in the first ~380 px (the collar starts lower down)
    best = None
    for y in range(top, top + 380, 4):
        xs = [x for x in range(0, w, 2) if dark(x, y)]
        if xs and (best is None or xs[-1] - xs[0] > best[1] - best[0]):
            best = (xs[0], xs[-1], y)
    cx0 = (best[0] + best[1]) // 2
    r0 = (best[1] - best[0]) / 2
    pts = []
    for y in range(top + 4, int(top + 1.3 * r0), 3):
        if not dark(cx0, y):
            continue
        l = cx0
        while l > 0 and dark(l - 1, y):
            l -= 1
        r = cx0
        while r < w - 1 and dark(r + 1, y):
            r += 1
        pts += [(l, y), (r + 1, y)]
    for x in range(int(cx0 - 0.6 * r0), int(cx0 + 0.6 * r0), 6):
        for y in range(top - 2, top + 200):
            if dark(x, y):
                pts.append((x, y))
                break
    return fit_circle(pts)


def find_collar(mask, head):
    """y of the pale line where the collar meets the head."""
    cx, cy, r = head
    ys = [y for y in range(int(cy + 0.4 * r), int(cy + 1.3 * r))
          for x in range(int(cx - 1.1 * r), int(cx + 1.1 * r), 3) if mask.light_inside(x, y)]
    if not ys:
        return cy + 0.8 * r
    ys.sort()
    return ys[len(ys) // 2]


def recolour(im):
    """Black body -> player colour, the pale collar line -> cream, alpha untouched."""
    lum = im.convert("L")
    a = im.getchannel("A")
    lut = [tuple(int(BODY[c] + (CREAM[c] - BODY[c]) * (v / 255.0)) for c in range(3)) for v in range(256)]
    chans = [lum.point([lut[v][c] for v in range(256)]) for c in range(3)]
    return Image.merge("RGBA", chans + [a])


def shrink(im):
    im = im.crop(CROP)
    w, h = im.size
    return im.convert("RGBa").resize((w // SCALE, h // SCALE), Image.LANCZOS).convert("RGBA")


# ---------- cape marks ----------

def mark_spot(mask, head, collar, kind):
    """Where the mark goes in this frame: a point well inside the cape."""
    cx, cy, r = head
    if kind == "button":
        y = int(collar + 0.55 * r)
        sp = mask.span(y, int(cx + 0.2 * r)) or mask.span(y, int(cx))
        x = sp[1] - 0.34 * r
        return x, y, 0.0
    if kind == "pin":
        # a big white safety pin across the collar: clasp just under the chin on the back side,
        # slanting about 40 degrees down toward the front, its coil on the chest
        y = int(collar + 0.56 * r)
        sp = mask.span(y, int(cx)) or mask.span(y, int(cx + 0.2 * r))
        x = (sp[0] + sp[1]) / 2 - 0.02 * r
        return x, y, -40.0
    y = int(collar + 1.85 * r)
    sp = mask.span(y, int(cx)) or mask.span(y, int(cx - 0.3 * r))
    x = sp[0] + 0.40 * (sp[1] - sp[0])
    return x, y, -9.0


def draw_mark(im, mask, spot, r, kind, ss=3):
    """Paint the mark into a full-size frame, clipped to the silhouette."""
    x, y, angle = spot
    size = int({"button": 0.30, "pin": 1.05}.get(kind, 0.74) * r * 1.4)
    S = size * ss
    tile = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(tile)
    c = S / 2
    if kind == "pin":
        # drawn lying flat (clasp left, coil right), then turned by the spot's angle
        L = 1.12 * r * ss                 # end to end
        w = max(3, int(0.075 * r * ss))   # wire
        x0, x1 = c - L / 2, c + L / 2
        gap = 0.10 * r * ss               # between the two wires
        coil = 0.13 * r * ss
        # the two wires, meeting at the coil
        d.line([(x0 + 0.20 * r * ss, c - gap), (x1 - coil, c - gap * 0.35)], fill=CREAM + (255,), width=w)
        d.line([(x0 + 0.20 * r * ss, c + gap), (x1 - coil, c + gap * 0.35)], fill=CREAM + (255,), width=w)
        # the coil: a ring
        cxk = x1 - coil
        d.ellipse([cxk - coil, c - coil, cxk + coil, c + coil], outline=CREAM + (255,), width=w)
        # the clasp: a rounded cap over the wire ends, with a dark slot
        cap_w, cap_h = 0.30 * r * ss, 0.34 * r * ss
        d.rounded_rectangle([x0, c - cap_h / 2, x0 + cap_w, c + cap_h / 2], radius=cap_h * 0.45, fill=CREAM + (255,))
        d.line([(x0 + cap_w * 0.35, c - cap_h * 0.12), (x0 + cap_w * 0.92, c - cap_h * 0.12)], fill=BODY + (255,), width=max(2, w // 2))
    elif kind == "button":
        rad = 0.15 * r * ss
        d.ellipse([c - rad, c - rad, c + rad, c + rad], fill=CREAM + (255,))
        hole = 0.032 * r * ss
        for dx in (-0.045, 0.045):
            hx = c + dx * r * ss
            d.ellipse([hx - hole, c - hole, hx + hole, c + hole], fill=BODY + (255,))
    else:
        half = 0.34 * r * ss
        d.rectangle([c - half, c - half * 0.86, c + half, c + half * 0.86], fill=PATCH + (255,))
        # running stitch just inside the edge
        inset, dash, gap, th = half * 0.8, 0.07 * r * ss, 0.055 * r * ss, max(2, int(0.028 * r * ss))
        edges = [((-inset, -inset * 0.82), (inset, -inset * 0.82)), ((inset, -inset * 0.82), (inset, inset * 0.82)),
                 ((inset, inset * 0.82), (-inset, inset * 0.82)), ((-inset, inset * 0.82), (-inset, -inset * 0.82))]
        for (x0, y0), (x1, y1) in edges:
            length = math.hypot(x1 - x0, y1 - y0)
            t = 0.0
            while t < length:
                t1 = min(length, t + dash)
                d.line([(c + x0 + (x1 - x0) * t / length, c + y0 + (y1 - y0) * t / length),
                        (c + x0 + (x1 - x0) * t1 / length, c + y0 + (y1 - y0) * t1 / length)],
                       fill=CREAM + (255,), width=th)
                t = t1 + gap
    tile = tile.rotate(angle, resample=Image.BICUBIC)
    tile = tile.convert("RGBa").resize((size, size), Image.LANCZOS).convert("RGBA")
    ox, oy = int(x - size / 2), int(y - size / 2)
    # clip to the cape: only where the frame is solid
    clip = im.getchannel("A").crop((ox, oy, ox + size, oy + size))
    tile.putalpha(ImageChops.multiply(tile.getchannel("A"), clip))
    im.alpha_composite(tile, (ox, oy))


# ---------- eye shapes ----------

def eye_open(ss=4):
    w, h = EYE_CANVAS[0] * ss, EYE_CANVAS[1] * ss
    im = Image.new("RGBA", (w, h), CREAM + (0,))
    ImageDraw.Draw(im).ellipse([2 * ss, 2 * ss, w - 2 * ss, h - 2 * ss], fill=CREAM + (255,))
    return im.convert("RGBa").resize(EYE_CANVAS, Image.LANCZOS).convert("RGBA")


def eye_drowsy(ss=4):
    """The open eye with its top half gone: a heavy lid."""
    w, h = EYE_CANVAS[0] * ss, EYE_CANVAS[1] * ss
    im = Image.new("RGBA", (w, h), CREAM + (0,))
    d = ImageDraw.Draw(im)
    d.ellipse([2 * ss, 2 * ss, w - 2 * ss, h - 2 * ss], fill=CREAM + (255,))
    d.rectangle([0, 0, w, int(h * 0.5)], fill=CREAM + (0,))
    return im.convert("RGBa").resize(EYE_CANVAS, Image.LANCZOS).convert("RGBA")


def eye_happy(ss=4):
    """^ : a thick arch."""
    w, h = HAPPY_CANVAS[0] * ss, HAPPY_CANVAS[1] * ss
    im = Image.new("RGBA", (w, h), CREAM + (0,))
    d = ImageDraw.Draw(im)
    th = int(h * 0.30)
    for i in range(61):
        t = i / 60
        ang = math.pi * (1 - t)
        x = w / 2 + math.cos(ang) * (w / 2 - th * 0.6)
        y = h - th * 0.6 - math.sin(ang) * (h - th * 1.2)
        rr = th / 2
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=CREAM + (255,))
    return im.convert("RGBa").resize(HAPPY_CANVAS, Image.LANCZOS).convert("RGBA")


# ---------- main ----------

def main():
    args = [a for a in sys.argv[1:]]
    mark = "button"
    if "--mark" in args:
        i = args.index("--mark")
        mark = args[i + 1]
        del args[i:i + 2]
    src = args[0] if args else SRC_COPY
    frames = gather(src)
    os.makedirs(SRC_COPY, exist_ok=True)
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(REVIEW, exist_ok=True)
    for stale in ("kid_curl.png", "kid_curl.png.meta"):
        p = os.path.join(OUT, stale)
        if os.path.exists(p):
            os.remove(p)

    heads, files, full, spots = [], [], [], {"button": [], "patch": [], "pin": []}
    for (kind, i), path in frames:
        copy = os.path.join(SRC_COPY, "%s_%d.png" % (kind, i))
        if os.path.abspath(path) != os.path.abspath(copy):
            shutil.copyfile(path, copy)
        im = Image.open(path).convert("RGBA")
        mask = Mask(im)
        head = find_head(mask)
        collar = find_collar(mask, head)
        for k in spots:
            spots[k].append(mark_spot(mask, head, collar, k))
        heads.append(head)
        frame = recolour(im)
        full.append((frame, mask))
        if mark in spots:
            frame = frame.copy()
            draw_mark(frame, mask, spots[mark][-1], head[2], mark)
        name = "kid_%s_%02d.png" % (kind, i)
        shrink(frame).save(os.path.join(OUT, name))
        files.append(name)
        print("%-16s head (%.0f, %.0f) r %.0f  collar %d" % (name, head[0], head[1], head[2], collar))

    idle_heads = heads[:IDLE]
    pivot_x = sum(h[0] for h in idle_heads) / IDLE
    idle_top = min(h[1] - h[2] for h in idle_heads)
    ppu_src = (BASELINE - idle_top) / WORLD_HEIGHT
    cw, ch = CROP[2] - CROP[0], CROP[3] - CROP[1]
    data = {
        "pixelsPerUnit": ppu_src / SCALE,
        "pivot": [(pivot_x - CROP[0]) / cw, 1 - (BASELINE - CROP[1]) / ch],
        "frames": files,
        "idleCount": IDLE,
        "walkCount": WALK,
        "mark": mark,
        # head circle in world units, relative to the feet pivot (y up)
        "heads": [{"x": (cx - pivot_x) / ppu_src, "y": (BASELINE - cy) / ppu_src, "r": r / ppu_src} for cx, cy, r in heads],
        "face": FACE,
    }
    eyes = {"open": eye_open(), "drowsy": eye_drowsy(), "happy": eye_happy()}
    eyes["open"].save(os.path.join(OUT, "kid_eye.png"))
    eyes["drowsy"].save(os.path.join(OUT, "kid_eye_drowsy.png"))
    eyes["happy"].save(os.path.join(OUT, "kid_eye_happy.png"))
    with open(os.path.join(OUT, "kid.json"), "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1)

    previews(full, heads, spots, eyes, mark)


# ---------- previews (same layout maths as the game) ----------

BG = (196, 178, 150, 255)


def face_on(im, head, eyes, expr="open", look=(0.0, 0.0)):
    """Paste the eyes onto a full-size source frame (facing right)."""
    cx, cy, r = head
    out = im.copy()
    for key, wmul in (("nearEye", 1.0), ("farEye", FACE["farEyeWidth"])):
        ex = cx + (FACE[key][0] + look[0]) * r
        ey = cy - (FACE[key][1] + look[1]) * r
        ew, eh = FACE["eyeSize"][0] * r * wmul, FACE["eyeSize"][1] * r
        if expr == "wide":
            ew, eh = ew * 1.18, eh * 1.18
        if expr == "happy":
            e = eyes["happy"].resize((max(1, int(ew * 1.55)), max(1, int(eh * 0.62))), Image.LANCZOS)
            ey -= 0.06 * r
        else:
            e = eyes["drowsy" if expr == "drowsy" else "open"].resize((max(1, int(ew)), max(1, int(eh))), Image.LANCZOS)
        out.alpha_composite(e, (int(ex - e.width / 2), int(ey - e.height / 2)))
    return out


def card(im, box, height):
    t = im.crop(box)
    t = t.resize((int(height * t.width / t.height), height), Image.LANCZOS)
    c = Image.new("RGBA", t.size, BG)
    c.alpha_composite(t)
    return c


def label(img, text, xy):
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    except OSError:
        font = None
    ImageDraw.Draw(img).text(xy, text, fill=(70, 40, 30, 255), font=font)


def previews(full, heads, spots, eyes, mark):
    def marked(k, kind):
        frame, mask = full[k]
        if kind not in spots:
            return frame
        f = frame.copy()
        draw_mark(f, mask, spots[kind][k], heads[k][2], kind)
        return f

    box = (300, 120, 1750, 1900)

    # every frame, as the game will show it
    cell = 320
    sheet = Image.new("RGBA", (cell * 5, cell * 3), BG)
    for k in range(len(full)):
        t = card(face_on(marked(k, mark), heads[k], eyes), box, cell)
        sheet.alpha_composite(t, ((k % 5) * cell + (cell - t.width) // 2, (k // 5) * cell))
    sheet.convert("RGB").save(os.path.join(REVIEW, "sheet.png"))

    # expressions on the first idle frame
    exprs = [("平常", "open", (0, 0)), ("睁大（跳/掉）", "wide", (0, 0.06)), ("^ ^（落地/到窗）", "happy", (0, 0)),
             ("往后张望", "open", (-0.28, 0.02)), ("犯困", "drowsy", (0, -0.02))]
    hb = (560, 230, 1560, 1250)
    h = 300
    strip = Image.new("RGBA", (h * len(exprs), h + 30), BG)
    for i, (name, expr, look) in enumerate(exprs):
        t = card(face_on(marked(0, mark), heads[0], eyes, expr, look), hb, h)
        strip.alpha_composite(t, (i * h, 30))
        label(strip, name, (i * h + 8, 4))
    strip.convert("RGB").save(os.path.join(REVIEW, "expressions.png"))

    # cape marks side by side: big, and at the size the game draws the kid (~110 px tall)
    kinds = ["button", "patch"]
    big_h, small_h = 560, 110
    marks = Image.new("RGBA", ((big_h * 2 // 3 + 40) * 2 + 260, big_h + 30), BG)
    x = 0
    for kind in kinds:
        t = card(face_on(marked(0, kind), heads[0], eyes), box, big_h)
        marks.alpha_composite(t, (x, 30))
        label(marks, {"button": "纽扣", "patch": "补丁"}[kind], (x + 10, 8))
        x += t.width + 40
    for j, kind in enumerate(kinds):
        for n, k in enumerate((0, IDLE + 2)):
            t = card(face_on(marked(k, kind), heads[k], eyes), box, small_h)
            marks.alpha_composite(t, (x + n * (t.width + 6), 60 + j * (small_h + 40)))
        label(marks, "游戏里的大小", (x, 40))
    marks.convert("RGB").save(os.path.join(REVIEW, "cape_marks.png"))

    def gif(seq, name, ms):
        imgs = [card(im, box, 420).convert("P", palette=Image.ADAPTIVE, colors=64) for im in seq]
        imgs[0].save(os.path.join(REVIEW, name), save_all=True, append_images=imgs[1:], duration=ms, loop=0, disposal=2)

    shown = [face_on(marked(k, mark), heads[k], eyes) for k in range(len(full))]
    idle = shown[:IDLE]
    gif(idle + idle[-2:0:-1], "idle.gif", 160)
    gif(shown[IDLE:], "walk.gif", 80)


if __name__ == "__main__":
    main()
