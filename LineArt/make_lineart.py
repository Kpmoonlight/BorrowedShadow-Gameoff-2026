#!/usr/bin/env python3
"""
借影子 · 线稿生成器

Reads LineArt/layout.json (exported by Unity: 借影子 / 导出房间布局, or every scene rebuild) and draws
line art for the artist:

  01_character.svg   the shadow: collision box, poses
  02_furniture.svg   every piece of furniture, front + side views inside its gameplay (shadow) box
  03_room01.svg ...  each room from the exact in-game camera (1600x900 frame), for painting over

Every SVG is also exported as a 2x PNG with headless Chrome/Edge.
Usage:  python make_lineart.py            (from anywhere)
"""
import json
import math
import random
import subprocess
from pathlib import Path

HERE = Path(__file__).resolve().parent
LAYOUT = HERE / "layout.json"

PAPER = "#fbf8f2"
INK = "#3b3330"
INK_SOFT = "#7a6e66"
GUIDE = "#c8bdb3"
NOTE = "#4f79a8"
BOX = "#d0603f"        # gameplay / shadow box
LIGHT = "#d9a441"      # light, glow, sparkles
SHADOW_FILL = "#2a2630"
FONT = "Microsoft YaHei, PingFang SC, Noto Sans SC, sans-serif"

W, H = 1600, 900


# ---------------------------------------------------------------- vector helpers

def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def mul(a, k): return (a[0] * k, a[1] * k, a[2] * k)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def norm(a):
    l = math.sqrt(dot(a, a))
    return (a[0] / l, a[1] / l, a[2] / l)


def v3(d): return (d["x"], d["y"], d["z"])


class Cam:
    """Same maths as a Unity camera made with Quaternion.LookRotation(target - pos, Vector3.up)."""

    def __init__(self, pos, target, fov_deg, w=W, h=H):
        self.pos, self.w, self.h = pos, w, h
        self.f = norm(sub(target, pos))
        self.r = norm(cross((0, 1, 0), self.f))
        self.u = cross(self.f, self.r)
        self.focal = (h / 2) / math.tan(math.radians(fov_deg) / 2)

    def depth(self, p):
        return dot(sub(p, self.pos), self.f)

    def __call__(self, p):
        d = sub(p, self.pos)
        lz = max(dot(d, self.f), 1e-4)
        return (self.w / 2 + dot(d, self.r) / lz * self.focal,
                self.h / 2 - dot(d, self.u) / lz * self.focal)


# ---------------------------------------------------------------- svg

class SVG:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.parts = []
        self.rng = random.Random(11)

    def raw(self, s):
        self.parts.append(s)

    def layer(self, name):
        self.parts.append(f'<g id="{name}" inkscape:groupmode="layer" inkscape:label="{name}">')

    def end(self):
        self.parts.append("</g>")

    def _wobble(self, pts, amp, closed):
        """Hand-drawn feel: resample the polyline and nudge points sideways a little."""
        if amp <= 0 or len(pts) < 2:
            return pts
        seq = list(pts) + ([pts[0]] if closed else [])
        out = []
        for i in range(len(seq) - 1):
            a, b = seq[i], seq[i + 1]
            dx, dy = b[0] - a[0], b[1] - a[1]
            L = math.hypot(dx, dy)
            n = max(1, int(L / 22))
            nx, ny = (-dy / L, dx / L) if L > 1e-6 else (0, 0)
            for k in range(n):
                t = k / n
                j = 0 if k == 0 else self.rng.uniform(-amp, amp)
                out.append((a[0] + dx * t + nx * j, a[1] + dy * t + ny * j))
        out.append(seq[-1])
        return out

    @staticmethod
    def _smooth(pts, closed):
        """Catmull-Rom through the points, as cubic Beziers."""
        if len(pts) < 3:
            return "M " + " L ".join(f"{x:.1f},{y:.1f}" for x, y in pts)
        p = list(pts)
        if closed:
            p = p[:-1] if p[0] == p[-1] else p
            p = [p[-1]] + p + [p[0], p[1]]
        else:
            p = [p[0]] + p + [p[-1]]
        d = f"M {p[1][0]:.1f},{p[1][1]:.1f}"
        for i in range(1, len(p) - 2):
            p0, p1, p2, p3 = p[i - 1], p[i], p[i + 1], p[i + 2]
            c1 = (p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6)
            c2 = (p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6)
            d += f" C {c1[0]:.1f},{c1[1]:.1f} {c2[0]:.1f},{c2[1]:.1f} {p2[0]:.1f},{p2[1]:.1f}"
        return d + (" Z" if closed else "")

    def line(self, pts, width=1.6, color=INK, closed=False, wobble=0.6, dash=None, fill="none", opacity=1.0, smooth=False):
        pts = [(float(x), float(y)) for x, y in pts]
        w = self._wobble(pts, wobble, closed)
        if smooth or wobble > 0:
            d = self._smooth(w, closed) if (smooth or len(w) > len(pts)) else None
        else:
            d = None
        if d is None:
            d = "M " + " L ".join(f"{x:.1f},{y:.1f}" for x, y in w) + (" Z" if closed else "")
        extra = f' stroke-dasharray="{dash}"' if dash else ""
        op = f' opacity="{opacity}"' if opacity < 1 else ""
        self.parts.append(f'<path d="{d}" fill="{fill}" stroke="{color}" stroke-width="{width}" '
                          f'stroke-linecap="round" stroke-linejoin="round"{extra}{op}/>')

    def fill(self, pts, color=PAPER, opacity=1.0):
        d = "M " + " L ".join(f"{x:.1f},{y:.1f}" for x, y in pts) + " Z"
        op = f' fill-opacity="{opacity}"' if opacity < 1 else ""
        self.parts.append(f'<path d="{d}" fill="{color}"{op} stroke="none"/>')

    def path_d(self, d, width=1.6, color=INK, fill="none", dash=None, opacity=1.0, transform=None):
        extra = f' stroke-dasharray="{dash}"' if dash else ""
        op = f' opacity="{opacity}"' if opacity < 1 else ""
        tr = f' transform="{transform}"' if transform else ""
        self.parts.append(f'<path d="{d}" fill="{fill}" stroke="{color}" stroke-width="{width}" '
                          f'stroke-linecap="round" stroke-linejoin="round"{extra}{op}{tr}/>')

    def ellipse(self, cx, cy, rx, ry, width=1.4, color=INK, fill="none", opacity=1.0):
        op = f' opacity="{opacity}"' if opacity < 1 else ""
        self.parts.append(f'<ellipse cx="{cx:.1f}" cy="{cy:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{fill}" '
                          f'stroke="{color}" stroke-width="{width}"{op}/>')

    def text(self, x, y, s, size=16, color=INK_SOFT, anchor="start", weight="normal"):
        s = s.replace("&", "&amp;").replace("<", "&lt;")
        self.parts.append(f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" '
                          f'fill="{color}" text-anchor="{anchor}" font-weight="{weight}">{s}</text>')

    def sparkle(self, x, y, r, color=LIGHT, width=1.3):
        self.line([(x - r, y), (x + r, y)], width, color, wobble=0)
        self.line([(x, y - r), (x, y + r)], width, color, wobble=0)
        q = r * 0.45
        self.line([(x - q, y - q), (x + q, y + q)], width * 0.7, color, wobble=0)
        self.line([(x - q, y + q), (x + q, y - q)], width * 0.7, color, wobble=0)

    def save(self, path):
        head = (f'<svg xmlns="http://www.w3.org/2000/svg" '
                f'xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" '
                f'width="{self.w}" height="{self.h}" viewBox="0 0 {self.w} {self.h}">\n'
                f'<rect width="{self.w}" height="{self.h}" fill="{PAPER}"/>\n')
        Path(path).write_text(head + "\n".join(self.parts) + "\n</svg>\n", encoding="utf-8")


# ---------------------------------------------------------------- boxes and faces

