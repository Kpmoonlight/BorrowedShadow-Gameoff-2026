"""The 20 rooms of level_plan_v3.md, as data for the solver: start layout, the intended solution, and the checks
that must fail (shortcuts). Run: python rooms_v3.py [room numbers]."""
import sys
from level_solver import Room, NAMES, sweep, overlaps

DAWN, MORNING, NOON, AFTERNOON, DUSK = range(5)
rooms = {}


def room(n):
    def deco(fn):
        rooms[n] = fn
        return fn
    return deco


def expect(tag, value, want):
    ok = bool(value) == want
    print(("  ok   " if ok else "  FAIL ") + tag + ("" if not value else "  -> " + str(value if isinstance(value, list) else value)[:160]))
    return ok


# ---------------------------------------------------------------- chapter 1

@room(1)
def r1():
    r = Room((5.4, 5.0)).piece("Crate", "crate", (-6, 0, -2)).piece("Table", "table", (-1.5, 0, -5)).piece("Shelf", "shelf", (2, 0, -6.5))
    sol = {"Crate": (-5.5, 0, -.7), "Table": (-2.0, 0, -.8), "Shelf": (1.0, 0, -.5)}
    expect("steps by the wall, noon", r.solve(NOON, moved=sol), True)
    expect("as it starts, any hour", any(r.solve(st) for st in range(5)), False)
    return r


@room(2)
def r2():
    r = Room((5.0, 5.0)).piece("Table", "table", (4.5, 0, -5.5)).rope("A", -1.5, -2.0, 6.1)
    planks = [("Plank", (2.1, 5.57, -1.6))]
    expect("table under the rope, pulled", r.solve(NOON, ("A",), {"Table": (-3.0, 0, -1.0)}, planks), True)
    expect("rope not pulled (plank still up)", sweep(r, ["Table"], [NOON], (), []), False)
    expect("pulled, table anywhere but no rope", sweep(Room((5.0, 5.0)).piece("Table", "table", (4.5, 0, -5.5)), ["Table"], [NOON], (), planks), False)
    return r


@room(3)
def r3():
    # wait for the sun: the noon rope takes you to the plank; dawn moves the rope's shadow across
    r = Room((5.7, 6.4)).piece("Table", "table", (5.25, 0, -6.0)).rope("A", -2.0, -7.0, 8.8)
    planks = [("Plank", (0.0, 5.0, -0.6))]
    m = {"Table": (-4.0, 0, -1.0)}
    expect("noon: table -> rope -> plank", r.solve(NOON, ("A",), m, planks, goal="Plank"), True)
    p = r.solve(DAWN, ("A",), m, planks, start="Plank")
    expect("dawn, from the plank -> doorstep", p, True)
    for st in (NOON, MORNING):
        expect("no way to the doorstep at %s" % NAMES[st], sweep(r, ["Table"], [st], ("A",), planks), False)
    expect("dawn from the floor (no plank stop)", sweep(r, ["Table"], [DAWN], ("A",), planks), False)
    return r


@room(4)
def r4():
    # the curtain: one pull opens it (dawn, morning) and lowers the plank
    r = Room((5.8, 6.1)).piece("Table", "table", (4.0, 0, -6.0)).piece("Shelf", "shelf", (6.5, 0, -6.75)).rope("A", -4.0, -4.0, 7.6)
    planks = [("Plank", (2.1, 6.15, -1.25))]
    m = {"Table": (-3.5, 0, -1.25), "Shelf": (-1.25, 0, -1.75)}
    expect("dawn: table -> shelf -> rope -> plank -> doorstep", r.solve(DAWN, ("A",), m, planks), True)
    for st in (NOON, AFTERNOON, DUSK):
        expect("curtain-free hours fail (%s)" % NAMES[st], sweep(r, ["Table", "Shelf"], [st], ("A",), planks, xs=[x * 1.0 for x in range(-7, 8)], zs=[-.5, -1.25, -2.0, -3.0, -4.5, -6.0, -7.5]), False)
    return r


# ---------------------------------------------------------------- chapter 2: near and far

