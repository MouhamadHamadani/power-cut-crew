"""The street kit (slice D): the four gameplay buildings, six background block buildings, a minaret silhouette and the
pieces that replace the grey-box obstacles. Unity space; a building's front (towards the generator) is local -z.

Buildings carry no clutter of their own: Editor/StreetSetup.cs hangs tanks, dishes, AC units, signs, chairs and wires
on the named empties (Roof_*, Ac_*, Sign, Balcony_*, Wire_*, Neighbor_*), so one model gives many different buildings.
Window panes use the "Window" material and are split into parts by what powers them (see _pane).
"""
import random

from common import Model

GROUND_FLOOR = 3.6   # shop front and sign zone of every building


def _pane(m, group, size, pos):
    """A window pane. Gameplay buildings have one part ("Windows": lit by that building's power). Background buildings split their panes:
    WindowsA are homes with their own generator (always lit), WindowsB follow the mains (dark in the blackout), WindowsC are never lit."""
    m.part(group).box(size, pos, "Window")


def _window(m, group, x, y, z, w, h, shutter, rng, closed_chance=0.0, face=-1):
    """A window on the front (face -1, at depth z) with a sill and open or closed shutters."""
    out = face * 0.03
    if shutter and rng.random() < closed_chance:
        m.box((w, h, 0.07), (x, y, z + out), shutter)
        for i in range(4):
            m.box((w, 0.03, 0.09), (x, y - h / 2 + (i + 0.5) * h / 4, z + out), "concrete_dark")
    else:
        _pane(m, group, (w, h, 0.06), (x, y, z + out * 0.5))
        m.box((0.05, h, 0.08), (x, y, z + out), "concrete_light")
        if shutter:
            for sx in (-1, 1):
                m.box((w * 0.45, h, 0.05), (x + sx * (w * 0.5 + w * 0.24), y, z + out * 1.4), shutter)
    m.box((w + 0.25, 0.08, 0.16), (x, y - h / 2 - 0.04, z + out * 2), "concrete_light")


def _balcony(m, x, y, z, w, rng, solid):
    """A balcony slab sticking out of the front at floor height y, with a wall or a railing."""
    depth = 1.0
    zc = z - depth / 2
    m.box((w, 0.14, depth), (x, y, zc), "concrete_light")
    if solid:
        m.box((w, 0.9, 0.1), (x, y + 0.5, z - depth + 0.05), "concrete_light")
        for sx in (-1, 1):
            m.box((0.1, 0.9, depth), (x + sx * (w / 2 - 0.05), y + 0.5, zc), "concrete_light")
    else:
        m.box((w, 0.06, 0.06), (x, y + 1.0, z - depth + 0.04), "steel_dark")
        n = max(3, int(w / 0.35))
        for i in range(n + 1):
            m.box((0.035, 0.95, 0.035), (x - w / 2 + i * w / n, y + 0.52, z - depth + 0.04), "steel_dark")
        for sx in (-1, 1):
            m.box((0.06, 0.06, depth), (x + sx * (w / 2 - 0.03), y + 1.0, zc), "steel_dark")
            m.box((0.035, 0.95, 0.035), (x + sx * (w / 2 - 0.03), y + 0.52, zc), "steel_dark")


def _awning(m, x, y, z, w, depth, color, stripes=True):
    """A sloped shop awning in stripes of the building's colour and cream."""
    n = max(2, int(w / 0.45))
    for i in range(n):
        c = color if (i % 2 == 0 or not stripes) else "cream"
        m.box((w / n, 0.06, depth * 1.06), (x - w / 2 + (i + 0.5) * w / n, y, z - depth / 2), c, rot=(-18, 0, 0))
    m.box((w, 0.2, 0.05), (x, y - 0.25, z - depth + 0.03), color)
    for sx in (-1, 1):
        m.box((0.04, 0.04, depth), (x + sx * (w / 2 - 0.05), y - 0.12, z - depth / 2), "steel_dark", rot=(-18, 0, 0))