class Box:
    def __init__(self, d):
        self.group = d["group"]
        self.part = d["part"]
        self.display = d["display"]
        self.furniture = d["furniture"]
        self.movable = d["movable"]
        self.caster = d["caster"]
        self.solid = d["solid"]
        self.c = v3(d["center"])
        self.s = v3(d["size"])

    @property
    def lo(self): return (self.c[0] - self.s[0] / 2, self.c[1] - self.s[1] / 2, self.c[2] - self.s[2] / 2)
    @property
    def hi(self): return (self.c[0] + self.s[0] / 2, self.c[1] + self.s[1] / 2, self.c[2] + self.s[2] / 2)

    @property
    def is_cord(self):
        return self.s[0] < 0.07 and self.s[2] < 0.07

    def faces(self):
        (x0, y0, z0), (x1, y1, z1) = self.lo, self.hi
        sx, sy, sz = self.s
        return [
            # name, origin, U axis, V axis, normal, width, height
            ("front", (x0, y0, z0), (1, 0, 0), (0, 1, 0), (0, 0, -1), sx, sy),
            ("top", (x0, y1, z0), (1, 0, 0), (0, 0, 1), (0, 1, 0), sx, sz),
            ("left", (x0, y0, z1), (0, 0, -1), (0, 1, 0), (-1, 0, 0), sz, sy),
            ("right", (x1, y0, z0), (0, 0, 1), (0, 1, 0), (1, 0, 0), sz, sy),
        ]


def face_point(origin, U, V, u, v):
    return add(add(origin, mul(U, u)), mul(V, v))


# ---------------------------------------------------------------- furniture details
# Each returns a list of strokes in face-local units: (points[(u, v)], weight) with weight 'fine' or 'mid'.

def inset(w, h, m):
    return [(m, m), (w - m, m), (w - m, h - m), (m, h - m), (m, m)]


def details(group, part, face, w, h, seed):
    rng = random.Random(seed)
    out = []
    g = group
    side = face in ("left", "right")

    if g == "Crate":
        out.append((inset(w, h, 0.08), "mid"))
        if face == "top":
            for k in (1, 2):
                out.append(([(0.08, h * k / 3), (w - 0.08, h * k / 3)], "fine"))
        else:
            for k in (1, 2):
                out.append(([(0.08, h * k / 3), (w - 0.08, h * k / 3)], "fine"))
            out.append(([(0.12, 0.12), (w - 0.12, h - 0.12)], "fine"))
        for (a, b) in ((0.14, 0.14), (w - 0.14, 0.14), (0.14, h - 0.14), (w - 0.14, h - 0.14)):
            out.append(([(a, b), (a + 0.01, b + 0.01)], "dot"))

    elif g == "Table":
        if part == "Top":
            if face == "top":
                out.append((inset(w, h, 0.08), "mid"))
                for k in range(3):
                    y = h * (0.3 + 0.2 * k)
                    x0 = 0.3 + rng.uniform(0, 0.4)
                    out.append(([(x0, y), (x0 + 0.4, y + 0.04), (x0 + 0.8, y - 0.02)], "fine"))
            else:
                out.append(([(0.05, h * 0.35), (w - 0.05, h * 0.35)], "fine"))
        else:  # legs
            out.append(([(0.02, 0.16), (w - 0.02, 0.16)], "fine"))
            out.append(([(0.02, h - 0.12), (w - 0.02, h - 0.12)], "fine"))

    elif g == "Shelf":
        out.append((inset(w, h, 0.08), "mid"))
        if face == "front":
            levels = [0.08, 0.9, 1.8, 2.7, h - 0.08]
            for lv in levels[1:-1]:
                out.append(([(0.08, lv), (w - 0.08, lv)], "mid"))
                out.append(([(0.08, lv + 0.06), (w - 0.08, lv + 0.06)], "fine"))
            for i in range(len(levels) - 1):
                base, top = levels[i] + (0.06 if i else 0), levels[i + 1]
                gap = top - base
                x = 0.14
                if i == 3:  # a round jar and a sprig on the top shelf
                    out.append((circle_pts(0.45, base + 0.2, 0.17, 0.2), "mid"))
                    out.append(([(0.9, base), (0.92, base + gap * 0.6), (0.85, base + gap * 0.75)], "fine"))
                    out.append(([(0.92, base + gap * 0.45), (1.05, base + gap * 0.62)], "fine"))
                    continue
                while x < w - 0.22:
                    bw = rng.uniform(0.09, 0.17)
                    bh = gap * rng.uniform(0.55, 0.85)
                    lean = rng.random() < 0.18
                    if lean:
                        out.append(([(x, base), (x + bw, base), (x + bw + bh * 0.35, base + bh * 0.93),
                                     (x + bh * 0.35, base + bh), (x, base)], "fine"))
                        x += bw + bh * 0.4
                    else:
                        out.append(([(x, base), (x + bw, base), (x + bw, base + bh), (x, base + bh), (x, base)], "fine"))
                        if bw > 0.12:
                            out.append(([(x + 0.03, base + bh * 0.75), (x + bw - 0.03, base + bh * 0.75)], "fine"))
                        x += bw + rng.uniform(0.0, 0.03)
        elif side:
            out.append(([(w * 0.5, 0.2), (w * 0.52, h * 0.5), (w * 0.48, h - 0.2)], "fine"))

    elif g == "Bed":
        if part == "Frame":
            if face == "top":
                # blanket with a soft folded edge
                out.append(([(0.1, h * 0.2), (w * 0.3, h * 0.26), (w * 0.55, h * 0.18), (w * 0.72, h * 0.24)], "mid"))
                out.append(([(w * 0.72, 0.08), (w * 0.72, h - 0.08)], "fine"))
                for k in range(3):
                    x = w * (0.15 + 0.17 * k)
                    out.append(([(x, h * 0.35), (x + 0.15, h * 0.55), (x + 0.05, h * 0.8)], "fine"))
            else:
                out.append((inset(w, h, 0.06), "fine"))
                out.append(([(0.1, h * 0.55), (w * 0.35, h * 0.45), (w * 0.6, h * 0.6), (w - 0.1, h * 0.5)], "fine"))
        elif part == "Headboard":
            if side:
                out.append(([(0.1, h * 0.35), (w * 0.25, h * 0.85), (w * 0.5, h * 0.95), (w * 0.75, h * 0.85), (w - 0.1, h * 0.35)], "mid"))
            else:
                out.append((inset(w, h, 0.04), "fine"))
        elif part == "Pillow":
            out.append(([(0.06, h * 0.5), (w * 0.5, h * 0.42), (w - 0.06, h * 0.5)], "fine"))

    elif g == "Screen":
        out.append((inset(w, h, 0.05), "mid"))
        if face == "front":
            panels = 4
            for k in range(1, panels):
                out.append(([(w * k / panels, 0.05), (w * k / panels, h - 0.05)], "mid"))
            pw = w / panels
            for k in range(panels):
                cx = pw * (k + 0.5)
                out.append((inset_at(pw * k, 0, pw, h, 0.07), "fine"))
                if k in (0, 2):
                    out += swirl_cloud(cx, h * (0.62 if k == 0 else 0.4), pw * 0.32)
                elif k == 1:
                    out.append((circle_pts(cx, h * 0.75, pw * 0.18, pw * 0.18), "mid"))
                    for j in range(8):
                        a = j * math.pi / 4
                        r0, r1 = pw * 0.24, pw * 0.32
                        out.append(([(cx + math.cos(a) * r0, h * 0.75 + math.sin(a) * r0),
                                     (cx + math.cos(a) * r1, h * 0.75 + math.sin(a) * r1)], "fine"))
                else:
                    for j in range(3):
                        y = h * (0.3 + 0.15 * j)
                        out.append(([(cx - pw * 0.3, y), (cx - pw * 0.1, y + 0.06), (cx + pw * 0.1, y), (cx + pw * 0.3, y + 0.06)], "fine"))

    elif g == "Wardrobe":
        out.append((inset(w, h, 0.07), "mid"))
        if face == "front":
            out.append(([(w / 2, 0.25), (w / 2, h - 0.3)], "mid"))
            out.append(([(0.07, h - 0.3), (w - 0.07, h - 0.3)], "mid"))
            out.append(([(0.07, 0.25), (w - 0.07, 0.25)], "mid"))
            for half in (0, 1):
                x0 = 0.16 + half * w / 2
                x1 = w / 2 - 0.1 + half * w / 2
                # arched door panel
                arch = [(x0, 0.45), (x0, h - 1.1)]
                cx, r = (x0 + x1) / 2, (x1 - x0) / 2
                for j in range(9):
                    a = math.pi - j * math.pi / 8
                    arch.append((cx + math.cos(a) * r, h - 1.1 + math.sin(a) * r * 0.9))
                arch += [(x1, 0.45), (x0, 0.45)]
                out.append((arch, "fine"))
            out.append((circle_pts(w / 2 - 0.1, h * 0.5, 0.04, 0.04), "mid"))
            out.append((circle_pts(w / 2 + 0.1, h * 0.5, 0.04, 0.04), "mid"))
        elif face == "top":
            pass
        else:
            out.append(([(0.07, h - 0.3), (w - 0.07, h - 0.3)], "fine"))

    elif g == "Cabinet":
        out.append((inset(w, h, 0.06), "mid"))
        if face == "front":
            n = 5
            for k in range(1, n):
                y = h * k / n
                out.append(([(0.06, y), (w - 0.06, y)], "mid"))
            for k in range(n):
                y = h * (k + 0.5) / n
                out.append(([(w / 2 - 0.15, y + 0.02), (w / 2, y - 0.04), (w / 2 + 0.15, y + 0.02)], "fine"))
                out.append(([(w / 2, y - 0.04), (w / 2, y - 0.14)], "fine"))  # little tassel

    elif g == "Plank":
        if part == "Board":
            out.append(([(0.1, h * 0.5), (w * 0.4, h * 0.55), (w * 0.7, h * 0.45), (w - 0.1, h * 0.5)], "fine"))
            if face == "front" or face == "top":
                out.append((circle_pts(w * 0.25, h * 0.5, 0.05, min(h * 0.3, 0.05)), "fine"))

    return out