@room(5)
def r5():
    # push it back: the wardrobe by the wall is too tall to climb from the table
    r = Room((6.3, 6.2)).piece("Table", "table", (-4.5, 0, -6.5)).piece("Wardrobe", "wardrobe", (4.5, 0, -6.0)).rope("A", 0.5, -1.0, 7.57)
    planks = [("Plank", (3.5, 6.41, -1.0))]
    m = {"Table": (-2.6, 0, -.8), "Wardrobe": (0.2, 0, -1.5)}
    expect("noon: table -> wardrobe (pushed back) -> rope -> plank -> doorstep", r.solve(NOON, ("A",), m, planks), True)
    expect("wardrobe flush against the wall", r.solve(NOON, ("A",), {"Table": (-2.6, 0, -.8), "Wardrobe": (0.2, 0, -.45)}, planks), False)
    flush = sweep(r, ["Table", "Wardrobe"], [NOON], ("A",), planks, xs=[x * .5 for x in range(-14, 15)], zs=[-.45, -.6, -.7])
    expect("any layout with the wardrobe by the wall", flush, False)
    expect("without pulling the rope", sweep(r, ["Table", "Wardrobe"], [NOON], (), [], xs=[x * 1.0 for x in range(-7, 8)], zs=[-.5, -1.25, -1.5, -2.0, -3.0, -4.5]), False)
    return r


@room(6)
def r6():
    # one behind the other: two bookshelves the same height make no stairs until one stands further back
    r = Room((6.4, 6.0)).piece("Shelf", "shelf", (-3.0, 0, -7.6)).piece("Shelf B", "shelf", (3.5, 0, -7.6)).rope("A", 0.4, -1.0, 7.5)
    planks = [("Plank", (3.3, 6.21, -1.0))]
    m = {"Shelf": (-1.5, 0, -3.2), "Shelf B": (0.2, 0, -.5)}
    expect("noon: deep shelf -> shelf by the wall -> rope -> plank", r.solve(NOON, ("A",), m, planks), True)
    expect("both by the wall", sweep(r, ["Shelf", "Shelf B"], [NOON], ("A",), planks, xs=[x * .5 for x in range(-14, 15)], zs=[-.35, -.5]), False)
    return r


@room(7)
def r7():
    # the screen: deep in the room, its shadow walks with the sun; at dusk it is the missing step
    r = Room((-5.6, 6.3)).piece("Table", "table", (5.6, 0, -7.0)).piece("Screen", "screen", (3.6, 0, -4.6)).rope("A", 1.3, -0.6, 6.6)
    planks = [("Plank", (-2.4, 6.3, -1.0))]
    expect("dusk: table -> screen -> rope -> plank -> doorstep", r.solve(DUSK, ("A",), {"Table": (-2.2, 0, -.7)}, planks), True)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.6, -1.0, -1.5, -2.5, -3.5, -5.5, -7.0]
    for st in (DAWN, MORNING, NOON, AFTERNOON):
        expect("no way at %s" % NAMES[st], sweep(r, ["Table"], [st], ("A",), planks, xs=xs, zs=zs, fixed={"Screen": (3.6, 0, -4.6)}), False)
    return r


BEDS = {"Bed": (-2.0, 0, -1.3), "Bed B": (2.0, 0, -1.3)}


@room(8)
def r8():
    # behind the beds: twin beds keep everything away from the wall under the rope; at dawn the deep pieces slide over
    r = (Room((2.9, 6.4)).piece("Bed", "bed", BEDS["Bed"]).piece("Bed B", "bed", BEDS["Bed B"])
         .piece("Table", "table", (-5.0, 0, -7.0)).piece("Shelf", "shelf", (-5.5, 0, -5.0)).piece("Wardrobe", "wardrobe", (5.5, 0, -7.0))
         .rope("A", -0.56, -0.8, 7.39))
    sol = {"Table": (-4.4, 0, -3.1), "Shelf": (-2.5, 0, -2.8), "Wardrobe": (-1.0, 0, -2.9)}
    expect("dawn: deep table -> deep shelf -> deep wardrobe -> rope -> doorstep", r.solve(DAWN, ("A",), sol), True)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.45, -.8, -1.5, -2.8, -3.3, -4.0, -5.0, -6.5]
    for st in (MORNING, NOON):
        fx = dict(BEDS); fx["Table"] = sol["Table"]
        expect("no way at %s (table at its spot)" % NAMES[st], sweep(r, ["Shelf", "Wardrobe"], [st], ("A",), None, xs=xs, zs=zs, fixed=fx, limit=1), False)
    return r