def _roller_shutter(m, x, z, w, h, open_frac):
    """A shop's roller shutter, part of the way up."""
    hh = h * (1 - open_frac)
    if hh <= 0.05:
        return
    y = h - hh / 2
    m.box((w, hh, 0.06), (x, y, z - 0.05), "steel")
    for i in range(int(hh / 0.18)):
        m.box((w, 0.035, 0.08), (x, h - 0.09 - i * 0.18, z - 0.05), "steel_dark")


def _parapet(m, w, d, y, color, rebar_rng=None):
    for sz in (-1, 1):
        m.box((w, 0.5, 0.18), (0, y + 0.25, sz * (d / 2 - 0.09)), color)
    for sx in (-1, 1):
        m.box((0.18, 0.5, d), (sx * (w / 2 - 0.09), y + 0.25, 0), color)
    if rebar_rng is not None:
        # unfinished columns with the rebar still sticking out: the next floor is always planned
        for sx in (-1, 1):
            for sz in (-1, 1):
                if rebar_rng.random() < 0.6:
                    cx, cz = sx * (w / 2 - 0.3), sz * (d / 2 - 0.3)
                    m.box((0.36, 0.7, 0.36), (cx, y + 0.35, cz), "concrete_dark")
                    for bx in (-0.1, 0.1):
                        for bz in (-0.1, 0.1):
                            m.box((0.03, 0.9 + rebar_rng.random() * 0.5, 0.03), (cx + bx, y + 1.1, cz + bz), "rust", rot=(rebar_rng.uniform(-6, 6), 0, rebar_rng.uniform(-6, 6)))


# ---------- the seven gameplay buildings (4 x 4 m, heights from BuildingTuning) ----------

GAMEPLAY = [
    # height, wall, awning, shutters
    (3.6, "plaster_yellow", "awning_red", "shutter_green"),
    (6.4, "plaster_pink", "awning_green", "shutter_brown"),
    (4.8, "plaster_blue", "awning_yellow", "shutter_brown"),
    (8.0, "plaster_green", "awning_blue", "shutter_green"),
    # the growing street (Prompt 13 D): vacant slots in Street_01 that open in later shifts
    (5.2, "sand", "awning_red", "shutter_brown"),
    (4.2, "concrete", "awning_blue", "shutter_green"),
    (7.0, "plaster_pink", "awning_yellow", "shutter_green"),
]


def _shop_building(index):
    height, wall, awning, shutter = GAMEPLAY[index]
    rng = random.Random(100 + index)
    m = Model(f"building_{index}")
    z = -2.0
    m.box((4.0, height, 4.0), (0, height / 2, 0), wall)
    m.box((4.06, 0.5, 4.06), (0, 0.25, 0), "concrete_dark")
    # the shop: a door on the left, a window on the right; the middle stays free for the socket and its lamp
    m.box((0.95, 2.15, 0.08), (-1.3, 1.08, z - 0.02), "shutter_brown" if index % 2 else "shutter_green")
    m.box((0.2, 0.06, 0.12), (-1.0, 1.05, z - 0.05), "lamp")
    _pane(m, "Windows", (0.6, 0.5, 0.06), (-1.3, 1.75, z - 0.06))
    _pane(m, "Windows", (1.2, 1.3, 0.06), (1.25, 1.65, z - 0.02))
    m.box((1.36, 0.08, 0.14), (1.25, 0.96, z - 0.05), "concrete_light")
    m.box((1.36, 0.08, 0.14), (1.25, 2.34, z - 0.05), "concrete_light")
    m.box((0.06, 1.3, 0.1), (1.25, 1.65, z - 0.05), "concrete_light")
    _awning(m, 0, 2.78, z, 3.8, 0.85, awning)
    m.empty("Sign", (0, 3.22, z - 0.02), (0, 180, 0))
    # the floors above the shop
    upper = height - GROUND_FLOOR
    floors = int(upper / 2.2 + 0.5)
    if floors > 0:
        fh = upper / floors
        for k in range(floors):
            base = GROUND_FLOOR + k * fh
            m.box((4.1, 0.1, 4.1), (0, base, 0), "concrete_light")
            wh = min(1.3, fh - 0.55)
            wy = base + 0.45 + wh / 2 if fh > 1.6 else base + fh / 2
            balcony = fh >= 2.0 and (k + index) % 2 == 0
            for i, x in enumerate((-1.25, 0, 1.25)):
                if balcony and i == 1:
                    _pane(m, "Windows", (0.85, min(1.9, fh - 0.4), 0.06), (x, base + 0.07 + min(1.9, fh - 0.4) / 2, z - 0.02))
                    _balcony(m, x, base + 0.02, z, 1.7, rng, solid=index % 2 == 0)
                    m.empty(f"Balcony_{k}", (x, base + 0.1, z - 0.55), (0, 180, 0))
                else:
                    _window(m, "Windows", x, wy, z, 0.75, wh, shutter if fh > 1.6 else None, rng)
            # side windows
            for sx in (-1, 1):
                m.part("Windows").box((0.06, wh, 0.75), (sx * 2.01, wy, 0.3), "Window")
                m.box((0.16, 0.08, 1.0), (sx * 2.03, wy - wh / 2 - 0.04, 0.3), "concrete_light")
            m.empty(f"Neighbor_{k}", (0 if balcony else -1.25, base + (0.1 if balcony else 0.45), z - (0.45 if balcony else 0.0)), (0, 180, 0))
    _parapet(m, 4.0, 4.0, height, "concrete_light", rng)
    m.empty("Roof_0", (0.6, height, 0.6))
    m.empty("Roof_1", (-0.9, height, -0.5))
    for i, x in enumerate((-1.9, 1.9)):
        m.box((0.08, 0.5, 0.08), (x, height + 0.75, z + 0.1), "steel_dark")
        m.empty(f"Wire_{i}", (x, height + 0.98, z + 0.1))
    m.empty("Ac_0", (1.25, 2.9 if height < 4 else GROUND_FLOOR + 0.2, 2.0), (0, 0, 0))
    return m


