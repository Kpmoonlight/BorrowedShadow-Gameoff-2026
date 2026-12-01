"""Level design helper for Borrowed Shadow (2026-12-02).

Models the wall the way the game does closely enough to design with:
- shadows: every box's 8 corners projected along the sun, (x + s*d, y - b*d) with d = -z, convex hull, clipped
  to the 16 x 10 stage (the game uses the furniture models' vertices: close to these boxes);
- rope shadows are ladders (handle + cord bounds; a pulled rope hangs 0.8 lower);
- the kid: capsule 0.5 x 0.9, run 5, jump 11.64 (from a ladder 10.08), gravity 29.43, apex hang 0.55 while
  |vy| < 1.2, falling 1.6 heavier, head stops at the ceiling (y = 10);
- the goal: a doorstep platform 1.5 wide; standing on it wins.

It answers "can the kid get from the start to the doorstep in this arrangement?" with a reachability search
over platforms and ladders, and can sweep every arrangement of the movable pieces to look for shortcuts.
It is a design aid: AutoDemo plays every room for real.
"""
import math
from functools import lru_cache

STAGES = [(.70, .22), (.35, .40), (0.0, .60), (-.35, .40), (-.70, .22)]
NAMES = ["dawn", "morning", "noon", "afternoon", "dusk"]
WALL = (-8.0, 8.0, 0.0, 10.0)
G = 9.81 * 3
DT = 0.02
KID_W, KID_H = 0.5, 0.9

# furniture: parts as (centre offset, size); pos.y = 0 on the floor (planks: pos.y = underside of the board)
PARTS = {
    "crate": [((0, .5, 0), (1, 1, 1))],
    "table": [((0, 1.5, 0), (2.4, .2, 1.2)), ((-1.05, .7, .45), (.15, 1.4, .15)), ((1.05, .7, .45), (.15, 1.4, .15)),
              ((-1.05, .7, -.45), (.15, 1.4, .15)), ((1.05, .7, -.45), (.15, 1.4, .15))],
    "shelf": [((0, 1.8, 0), (1.6, 3.6, .6))],
    "wardrobe": [((0, 2.1, 0), (1.6, 4.2, .8))],
    "cabinet": [((0, 1.75, 0), (1.2, 3.5, .5))],
    "screen": [((0, 2.05, 0), (1.6, 4.1, .4))],
    "bed": [((0, .3, 0), (4, .6, 2.2)), ((1.9, .55, 0), (.2, 1.1, 2.2))],
    "plank": [((0, .075, 0), (2.2, .15, .8))],
}
FOOT = {"crate": (1, 1), "table": (2.4, 1.2), "shelf": (1.6, .6), "wardrobe": (1.6, .8), "cabinet": (1.2, .5),
        "screen": (1.6, .4), "bed": (4, 2.2)}


def project(p, st):
    s, b = STAGES[st]
    d = -p[2]
    return (p[0] + s * d, p[1] - b * d)


def hull(pts):
    pts = sorted(set(pts))
    if len(pts) < 3:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 1e-9:
            lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and cross(hi[-2], hi[-1], p) <= 1e-9:
            hi.pop()
        hi.append(p)
    return lo[:-1] + hi[:-1]


def clip(poly):
    """Sutherland-Hodgman against the stage rectangle."""
    def clip_axis(poly, axis, value, keep_greater):
        out = []
        n = len(poly)
        for i in range(n):
            a, b = poly[i], poly[(i + 1) % n]
            ina = (a[axis] >= value) if keep_greater else (a[axis] <= value)
            inb = (b[axis] >= value) if keep_greater else (b[axis] <= value)
            if ina:
                out.append(a)
            if ina != inb:
                t = (value - a[axis]) / (b[axis] - a[axis])
                out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        return out
    for axis, value, keep in ((0, WALL[0], True), (0, WALL[1], False), (1, WALL[2], True), (1, WALL[3], False)):
        if not poly:
            return []
        poly = clip_axis(poly, axis, value, keep)
    return poly


def box_shadow(centre, size, st):
    cx, cy, cz = centre
    w, h, d = size
    pts = []
    for dx in (-w / 2, w / 2):
        for dy in (-h / 2, h / 2):
            for dz in (-d / 2, d / 2):
                pts.append(project((cx + dx, cy + dy, cz + dz), st))
    return clip(hull(pts))


class Shape:
    """One shadow polygon: its top (where the kid can stand) and its footprint on the floor (a wall to walk into)."""

    def __init__(self, name, poly):
        self.name, self.poly = name, poly
        ys = [p[1] for p in poly]
        self.top, self.bottom = max(ys), min(ys)
        tops = [p[0] for p in poly if p[1] > self.top - .02]
        self.xl, self.xr = min(tops), max(tops)
        self.left, self.right = min(p[0] for p in poly), max(p[0] for p in poly)