@room(9)
def r9():
    # the right hour (chapter exam): the curtain, a fixed cabinet deep in the room, a bed, a wardrobe pushed back
    r = (Room((6.4, 6.6)).piece("Crate", "crate", (3.5, 0, -7.0)).piece("Cabinet", "cabinet", (-5.65, 0, -5.0))
         .piece("Bed", "bed", (1.6, 0, -1.3)).piece("Wardrobe", "wardrobe", (5.6, 0, -7.3)).rope("A", 0.7, -3.5, 8.0))
    sol = {"Crate": (-4.5, 0, -1.0), "Wardrobe": (-0.9, 0, -2.9)}
    expect("dawn: crate -> cabinet -> wardrobe (deep) -> rope -> doorstep", r.solve(DAWN, ("A",), sol), True)
    fx = {"Cabinet": (-5.65, 0, -5.0), "Bed": (1.6, 0, -1.3)}
    zs = [-.45, -.8, -1.2, -1.6, -2.0, -2.4, -2.9, -3.5, -4.5, -6.0, -7.5]
    for st in (MORNING, NOON, AFTERNOON, DUSK):
        expect("no way at %s" % NAMES[st], sweep(r, ["Crate", "Wardrobe"], [st], ("A",), None, xs=[x * 1.0 for x in range(-7, 8)], zs=zs, fixed=fx, limit=1), False)
    near = [f for f in sweep(r, ["Crate", "Wardrobe"], [DAWN], ("A",), None, xs=[x * 1.0 for x in range(-7, 8)], zs=zs, fixed=fx, limit=60)
            if f[1]["Wardrobe"][1] > -1.0]
    expect("dawn with the wardrobe near the wall", near, False)
    return r


# ---------------------------------------------------------------- chapter 3: relay

@room(10)
def r10():
    # build it twice: a fixed wardrobe splits the wall; the same table and shelf take you over, then up the other side
    r = (Room((6.3, 5.3)).piece("Divider", "wardrobe", (0.0, 0, -0.6)).piece("Table", "table", (-5.0, 0, -6.5)).piece("Shelf", "shelf", (-2.5, 0, -7.4)))
    expect("left: table -> shelf -> the divider's top", r.solve(NOON, (), {"Table": (-3.4, 0, -.8), "Shelf": (-1.6, 0, -2.2)}, goal="Divider"), True)
    expect("right (after carrying them over): divider -> table -> shelf -> doorstep",
           r.solve(NOON, (), {"Table": (-3.4, 0, -.8), "Shelf": (3.9, 0, -.5)}, start="Divider"), True)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.5, -.8, -1.2, -1.8, -2.4, -3.0, -4.0, -5.5, -7.0]
    expect("no single arrangement does it (any hour)", sweep(r, ["Table", "Shelf"], range(5), (), None, xs=xs, zs=zs, fixed={"Divider": (0, 0, -.6)}, limit=1), False)
    return r