def building_0():
    return _shop_building(0)


def building_1():
    return _shop_building(1)


def building_2():
    return _shop_building(2)


def building_3():
    return _shop_building(3)


def building_4():
    return _shop_building(4)


def building_5():
    return _shop_building(5)


def building_6():
    return _shop_building(6)


for _f in (building_0, building_1, building_2, building_3, building_4, building_5, building_6):
    _f.view = (215.0, 12.0)


# ---------- background block buildings ----------

def _block(name, width, depth, floors, wall, shutter, awning, seed, floor_h=3.0, stairs=True):
    rng = random.Random(seed)
    m = Model(name)
    height = GROUND_FLOOR + floors * floor_h
    z = -depth / 2
    m.box((width, height, depth), (0, height / 2, 0), wall)
    m.box((width + 0.08, 0.6, depth + 0.08), (0, 0.3, 0), "concrete_dark")
    # shops on the ground floor
    bays = max(2, int(width / 3.2))
    bw = width / bays
    for b in range(bays):
        x = -width / 2 + (b + 0.5) * bw
        _pane(m, "WindowsB", (bw - 0.7, 2.3, 0.06), (x, 1.5, z - 0.01))
        _roller_shutter(m, x, z, bw - 0.7, 2.65, rng.choice((0.0, 0.0, 0.35, 0.7, 1.0)))
        if rng.random() < 0.7:
            _awning(m, x, 2.9, z, bw - 0.4, 0.8, rng.choice((awning, "awning_red", "awning_green", "awning_yellow", "awning_blue")), stripes=rng.random() < 0.6)
        m.box((0.3, GROUND_FLOOR, 0.12), (x - bw / 2 + 0.15, GROUND_FLOOR / 2, z - 0.03), "concrete_dark")
    m.empty("Sign", (rng.choice((-1, 1)) * (width / 2 - bw / 2), 3.25, z - 0.02), (0, 180, 0))
    # the floors: windows with shutters, some balconies, a stairwell strip
    columns = max(3, int(width / 2.1))
    cw = width / columns
    stair_col = rng.randrange(columns) if stairs else -1
    wires = 0
    for k in range(floors):
        base = GROUND_FLOOR + k * floor_h
        m.box((width + 0.12, 0.12, depth + 0.12), (0, base, 0), "concrete_light")
        for c in range(columns):
            x = -width / 2 + (c + 0.5) * cw
            group = rng.choices(("WindowsA", "WindowsB", "WindowsC"), weights=(0.16, 0.56, 0.28))[0]
            if c == stair_col:
                _pane(m, "WindowsB", (0.55, 1.1, 0.06), (x, base + floor_h * 0.75, z - 0.01))
                m.box((0.75, 0.08, 0.12), (x, base + floor_h * 0.75 - 0.6, z - 0.04), "concrete_light")
                continue
            if rng.random() < 0.38 and cw > 1.6:
                _pane(m, group, (0.9, 2.05, 0.06), (x, base + 0.07 + 1.02, z - 0.01))
                _balcony(m, x, base + 0.02, z, min(cw - 0.25, 2.2), rng, solid=rng.random() < 0.5)
                if rng.random() < 0.35:
                    m.empty(f"Balcony_{k}_{c}", (x, base + 0.1, z - 0.55), (0, 180, 0))
                if rng.random() < 0.3:
                    # laundry on a line across the balcony
                    m.box((min(cw - 0.3, 2.1), 0.012, 0.012), (x, base + 1.75, z - 0.95), "steel_dark")
                    for i in range(rng.randint(2, 4)):
                        m.box((0.3, rng.uniform(0.35, 0.6), 0.02), (x - 0.7 + i * 0.42, base + 1.5, z - 0.95),
                              rng.choice(("white", "awning_red", "plastic_blue", "awning_yellow", "cream", "plaster_pink")), rot=(rng.uniform(-6, 6), 0, 0))
            else:
                _window(m, group, x, base + 1.55, z, 1.0, 1.35, shutter, rng, closed_chance=0.22)
                if rng.random() < 0.18:
                    m.empty(f"Ac_{k}_{c}", (x, base + 0.45, z), (0, 180, 0))
        # plain windows on the sides
        for sx in (-1, 1):
            for j in range(max(1, int(depth / 3.5))):
                zz = -depth / 2 + (j + 0.5) * depth / max(1, int(depth / 3.5))
                group = rng.choices(("WindowsA", "WindowsB", "WindowsC"), weights=(0.14, 0.5, 0.36))[0]
                m.part(group).box((0.06, 1.3, 1.0), (sx * (width / 2 + 0.01), base + 1.55, zz), "Window")
        if k in (1, 2):
            for sx in (-1, 1):
                m.empty(f"Wire_{wires}", (sx * (width / 2 - 0.4), base + 0.25, z - 0.06))
                wires += 1
    _parapet(m, width, depth, height, "concrete_light", rng)
    for i in range(max(2, int(width / 3))):
        m.empty(f"Roof_{i}", (-width / 2 + 1.2 + i * (width - 2.4) / max(1, int(width / 3) - 1), height, rng.uniform(-depth / 4, depth / 4)))
    for sx in (-1, 1):
        m.box((0.08, 0.6, 0.08), (sx * (width / 2 - 0.3), height + 0.8, z + 0.2), "steel_dark")
        m.empty(f"Wire_{wires}", (sx * (width / 2 - 0.3), height + 1.08, z + 0.2))
        wires += 1
    return m


