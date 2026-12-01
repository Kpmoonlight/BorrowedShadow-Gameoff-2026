"""
Colours the paper-strip line art (the long room strip and the paper roll it unrolls from) in a few palettes.

    python Tools/colour_strip.py

Reads   ArtSource/Strip/strip_lineart.png, scroll_lineart.png
Writes  ArtReview/StripColour/strip_<P>.png, scroll_<P>.png   (transparent outside the paper)
        ArtReview/StripColour/compare.png                     all palettes stacked, for choosing

How it works: the drawing's lines are kept exactly as drawn and laid over flat colours (multiply),
so the pencil shading in the drawing stays. Every enclosed area of the drawing is coloured as the
part it belongs to (named by a point inside it below); areas nobody named take the colour of the
object box they sit in, or the wall.
"""
import math
import os
from collections import deque

from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "Strip")
OUT = os.path.join(ROOT, "ArtReview", "StripColour")
LINE = 215          # darker than this is a line
FLOOR_BAND = (470, 500)

# ---------- what is what in the strip (points inside each area, in strip_lineart.png pixels) ----------
# "part:d" is a darker shade of the part's colour.
SEEDS = {
    # shelf, books, rabbit, notes, rope
    (71, 261): "book_red", (84, 270): "book_red:d", (94, 257): "book_teal", (108, 258): "book_mustard",
    (179, 258): "rabbit", (90, 310): "wood:d", (225, 307): "wood:d",
    (59, 366): "note", (58, 359): "gold",
    (207, 395): "tassel", (206, 375): "tassel",
    # the pile of books on the floor
    (96, 440): "book_teal", (70, 465): "book_red:d", (131, 461): "book_red",
    (75, 489): "book_mustard:d", (144, 483): "book_mustard",
    # window, clock, curtain
    (561, 350): "glass", (540, 237): "glass", (540, 294): "glass", (583, 302): "glass", (604, 393): "glass",
    (554, 408): "wood", (567, 384): "clock", (572, 369): "clock_face",
    (620, 263): "curtain", (637, 408): "curtain", (634, 345): "tieback",
    # sundial
    (762, 457): "stone", (764, 481): "stone:d", (769, 440): "brass",
    # wardrobe and its fold-down table (the triangle under the strut is wall)
    (919, 247): "wood:d", (918, 256): "wood", (918, 266): "wood:d", (889, 382): "wood", (953, 369): "wood",
    (920, 481): "wood:d", (908, 385): "brass", (930, 385): "brass",
    (1006, 356): "wall", (993, 370): "wall", (1029, 384): "wood",
    # rings (the holes are wall)
    (1157, 316): "wall", (1185, 315): "wall",
    # ruler bridge on two piles of books
    (1372, 437): "ruler", (1265, 455): "book_navy", (1301, 456): "book_navy:d",
    (1261, 477): "book_red", (1302, 477): "book_red:d",
    (1472, 455): "book_mustard", (1446, 477): "book_teal:d", (1492, 476): "book_teal",
    # blind and its pull, the rope with a tassel
    (1360, 240): "blind", (1360, 255): "blind", (1361, 270): "blind", (1362, 286): "blind", (1361, 301): "blind",
    (1407, 354): "brass", (1614, 401): "tassel",
    # open window
    (1724, 272): "shutter", (1710, 230): "shutter", (1808, 283): "shutter",
    (1822, 230): "shutter", (1735, 297): "glass", (1766, 282): "sky", (1766, 321): "wood", (1767, 331): "wood",
    (1719, 344): "wood:d", (1816, 342): "wood:d", (1818, 349): "wood:d", (1824, 340): "wood:d",
    # louvred shutter
    (1939, 317): "shutter2:d", (1938, 284): "shutter2", (1938, 297): "shutter2", (1938, 308): "shutter2",
    (1939, 329): "shutter2", (1939, 339): "shutter2", (1938, 350): "shutter2", (1938, 360): "shutter2",
    # plank shutter
    (2024, 278): "wood_light:d", (2075, 278): "wood_light:d", (2046, 285): "wood_light:d",
    (2035, 322): "wood_light", (2064, 322): "wood_light", (2049, 349): "wood_light:d", (2050, 363): "wood_light",
    # the peeled corner: the back of the paper, what is under it, the little house
    (2073, 438): "paper_back", (2055, 476): "under", (2142, 429): "under",
    (2121, 458): "house", (2095, 459): "lamp", (2111, 454): "lamp", (2111, 467): "lamp",
}