@room(11)
def r11():
    # the hidden rope: as room 10, but on the far side the doorstep is higher; a plank lowered by a rope hidden
    # behind the bookshelf (where the shelf starts) bridges the last climb
    r = (Room((7.0, 6.6)).piece("Divider", "wardrobe", (-0.5, 0, -0.6)).piece("Table", "table", (-5.0, 0, -6.6))
         .piece("Shelf", "shelf", (6.25, 0, -0.5)))
    planks = [("Plank", (4.9, 5.61, -1.0))]
    expect("left: table -> shelf -> divider", r.solve(NOON, ("X",), {"Table": (-3.9, 0, -.8), "Shelf": (-2.1, 0, -2.2)}, planks, goal="Divider"), True)
    expect("right: divider -> table -> shelf -> plank -> doorstep",
           r.solve(NOON, ("X",), {"Table": (-3.9, 0, -.8), "Shelf": (2.6, 0, -.5)}, planks, start="Divider"), True)
    expect("right without the plank (X not pulled)",
           sweep(r, ["Table", "Shelf"], [NOON], (), [], xs=[x * 1.0 for x in range(-7, 8)], zs=[-.5, -.8, -1.5, -2.4, -4.0], fixed={"Divider": (-.5, 0, -.6)}, limit=1), False)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.5, -.8, -1.2, -1.8, -2.4, -3.0, -4.0, -5.5, -7.0]
    expect("no single arrangement does it", sweep(r, ["Table", "Shelf"], [NOON], ("X",), planks, xs=xs, zs=zs, fixed={"Divider": (-.5, 0, -.6)}, limit=1), False)
    return r


@room(12)
def r12():
    # two walls: two fixed cabinets make three stretches of wall; the table goes over twice, then table and shelf
    r = (Room((7.1, 5.5)).piece("Cabinet", "cabinet", (-3.2, 0, -0.5)).piece("Cabinet B", "cabinet", (3.2, 0, -0.5))
         .piece("Table", "table", (-5.0, 0, -6.6)).piece("Shelf", "shelf", (-1.0, 0, -7.4)))
    fx = {"Cabinet": (-3.2, 0, -.5), "Cabinet B": (3.2, 0, -.5)}
    expect("left: table -> first cabinet", r.solve(NOON, (), {"Table": (-5.4, 0, -.8), "Shelf": (-1.0, 0, -7.4)}, goal="Cabinet"), True)
    expect("middle: table -> second cabinet", r.solve(NOON, (), {"Table": (1.2, 0, -.8), "Shelf": (-1.0, 0, -7.4)}, start="Cabinet", goal="Cabinet B"), True)
    expect("right: table -> shelf -> doorstep", r.solve(NOON, (), {"Table": (1.2, 0, -.8), "Shelf": (5.2, 0, -.5)}, start="Cabinet B"), True)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.5, -.8, -1.2, -1.8, -2.4, -3.0, -4.0, -5.5, -7.0]
    expect("no single arrangement does it (noon only)", sweep(r, ["Table", "Shelf"], [NOON], (), None, xs=xs, zs=zs, fixed=fx, limit=1), False)
    return r


@room(13)
def r13():
    # don't pull yet: rope B lowers a plank across rope A's shadow. Pulled first, it blocks the climb to the high
    # plank; pulled from up there, it is the step down toward the doorstep.
    r = (Room((4.8, 6.1)).piece("Table", "table", (5.0, 0, -6.6)).piece("Shelf", "shelf", (2.0, 0, -7.4))
         .rope("A", -1.0, -0.8, 6.5).rope("B", -7.4, -0.4, 8.6))
    high = ("Plank", (-3.4, 6.75, -0.9))            # top about 6.6 (noon)
    across = ("Plank B", (-0.3, 6.36, -0.9))         # top about 6.15, across rope A's shadow
    m = {"Table": (-3.6, 0, -.8), "Shelf": (-1.8, 0, -.5)}
    expect("table -> shelf -> rope A -> the high plank", r.solve(NOON, ("A",), m, [high], goal="Plank"), True)
    expect("from the high plank, B pulled: -> plank B -> doorstep", r.solve(NOON, ("A", "B"), m, [high, across], start="Plank"), True)
    expect("no way to the doorstep without plank B", sweep(r, ["Table", "Shelf"], [NOON], ("A",), [high], xs=[x * 1.0 for x in range(-7, 8)], zs=[-.5, -.8, -1.5, -2.4, -4.0], limit=1), False)
    # (that plank B, once down, blocks rope A's shadow for a kid still below it is checked in the game: AutoDemo)
    expect("plank B is out of reach from the furniture", sweep(Room((4.8, 6.1)).piece("Table", "table", (5.0, 0, -6.6)).piece("Shelf", "shelf", (2.0, 0, -7.4)).rope("B", -7.4, -0.4, 8.6),
           ["Table", "Shelf"], [NOON], ("B",), [across], xs=[x * 1.0 for x in range(-7, 8)], zs=[-.5, -.8, -1.5, -2.4, -4.0], limit=1), False)
    return r