def piece_shapes(kind, pos, st, name=None):
    out = []
    for i, (off, size) in enumerate(PARTS[kind]):
        c = (pos[0] + off[0], pos[1] + off[1], pos[2] + off[2])
        poly = box_shadow(c, size, st)
        if len(poly) >= 3:
            out.append(Shape((name or kind) + ("" if i == 0 else "#%d" % i), poly))
    return out


def ladder(x, z, handle_y, st, pulled=True, ext_to=None):
    """A rope's shadow: the union of its handle's and its cord's shadow bounds (as PullRope.LadderRect)."""
    drop = .8 if pulled else 0.0
    hy = handle_y - drop
    a = box_shadow((x, hy + .2, z), (.22, .4, .22), st)
    b = box_shadow((x, hy + 3.4, z), (.04, 6, .04), st)
    pts = a + b
    if not pts:
        return None
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    return {"x": (min(xs) + max(xs)) / 2, "bottom": min(ys), "top": max(ys)}


# ---------------------------------------------------------------- the jump

@lru_cache(maxsize=None)
def arc(feet0, ladder_jump=False, hold=True):
    """Feet height after each step of a full-speed jump, as (dx, feet) samples until it falls to the floor."""
    vy = math.sqrt(2 * G * 2.3 * (.75 if ladder_jump else 1.0))
    x, y = 0.0, feet0
    out = [(0.0, y)]
    for _ in range(400):
        mult = 1.0
        if abs(vy) < 1.2 and hold:
            mult = .55
        elif vy < 0:
            mult = 1.6
        vy -= G * mult * DT
        vy = max(vy, -16)
        x += 5 * DT
        y += vy * DT
        if y + KID_H > WALL[3]:
            y = WALL[3] - KID_H
            vy = min(vy, 0)
        out.append((x, y))
        if y < -1:
            break
    return tuple(out)


@lru_cache(maxsize=None)
def _reach(f, target, ladder_jump):
    """How far out the feet are still at or above target (the last such dx), or -1 if the arc never gets there."""
    best = -1.0
    for dx, y in arc(f, ladder_jump):
        if y >= target - .02:
            best = dx
    return best


def can_land(feet0, target_y, gap, ladder_jump=False):
    """Jumping from feet0, can the kid come down on a top at target_y that starts gap away?"""
    return _reach(round(feet0 * 20) / 20, round(target_y * 20) / 20, ladder_jump) >= gap - 1e-6


@lru_cache(maxsize=None)
def _window(f, need, ladder_jump):
    """The dx interval over which the feet are at or above need (a ladder can be taken anywhere in it)."""
    lo = hi = None
    for dx, y in arc(f, ladder_jump):
        if y >= need:
            lo = dx if lo is None else lo
            hi = dx
    return lo, hi


def can_reach_height(feet0, need_feet, dist, ladder_jump=False):
    """Does the arc put the feet at need_feet or higher somewhere within dist +- 0.32 (a ladder grab)?"""
    if dist <= .32 and feet0 >= need_feet:
        return True
    lo, hi = _window(round(feet0 * 20) / 20, round(need_feet * 20) / 20, ladder_jump)
    if lo is None:
        return False
    # the kid can take off slower than full speed (or straight up), so anything up to the far end is in reach
    return dist <= hi + .32


# ---------------------------------------------------------------- the room