# Areas nobody named: the part of the object box their centre is in (smallest box wins).
BOXES = [
    ((35, 275, 255, 335), "wood"),          # shelf
    ((35, 420, 185, 505), "book_red"),
    ((488, 214, 612, 412), "glass"),
    ((565, 214, 690, 450), "curtain"),
    ((728, 415, 800, 492), "stone"),
    ((835, 235, 1000, 492), "wood"),
    ((1300, 230, 1422, 310), "blind"),
    ((1230, 428, 1522, 490), "book_teal"),
    ((1695, 225, 1845, 360), "shutter"),
    ((1900, 262, 1975, 372), "shutter2"),
    ((2014, 262, 2086, 372), "wood_light"),
    ((2085, 400, 2140, 486), "house"),
    ((2020, 370, 2156, 490), "under"),
]

# Shapes whose outline has a small gap, so they leak into the wall: closed with thicker lines, inside these boxes.
LEAKY = [((35, 279, 255, 334), "wood"),     # the shelf board
         ((128, 222, 222, 287), "rabbit"),  # its ears and feet
         ((60, 352, 122, 416), "note")]     # the note with the moon

# Ropes: their little twisted cells are rope, wherever they are.
ROPES = [(197, 296, 216, 386), (1148, 214, 1194, 312), (1598, 214, 1622, 394), (1402, 306, 1412, 350)]

# Painted over the clock: its face.
CIRCLES = [((567, 377), 15, "clock", "clock_face")]

# Sunlight from the window: two shafts, bright at the window, fading away from it.
BEAMS = [[(510, 231), (510, 297), (362, 442), (284, 455)],
         [(508, 345), (511, 410), (455, 474), (384, 480)]]

# ---------- palettes ----------
PALETTES = {
    "A": dict(
        title="A  暖阳午后",
        wall=(236, 216, 178), floor=(198, 150, 102), wood=(168, 112, 70), wood_light=(198, 152, 104),
        book_red=(172, 74, 58), book_teal=(60, 120, 116), book_mustard=(212, 162, 66), book_navy=(64, 78, 120),
        rope=(206, 184, 146), rabbit=(246, 234, 224), tassel=(188, 88, 66), note=(250, 244, 228), gold=(214, 168, 66),
        glass=(204, 226, 226), sky=(178, 214, 232), clock=(150, 98, 60), clock_face=(250, 244, 228),
        curtain=(150, 172, 128), tieback=(198, 150, 70), stone=(204, 194, 178), brass=(214, 170, 80),
        ruler=(234, 202, 122), blind=(238, 228, 202), shutter=(98, 142, 132), shutter2=(112, 152, 140),
        paper_back=(222, 204, 172), under=(250, 204, 120), house=(214, 128, 84), lamp=(255, 228, 130),
        light=(255, 240, 180), light_strength=0.55,
    ),
    "B": dict(
        title="B  墨绿墙纸（和菜单同色）",
        wall=(120, 148, 128), floor=(124, 88, 58), wood=(176, 124, 78), wood_light=(206, 162, 110),
        book_red=(170, 76, 60), book_teal=(232, 216, 178), book_mustard=(204, 154, 62), book_navy=(108, 72, 98),
        rope=(206, 184, 146), rabbit=(248, 238, 226), tassel=(222, 176, 84), note=(250, 242, 220), gold=(222, 174, 70),
        glass=(240, 220, 160), sky=(252, 224, 150), clock=(118, 82, 54), clock_face=(250, 240, 214),
        curtain=(214, 176, 96), tieback=(150, 62, 52), stone=(216, 206, 186), brass=(228, 184, 90),
        ruler=(240, 212, 134), blind=(240, 224, 188), shutter=(70, 98, 86), shutter2=(178, 98, 72),
        paper_back=(228, 212, 178), under=(255, 214, 128), house=(236, 228, 212), lamp=(255, 214, 110),
        light=(255, 230, 150), light_strength=0.42,
    ),
    "C": dict(
        title="C  一天的光（左边早晨 → 右边天黑，回家）",
        wall=(240, 224, 190), floor=(200, 152, 104), wood=(168, 112, 70), wood_light=(198, 152, 104),
        book_red=(172, 74, 58), book_teal=(60, 120, 116), book_mustard=(212, 162, 66), book_navy=(64, 78, 120),
        rope=(206, 184, 146), rabbit=(246, 234, 224), tassel=(188, 88, 66), note=(250, 244, 228), gold=(214, 168, 66),
        glass=(214, 232, 236), sky=(190, 220, 236), clock=(150, 98, 60), clock_face=(250, 244, 228),
        curtain=(150, 172, 128), tieback=(198, 150, 70), stone=(204, 194, 178), brass=(214, 170, 80),
        ruler=(234, 202, 122), blind=(238, 228, 202), shutter=(98, 142, 132), shutter2=(112, 152, 140),
        paper_back=(222, 204, 172), under=(255, 196, 110), house=(226, 132, 86), lamp=(255, 232, 140),
        light=(255, 244, 200), light_strength=0.55,
        # the light of the day along the strip: (x from 0 to 1, multiply colour)
        daylight=[(0.0, (1.03, 1.02, 0.98)), (0.40, (1.0, 0.97, 0.88)), (0.62, (1.0, 0.86, 0.70)),
                  (0.80, (0.86, 0.70, 0.66)), (0.93, (0.56, 0.58, 0.78)), (1.0, (0.50, 0.53, 0.76))],
        glows=("lamp", "under"),     # these give light, the evening doesn't darken them
    ),
}