@room(14)
def r14():
    # far and slanted (chapter exam): one wardrobe, used twice. Left: pushed back a little so the table reaches it.
    # Right: two beds cover the floor by the wall, so the wardrobe stands deep behind them and dawn slides it across.
    r = (Room((4.8, 5.45)).piece("Divider", "wardrobe", (-1.0, 0, -0.6)).piece("Bed", "bed", (1.8, 0, -1.3)).piece("Bed B", "bed", (5.8, 0, -1.3))
         .piece("Table", "table", (-5.0, 0, -6.6)).piece("Wardrobe", "wardrobe", (-3.0, 0, -7.2)))
    fx = {"Divider": (-1.0, 0, -.6), "Bed": (1.8, 0, -1.3), "Bed B": (5.8, 0, -1.3)}
    expect("left (noon): table -> wardrobe (pushed back) -> divider",
           r.solve(NOON, (), {"Table": (-5.0, 0, -.8), "Wardrobe": (-3.1, 0, -2.0)}, goal="Divider"), True)
    expect("right (dawn): divider -> wardrobe (deep, slid over the beds) -> doorstep",
           r.solve(DAWN, (), {"Table": (-5.0, 0, -.8), "Wardrobe": (0.3, 0, -2.9)}, start="Divider"), True)
    xs = [x * 1.0 for x in range(-7, 8)]; zs = [-.5, -.8, -1.2, -1.8, -2.4, -2.9, -3.5, -4.5, -6.0]
    expect("no single arrangement does it", sweep(r, ["Table", "Wardrobe"], range(5), (), None, xs=xs, zs=zs, fixed=fx, limit=1), False)
    for st in (MORNING, NOON):
        expect("right side at %s (no slide)" % NAMES[st],
               any(r.solve(st, (), {"Table": (-5.0, 0, -.8), "Wardrobe": (x * .5, 0, z)}, start="Divider")
                   for x in range(-14, 15) for z in zs
                   if not overlaps(r, {"Table": (-5.0, 0, -.8), "Wardrobe": (x * .5, 0, z)})), False)
    return r



# ---------------------------------------------------------------- chapter 4: everything

DIV = {"Divider": (-0.5, 0, -.6)}
XS = [x * 1.0 for x in range(-7, 8)]
ZS = [-.5, -.8, -1.2, -1.8, -2.4, -3.0, -4.0, -5.5, -7.0]


@room(15)
def r15():
    # three ropes: the hidden one lowers the bridge, one lowers the high plank, the third drops a plank onto the bridge
    r = (Room((-0.6, 7.2)).piece("Divider", "wardrobe", (-0.5, 0, -0.6)).piece("Table", "table", (-5.0, 0, -6.6))
         .piece("Shelf", "shelf", (6.25, 0, -0.5)).rope("A", -7.4, -0.4, 8.6).rope("D", 7.4, -0.4, 8.6))
    P = ("Plank", (5.6, 5.61, -1.0)); P2 = ("Plank B", (2.2, 6.86, -1.0)); Q = ("Plank C", (5.6, 6.25, -1.0))
    expect("left: table -> shelf -> divider", r.solve(NOON, ("X", "A"), {"Table": (-3.9, 0, -.8), "Shelf": (-2.1, 0, -2.2)}, [P, P2], goal="Divider"), True)
    right = {"Table": (1.5, 0, -.8), "Shelf": (3.6, 0, -.5)}
    expect("right: divider -> table -> shelf -> bridge -> high plank -> doorstep", r.solve(NOON, ("X", "A"), right, [P, P2], start="Divider"), True)
    expect("right with the third rope pulled (plank on the bridge)", r.solve(NOON, ("X", "A", "D"), right, [P, P2, Q], start="Divider"), False)
    expect("no single arrangement does it", sweep(r, ["Table", "Shelf"], [NOON], ("X", "A"), [P, P2], xs=XS, zs=ZS, fixed=DIV, limit=1), False)
    return r