def block_a():
    return _block("block_a", 9.0, 8.0, 3, "plaster_yellow", "shutter_green", "awning_red", 11)


def block_b():
    return _block("block_b", 11.0, 8.0, 4, "concrete", "shutter_brown", "awning_green", 12)


def block_c():
    return _block("block_c", 8.0, 8.0, 5, "plaster_pink", "shutter_green", "awning_blue", 13)


def block_d():
    return _block("block_d", 12.0, 9.0, 6, "sand", "shutter_brown", "awning_yellow", 14)


def block_e():
    return _block("block_e", 9.5, 8.0, 7, "plaster_blue", "shutter_brown", "awning_red", 15)


def block_f():
    return _block("block_f", 10.5, 9.0, 8, "concrete_light", "shutter_green", "awning_green", 16)


for _f in (block_a, block_b, block_c, block_d, block_e, block_f):
    _f.view = (205.0, 10.0)


# ---------- landmarks and the pieces that stand where the grey-box obstacles stood ----------

def minaret():
    """A generic slim minaret for the skyline (no real building): square base, round shaft, a lit gallery, a pointed cap."""
    m = Model("minaret")
    m.box((3.2, 7.0, 3.2), (0, 3.5, 0), "sand")
    m.box((3.5, 0.3, 3.5), (0, 7.1, 0), "concrete_light")
    m.cyl(1.15, 11.0, (0, 12.7, 0), "sand", segs=10, radius2=1.0)
    m.cyl(1.75, 0.3, (0, 18.3, 0), "concrete_light", segs=10)
    m.cyl(1.7, 0.9, (0, 18.9, 0), "concrete_light", segs=10, radius2=1.75)
    m.part("MinaretGlow").cyl(1.02, 0.5, (0, 19.9, 0), "Glow", segs=10)
    m.cyl(0.85, 4.0, (0, 21.2, 0), "sand", segs=10)
    m.cyl(1.0, 0.25, (0, 23.3, 0), "concrete_light", segs=10)
    m.cyl(0.95, 3.2, (0, 25.0, 0), "plastic_green", segs=10, radius2=0.05)
    m.ball(0.22, (0, 26.8, 0), "lamp", segs=6, rings=4)
    m.part("WindowsA").box((0.5, 1.2, 0.08), (0, 4.5, -1.61), "Window")
    return m