# ---------- pixels ----------

def grow(mask_img, n):
    """4-neighbour dilation of a 0/255 'L' image, n times."""
    for _ in range(n):
        m = mask_img
        mask_img = ImageChops.lighter(
            ImageChops.lighter(m, ImageChops.offset(m, 1, 0)),
            ImageChops.lighter(ImageChops.offset(m, -1, 0),
                               ImageChops.lighter(ImageChops.offset(m, 0, 1), ImageChops.offset(m, 0, -1))))
    return mask_img


def label(free, W, H):
    """Connected areas (4-neighbour) of the pixels where free[p] is true."""
    lab = [0] * (W * H)
    comps = [None]
    n = 0
    for start in range(W * H):
        if not free[start] or lab[start]:
            continue
        n += 1
        lab[start] = n
        q = deque([start])
        cnt = sx = sy = 0
        while q:
            p = q.popleft()
            x, y = p % W, p // W
            cnt += 1
            sx += x
            sy += y
            if x > 0 and free[p - 1] and not lab[p - 1]:
                lab[p - 1] = n; q.append(p - 1)
            if x < W - 1 and free[p + 1] and not lab[p + 1]:
                lab[p + 1] = n; q.append(p + 1)
            if y > 0 and free[p - W] and not lab[p - W]:
                lab[p - W] = n; q.append(p - W)
            if y < H - 1 and free[p + W] and not lab[p + W]:
                lab[p + W] = n; q.append(p + W)
        comps.append((cnt, sx / cnt, sy / cnt))
    return lab, comps


def spread(part, W, H):
    """Give every unassigned pixel (None) the part of the nearest assigned pixel (outside excluded)."""
    q = deque(p for p in range(W * H) if part[p] not in (None, "outside"))
    while q:
        p = q.popleft()
        x, y = p % W, p // W
        for qq, ok in ((p - 1, x > 0), (p + 1, x < W - 1), (p - W, y > 0), (p + W, y < H - 1)):
            if ok and part[qq] is None:
                part[qq] = part[p]
                q.append(qq)


def inside(poly, x, y):
    c = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % n]
        if (y1 > y) != (y2 > y) and x < x1 + (y - y1) * (x2 - x1) / (y2 - y1):
            c = not c
    return c


def colour_of(pal, name):
    dark = name.endswith(":d")
    c = pal[name[:-2] if dark else name]
    return tuple(v * 0.78 for v in c) if dark else c


# ---------- the strip ----------