class Room:
    def __init__(self, doorstep, spawn_x=-7.3):
        self.doorstep = doorstep            # (centre x, top y)
        self.spawn_x = spawn_x
        self.pieces = []                    # (name, kind, pos)
        self.ropes = []                     # (name, x, z, handle_y)
        self.planks = []                    # (name, pos) : already where they hang in this state

    def piece(self, name, kind, pos):
        self.pieces.append((name, kind, pos))
        return self

    def rope(self, name, x, z, handle_y):
        self.ropes.append((name, x, z, handle_y))
        return self

    def plank(self, name, pos):
        self.planks.append((name, pos))
        return self

    def layout(self, st, pulled=(), moved=None, planks=None):
        moved = moved or {}
        shapes = []
        for name, kind, pos in self.pieces:
            shapes += piece_shapes(kind, moved.get(name, pos), st, name)
        for name, pos in (planks if planks is not None else self.planks):
            shapes += piece_shapes("plank", pos, st, name)
        lads = []
        for name, x, z, hy in self.ropes:
            l = ladder(x, z, hy, st, name in pulled)
            if l and l["top"] - l["bottom"] > .3:
                l["name"] = name
                lads.append(l)
        return shapes, lads

    def solve(self, st, pulled=(), moved=None, planks=None, start=None, verbose=False, goal="DOORSTEP"):
        """Reachability from the start (or from a given platform name) to the doorstep. Returns the path or None."""
        shapes, lads = self.layout(st, pulled, moved, planks)
        cx, dy = self.doorstep
        # platforms: the floor between the shadows standing on it, every shadow's top, the doorstep
        walls = sorted((s.left, s.right) for s in shapes if s.bottom <= .03)
        floor = []
        x = WALL[0]
        for l, r in walls:
            if l > x + .55:
                floor.append(("floor", x, l, 0.0))
            x = max(x, r)
        if WALL[1] > x + .55:
            floor.append(("floor", x, WALL[1], 0.0))
        plats = [("floor@%.1f" % a, a, b, y) for _, a, b, y in floor]
        def free_parts(name, xl, xr, y):
            """The parts of a top that no taller shadow covers (shadows merge: a top inside another is no top)."""
            parts = [(xl, xr)]
            for sh in shapes:
                if sh.name == name or sh.top <= y + .05:
                    continue
                if sh.bottom >= y and sh.bottom > y + KID_H + .05:
                    continue        # far enough above: room to stand under it
                cut = []
                for a, b in parts:
                    if sh.right <= a or sh.left >= b:
                        cut.append((a, b))
                        continue
                    if sh.left > a:
                        cut.append((a, sh.left))
                    if sh.right < b:
                        cut.append((sh.right, b))
                parts = cut
            return [(a, b) for a, b in parts if b - a > .3]

        for sh in shapes:
            if sh.xr - sh.xl > .3 and sh.top > .05:
                parts = free_parts(sh.name, sh.xl, sh.xr, sh.top)
                for i, (a, b) in enumerate(parts):
                    plats.append((sh.name if i == 0 else sh.name + "~%d" % i, a, b, sh.top))
        for i, (a, b) in enumerate(free_parts("DOORSTEP", cx - .75, cx + .75, dy)):
            plats.append(("DOORSTEP" if i == 0 else "DOORSTEP~%d" % i, a, b, dy))
        nodes = [("P",) + p for p in plats] + [("L", l["name"], l["x"], l["bottom"], l["top"]) for l in lads]

        def gap(a1, a2, b1, b2):
            return max(0.0, b1 - a2, a1 - b2)

        def blocked(x1, x2, level, skip):
            """A shadow standing between x1 and x2 that rises well above both ends of the jump is a wall in the way."""
            lo, hi = min(x1, x2), max(x1, x2)
            if hi - lo < .05:
                return False
            for sh in shapes:
                if sh.name in skip:
                    continue
                if sh.left < hi - .02 and sh.right > lo + .02 and sh.top > level + .3 and sh.bottom < level + 1.2:
                    return True
            return False

        def between(xl, xr, xl2, xr2):
            """The open stretch between two tops (empty when they overlap)."""
            if xl2 >= xr:
                return xr, xl2
            if xl >= xr2:
                return xr2, xl
            return 0.0, 0.0

        def edges(n):
            out = []
            if n[0] == "P":
                _, name, xl, xr, y = n
                for m in nodes:
                    if m is n:
                        continue
                    if m[0] == "P":
                        _, n2, xl2, xr2, y2 = m
                        g = gap(xl, xr, xl2, xr2)
                        if y2 - y > 2.34:   # a held jump rises about 2.32 (the apex hang)
                            continue
                        if g == 0 and y2 > y + .2 and not (xl < xl2 - .9 or xr > xr2 + .9):   # room to rise beside it, not under it
                            continue        # right under it: the head meets its underside
                        if g == 0 and y2 <= y + .2:
                            out.append(m); continue
                        a, b = between(xl, xr, xl2, xr2)
                        if blocked(a, b, max(y, y2), (name, n2)):
                            continue
                        if can_land(y, y2, g + .1):
                            out.append(m)
                    else:
                        _, n2, lx, lb, lt = m
                        need = lb - .72
                        if lt - .9 < y - .5:
                            continue
                        d = 0.0 if xl <= lx <= xr else min(abs(lx - xl), abs(lx - xr))
                        if need <= y and d <= .32:
                            out.append(m); continue
                        edge = xl if lx < xl else xr
                        if d > .32 and blocked(edge, lx, max(y, need), (name,)):
                            continue
                        if can_reach_height(y, need, d):
                            out.append(m)
            else:
                _, name, lx, lb, lt = n
                lo, hi = max(lb - .72, 0.0), lt - .9
                f = lo
                while f <= hi + 1e-6:
                    for m in nodes:
                        if m is n:
                            continue
                        if m[0] == "P":
                            _, n2, xl2, xr2, y2 = m
                            d = 0.0 if xl2 <= lx <= xr2 else min(abs(lx - xl2), abs(lx - xr2))
                            if y2 <= f + .05 and d <= .3:
                                out.append(m)
                                continue
                            edge = xl2 if lx < xl2 else xr2
                            if d > .3 and blocked(lx, edge, max(f, y2), (n2,)):
                                continue
                            if can_land(f, y2, d + .1, True):
                                out.append(m)
                        else:
                            _, n2, lx2, lb2, lt2 = m
                            if blocked(lx, lx2, max(f, lb2 - .72), ()):
                                continue
                            if can_reach_height(f, lb2 - .72, abs(lx2 - lx), True):
                                out.append(m)
                    f += .25
            return out

        spawn = start
        if spawn is None:
            for p in nodes:
                if p[0] == "P" and p[1].startswith("floor") and p[2] <= self.spawn_x <= p[3]:
                    spawn = p
        else:
            spawn = next((p for p in nodes if p[1] == start), None)
        if spawn is None:
            return None
        prev = {spawn: None}
        queue = [spawn]
        while queue:
            n = queue.pop(0)
            if n[1] == goal:
                path = []
                while n is not None:
                    path.append(n[1])
                    n = prev[n]
                return list(reversed(path))
            for m in edges(n):
                if m not in prev:
                    prev[m] = n
                    queue.append(m)
        if verbose:
            print("reached:", sorted(p[1] for p in prev))
        return None

    def reachable(self, st, pulled=(), moved=None, planks=None, start=None):
        """Every platform/ladder name the kid can get to (for relay designs: where can it wait?)."""
        shapes, lads = self.layout(st, pulled, moved, planks)
        saved = self.doorstep
        self.doorstep = (99, -99)
        try:
            res = []
            # reuse solve's graph by asking for an impossible goal and reading the visited set
            import io, contextlib
            buf = io.StringIO()
            with contextlib.redirect_stdout(buf):
                self.solve(st, pulled, moved, planks, start, verbose=True)
            line = buf.getvalue().strip()
            return line
        finally:
            self.doorstep = saved

    def describe(self, st, pulled=(), moved=None, planks=None):
        shapes, lads = self.layout(st, pulled, moved, planks)
        print("--", NAMES[st])
        for s in shapes:
            print("  %-12s top %5.2f over x %6.2f..%6.2f   (spans %6.2f..%6.2f, bottom %5.2f)" % (s.name, s.top, s.xl, s.xr, s.left, s.right, s.bottom))
        for l in lads:
            print("  ladder %-6s x %6.2f  y %5.2f..%5.2f" % (l["name"], l["x"], l["bottom"], l["top"]))
        print("  doorstep x %.2f..%.2f top %.2f" % (self.doorstep[0] - .75, self.doorstep[0] + .75, self.doorstep[1]))