def corner_shop():
    """A small kiosk shop (3 x 2.6 x 2.2 m) with a counter opening, an awning and a lit strip."""
    m = Model("corner_shop")
    m.box((3.0, 2.6, 2.2), (0, 1.3, 0), "plaster_yellow")
    m.box((3.1, 0.12, 2.4), (0, 2.66, -0.05), "concrete_dark")
    m.part("WindowsB").box((1.9, 1.1, 0.06), (0.25, 1.55, -1.11), "Window")
    m.box((2.1, 0.1, 0.5), (0.25, 0.98, -1.25), "wood")
    m.box((0.7, 1.9, 0.07), (-1.05, 0.95, -1.11), "shutter_green")
    _awning(m, 0.1, 2.35, -1.1, 2.9, 0.9, "awning_red")
    for i, c in enumerate(("awning_red", "plastic_blue", "awning_yellow", "plastic_green")):
        m.box((0.32, 0.32, 0.32), (-0.45 + i * 0.42, 1.2, -1.3), c, bevel=0.03)
    m.part("ShopGlow").box((1.9, 0.05, 0.05), (0.25, 2.14, -1.14), "Glow")
    m.empty("Sign", (0, 2.95, -1.12), (0, 180, 0))
    return m


corner_shop.view = (205.0, 15.0)


def barber_pole():
    """The striped barber's pole on a wall bracket (origin at the wall, z out)."""
    m = Model("barber_pole")
    m.box((0.08, 0.08, 0.3), (0, 0.45, 0.15), "steel_dark")
    m.box((0.08, 0.08, 0.3), (0, -0.45, 0.15), "steel_dark")
    for i in range(9):
        m.cyl(0.11, 0.1, (0, -0.4 + i * 0.1, 0.3), ("white", "awning_red", "white", "awning_blue")[i % 4], segs=10, rot=(0, i * 25, 0))
    for y in (-0.5, 0.5):
        m.cyl(0.13, 0.08, (0, y, 0.3), "steel_light", segs=10)
    m.ball(0.09, (0, 0.6, 0.3), "steel_light", segs=6, rings=4)
    return m


def planter_box():
    """Stands where obstacle 0 stood: 2 x 1 x 2 m."""
    m = Model("planter_box")
    m.box((2.0, 0.85, 2.0), (0, 0.425, 0), "concrete", bevel=0.05)
    m.box((1.7, 0.1, 1.7), (0, 0.86, 0), "wood_dark")
    rng = random.Random(5)
    for i in range(7):
        x, zz = rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6)
        m.ball(rng.uniform(0.28, 0.45), (x, 0.95, zz), rng.choice(("leaf", "leaf_dark")), segs=6, rings=4, scale=(1, 0.45, 1))
    return m