def strip_parts(path):
    g = Image.open(path).convert("L")
    W, H = g.size
    lum = g.tobytes()
    lines = g.point(lambda v: 255 if v < LINE else 0)
    free = [v == 0 for v in grow(lines, 1).tobytes()]
    lab, comps = label(free, W, H)

    by_comp = {}
    by_comp[lab[0]] = "outside"
    for (x, y), name in SEEDS.items():
        c = lab[y * W + x]
        if c == 0:
            print("seed on a line:", (x, y), name)
            continue
        by_comp[c] = name
    wall = max((c for c in range(1, len(comps)) if c not in by_comp), key=lambda c: comps[c][0])
    by_comp[wall] = "wall"
    for c in range(1, len(comps)):
        if c in by_comp:
            continue
        _, cx, cy = comps[c]
        best = None
        for (x0, y0, x1, y1), name in BOXES:
            if x0 <= cx <= x1 and y0 <= cy <= y1:
                area = (x1 - x0) * (y1 - y0)
                if best is None or area < best[0]:
                    best = (area, name)
        by_comp[c] = best[1] if best else "wall"
    part = [by_comp[l] if l else None for l in lab]

    # close the leaky outlines: thicker lines, but only inside their boxes
    thick = grow(lines, 3).tobytes()
    for (x0, y0, x1, y1), name in LEAKY:
        seen = set()
        for y in range(y0 + 1, y1):
            for x in range(x0 + 1, x1):
                p = y * W + x
                if p in seen or part[p] != "wall" or thick[p]:
                    continue
                region, q, edge = [], deque([p]), False
                seen.add(p)
                while q:
                    r = q.popleft()
                    region.append(r)
                    rx, ry = r % W, r // W
                    if rx <= x0 or rx >= x1 or ry <= y0 or ry >= y1:
                        edge = True
                        continue
                    for s in (r - 1, r + 1, r - W, r + W):
                        if s not in seen and part[s] == "wall" and not thick[s]:
                            seen.add(s)
                            q.append(s)
                if edge or len(region) < 6:
                    continue
                # enclosed: this is the object; win back the rim the thick lines took
                ring = set(region)
                for _ in range(3):
                    more = set()
                    for r in ring:
                        for s in (r - 1, r + 1, r - W, r + W):
                            if s not in ring and part[s] == "wall":
                                more.add(s)
                    ring |= more
                for r in ring:
                    part[r] = name
        # crumbs of wall left in the corners of the shape: mostly surrounded by it -> it
        for _ in range(2):
            flip = []
            for y in range(y0 + 3, y1 - 3):
                for x in range(x0 + 3, x1 - 3):
                    p = y * W + x
                    if part[p] != "wall":
                        continue
                    near = [part[(y + dy) * W + x + dx] for dy in range(-3, 4) for dx in range(-3, 4)]
                    if near.count(name) > 0.5 * sum(1 for v in near if v is not None):
                        flip.append(p)
            for p in flip:
                part[p] = name

    # rope cells: small enclosed bits inside the rope boxes (the wall beside a rope is one big area)
    for x0, y0, x1, y1 in ROPES:
        for y in range(y0, y1):
            for x in range(x0, x1):
                p = y * W + x
                l = lab[p]
                if l and comps[l][0] < 60 and part[p] in ("wall", "wood", "brass"):
                    part[p] = "rope"

    for (cx, cy), rad, target, name in CIRCLES:
        for y in range(cy - rad, cy + rad + 1):
            for x in range(cx - rad, cx + rad + 1):
                p = y * W + x
                if (x - cx) ** 2 + (y - cy) ** 2 <= rad * rad and part[p] == target:
                    part[p] = name

    # the floor: wall below the floor line
    floor_y = []
    last = 487
    for x in range(W):
        ys = [y for y in range(*FLOOR_BAND) if lum[y * W + x] < LINE]
        if ys:   # the line nearest where the floor usually is (sunbeams and book bottoms end close by)
            last = min(ys, key=lambda y: abs(y - 486))
        floor_y.append(last)
    for p in range(W * H):
        if part[p] == "wall" and p // W > floor_y[p % W]:
            part[p] = "floor"

    spread(part, W, H)
    return W, H, lum, part, floor_y


def paint_strip(W, H, lum, part, floor_y, pal):
    top, fl = 215, 487
    beam_px = {}
    for poly in BEAMS:
        xs = [p[0] for p in poly]
        ys = [p[1] for p in poly]
        x_far, x_near = min(xs), max(xs)
        for y in range(min(ys), max(ys) + 1):
            for x in range(x_far, x_near + 1):
                if inside(poly, x, y):
                    t = (x - x_far) / (x_near - x_far)        # 1 at the window
                    beam_px[y * W + x] = max(beam_px.get(y * W + x, 0), 0.25 + 0.75 * t)
    day = pal.get("daylight")
    glows = pal.get("glows", ())
    cache = {}
    out = bytearray(W * H * 4)
    for p in range(W * H):
        name = part[p]
        x, y = p % W, p // W
        L = lum[p]
        if name == "outside":
            a = max(0, min(255, (246 - L) * 5))
            if a == 0:
                continue
            base = pal["wall"]
            out[p * 4:p * 4 + 4] = bytes((int(base[0] * L / 255), int(base[1] * L / 255), int(base[2] * L / 255), a))
            continue
        c = cache.get(name)
        if c is None:
            c = cache[name] = colour_of(pal, name)
        r, g, b = c
        if name == "wall":
            k = 1.04 - 0.09 * max(0.0, min(1.0, (y - top) / (fl - top)))
            r, g, b = r * k, g * k, b * k
        elif name == "floor":
            k = 0.97 - 0.12 * max(0.0, min(1.0, (y - floor_y[x]) / 30))
            r, g, b = r * k, g * k, b * k
        if p in beam_px and name in ("wall", "floor"):
            s = pal["light_strength"] * beam_px[p]
            lr, lg, lb = pal["light"]
            r, g, b = r + (lr - r) * s, g + (lg - g) * s, b + (lb - b) * s
        if day and name not in glows:
            u = x / (W - 1)
            for i in range(len(day) - 1):
                (u0, c0), (u1, c1) = day[i], day[i + 1]
                if u0 <= u <= u1:
                    t = (u - u0) / (u1 - u0)
                    r *= c0[0] + (c1[0] - c0[0]) * t
                    g *= c0[1] + (c1[1] - c0[1]) * t
                    b *= c0[2] + (c1[2] - c0[2]) * t
                    break
        k = L / 255
        out[p * 4:p * 4 + 4] = bytes((min(255, int(r * k)), min(255, int(g * k)), min(255, int(b * k)), 255))
    return Image.frombytes("RGBA", (W, H), bytes(out))