def inset_at(x, y, w, h, m):
    return [(x + m, y + m), (x + w - m, y + m), (x + w - m, y + h - m), (x + m, y + h - m), (x + m, y + m)]


def circle_pts(cx, cy, rx, ry, n=16):
    return [(cx + math.cos(2 * math.pi * k / n) * rx, cy + math.sin(2 * math.pi * k / n) * ry) for k in range(n + 1)]


def swirl_cloud(cx, cy, r):
    """A soft cloud built from three bumps and a curl, in face-local units."""
    out = []
    pts = []
    for j in range(25):
        a = math.pi * j / 24
        bump = 1 + 0.25 * math.sin(a * 3)
        pts.append((cx - r * math.cos(a), cy + r * 0.55 * math.sin(a) * bump))
    pts.append((cx - r, cy))
    out.append((pts, "fine"))
    curl = []
    for j in range(20):
        a = j * 0.45
        rr = r * 0.35 * (1 - j / 22)
        curl.append((cx + r * 0.2 + math.cos(a) * rr, cy + r * 0.25 + math.sin(a) * rr))
    out.append((curl, "fine"))
    return out


WEIGHT = {"outline": 2.1, "mid": 1.4, "fine": 0.9, "dot": 2.4}


# ---------------------------------------------------------------- room perspective sheets

def draw_box_faces(svg, cam, box, seed):
    """Returns [(depth, callable)] for every visible face of a box."""
    items = []
    for i, (name, origin, U, V, n, w, h) in enumerate(box.faces()):
        if w < 1e-4 or h < 1e-4:
            continue
        center = face_point(origin, U, V, w / 2, h / 2)
        if dot(n, sub(cam.pos, center)) <= 0:
            continue
        corners3 = [face_point(origin, U, V, u, v) for u, v in ((0, 0), (w, 0), (w, h), (0, h))]
        corners = [cam(p) for p in corners3]
        strokes = details(box.group, box.part, name, w, h, seed * 7 + i)
        depth = max(cam.depth(p) for p in corners3) * 0.5 + cam.depth(center) * 0.5

        def draw(corners=corners, strokes=strokes, origin=origin, U=U, V=V):
            svg.fill(corners)
            for pts, weight in strokes:
                proj = [cam(face_point(origin, U, V, u, v)) for u, v in pts]
                if weight == "dot":
                    svg.ellipse(proj[0][0], proj[0][1], 1.3, 1.3, 0, INK, fill=INK)
                else:
                    svg.line(proj, WEIGHT[weight], INK_SOFT if weight == "fine" else INK, wobble=0.35)
            svg.line(corners, WEIGHT["outline"], INK, closed=True, wobble=0.5)

        items.append((depth, draw))
    return items


def draw_cord(svg, cam, box):
    (x0, y0, z0), (x1, y1, z1) = box.lo, box.hi
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    top = min(y1, 10.5)
    a, b = cam((cx, y0, cz)), cam((cx, top, cz))
    depth = cam.depth((cx, (y0 + top) / 2, cz))

    def draw():
        # a slightly twisted rope: two strands
        n = 18
        for s in (-1, 1):
            pts = []
            for k in range(n + 1):
                t = k / n
                x = a[0] + (b[0] - a[0]) * t + s * 1.2 * math.sin(t * 40)
                y = a[1] + (b[1] - a[1]) * t
                pts.append((x, y))
            svg.line(pts, 1.0, INK, wobble=0)
    return [(depth, draw)]


def draw_handle(svg, cam, box):
    c = box.c
    p = cam(c)
    top = cam((c[0], box.hi[1], c[2]))
    bot = cam((c[0], box.lo[1], c[2]))
    hw = abs(cam((box.hi[0], c[1], box.lo[2]))[0] - cam((box.lo[0], c[1], box.lo[2]))[0]) / 2
    hgt = bot[1] - top[1]
    depth = cam.depth(c) - 0.01

    def draw():
        x, y0 = p[0], top[1]
        # a rounded wooden toggle with a little cap, and a tassel underneath
        svg.raw(f'<rect x="{x - hw:.1f}" y="{y0 + hgt * 0.1:.1f}" width="{hw * 2:.1f}" height="{hgt * 0.55:.1f}" '
                f'rx="{hw:.1f}" fill="{PAPER}" stroke="{INK}" stroke-width="1.8"/>')
        svg.line([(x - hw * 0.6, y0 + hgt * 0.1), (x + hw * 0.6, y0 + hgt * 0.1)], 1.4, INK, wobble=0)
        for k in range(-3, 4):
            svg.line([(x + k * hw * 0.22, y0 + hgt * 0.65), (x + k * hw * 0.3, y0 + hgt * 1.05)], 0.9, INK_SOFT, wobble=0.3)
        svg.line([(x - hw * 0.7, y0 + hgt * 0.66), (x + hw * 0.7, y0 + hgt * 0.66)], 1.2, INK, wobble=0)
    return [(depth, draw)]


def draw_curtain(svg, cam, box):
    """A tall cloth on the left side of the room: soft vertical folds and a pooled hem."""
    (x0, y0, z0), (x1, y1, z1) = box.lo, box.hi
    x = x1
    depth = cam.depth(box.c)

    def draw():
        outline = [cam((x, y0, z0)), cam((x, y0, z1)), cam((x, y1, z1)), cam((x, y1, z0))]
        svg.fill(outline)
        folds = 7
        for k in range(folds + 1):
            z = z0 + (z1 - z0) * k / folds
            pts = []
            for j in range(13):
                y = y1 - (y1 - y0) * j / 12
                sway = math.sin(j * 0.6 + k) * 0.08
                pts.append(cam((x, y, z + sway)))
            svg.line(pts, 1.0 if 0 < k < folds else 2.0, INK_SOFT if 0 < k < folds else INK, wobble=0.3, smooth=True)
        hem = []
        for j in range(33):
            z = z0 + (z1 - z0) * j / 32
            hem.append(cam((x, y0 + 0.05 + 0.08 * abs(math.sin(j * math.pi / 4.5)), z)))
        svg.line(hem, 2.0, INK, wobble=0.3, smooth=True)
        svg.line([cam((x, y1, z0)), cam((x, y1, z1))], 2.0, INK, wobble=0.3)
    return [(depth, draw)]


