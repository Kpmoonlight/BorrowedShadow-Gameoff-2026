"""
Jump frames for the shadow kid, made from the artist's idle frame: the legs are taken off,
the cape is bent (squashed, stretched, flared, lifted, trailing) and new stick legs are drawn
in the artist's style (thin, slightly tapered, flat wedge feet).

    python Tools/make_shadow_kid_jump.py

Writes:
    ArtSource/ShadowKid/jump_N.png        full-size black frames, same canvas as the artist's
    ArtReview/ShadowKid/jump_sheet.png    the frames side by side, with eyes and the cape mark
    ArtReview/ShadowKid/jump.gif          a whole jump: crouch, take-off, rise, top, fall, land
    ArtReview/ShadowKid/jump_small.gif    the same at the size the game draws the kid
"""
import json
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_shadow_kid as kid  # noqa: E402

ROOT = kid.ROOT
SRC = kid.SRC_COPY
REVIEW = kid.REVIEW
BASELINE = kid.BASELINE
INK = (0, 0, 0, 255)          # the artist's frames are plain black; recolour() turns them into the player colour

# ---------- poses ----------
# Units: head radii (r = 287 source px). x is towards where the kid faces, y is up.
#   head:   how far the head (and the top of the cape) moves
#   sx:     width of the cape at the hem, 1 = as drawn
#   flare:  extra width growing towards the hem
#   lift:   hem corners go up (+) or down (-)
#   trail:  hem pulled back, behind the kid
#   ripple: a wave along the hem
#   hip:    where the hem centre goes, relative to where it is in the idle frame
#   legs:   per leg, back leg first: hip, knee, ankle (relative to the idle hem centre; an ankle at -0.92 or
#           lower stands on the ground line), foot angle in degrees (0 = flat, toe forward; -90 = toe straight
#           down) and whether the foot is turned out backwards like the back foot in the idle duck stance
POSES = [
    dict(name="crouch", label="蓄力", head=(0.04, -0.40), sx=1.07, flare=0.10, lift=-0.05, trail=0.0, ripple=0.0,
         hip=(0.02, -0.30),
         legs=[((-0.36, -0.22), (-0.05, -0.62), (-0.40, -0.93), 0, True),
               ((0.36, -0.22), (0.70, -0.55), (0.42, -0.93), 0, False)]),
    dict(name="takeoff", label="起跳", head=(0.10, 0.28), sx=0.92, flare=-0.06, lift=-0.10, trail=0.22, ripple=0.0,
         hip=(0.04, 0.12),
         legs=[((-0.30, 0.10), (-0.34, -0.38), (-0.40, -0.80), -18, True),
               ((0.30, 0.10), (0.28, -0.38), (0.24, -0.80), -18, False)]),
    dict(name="rise", label="上升", head=(0.06, 0.12), sx=0.95, flare=0.0, lift=-0.18, trail=0.32, ripple=0.04,
         hip=(0.0, 0.10),
         legs=[((-0.28, 0.10), (-0.05, -0.20), (-0.36, -0.42), -75, False),
               ((0.28, 0.10), (0.58, -0.12), (0.30, -0.38), -60, False)]),
    dict(name="top", label="最高点", head=(0.0, 0.0), sx=1.06, flare=0.14, lift=0.16, trail=0.08, ripple=0.06,
         hip=(0.0, 0.12),
         legs=[((-0.28, 0.14), (0.00, -0.10), (-0.30, -0.30), -80, False),
               ((0.28, 0.14), (0.62, -0.02), (0.36, -0.26), -65, False)]),
    dict(name="fall", label="下落", head=(-0.02, -0.06), sx=1.00, flare=0.30, lift=0.50, trail=-0.06, ripple=0.08,
         hip=(0.0, 0.08),
         legs=[((-0.30, 0.10), (-0.36, -0.36), (-0.38, -0.76), -55, False),
               ((0.30, 0.10), (0.44, -0.32), (0.50, -0.70), -30, False)]),
    dict(name="land", label="落地", head=(0.02, -0.52), sx=1.14, flare=0.20, lift=-0.14, trail=0.0, ripple=0.03,
         hip=(0.0, -0.36),
         legs=[((-0.40, -0.26), (-0.20, -0.66), (-0.52, -0.93), 0, True),
               ((0.40, -0.26), (0.84, -0.60), (0.56, -0.93), 0, False)]),
]