@room(16)
def r16():
    # behind the curtain: the screen's dawn shadow is the step over the wardrobe; then the table has to follow
    r = (Room((6.9, 3.4)).piece("Divider", "wardrobe", (0.5, 0, -0.6)).piece("Screen", "screen", (-4.2, 0, -4.6)).piece("Table", "table", (5.0, 0, -6.8))
         .rope("C", -7.4, -0.4, 8.6))
    fx = {"Divider": (0.5, 0, -.6), "Screen": (-4.2, 0, -4.6)}
    expect("left (dawn): table -> screen -> divider", r.solve(DAWN, ("C",), {"Table": (-3.4, 0, -.8)}, goal="Divider"), True)
    expect("right: divider -> table -> doorstep", r.solve(DAWN, ("C",), {"Table": (4.6, 0, -.8)}, start="Divider"), True)
    zs = [-.5, -.8, -1.2, -1.8, -2.4, -3.0, -4.0, -5.5, -7.0]
    expect("no single arrangement does it (any hour)", sweep(r, ["Table"], range(5), ("C",), None, xs=[x * .5 for x in range(-14, 15)], zs=zs, fixed=fx, limit=1), False)
    return r


@room(17)
def r17():
    # the screen walks: cross at noon, climb at dawn, come down at dusk
    r = (Room((-7.25, 7.0)).piece("Screen", "screen", (-2.6, 0, -4.6)).piece("Table", "table", (2.4, 0, -0.7))
         .rope("A", 2.5, -0.6, 6.6).rope("B", -5.6, -0.6, 6.75))
    pl = [("Plank", (0.5, 6.56, -0.9))]
    expect("noon: floor -> table", r.solve(NOON, ("A", "B"), None, pl, goal="Table"), True)
    for st in (DAWN, MORNING, AFTERNOON, DUSK):
        expect("floor -> table at %s (the screen is a wall)" % NAMES[st], r.solve(st, ("A", "B"), None, pl, goal="Table"), False)
    expect("dawn: table -> plank", r.solve(DAWN, ("A", "B"), None, pl, start="Table", goal="Plank"), True)
    expect("dusk: plank -> doorstep", r.solve(DUSK, ("A", "B"), None, pl, start="Plank"), True)
    for st in (DAWN, MORNING, NOON, AFTERNOON):
        expect("plank -> doorstep at %s" % NAMES[st], r.solve(st, ("A", "B"), None, pl, start="Plank"), False)
        expect("table -> doorstep at %s" % NAMES[st], r.solve(st, ("A", "B"), None, pl, start="Table"), False)
    return r


@room(18)
def r18():
    # both sides: the screen is the step at dusk on the left; at dawn it has walked over to the right
    r = (Room((7.2, 5.0)).piece("Divider", "wardrobe", (-1.0, 0, -0.6)).piece("Screen", "screen", (0.48, 0, -4.6)).piece("Screen B", "screen", (2.4, 0, -4.6))
         .piece("Table", "table", (-5.0, 0, -6.6)).rope("C", -7.4, -0.4, 8.6).rope("B", 7.4, -0.4, 8.6))
    fx = {"Divider": (-1.0, 0, -.6), "Screen": (0.48, 0, -4.6), "Screen B": (2.4, 0, -4.6)}
    expect("left (dusk): table -> screen -> divider", r.solve(DUSK, ("C", "B"), {"Table": (-4.0, 0, -.8)}, goal="Divider"), True)
    expect("right (dawn): divider -> screen -> doorstep", r.solve(DAWN, ("C", "B"), {"Table": (-4.0, 0, -.8)}, start="Divider"), True)
    for st in (MORNING, NOON, AFTERNOON, DUSK):
        expect("from the divider at %s" % NAMES[st], r.solve(st, ("C", "B"), {"Table": (-4.0, 0, -.8)}, start="Divider"), False)
    expect("one hour is not enough", sweep(r, ["Table"], range(5), ("C", "B"), None, xs=[x * .5 for x in range(-14, 15)], zs=ZS, fixed=fx, limit=1), False)
    return r