def draw_room_shell(svg, cam, room):
    # floor with boards running toward the wall
    floor = [cam(p) for p in ((-8, 0, -9.5), (8, 0, -9.5), (8, 0, 0), (-8, 0, 0))]
    svg.fill(floor)
    for k in range(1, 20):
        x = -8 + 16 * k / 20
        svg.line([cam((x, 0, -9.5)), cam((x, 0, 0))], 0.8, GUIDE, wobble=0.4)
    rng = random.Random(3)
    for k in range(20):
        x = -8 + 16 * k / 20
        for _ in range(2):
            z = rng.uniform(-9, -0.5)
            svg.line([cam((x, 0, z)), cam((x + 0.8, 0, z))], 0.8, GUIDE, wobble=0.2)
    svg.line(floor, 2.0, INK, closed=True, wobble=0.5)

    # the shadow wall: kept clean on purpose (shadows are the gameplay)
    wall = [cam(p) for p in ((-8, 0, 0), (8, 0, 0), (8, 9, 0), (-8, 9, 0))]
    svg.fill(wall)
    svg.line([cam((-8, 0.18, 0)), cam((8, 0.18, 0))], 1.2, INK_SOFT, wobble=0.4)   # skirting
    svg.line([cam((-8, 8.8, 0)), cam((8, 8.8, 0))], 1.2, INK_SOFT, wobble=0.4)     # crown moulding
    svg.line(wall, 2.2, INK, closed=True, wobble=0.5)


def draw_window(svg, cam, rect):
    """The goal: a small glowing window, light spilling out, a cloud drifting past outside."""
    cx, cy = rect["x"] + rect["width"] / 2, rect["y"] + rect["height"] / 2
    f, g = 0.725, 0.6

    def P(x, y): return cam((cx + x, cy + y, 0))
    # glow rays
    for k in range(14):
        a = 2 * math.pi * k / 14 + 0.1
        r0, r1 = 1.0, 1.75 + 0.35 * (k % 2)
        svg.line([P(math.cos(a) * r0, math.sin(a) * r0), P(math.cos(a) * r1, math.sin(a) * r1)], 1.0, LIGHT,
                 wobble=0, dash="5 6")
    frame = [P(-f, -f), P(f, -f), P(f, f), P(-f, f)]
    glass = [P(-g, -g), P(g, -g), P(g, g), P(-g, g)]
    svg.fill(frame)
    svg.line(frame, 2.2, INK, closed=True, wobble=0.3)
    svg.line(glass, 1.6, INK, closed=True, wobble=0.3)
    svg.line([P(0, -g), P(0, g)], 1.4, INK, wobble=0.2)
    svg.line([P(-g, 0), P(g, 0)], 1.4, INK, wobble=0.2)
    svg.line([P(-f - 0.1, -f - 0.08), P(f + 0.1, -f - 0.08)], 2.0, INK, wobble=0.2)  # sill
    # cloud outside, in the upper panes
    cloud = []
    for j in range(17):
        a = math.pi * j / 16
        bump = 1 + 0.3 * abs(math.sin(a * 3))
        cloud.append(P(-0.45 + 0.9 * j / 16, 0.18 + 0.16 * math.sin(a) * bump))
    svg.line(cloud, 1.1, LIGHT, wobble=0, smooth=True)
    svg.line([P(-0.45, 0.18), P(0.45, 0.18)], 1.1, LIGHT, wobble=0)
    rng = random.Random(5)
    for _ in range(9):
        a, r = rng.uniform(0, 2 * math.pi), rng.uniform(1.1, 2.4)
        x, y = P(math.cos(a) * r, math.sin(a) * r)
        svg.sparkle(x, y, rng.uniform(3, 6))


def draw_shadow_kid_on_wall(svg, cam, start):
    x, y = start[0], start[1] - 0.45
    s = abs(cam((x + 1, y, 0))[0] - cam((x, y, 0))[0])  # px per unit at the wall
    origin = cam((x, y, 0))
    kid_path(svg, origin[0], origin[1], s, Pose(), fill=SHADOW_FILL, eyes_fill=PAPER, outline=1.2)


def room_sheet(room, index, labels=True):
    notes_h = 150 if labels else 0
    svg = SVG(W, H + notes_h)
    cam = Cam(v3(room["camPos"]), v3(room["camTarget"]), room["camFov"])
    boxes = [Box(b) for b in room["boxes"]]

    svg.raw(f'<defs><clipPath id="frame"><rect x="0" y="0" width="{W}" height="{H}"/></clipPath></defs>')
    svg.raw('<g clip-path="url(#frame)">')
    svg.layer("房间")
    draw_room_shell(svg, cam, room)
    draw_window(svg, cam, room["window"])
    draw_shadow_kid_on_wall(svg, cam, v3(room["playerStart"]))
    svg.end()

    svg.layer("家具与道具")
    items = []
    seed = 1
    for b in boxes:
        seed += 1
        if b.group in ("Shelf",) and b.part.startswith("Board"):
            continue  # shelf boards are drawn as details
        if b.group == "Screen" and b.part.startswith("Seam"):
            continue
        if b.group == "CurtainRod":
            continue
        if b.group == "Curtain":
            items += draw_curtain(svg, cam, b)
        elif b.part == "Handle":
            items += draw_handle(svg, cam, b)
        elif b.is_cord:
            items += draw_cord(svg, cam, b)
        else:
            items += draw_box_faces(svg, cam, b, seed)
    for _, draw in sorted(items, key=lambda it: -it[0]):
        draw()
    svg.end()

    svg.layer("光尘")
    rng = random.Random(index * 13)
    for _ in range(26):
        x, y = rng.uniform(120, W - 120), rng.uniform(80, H - 260)
        if rng.random() < 0.5:
            svg.sparkle(x, y, rng.uniform(2.5, 4.5), LIGHT, 1.0)
        else:
            svg.ellipse(x, y, 1.6, 1.6, 0.9, LIGHT)
    svg.end()

    if not labels:  # level-select thumbnail: just the room
        svg.raw("</g>")
        return svg

    svg.layer("标注")

    def tag(ax, ay, dx, dy, s):
        tx, ty = ax + dx, ay + dy
        tw = len(s) * 15 + 10
        svg.line([(ax, ay), (tx, ty + 4)], 0.9, NOTE, wobble=0)
        svg.raw(f'<rect x="{tx - 4:.1f}" y="{ty - 16:.1f}" width="{tw:.1f}" height="22" rx="4" fill="{PAPER}" fill-opacity="0.85"/>')
        svg.text(tx + 1, ty, s, 15, NOTE)

    labels = {}
    for b in boxes:
        if b.furniture and b.group not in labels:
            labels[b.group] = b
    for g, b in labels.items():
        group_boxes = [x for x in boxes if x.group == g]
        top_y = max(x.hi[1] for x in group_boxes)
        cx = sum(x.c[0] for x in group_boxes) / len(group_boxes)
        cz = min(x.lo[2] for x in group_boxes)
        ax, ay = cam((cx, top_y, cz))
        tag(ax, ay - 4, 14, -40, b.display + ("（可拖动）" if b.movable else "（固定）"))
    for b in boxes:
        if b.part == "Handle":
            ax, ay = cam(b.c)
            tag(ax + 10, ay, 36, 26, "拉绳（只有影子能拉）")
    wc = room["window"]
    wx, wy = cam((wc["x"] + wc["width"] + 0.15, wc["y"] + wc["height"] * 0.5, 0))
    tag(wx, wy, 40, -50, "目标小窗")
    sx, sy = cam((room["playerStart"]["x"], room["playerStart"]["y"] + 0.5, 0))
    tag(sx, sy, 10, -46, "影子小人出生点")
    svg.end()
    svg.raw("</g>")

    # frame of the game screen and the notes band
    svg.layer("说明")
    svg.raw(f'<rect x="0.5" y="0.5" width="{W - 1}" height="{H - 1}" fill="none" stroke="{GUIDE}" stroke-width="1"/>')
    y0 = H + 34
    svg.text(24, y0, f"{room['title']} · 构图线稿", 22, INK, weight="bold")
    svg.text(24, y0 + 30, f"游戏镜头 1600×900（框内即游戏画面，可直接叠图描绘）　　{room['goal']}", 15, INK_SOFT)
    svg.text(24, y0 + 56, "家具位置为开局位置，玩家会拖动它们；墙面是影子的舞台，请保持干净、低对比，影子由程序绘制。", 15, INK_SOFT)
    svg.text(24, y0 + 82, "气氛：柔和暖光从镜头这一侧照进来；空气里漂着光尘；小窗外有云，窗口是全场最亮、最暖的地方。", 15, INK_SOFT)
    svg.end()
    return svg