# ---------- taking the legs off ----------

def run_width(mask, x, y):
    sp = mask.span(y, x)
    return sp[1] - sp[0] + 1 if sp else 0


def strip_legs(im, r):
    """Clear the legs and feet: everything thin that hangs below the cape."""
    mask = kid.Mask(im)
    seed_y = BASELINE - int(0.35 * r)
    seeds = []
    x = 0
    while x < mask.w:
        if mask.solid(x, seed_y):
            l = x
            while mask.solid(x, seed_y):
                x += 1
            if x - l < 0.25 * r:
                seeds.append(((l + x) // 2, seed_y))
        x += 1
    thin = 0.28 * r
    feet_top = BASELINE - int(0.22 * r)
    a = im.getchannel("A").load()
    seen = set()
    stack = list(seeds)
    widths = {}
    while stack:
        x, y = stack.pop()
        if (x, y) in seen or not (0 <= x < mask.w and 0 <= y < mask.h) or a[x, y] == 0:
            continue
        if y < feet_top:
            sp = mask.span(y, x)
            if sp is None:
                continue
            key = (y, sp[0])
            if key not in widths:
                widths[key] = sp[1] - sp[0] + 1
            if widths[key] >= thin:
                continue
        seen.add((x, y))
        stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    # and the soft edge pixels around them
    rim = set()
    for x, y in seen:
        for dy in range(-3, 4):
            for dx in range(-3, 4):
                q = (x + dx, y + dy)
                if 0 <= q[0] < mask.w and 0 <= q[1] < mask.h and 0 < a[q] <= 200:
                    rim.add(q)
    out = im.copy()
    px = out.load()
    for x, y in seen | rim:
        px[x, y] = (0, 0, 0, 0)
    hem = min(y for _, y in seen) if seen else BASELINE
    return out, [s[0] for s in seeds], hem


# ---------- bending the cape ----------

def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def make_warp(pose, head, collar, hem, r):
    """Forward map: idle-frame point -> posed point (source pixels, y down)."""
    cx = head[0]
    hdx, hdy = pose["head"][0] * r, -pose["head"][1] * r
    bx, by = pose["hip"][0] * r, -pose["hip"][1] * r
    span = hem - collar

    def f(x, y):
        t = (y - collar) / span
        tc = max(0.0, min(1.0, t))
        # head and collar ride on top of the cape, the hem rides on the hips
        k = smooth(t)
        ox = hdx * (1 - k) + bx * k
        oy = hdy * (1 - k) + by * k
        # width: as drawn at the collar, sx at the hem, plus flare
        u = (x - cx)
        scale = 1 + (pose["sx"] - 1) * tc + pose["flare"] * tc * tc
        nx = cx + u * scale
        # hem shapes
        side = max(-1.6, min(1.6, u / (1.4 * r)))
        t2 = tc * tc
        nx += -pose["trail"] * r * t2
        lift = -pose["lift"] * r * side * side * t2
        wave = pose["ripple"] * r * math.sin(side * 4.2 + 0.6) * t2 * tc
        ny = y + lift + wave
        # squash / stretch comes from the head and the hips moving by different amounts
        return nx + ox, ny + oy

    return f


def invert(f, X, Y, iters=14):
    x, y = X, Y
    for _ in range(iters):
        fx, fy = f(x, y)
        x, y = x + (X - fx), y + (Y - fy)
    return x, y


def warp(im, f, box, cell=16):
    """Apply forward map f to im, solving it backwards on a grid (PIL mesh transform)."""
    x0, y0, x1, y1 = box
    cols = (x1 - x0) // cell + 1
    rows = (y1 - y0) // cell + 1
    pts = {}
    for j in range(rows + 1):
        for i in range(cols + 1):
            X, Y = x0 + i * cell, y0 + j * cell
            pts[i, j] = invert(f, X, Y)
    mesh = []
    for j in range(rows):
        for i in range(cols):
            X, Y = x0 + i * cell, y0 + j * cell
            ul, ll, lr, ur = pts[i, j], pts[i, j + 1], pts[i + 1, j + 1], pts[i + 1, j]
            mesh.append(((X, Y, X + cell, Y + cell), (*ul, *ll, *lr, *ur)))
    return im.transform(im.size, Image.MESH, mesh, resample=Image.BICUBIC)


# ---------- legs ----------

def draw_leg(d, pts, width, foot_angle, mirror, grounded, r):
    """A stick leg like the artist's: thin, a touch thinner at the ankle, a flat wedge foot."""
    (hx, hy), (kx, ky), (ax, ay) = pts
    segs = [((hx, hy), (kx, ky), width, width * 0.95), ((kx, ky), (ax, ay), width * 0.95, width * 0.85)]
    for (px, py), (qx, qy), w0, w1 in segs:
        dx, dy = qx - px, qy - py
        ln = math.hypot(dx, dy) or 1
        nx, ny = -dy / ln, dx / ln
        poly = [(px + nx * w0 / 2, py + ny * w0 / 2), (qx + nx * w1 / 2, qy + ny * w1 / 2),
                (qx - nx * w1 / 2, qy - ny * w1 / 2), (px - nx * w0 / 2, py - ny * w0 / 2)]
        d.polygon(poly, fill=INK)
    for (px, py), w in (((kx, ky), width * 0.95), ((ax, ay), width * 0.85)):
        d.ellipse([px - w / 2, py - w / 2, px + w / 2, py + w / 2], fill=INK)
    # foot, in its own frame: s along the toe, t up from the sole. On the ground it is the artist's long
    # wedge; pointed in the air it is a little shorter and flatter so it doesn't read as a spike.
    a = math.radians(foot_angle)
    ux, uy = math.cos(a), -math.sin(a)              # toe direction (y down on screen)
    vx, vy = uy, -ux                                # top of the foot
    L, H, B = (0.50, 0.12, 0.07) if grounded else (0.36, 0.075, 0.035)
    shape = [(-B, 0.00), (-B - 0.01, 0.6 * H), (-0.02, H), (0.08, 0.85 * H), (0.6 * L, 0.42 * H), (L, 0.01),
             (0.94 * L, -0.015), (0.4 * L, -0.02), (0.00, -0.02)]
    foot = [((s * ux + t * vx) * r, (s * uy + t * vy) * r) for s, t in shape]
    if mirror:                                      # turned out backwards: reflect about the ankle
        foot = [(-x, y) for x, y in foot]
    d.polygon([(ax + x, ay + y) for x, y in foot], fill=INK)


# ---------- building a frame ----------

def build(base, head, collar, hem_y, hem_x, pose, r):
    f = make_warp(pose, head, collar, hem_y, r)
    box = (300, 120, 1780, 1900)
    cape = warp(base, f, box)
    body = cape.copy()
    d = ImageDraw.Draw(body)
    ox, oy = hem_x, hem_y
    w = 0.074 * r
    for (hip, knee, ankle, foot, mirror) in pose["legs"]:
        pts = [(ox + p[0] * r, oy - p[1] * r) for p in (hip, knee, ankle)]
        grounded = ankle[1] <= -0.9
        if grounded:                                 # standing: the sole is on the ground line
            pts[2] = (pts[2][0], BASELINE)
        draw_leg(d, pts, w, foot, mirror, grounded or pose["name"] == "takeoff", r)
    # the legs go under the cape: paint the cape back over them
    body.alpha_composite(cape)
    new_head = (head[0] + pose["head"][0] * r, head[1] - pose["head"][1] * r, r)
    return body, new_head


def main():
    os.makedirs(REVIEW, exist_ok=True)
    src = Image.open(os.path.join(SRC, "idle_1.png")).convert("RGBA")
    mask = kid.Mask(src)
    head = kid.find_head(mask)
    collar = kid.find_collar(mask, head)
    r = head[2]
    base, leg_xs, hem_y = strip_legs(src, r)
    hem_x = sum(leg_xs) / len(leg_xs)
    print("head", [round(v) for v in head], "collar", collar, "legs at", leg_xs, "hem", hem_y)

    frames, heads = [], []
    for n, pose in enumerate(POSES, 1):
        im, h = build(base, head, collar, hem_y, hem_x, pose, r)
        im.save(os.path.join(SRC, "jump_%d.png" % n))
        frames.append(im)
        heads.append(h)
        print("jump_%d %-8s head (%.0f, %.0f)" % (n, pose["name"], h[0], h[1]))
    previews(src, frames, heads)


# ---------- previews ----------

def dressed(im, head, mark, expr, look):
    m = kid.Mask(im)
    frame = kid.recolour(im)
    if mark in ("button", "patch", "pin"):
        collar = kid.find_collar(m, head)
        kid.draw_mark(frame, m, kid.mark_spot(m, head, collar, mark), head[2], mark)
    eyes = {"open": kid.eye_open(), "drowsy": kid.eye_drowsy(), "happy": kid.eye_happy()}
    return kid.face_on(frame, head, eyes, expr, look)


def previews(idle_src, frames, heads):
    try:
        mark = json.load(open(os.path.join(kid.OUT, "kid.json"), encoding="utf-8")).get("mark", "button")
    except OSError:
        mark = "button"
    idle_head = kid.find_head(kid.Mask(idle_src))
    exprs = [("open", (0, 0)), ("wide", (0, 0.06)), ("wide", (0, 0.07)), ("wide", (0, 0.02)),
             ("wide", (0, -0.07)), ("open", (0, -0.02))]
    shown = [dressed(im, h, mark, e, l) for im, h, (e, l) in zip(frames, heads, exprs)]
    idle = dressed(idle_src, idle_head, mark, "open", (0, 0))

    box = (300, 0, 1750, 1900)
    BG = kid.BG

    # sheet: idle for reference, then the six poses
    cell_h = 420
    cards = [kid.card(idle, box, cell_h)] + [kid.card(im, box, cell_h) for im in shown]
    labels = ["站着（原画）"] + [p["label"] for p in POSES]
    cw = cards[0].width
    sheet = Image.new("RGBA", (cw * len(cards), cell_h + 34), BG)
    for i, (c, t) in enumerate(zip(cards, labels)):
        sheet.alpha_composite(c, (i * cw, 34))
        kid.label(sheet, t, (i * cw + 10, 6))
    sheet.convert("RGB").save(os.path.join(REVIEW, "jump_sheet.png"))

    # animated: the kid moves along a jump arc on a tall canvas
    seq = [(idle, 0, 300), (shown[0], 0, 140), (shown[1], 0.0, 70), (shown[2], 0.55, 120),
           (shown[3], 0.80, 170), (shown[4], 0.45, 120), (shown[4], 0.12, 60), (shown[5], 0, 120),
           (shown[0], 0, 80), (idle, 0, 600)]

    def gif(name, h, colours=64):
        W = int(h * 0.9)
        H = int(h * 1.55)
        imgs, ms = [], []
        for im, up, dur in seq:
            c = im.crop(box)
            c = c.resize((int(h * c.width / c.height), h), Image.LANCZOS)
            canvas = Image.new("RGBA", (W, H), BG)
            canvas.alpha_composite(c, ((W - c.width) // 2, int(H - h - up * h * 0.75)))
            imgs.append(canvas.convert("RGB").convert("P", palette=Image.ADAPTIVE, colors=colours))
            ms.append(dur)
        imgs[0].save(os.path.join(REVIEW, name), save_all=True, append_images=imgs[1:], duration=ms, loop=0)

    gif("jump.gif", 420)
    gif("jump_small.gif", 110, 32)


if __name__ == "__main__":
    main()