def skip_bin():
    """Stands where obstacle 1 stood: 3 x 1.5 x 1.5 m, a builder's skip full of rubble."""
    m = Model("skip_bin")
    pts = [(-1.2, 0, -0.62), (1.2, 0, -0.62), (1.2, 0, 0.62), (-1.2, 0, 0.62), (-1.5, 1.3, -0.75), (1.5, 1.3, -0.75), (1.5, 1.3, 0.75), (-1.5, 1.3, 0.75)]
    m.poly(pts, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "awning_yellow")
    m.box((3.06, 0.1, 1.56), (0, 1.3, 0), "rust")
    for sx in (-1, 1):
        m.box((0.1, 0.35, 0.5), (sx * 1.47, 0.9, 0), "steel_dark")
    rng = random.Random(6)
    for i in range(9):
        m.box((rng.uniform(0.3, 0.7), rng.uniform(0.15, 0.3), rng.uniform(0.3, 0.6)), (rng.uniform(-1.1, 1.1), 1.38, rng.uniform(-0.45, 0.45)),
              rng.choice(("concrete", "concrete_dark", "wood", "rust")), rot=(rng.uniform(-20, 20), rng.uniform(0, 90), rng.uniform(-20, 20)))
    return m


def barrier_wall():
    """Stands where obstacle 2 stood: 1.5 x 1 x 4 m, two concrete road barriers with sandbags."""
    m = Model("barrier_wall")
    for zc in (-1.0, 1.0):
        pts = [(-0.7, 0, zc - 0.97), (0.7, 0, zc - 0.97), (0.7, 0, zc + 0.97), (-0.7, 0, zc + 0.97),
               (-0.3, 0.95, zc - 0.95), (0.3, 0.95, zc - 0.95), (0.3, 0.95, zc + 0.95), (-0.3, 0.95, zc + 0.95)]
        m.poly(pts, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "concrete")
        m.box((0.62, 0.06, 0.5), (0, 0.75, zc), "awning_red", rot=(0, 0, 0))
    rng = random.Random(7)
    for i in range(5):
        m.box((0.55, 0.16, 0.32), (rng.uniform(-0.1, 0.1), 1.0 + (i % 2) * 0.15, -1.4 + i * 0.7), "sand", rot=(0, rng.uniform(-15, 15), 0), bevel=0.04)
    return m


def power_cabinet():
    """Stands where obstacle 3 stood: 2.5 x 2 x 2.5 m, the street's dead transformer cabinet."""
    m = Model("power_cabinet")
    m.box((2.5, 0.2, 2.5), (0, 0.1, 0), "concrete_dark")
    m.box((2.3, 1.7, 2.3), (0, 1.05, 0), "steel_light", bevel=0.04)
    m.box((2.5, 0.12, 2.5), (0, 1.94, 0), "steel_dark")
    for sz in (-1, 1):
        for sx in (-1, 1):
            m.box((1.0, 1.4, 0.04), (sx * 0.55, 1.05, sz * 1.16), "steel")
            m.box((0.06, 0.2, 0.06), (sx * 0.15, 1.05, sz * 1.19), "steel_dark")
        m.box((0.5, 0.42, 0.02), (0, 1.5, sz * 1.19), "lamp")
        m.poly([(-0.07, 1.62, sz * 1.205), (0.05, 1.5, sz * 1.205), (-0.02, 1.5, sz * 1.205), (0.06, 1.36, sz * 1.205), (-0.08, 1.48, sz * 1.205), (0.0, 1.48, sz * 1.205)],
               [(0, 1, 2), (2, 3, 4), (2, 4, 5), (0, 2, 5)], "night")
    for i in range(5):
        m.box((0.03, 0.06, 1.7), (1.17, 0.6 + i * 0.22, 0), "steel_dark")
        m.box((0.03, 0.06, 1.7), (-1.17, 0.6 + i * 0.22, 0), "steel_dark")
    return m


def manhole():
    m = Model("manhole")
    m.cyl(0.42, 0.03, (0, 0.015, 0), "steel_dark", segs=12)
    m.cyl(0.36, 0.035, (0, 0.018, 0), "steel", segs=12)
    for i in range(3):
        m.box((0.6, 0.04, 0.05), (0, 0.02, -0.16 + i * 0.16), "steel_dark")
    return m


MODELS = {
    "Buildings": [building_0, building_1, building_2, building_3, building_4, building_5, building_6, block_a, block_b, block_c, block_d, block_e, block_f, minaret, corner_shop],
    "Street": [barber_pole, planter_box, skip_bin, barrier_wall, power_cabinet, manhole],
}