# ---------------------------------------------------------------- the shadow kid

class Pose:
    def __init__(self, sx=1.0, sy=1.0, lean=0.0, arm_f=-70, arm_b=-110, foot_f=0.0, foot_b=0.0,
                 wisp=0.0, blink=False, dissolve=0.0, lift=0.0, arm_len=0.17):
        self.sx, self.sy, self.lean = sx, sy, lean
        self.arm_f, self.arm_b = arm_f, arm_b     # degrees, 0 = pointing forward, -90 = down, 90 = up
        self.arm_len = arm_len                    # arms are soft and can stretch (e.g. reaching for a rope)
        self.foot_f, self.foot_b = foot_f, foot_b # forward offset of the feet
        self.wisp = wisp                          # -1 trails down, +1 floats up
        self.blink, self.dissolve, self.lift = blink, dissolve, lift


def catmull(pts, per=8):
    out = []
    p = [pts[0]] + list(pts) + [pts[-1]]
    for i in range(1, len(p) - 2):
        p0, p1, p2, p3 = p[i - 1], p[i], p[i + 1], p[i + 2]
        for k in range(per):
            t = k / per
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2
                                    + (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in range(2)))
    out.append(pts[-1])
    return out


def ribbon(center, w0, w1):
    """A tapered ribbon around a centre line (character units) -> closed outline."""
    left, right = [], []
    n = len(center)
    for i, (x, y) in enumerate(center):
        a = center[max(i - 1, 0)]
        b = center[min(i + 1, n - 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        L = math.hypot(dx, dy) or 1
        nx, ny = -dy / L, dx / L
        w = (w0 + (w1 - w0) * i / (n - 1)) / 2
        left.append((x + nx * w, y + ny * w))
        right.append((x - nx * w, y - ny * w))
    return left + right[::-1]


def kid_points(pose):
    """Body outline in character units (feet at y=0, facing +x), before squash and lean."""
    segs = [
        ((-0.18, 0.02), (-0.27, 0.12), (-0.27, 0.45), (-0.20, 0.62)),
        ((-0.20, 0.62), (-0.14, 0.78), (-0.10, 0.88), (-0.05, 0.92)),
        ((-0.05, 0.92), (0.06, 0.88), (0.22, 0.78), (0.23, 0.55)),
        ((0.23, 0.55), (0.25, 0.35), (0.24, 0.12), (0.17, 0.02)),
        ((0.17, 0.02), (0.08, -0.01), (-0.08, -0.01), (-0.18, 0.02)),
    ]
    return segs


def kid_path(svg, ox, oy, scale, pose, fill=PAPER, eyes_fill=INK, outline=2.0, show_parts=False):
    """Draw the kid with its feet centre at screen (ox, oy); scale = px per unit."""
    lean = math.radians(-pose.lean)

    def T(x, y):
        x, y = x * pose.sx, y * pose.sy + pose.lift
        xr = x * math.cos(lean) - y * math.sin(lean)
        yr = x * math.sin(lean) + y * math.cos(lean)
        return ox + xr * scale, oy - yr * scale

    op = 1 - pose.dissolve
    solid = fill != PAPER

    # the wisp: a ribbon of smoke from the tip of the head, a beat behind every movement
    w = pose.wisp
    spine = catmull([(-0.05, 0.9), (-0.12, 0.98 + 0.04 * w), (-0.22, 0.99 + 0.1 * w), (-0.31, 1.04 + 0.16 * w),
                     (-0.35, 1.11 + 0.2 * w), (-0.31, 1.15 + 0.21 * w), (-0.27, 1.12 + 0.2 * w)], 6)
    svg.line([T(*p) for p in ribbon(spine, 0.075, 0.012)], outline * 0.8, INK, closed=True, wobble=0,
             smooth=True, fill=fill, opacity=op)

    def arm(ang, base):
        a = math.radians(ang)
        L = pose.arm_len
        pts = catmull([base, (base[0] + math.cos(a) * L * 0.5 + 0.015, base[1] + math.sin(a) * L * 0.5 + 0.015),
                       (base[0] + math.cos(a) * L, base[1] + math.sin(a) * L)], 5)
        d = [T(*p) for p in pts]
        thick = 0.085 * scale
        if solid:
            svg.line(d, thick, fill, wobble=0, smooth=True, opacity=op)
        else:  # outlined mitten: a fat ink stroke with a paper stroke inside
            svg.line(d, thick, INK, wobble=0, smooth=True, opacity=op)
            svg.line(d, thick - outline * 2, PAPER, wobble=0, smooth=True, opacity=op)
        return d[-1]

    arm(pose.arm_b, (-0.19, 0.42))  # behind the body

    # body
    segs = kid_points(pose)
    p0 = T(*segs[0][0])
    d = f"M {p0[0]:.1f},{p0[1]:.1f}"
    for _, c1, c2, e in segs:
        a, b, c = T(*c1), T(*c2), T(*e)
        d += f" C {a[0]:.1f},{a[1]:.1f} {b[0]:.1f},{b[1]:.1f} {c[0]:.1f},{c[1]:.1f}"
    d += " Z"
    svg.path_d(d, outline, INK, fill=fill, opacity=1 - pose.dissolve)

    # feet
    for fx, off in ((-0.08, pose.foot_b), (0.09, pose.foot_f)):
        c = T(fx + off, 0.015)
        svg.ellipse(c[0], c[1], 0.065 * scale * pose.sx, 0.03 * scale, outline * 0.8, INK,
                    fill=fill if fill != PAPER else PAPER, opacity=1 - pose.dissolve)

    # eyes: the only thing that glows
    for ex, ey in ((0.08, 0.62), (0.165, 0.61)):
        c = T(ex, ey)
        if pose.blink:
            svg.line([(c[0] - 0.03 * scale, c[1]), (c[0] + 0.03 * scale, c[1])], 1.6, eyes_fill if fill != PAPER else INK, wobble=0)
        else:
            svg.ellipse(c[0], c[1], 0.026 * scale, 0.042 * scale, 0, INK, fill=eyes_fill if fill != PAPER else INK,
                        opacity=1 - pose.dissolve * 0.5)

    hand = arm(pose.arm_f, (0.19, 0.42))  # in front of the body

    if show_parts:
        svg.line([T(-0.27, 0.45), T(0.25, 0.45)], 0.7, GUIDE, wobble=0, dash="3 4")
    return hand


def character_sheet():
    svg = SVG(W, 1040)
    svg.layer("说明")
    svg.text(40, 54, "影子小人 · 线稿", 30, INK, weight="bold")
    notes = [
        "碰撞体 0.5 × 0.9（红色虚线框），造型请留在框内，脚底贴着框的底线；跳跃、落地等变形只改画面，不改碰撞。",
        "游戏里它就是一块影子：整体平涂深色，只有一双眼睛在发光。线稿里的白色身体只是为了看清结构。",
        "头顶有一缕「烟尾」，跟着动作延迟飘动（向上飘 = 轻，向下拖 = 快速下落）。圆润、柔软、没有尖角。",
        "朝向：默认面朝右，转身时水平翻转。动作参考下面的 10 个关键姿势，帧数由美术决定。",
    ]
    for i, s in enumerate(notes):
        svg.text(40, 92 + i * 26, s, 16, INK_SOFT)
    svg.end()

    poses = [
        ("待机", Pose(wisp=0.6)),
        ("待机 · 呼吸 / 眨眼", Pose(sy=1.03, wisp=0.9, blink=True)),
        ("走 · 1", Pose(lean=7, arm_f=-120, arm_b=-60, foot_f=0.07, foot_b=-0.05, wisp=0.1)),
        ("走 · 2", Pose(lean=7, arm_f=-60, arm_b=-120, foot_f=-0.04, foot_b=0.06, sy=1.02, wisp=0.3)),
        ("起跳（拉长）", Pose(sx=0.8, sy=1.22, arm_f=-130, arm_b=-140, wisp=-1)),
        ("最高点（舒展）", Pose(arm_f=20, arm_b=150, foot_f=0.03, foot_b=-0.03, wisp=0.6, lift=0.05)),
        ("下落", Pose(sx=0.92, sy=1.1, arm_f=60, arm_b=110, wisp=0.9)),
        ("落地（压扁）", Pose(sx=1.32, sy=0.72, arm_f=-30, arm_b=-150, wisp=-0.6)),
        ("拉绳（F）", Pose(sy=1.1, lean=-4, arm_f=74, arm_b=100, wisp=0.2, arm_len=0.42)),
        ("走进光里（通关）", Pose(sx=0.7, sy=0.7, arm_f=60, arm_b=120, wisp=1.2, dissolve=0.45, lift=0.25)),
    ]
    scale = 210
    cell_w, cell_h = 292, 380
    top = 220
    svg.layer("姿势")
    for i, (name, pose) in enumerate(poses):
        col, row = i % 5, i // 5
        cx = 40 + col * (cell_w + 12) + cell_w / 2
        base = top + row * (cell_h + 12) + cell_h - 70
        svg.raw(f'<rect x="{cx - cell_w / 2:.1f}" y="{base - cell_h + 70:.1f}" width="{cell_w}" height="{cell_h}" '
                f'rx="14" fill="none" stroke="{GUIDE}" stroke-width="1"/>')
        # collision box
        svg.raw(f'<rect x="{cx - 0.25 * scale:.1f}" y="{base - 0.9 * scale:.1f}" width="{0.5 * scale:.1f}" '
                f'height="{0.9 * scale:.1f}" rx="{0.25 * scale:.1f}" fill="none" stroke="{BOX}" '
                f'stroke-width="1.2" stroke-dasharray="6 5"/>')
        svg.line([(cx - 120, base), (cx + 120, base)], 1.0, GUIDE, wobble=0)
        hand = kid_path(svg, cx, base, scale, pose)
        if name.startswith("拉绳"):
            # the rope handle it is pulling, held in the stretched hand
            hx, hy = hand
            svg.line([(hx, hy - 70), (hx, hy - 16)], 1.2, INK, wobble=0)
            svg.raw(f'<rect x="{hx - 8:.1f}" y="{hy - 16:.1f}" width="16" height="26" rx="8" fill="{PAPER}" stroke="{INK}" stroke-width="1.6"/>')
            svg.text(hx + 14, hy - 40, "伸长的手臂", 12, NOTE)
        if name.startswith("落地"):
            for s in (-1, 1):
                for k in range(2):
                    px, py = cx + s * (70 + 26 * k), base - 8 - 6 * k
                    svg.ellipse(px, py, 10 - 3 * k, 7 - 2 * k, 1.2, INK_SOFT)
        if name.startswith("走进光"):
            rng = random.Random(4)
            for _ in range(10):
                svg.sparkle(cx + rng.uniform(-80, 80), base - rng.uniform(40, 220), rng.uniform(3, 6))
        if name.startswith("起跳") or name.startswith("下落"):
            for k in range(3):
                x = cx + (k - 1) * 22
                yy = base + (-30 if name.startswith("起跳") else -230)
                svg.line([(x, yy), (x, yy + (24 if name.startswith("起跳") else -24))], 1.0, GUIDE, wobble=0)
        svg.text(cx, base + 40, name, 17, INK, anchor="middle")
    svg.end()

    # scale reference: next to a 1 m crate
    svg.layer("比例")
    rx, ry, s = 1340, 190, 90
    svg.raw(f'<rect x="{rx:.1f}" y="{ry - s:.1f}" width="{s}" height="{s}" fill="none" stroke="{INK_SOFT}" stroke-width="1.4"/>')
    svg.text(rx + s / 2, ry + 22, "木箱 1m", 13, INK_SOFT, anchor="middle")
    kid_path(svg, rx + s + 40, ry, s, Pose(wisp=0.6), fill=SHADOW_FILL, eyes_fill=PAPER, outline=1.2)
    svg.text(rx + s + 40, ry + 22, "游戏中的样子", 13, INK_SOFT, anchor="middle")
    svg.end()
    return svg


# ---------------------------------------------------------------- furniture sheet

ITEM_NOTES = {
    "Crate": ("木箱", "圆角木板箱，板子微微弯曲，可贴一张褪色的纸签。"),
    "Table": ("桌子", "桌面大圆角，桌腿带一点弧度；桌腿的影子会挡路，别加横撑。"),
    "Shelf": ("书架", "书本倾斜错落，顶层放一个圆罐和一枝小植物，都不超出虚线框。"),
    "Bed": ("床", "被子是柔软的布，有自然褶皱；床头板做圆弧顶。"),
    "Screen": ("屏风", "四扇屏，画旋涡云、太阳、水纹这类柔和的纹样。"),
    "Wardrobe": ("衣柜", "拱形门板、小圆把手，顶部一圈线脚。"),
    "Cabinet": ("高柜", "五层抽屉，把手下面垂一个小流苏。"),
    "Plank": ("吊板", "一块旧木板吊在两根绳上，绳结清楚，平时轻轻摇晃。"),
    "PullRope": ("拉绳", "红色木把手 + 流苏；它的影子是暗红色，玩家要能一眼认出来。"),
    "Curtain": ("窗帘", "长布料，落地有堆褶；拉开后收成一束。没有影子，纯装饰。"),
}
ITEM_ROOMS = {}


def is_detail_part(b):
    """Parts that exist in the game only as decoration; the line art draws them as face details instead."""
    return (b.group == "Shelf" and b.part.startswith("Board")) or (b.group == "Screen" and b.part.startswith("Seam"))


def ortho_view(svg, boxes, origin, scale, ox, oy, side, top_y):
    """Front (x-y) or side (z-y) orthographic view; ox, oy = screen point of the group's floor centre."""
    faces = []
    for b in boxes:
        if b.is_cord or b.part == "Handle" or is_detail_part(b):
            continue
        if b.group == "Curtain":
            draw_curtain_ortho(svg, b, origin, scale, ox, oy, side)
            continue
        for name, forg, U, V, n, w, h in b.faces():
            if (not side and name != "front") or (side and name != "right"):
                continue
            depth = b.lo[2] if not side else -b.hi[0]
            faces.append((depth, b, name, forg, U, V, w, h))
    faces.sort(key=lambda f: -f[0])

    def S(p):
        rel = sub(p, origin)
        return (ox + (rel[2] if side else rel[0]) * scale, oy - rel[1] * scale)

    for _, b, name, forg, U, V, w, h in faces:
        corners = [S(face_point(forg, U, V, u, v)) for u, v in ((0, 0), (w, 0), (w, h), (0, h))]
        svg.fill(corners)
        for pts, weight in details(b.group, b.part, name, w, h, hash(b.part) % 97):
            proj = [S(face_point(forg, U, V, u, v)) for u, v in pts]
            if weight == "dot":
                svg.ellipse(proj[0][0], proj[0][1], 1.3, 1.3, 0, INK, fill=INK)
            else:
                svg.line(proj, WEIGHT[weight], INK_SOFT if weight == "fine" else INK, wobble=0.3)
        svg.line(corners, WEIGHT["outline"], INK, closed=True, wobble=0.4)

    for b in boxes:
        if b.is_cord:
            a, c = S((b.c[0], b.lo[1], b.c[2])), S((b.c[0], min(b.hi[1], top_y), b.c[2]))
            svg.line([a, c], 1.2, INK, wobble=0)
            svg.line([(c[0] - 4, c[1] + 2), (c[0] + 4, c[1] - 2)], 1.0, INK_SOFT, wobble=0)  # "continues up"
        elif b.part == "Handle":
            c = S(b.c)
            hw, hh = b.s[2 if side else 0] * scale / 2, b.s[1] * scale
            svg.raw(f'<rect x="{c[0] - hw:.1f}" y="{c[1] - hh / 2:.1f}" width="{hw * 2:.1f}" height="{hh * 0.6:.1f}" '
                    f'rx="{hw:.1f}" fill="{PAPER}" stroke="{INK}" stroke-width="1.6"/>')
            for k in range(-2, 3):
                svg.line([(c[0] + k * hw * 0.3, c[1] + hh * 0.12), (c[0] + k * hw * 0.4, c[1] + hh * 0.5)], 0.9, INK_SOFT, wobble=0)


def draw_curtain_ortho(svg, b, origin, scale, ox, oy, side):
    """Curtain seen from the front (a thin edge) or from the room (the cloth, with folds and a pooled hem)."""
    def S(y, h):
        return (ox + h * scale, oy - (y - origin[1]) * scale)
    y0, y1 = b.lo[1], b.hi[1]
    if not side:
        x0, x1 = b.lo[0] - origin[0], b.hi[0] - origin[0]
        svg.line([S(y0, x0), S(y0, x1), S(y1, x1), S(y1, x0)], 2.0, INK, closed=True, wobble=0.3)
        return
    z0, z1 = b.lo[2] - origin[2], b.hi[2] - origin[2]
    svg.fill([S(y0, z0), S(y0, z1), S(y1, z1), S(y1, z0)])
    folds = 9
    for k in range(folds + 1):
        z = z0 + (z1 - z0) * k / folds
        pts = [S(y1 - (y1 - y0) * j / 14, z + math.sin(j * 0.55 + k) * 0.1) for j in range(15)]
        edge = k in (0, folds)
        svg.line(pts, 2.0 if edge else 1.0, INK if edge else INK_SOFT, wobble=0.3, smooth=True)
    hem = [S(y0 + 0.06 + 0.1 * abs(math.sin(j * math.pi / 4.5)), z0 + (z1 - z0) * j / 36) for j in range(37)]
    svg.line(hem, 2.0, INK, wobble=0.3, smooth=True)
    svg.line([S(y1 + 0.1, z0 - 0.2), S(y1 + 0.1, z1 + 0.2)], 3.0, INK, wobble=0.2)  # rod


def furniture_sheet(layout):
    # one example of each group, in the first room it appears
    seen = {}
    for room in layout["rooms"]:
        for b in room["boxes"]:
            g = b["group"]
            ITEM_ROOMS.setdefault(g, [])
            num = room["scene"].replace("Room", "")
            if num not in ITEM_ROOMS[g]:
                ITEM_ROOMS[g].append(num)
            if g not in seen:
                seen[g] = room["scene"]
    order = ["Crate", "Table", "Shelf", "Bed", "Screen", "Wardrobe", "Cabinet", "Plank", "PullRope", "Curtain"]
    cols, cell_w, cell_h, top = 3, 510, 420, 170
    rows = math.ceil((len(order) + 2) / cols)
    svg = SVG(1600, top + rows * (cell_h + 14) + 30)

    svg.layer("说明")
    svg.text(40, 54, "家具 · 线稿（正视 + 侧视）", 30, INK, weight="bold")
    svg.text(40, 92, "红色虚线 = 影子按这个盒子计算（也是玩法尺寸）。造型请尽量填满虚线框：伸出框的部分不会有影子，框里的大镂空也不会透光。", 16, INK_SOFT)
    svg.text(40, 118, "正视 = 从镜头看向墙；侧视 = 从右边看，右侧是墙。尺寸单位：米。家具正面细节可以丰富；侧面在贴墙时几乎看不见，简洁即可。", 16, INK_SOFT)
    svg.end()

    rooms_by_scene = {r["scene"]: r for r in layout["rooms"]}
    svg.layer("家具")
    for i, g in enumerate(order):
        if g not in seen:
            continue
        col, row = i % cols, i // cols
        x0 = 40 + col * (cell_w + 14)
        y0 = top + row * (cell_h + 14)
        svg.raw(f'<rect x="{x0}" y="{y0}" width="{cell_w}" height="{cell_h}" rx="14" fill="none" stroke="{GUIDE}" stroke-width="1"/>')
        boxes = [Box(b) for b in rooms_by_scene[seen[g]]["boxes"] if b["group"] == g]
        if g == "Curtain":
            boxes = [b for b in boxes if b.part == "Curtain"]
        lo = (min(b.lo[0] for b in boxes), min(b.lo[1] for b in boxes), min(b.lo[2] for b in boxes))
        hi = (max(b.hi[0] for b in boxes), max(b.hi[1] for b in boxes), max(b.hi[2] for b in boxes))
        if g in ("PullRope", "Plank"):
            # cords run far above; show a few metres of them
            body = [b for b in boxes if not b.is_cord]
            lo = (min(b.lo[0] for b in boxes), min(b.lo[1] for b in body), min(b.lo[2] for b in boxes))
            hi = (max(b.hi[0] for b in boxes), max(b.hi[1] for b in body) + 1.6, max(b.hi[2] for b in boxes))
        size = sub(hi, lo)
        avail_w, avail_h = cell_w - 110, cell_h - 140
        scale = min(150.0, avail_h / max(size[1], 0.5), avail_w / (max(size[0], 0.3) + max(size[2], 0.3)))
        origin = ((lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2)
        base = y0 + cell_h - 62
        fx = x0 + 34 + size[0] * scale / 2
        sx_ = x0 + cell_w - 56 - size[2] * scale / 2

        cast = [b for b in boxes if b.caster and b.solid] or [b for b in boxes if b.caster]
        if g == "Curtain":
            cast = []
        if cast and g not in ("PullRope",):
            clo = (min(b.lo[0] for b in cast), min(b.lo[1] for b in cast), min(b.lo[2] for b in cast))
            chi = (max(b.hi[0] for b in cast), max(b.hi[1] for b in cast), max(b.hi[2] for b in cast))
            chi = (chi[0], min(chi[1], hi[1]), chi[2])
            for (cx, w_, d_) in ((fx, chi[0] - clo[0], (clo[0] - origin[0])), (sx_, chi[2] - clo[2], (clo[2] - origin[2]))):
                pass
            fl = fx + (clo[0] - origin[0]) * scale
            svg.raw(f'<rect x="{fl:.1f}" y="{base - (chi[1] - lo[1]) * scale:.1f}" width="{(chi[0] - clo[0]) * scale:.1f}" '
                    f'height="{(chi[1] - clo[1]) * scale:.1f}" fill="none" stroke="{BOX}" stroke-width="1.2" stroke-dasharray="6 5"/>')
            sl = sx_ + (clo[2] - origin[2]) * scale
            svg.raw(f'<rect x="{sl:.1f}" y="{base - (chi[1] - lo[1]) * scale:.1f}" width="{(chi[2] - clo[2]) * scale:.1f}" '
                    f'height="{(chi[1] - clo[1]) * scale:.1f}" fill="none" stroke="{BOX}" stroke-width="1.2" stroke-dasharray="6 5"/>')
            dims = f"宽 {chi[0] - clo[0]:.2f}  高 {chi[1] - clo[1]:.2f}  深 {chi[2] - clo[2]:.2f}"
        else:
            dims = f"宽 {size[0]:.2f}  高 {size[1]:.2f}  深 {size[2]:.2f}"

        svg.line([(x0 + 16, base), (x0 + cell_w - 16, base)], 1.0, GUIDE, wobble=0)
        ortho_view(svg, boxes, origin, scale, fx, base, False, hi[1])
        ortho_view(svg, boxes, origin, scale, sx_, base, True, hi[1])
        # the wall, on the right of the side view
        wall_x = sx_ + (hi[2] - origin[2]) * scale + (0.0 if g != "Curtain" else 6)
        if g in ("Shelf", "Cabinet", "Bed", "Table", "Crate", "Wardrobe", "Screen", "Plank", "PullRope"):
            svg.line([(sx_ + size[2] * scale / 2 + 14, base), (sx_ + size[2] * scale / 2 + 14, base - 40)], 1.0, GUIDE, wobble=0, dash="3 4")
            svg.text(sx_ + size[2] * scale / 2 + 18, base - 26, "→墙", 12, GUIDE)

        name, note = ITEM_NOTES.get(g, (g, ""))
        movable = any(b.movable for b in boxes)
        kind = "可拖动" if movable else ("固定" if any(b.furniture for b in boxes) else "机关 / 装饰")
        svg.text(x0 + 18, y0 + 30, name, 20, INK, weight="bold")
        svg.text(x0 + 18 + len(name) * 21 + 10, y0 + 30, f"{kind} · 出现在房间 {'、'.join(ITEM_ROOMS[g])}", 14, INK_SOFT)
        svg.text(x0 + 18, y0 + 54, dims + ("  （虚线 = 影子盒）" if cast else ""), 13, BOX if cast else INK_SOFT)
        svg.text(fx, base + 22, "正视", 13, INK_SOFT, anchor="middle")
        svg.text(sx_, base + 22, "侧视", 13, INK_SOFT, anchor="middle")
        svg.text(x0 + 18, base + 48, note, 14, NOTE)
    svg.end()

    # the extra cells: the goal window, and the shadow rules
    i = len(order)
    col, row = i % cols, i // cols
    x0, y0 = 40 + col * (cell_w + 14), top + row * (cell_h + 14)
    svg.raw(f'<rect x="{x0}" y="{y0}" width="{cell_w}" height="{cell_h}" rx="14" fill="none" stroke="{GUIDE}" stroke-width="1"/>')
    svg.text(x0 + 18, y0 + 30, "目标小窗", 20, INK, weight="bold")
    svg.text(x0 + 18 + 96, y0 + 30, "墙上 · 每个房间位置不同", 14, INK_SOFT)
    cx, cy, s = x0 + cell_w / 2, y0 + 200, 95
    for k in range(16):
        a = 2 * math.pi * k / 16
        svg.line([(cx + math.cos(a) * s * 1.15, cy + math.sin(a) * s * 1.15),
                  (cx + math.cos(a) * s * (1.6 + 0.25 * (k % 2)), cy + math.sin(a) * s * (1.6 + 0.25 * (k % 2)))],
                 1.0, LIGHT, wobble=0, dash="5 6")
    f, gl = s * 0.725 / 0.6, s
    svg.fill([(cx - f, cy - f), (cx + f, cy - f), (cx + f, cy + f), (cx - f, cy + f)])
    svg.line([(cx - f, cy - f), (cx + f, cy - f), (cx + f, cy + f), (cx - f, cy + f)], 2.2, INK, closed=True, wobble=0.3)
    svg.line([(cx - gl, cy - gl), (cx + gl, cy - gl), (cx + gl, cy + gl), (cx - gl, cy + gl)], 1.6, INK, closed=True, wobble=0.3)
    svg.line([(cx, cy - gl), (cx, cy + gl)], 1.4, INK, wobble=0.2)
    svg.line([(cx - gl, cy), (cx + gl, cy)], 1.4, INK, wobble=0.2)
    svg.raw(f'<rect x="{cx - gl:.1f}" y="{cy - gl:.1f}" width="{gl * 2:.1f}" height="{gl * 2:.1f}" fill="none" stroke="{BOX}" stroke-width="1.2" stroke-dasharray="6 5"/>')
    cloud = []
    for j in range(17):
        a = math.pi * j / 16
        cloud.append((cx - gl * 0.75 + gl * 1.5 * j / 16, cy - gl * 0.35 - gl * 0.3 * math.sin(a) * (1 + 0.3 * abs(math.sin(a * 3)))))
    svg.line(cloud, 1.2, LIGHT, wobble=0, smooth=True)
    svg.text(x0 + 18, y0 + 54, "玻璃 1.2 × 1.2（虚线 = 判定区，影子碰到即过关）  窗框 1.45", 13, BOX)
    svg.text(x0 + 18, y0 + cell_h - 18, "全场最亮最暖的地方；窗外有云慢慢飘，光从窗口溢出来。", 14, NOTE)

    i += 1
    col, row = i % cols, i // cols
    x0, y0 = 40 + col * (cell_w + 14), top + row * (cell_h + 14)
    svg.raw(f'<rect x="{x0}" y="{y0}" width="{cell_w}" height="{cell_h}" rx="14" fill="none" stroke="{GUIDE}" stroke-width="1"/>')
    svg.text(x0 + 18, y0 + 30, "影子规则（画之前请看）", 20, INK, weight="bold")
    rules = [
        "1. 墙上的影子 = 虚线盒子沿阳光方向投到墙上，",
        "    不是模型本身的轮廓。造型和盒子差太多，",
        "    看到的家具就和它的影子对不上。",
        "2. 绳子、吊索这类细东西的影子能看不能踩。",
        "3. 墙面是玩法区：纹样请低对比，不要画",
        "    像平台一样的横向深色块。",
        "4. 影子颜色由程序统一绘制（深紫灰），",
        "    拉绳把手的影子是暗红色。",
        "5. 家具贴墙时，影子几乎被它自己挡住；",
        "    玩家主要看到家具的正面和顶面。",
        "6. 光线一天五个时段：清晨、上午、正午、",
        "    下午、黄昏，墙面和天空颜色会跟着变。",
    ]
    for k, s in enumerate(rules):
        svg.text(x0 + 22, y0 + 66 + k * 27, s, 15, INK_SOFT)
    return svg


# ---------------------------------------------------------------- export

def find_browser():
    for p in (r"C:\Program Files\Google\Chrome\Application\chrome.exe",
              r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
              r"C:\Program Files\Microsoft\Edge\Application\msedge.exe"):
        if Path(p).exists():
            return p
    return None


def export_png(svg_path, w, h, scale=2, out=None, resize=None):
    browser = find_browser()
    if not browser:
        print("  (no Chrome/Edge found, PNG skipped)")
        return
    png = out or svg_path.with_suffix(".png")
    # Headless Chrome counts its own (invisible) window frame in --window-size, so render taller and crop.
    subprocess.run([browser, "--headless=new", "--disable-gpu", "--hide-scrollbars",
                    f"--force-device-scale-factor={scale}", f"--window-size={w},{h + 160}",
                    f"--screenshot={png}", svg_path.as_uri()],
                   check=False, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
    if png.exists():
        try:
            from PIL import Image
            with Image.open(png) as im:
                im = im.crop((0, 0, w * scale, h * scale))
                if resize:
                    im = im.resize(resize, Image.LANCZOS)
                im.save(png)
        except ImportError:
            pass
    print("  ->", png.name, "(ok)" if png.exists() else "(failed)")


def main():
    layout = json.loads(LAYOUT.read_text(encoding="utf-8"))
    sheets = [("01_character.svg", character_sheet()), ("02_furniture.svg", furniture_sheet(layout))]
    for i, room in enumerate(layout["rooms"]):
        sheets.append((f"{i + 3:02d}_{room['scene'].lower()}.svg", room_sheet(room, i)))
    for name, svg in sheets:
        path = HERE / name
        svg.save(path)
        print(name)
        export_png(path, svg.w, svg.h)

    # level-select thumbnails for the main menu (no labels), straight into the Unity project
    thumbs_svg = HERE / "_thumbs"
    thumbs_png = HERE.parent / "Assets" / "UI" / "LevelThumbs"
    thumbs_svg.mkdir(exist_ok=True)
    thumbs_png.mkdir(parents=True, exist_ok=True)
    for i, room in enumerate(layout["rooms"]):
        name = room["scene"].lower()
        svg = room_sheet(room, i, labels=False)
        path = thumbs_svg / f"{name}.svg"
        svg.save(path)
        print("thumb", name)
        export_png(path, svg.w, svg.h, scale=1, out=thumbs_png / f"{name}.png", resize=(640, 360))


if __name__ == "__main__":
    main()