# ---------- the roll ----------

def paint_scroll(path, pal):
    im = Image.open(path).convert("RGBA")
    W, H = im.size
    g = im.convert("L")
    lum = g.tobytes()
    alpha = im.getchannel("A").tobytes()
    free = [alpha[p] >= 128 and lum[p] >= LINE for p in range(W * H)]
    lab, comps = label(free, W, H)
    body = max(range(1, len(comps)), key=lambda c: comps[c][0])
    part = [None] * (W * H)
    for p in range(W * H):
        if alpha[p] < 128:
            part[p] = "outside"
        elif lab[p]:
            part[p] = "body" if lab[p] == body else ("end" if comps[lab[p]][2] > H - 160 else "body")
    spread(part, W, H)
    base = pal["paper_back"]
    out = bytearray(W * H * 4)
    for y in range(H):
        row = [x for x in range(W) if alpha[y * W + x] >= 128]
        if not row:
            continue
        x0, x1 = row[0], row[-1]
        for x in range(x0, x1 + 1):
            p = y * W + x
            if part[p] in (None, "outside"):
                continue
            t = (x - x0) / max(1, x1 - x0)
            if part[p] == "end":
                k = 0.86
            else:   # a cylinder lit from the upper left
                k = 0.74 + 0.30 * math.sin(math.pi * t) ** 0.7 + 0.07 * math.exp(-((t - 0.30) / 0.09) ** 2)
            L = lum[p] / 255
            out[p * 4:p * 4 + 4] = bytes((min(255, int(base[0] * k * L)), min(255, int(base[1] * k * L)),
                                          min(255, int(base[2] * k * L)), alpha[p]))
    return Image.frombytes("RGBA", (W, H), bytes(out))


# ---------- preview ----------

def compare(strips, scrolls):
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 26)
    box = (8, 200, 2164, 530)
    sw, sh = box[2] - box[0], box[3] - box[1]
    gap, head = 24, 44
    roll_w = None
    rows = []
    for key in strips:
        s = strips[key].crop(box)
        r = scrolls[key]
        bb = r.getbbox()
        r = r.crop(bb)
        r = r.resize((max(1, int(r.width * (sh - 10) / r.height)), sh - 10), Image.LANCZOS)
        roll_w = r.width
        rows.append((key, s, r))
    W = sw + roll_w + 40
    sheet = Image.new("RGB", (W, len(rows) * (sh + head + gap)), (58, 62, 60))
    d = ImageDraw.Draw(sheet)
    for i, (key, s, r) in enumerate(rows):
        y = i * (sh + head + gap) + head
        d.text((12, y - head + 6), PALETTES[key]["title"], fill=(240, 232, 214), font=font)
        sheet.paste(s, (0, y), s)
        sheet.paste(r, (sw + 20, y + 5), r)
    sheet.save(os.path.join(OUT, "compare.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    W, H, lum, part, floor_y = strip_parts(os.path.join(SRC, "strip_lineart.png"))
    strips, scrolls = {}, {}
    for key, pal in PALETTES.items():
        strips[key] = paint_strip(W, H, lum, part, floor_y, pal)
        strips[key].save(os.path.join(OUT, "strip_%s.png" % key))
        scrolls[key] = paint_scroll(os.path.join(SRC, "scroll_lineart.png"), pal)
        scrolls[key].save(os.path.join(OUT, "scroll_%s.png" % key))
        print("palette", key, "done")
    compare(strips, scrolls)


if __name__ == "__main__":
    main()
