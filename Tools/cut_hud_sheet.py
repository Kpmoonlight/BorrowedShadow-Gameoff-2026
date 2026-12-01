"""Cut ChatGPT's HUD asset sheet (ArtSource/Hud/hud_sheet_A.webp, pieces on flat grey) into Assets/Resources/Hud.
The grey is keyed out by flood-filling from each piece's surroundings (so grey inside a piece, like the polaroid's
window and the arch's punched holes, is opened too), with a soft alpha ramp on the edge. Prints the measurements
the game needs (arch hole centres, the polaroid's window)."""
import os
from collections import deque
from PIL import Image

ROOT = os.path.join(os.path.dirname(__file__), "..")
SRC = os.path.join(ROOT, "ArtSource", "Hud", "hud_sheet_A.webp")
OUT = os.path.join(ROOT, "Assets", "Resources", "Hud")
BG = (123, 123, 123)

PIECES = {   # name: crop box on the sheet, extra seed points (sheet coords) for grey enclosed by the piece
    "paper": ((30, 75, 510, 235), []),
    "pin": ((560, 110, 655, 205), []),
    "keycap": ((712, 72, 898, 242), []),
    "tape": ((930, 95, 1212, 205), []),
    "scrap": ((1240, 45, 1505, 255), []),
    "sun_0": ((65, 345, 262, 550), []),
    "sun_1": ((318, 322, 558, 562), []),
    "sun_2": ((612, 305, 892, 575), []),
    "sun_3": ((938, 322, 1198, 568), []),
    "sun_4": ((1242, 322, 1498, 568), []),
    "arch": ((32, 655, 505, 935), [(270, 860), (98, 797), (168, 716), (272, 684), (377, 716), (447, 797)]),
    "polaroid": ((538, 625, 852, 952), [(697, 760)]),
    "peg": ((912, 648, 1028, 945), []),
    "bulb": ((1100, 675, 1245, 895), []),
    "star": ((1300, 695, 1495, 860), [(1398, 790)]),
}


def dist(c):
    return max(abs(c[0] - BG[0]), abs(c[1] - BG[1]), abs(c[2] - BG[2]))


def cut(sheet, box, seeds):
    x0, y0, x1, y1 = box
    im = sheet.crop(box).convert("RGBA")
    w, h = im.size
    px = im.load()
    bg = [[False] * h for _ in range(w)]
    q = deque()
    starts = [(x, 0) for x in range(w)] + [(x, h - 1) for x in range(w)] + [(0, y) for y in range(h)] + [(w - 1, y) for y in range(h)]
    starts += [(sx - x0, sy - y0) for sx, sy in seeds]
    for x, y in starts:
        if 0 <= x < w and 0 <= y < h and not bg[x][y] and dist(px[x, y]) < 22:
            bg[x][y] = True
            q.append((x, y))
    while q:
        x, y = q.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and not bg[nx][ny] and dist(px[nx, ny]) < 22:
                bg[nx][ny] = True
                q.append((nx, ny))
    for y in range(h):
        for x in range(w):
            r, g, b, _ = px[x, y]
            if bg[x][y]:
                px[x, y] = (r, g, b, 0)
            else:
                # soft edge: pixels touching the grey fade by how grey they still are
                near = any(0 <= x + dx < w and 0 <= y + dy < h and bg[x + dx][y + dy] for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
                a = 255 if not near else max(60, min(255, int(dist((r, g, b)) * 4)))
                px[x, y] = (r, g, b, a)
    bb = im.getbbox()
    return im.crop(bb), (x0 + bb[0], y0 + bb[1])


def holes(im, origin, seeds):
    """Centres of transparent pockets around the seed points, in the cut image's pixels."""
    out = []
    a = im.split()[3].load()
    w, h = im.size
    for sx, sy in seeds:
        x, y = sx - origin[0], sy - origin[1]
        if not (0 <= x < w and 0 <= y < h) or a[x, y] != 0:
            continue
        seen, q = {(x, y)}, deque([(x, y)])
        while q:
            cx, cy = q.popleft()
            for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if 0 <= nx < w and 0 <= ny < h and (nx, ny) not in seen and a[nx, ny] == 0 and len(seen) < 60000:
                    seen.add((nx, ny))
                    q.append((nx, ny))
        xs, ys = [p[0] for p in seen], [p[1] for p in seen]
        out.append(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(xs), min(ys), max(xs), max(ys), len(seen)))
    return out


sheet = Image.open(SRC).convert("RGB")
for name, (box, seeds) in PIECES.items():
    im, origin = cut(sheet, box, seeds)
    im.save(os.path.join(OUT, name + ".png"))
    print(name, im.size)
    if name == "arch":
        for hcx, hcy, *_ in holes(im, origin, seeds[1:]):
            print("  hole", round(hcx, 1), round(hcy, 1))
    if name == "polaroid":
        for hcx, hcy, a, b, c, d, n in holes(im, origin, seeds):
            print("  window", a, b, c, d, "of", im.size)