BEDS2 = {"Divider": (-1.0, 0, -.6), "Bed": (1.8, 0, -1.3), "Bed B": (5.8, 0, -1.3)}


@room(19)
def r19():
    # one wardrobe: pushed back over the wall at noon; deep behind the beds at dawn under the rope
    r = (Room((-2.5, 7.3)).piece("Divider", "wardrobe", (-1.0, 0, -0.6)).piece("Bed", "bed", (1.8, 0, -1.3)).piece("Bed B", "bed", (5.8, 0, -1.3))
         .piece("Table", "table", (-5.0, 0, -6.6)).piece("Wardrobe", "wardrobe", (-3.0, 0, -7.2)).rope("C", -7.4, -0.4, 8.6).rope("R", 3.2, -0.6, 7.25))
    P = [("Plank", (0.8, 7.11, -1.0))]
    expect("left (noon): table -> wardrobe (pushed back) -> divider", r.solve(NOON, ("C", "R"), {"Table": (-5.0, 0, -.8), "Wardrobe": (-3.1, 0, -2.0)}, P, goal="Divider"), True)
    expect("right (dawn): divider -> wardrobe -> rope -> plank -> doorstep", r.solve(DAWN, ("C", "R"), {"Table": (-5.0, 0, -.8), "Wardrobe": (1.4, 0, -2.9)}, P, start="Divider"), True)
    zs = [-.5, -.8, -1.2, -1.8, -2.4, -2.9, -3.5, -4.5, -6.0]
    for st in (DAWN, MORNING, NOON):
        expect("no single arrangement does it at %s" % NAMES[st], sweep(r, ["Table", "Wardrobe"], [st], ("C", "R"), P, xs=XS, zs=zs, fixed=BEDS2, limit=1), False)
    return r


@room(20)
def r20():
    # home: the curtain's rope behind the wardrobe; noon over the wall on the pushed-back wardrobe; at dawn the
    # screen has walked right and the wardrobe, deep behind the beds, carries on to the rope, the plank, the doorstep
    r = (Room((3.6, 7.2)).piece("Divider", "wardrobe", (-1.0, 0, -0.6)).piece("Bed", "bed", (1.8, 0, -1.3)).piece("Bed B", "bed", (5.8, 0, -1.3))
         .piece("Screen", "screen", (0.48, 0, -4.6)).piece("Table", "table", (-5.0, 0, -6.6))
         .piece("Wardrobe", "wardrobe", (-4.0, 0, -0.6)).rope("R", 7.5, -0.6, 7.33))
    P = [("Plank", (5.0, 7.11, -1.0))]
    pulled = ("X", "R")
    fx = dict(BEDS2, Screen=(0.48, 0, -4.6))
    zs = [-.5, -.8, -1.4, -2.0, -2.9, -3.5, -4.5, -6.0, -7.5]
    expect("left (noon): table -> wardrobe (pushed back) -> divider", r.solve(NOON, pulled, {"Table": (-5.0, 0, -.8), "Wardrobe": (-3.1, 0, -2.0)}, P, goal="Divider"), True)
    expect("right (dawn): divider -> screen -> wardrobe -> rope -> plank -> doorstep", r.solve(DAWN, pulled, {"Table": (-5.0, 0, -.8), "Wardrobe": (6.0, 0, -2.9)}, P, start="Divider"), True)
    for st in (DAWN, MORNING, NOON):
        expect("no single arrangement does it at %s" % NAMES[st], sweep(r, ["Table", "Wardrobe"], [st], pulled, P, xs=XS, zs=zs, fixed=fx, limit=1), False)
    return r


if __name__ == "__main__":
    want = [int(a) for a in sys.argv[1:]] or sorted(rooms)
    for n in want:
        print("== room %d" % n)
        rooms[n]()