def sweep(room, piece_names, st_list, pulled=(), planks=None, xs=None, zs=None, fixed=None, limit=5):
    """Try every arrangement of the named movable pieces (grid) at the given hours; return the ones that solve."""
    import itertools
    fixed = fixed or {}
    xs = xs or [x * .5 for x in range(-15, 16)]
    zs = zs or [-.5, -1.0, -1.5, -2.0, -2.5, -3.0, -3.5, -4.0, -5.0, -6.0, -7.0, -8.0]
    kinds = {n: k for n, k, _ in room.pieces}
    found = []
    grids = []
    for n in piece_names:
        w, d = FOOT[kinds[n]]
        grids.append([(x, 0.0, z) for x in xs for z in zs if abs(x) + w / 2 <= 7.8 and -z - d / 2 >= .2 and -z + d / 2 <= 8.5])
    for combo in itertools.product(*grids):
        moved = dict(fixed)
        moved.update(dict(zip(piece_names, combo)))
        if overlaps(room, moved):
            continue
        for st in st_list:
            p = room.solve(st, pulled, moved, planks)
            if p:
                found.append((NAMES[st], {k: (v[0], v[2]) for k, v in moved.items()}, p))
                if len(found) >= limit:
                    return found
    return found


def overlaps(room, moved):
    rects = []
    for name, kind, pos in room.pieces:
        p = moved.get(name, pos)
        w, d = FOOT[kind]
        rects.append((p[0] - w / 2, p[0] + w / 2, p[2] - d / 2, p[2] + d / 2))
    for i in range(len(rects)):
        for j in range(i + 1, len(rects)):
            a, b = rects[i], rects[j]
            if a[0] < b[1] - 1e-6 and b[0] < a[1] - 1e-6 and a[2] < b[3] - 1e-6 and b[2] < a[3] - 1e-6:
                return True
    return False
