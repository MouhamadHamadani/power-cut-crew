"""Hero props (slice C). Every function returns a common.Model in Unity space.

The gameplay prefabs keep their grey-box colliders and logic; these meshes are dropped in as child visuals, so the sizes
and the named empties below follow the prefabs (see Editor/ArtSetup.cs, and ArtTests which compares the two).
"""
from common import Model

# the generator prefab's logic points (Prefabs/CoreLoop/Generator.prefab)
SWEET_SPOTS = [(-0.3, 0.7, -0.6), (0.3, 0.4, -0.6), (0.38, 0.85, 0.6), (-0.38, 0.3, 0.6)]
BELT_SLOT = (0.3, 0.22, 0.62)
BREAKER_BOX = (-0.38, 1.1, -0.28)
OUTLETS = [((-0.66, 0.35, 0), 270), ((0.66, 0.35, 0), 90), ((-0.66, 0.78, 0), 270), ((0.66, 0.78, 0), 90)]
CORD = (0, 0.6, 0.62)
TANK_CAP = (0, 1.08, 0)


def generator():
    m = Model("generator")
    # skid, canopy, roof
    m.box((1.26, 0.08, 1.0), (0, 0.04, 0), "steel_dark")
    for sx in (-1, 1):
        m.box((0.12, 0.05, 1.22), (sx * 0.5, 0.025, 0), "rubber")
    m.box((1.2, 0.88, 1.2), (0, 0.52, 0), "olive", bevel=0.035)
    m.box((1.25, 0.04, 1.25), (0, 0.975, 0), "olive_dark")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.07, 0.9, 0.07), (sx * 0.585, 0.52, sz * 0.585), "olive_dark")
    # fuel tank on the roof with a bright cap (pour here)
    m.box((0.72, 0.1, 0.56), (0.12, 1.04, 0.1), "jerry_red", bevel=0.02)
    m.cyl(0.11, 0.05, (0, 1.105, 0), "steel_dark", segs=10)
    m.cyl(0.085, 0.05, (0, 1.14, 0), "lamp", segs=10)
    # exhaust: muffler and a bent pipe at the back
    m.cyl(0.05, 0.1, (0.2, 1.04, -0.38), "steel_dark", segs=8)
    m.cyl(0.095, 0.2, (0.2, 1.17, -0.38), "rust", segs=10)
    m.tube([(0.2, 1.27, -0.38), (0.2, 1.36, -0.38), (0.2, 1.4, -0.47)], 0.04, "steel_dark")
    # breaker box (the lever itself stays in the prefab: it moves)
    m.box((0.3, 0.2, 0.25), BREAKER_BOX, "steel_light", bevel=0.015)
    m.box((0.31, 0.04, 0.26), (BREAKER_BOX[0], BREAKER_BOX[1] - 0.06, BREAKER_BOX[2]), "lamp")
    m.box((0.1, 0.02, 0.26), (BREAKER_BOX[0], BREAKER_BOX[1] - 0.06, BREAKER_BOX[2]), "cable_black")
    # recoil starter with the pull handle (front, +z)
    m.cyl(0.16, 0.05, (CORD[0], CORD[1], 0.615), "steel_dark", axis="z", segs=12)
    m.cyl(0.07, 0.03, (CORD[0], CORD[1], 0.65), "steel", axis="z", segs=10)
    m.box((0.22, 0.055, 0.055), (CORD[0], CORD[1], 0.69), "jerry_red", bevel=0.012)
    # fan pulley above the belt slot, and the belt as its own object (it disappears while the belt is broken)
    m.cyl(0.085, 0.04, (0.36, 0.55, 0.635), "steel", axis="z", segs=10)
    m.cyl(0.03, 0.05, (0.36, 0.55, 0.645), "steel_dark", axis="z", segs=6)
    belt = m.part("Belt")
    belt.torus(0.2, 0.028, (0.33, 0.385, 0.66), "rubber", rot=(90, 0, 10), segs=14, sides=5, squash=(0.55, 1, 1.0))
    # outlet panels on both sides (the reels and covers come from the prefab)
    for (pos, yaw) in OUTLETS:
        side = -1 if pos[0] < 0 else 1
        m.box((0.02, 0.34, 0.34), (side * 0.605, pos[1], 0), "steel_dark")
        m.empty(f"OutletSocket_{OUTLETS.index((pos, yaw))}", pos, (0, yaw, 0))
    # rated plate and louvres at the back, louvres at the front
    m.box((0.3, 0.2, 0.012), (0.3, 0.76, -0.604), "cream")
    m.box((0.24, 0.035, 0.014), (0.3, 0.81, -0.606), "night")
    m.box((0.16, 0.025, 0.014), (0.26, 0.74, -0.606), "night")
    m.box((0.1, 0.025, 0.014), (0.23, 0.7, -0.606), "spark_red")
    for i in range(4):
        m.box((0.4, 0.03, 0.02), (-0.3, 0.2 + i * 0.07, -0.605), "olive_dark", rot=(20, 0, 0))
        m.box((0.36, 0.03, 0.02), (-0.36, 0.66 + i * 0.07, 0.605), "olive_dark", rot=(-20, 0, 0))
    # a work lamp on a short post
    m.tube([(0.5, 0.99, 0.5), (0.5, 1.3, 0.5), (0.42, 1.36, 0.42)], 0.022, "steel_dark")
    m.cyl(0.11, 0.09, (0.4, 1.36, 0.4), "lamp", segs=8, radius2=0.04, rot=(-135, 45, 0))
    for i, p in enumerate(SWEET_SPOTS):
        m.empty(f"SweetSpot_{i}", p)
    m.empty("BeltSlot", BELT_SLOT)
    m.empty("LeverPivot", (BREAKER_BOX[0], BREAKER_BOX[1] + 0.1, BREAKER_BOX[2]))
    m.empty("ExhaustPoint", (0.2, 1.42, -0.5), (-45, 0, 0))
    m.empty("PourPoint", (0, 1.17, 0))
    m.empty("WorkLight", (0.36, 1.3, 0.36))
    return m


def jerrycan():
    """Fits the can's 0.4 x 0.5 x 0.2 collider (centre at the origin)."""
    m = Model("jerrycan")
    m.box((0.36, 0.4, 0.17), (0, -0.045, 0), "jerry_red", bevel=0.03)
    for sz in (-1, 1):
        for a in (-38, 38):
            m.box((0.36, 0.03, 0.012), (0, -0.045, sz * 0.088), "red_dark", rot=(0, 0, a))
    m.box((0.3, 0.03, 0.15), (0, 0.16, 0), "red_dark")
    # the triple handle and the spout
    for sz in (-0.045, 0, 0.045):
        m.box((0.15, 0.028, 0.028), (-0.05, 0.225, sz), "red_dark")
    for sx in (-0.125, 0.025):
        m.box((0.03, 0.06, 0.13), (sx, 0.2, 0), "red_dark")
    m.cyl(0.04, 0.09, (0.125, 0.2, 0), "steel_dark", segs=8, rot=(0, 0, -25))
    m.cyl(0.048, 0.03, (0.145, 0.235, 0), "lamp", segs=8, rot=(0, 0, -25))
    return m


def fuel_drum():
    """A 0.4 m radius, 1 m tall drum with a hand pump: the refill point."""
    m = Model("fuel_drum")
    m.cyl(0.39, 1.0, (0, 0.5, 0), "blue_drum", segs=16)
    for y in (0.015, 0.34, 0.66, 0.985):
        m.cyl(0.405, 0.035, (0, y, 0), "blue_dark", segs=16)
    m.cyl(0.33, 0.012, (0, 1.004, 0), "blue_dark", segs=16)
    m.cyl(0.05, 0.035, (-0.2, 1.02, 0.05), "steel_dark", segs=8)
    m.box((0.2, 0.16, 0.012), (0, 0.5, 0.392), "lamp")
    m.box((0.14, 0.03, 0.014), (0, 0.53, 0.394), "night")
    m.box((0.09, 0.03, 0.014), (-0.025, 0.47, 0.394), "spark_red")
    # rotary hand pump
    m.cyl(0.03, 0.42, (0.2, 1.2, 0), "steel", segs=8)
    m.cyl(0.085, 0.07, (0.2, 1.42, 0), "jerry_red", axis="z", segs=10)
    m.tube([(0.2, 1.42, 0.05), (0.2, 1.42, 0.12), (0.2, 1.32, 0.12)], 0.016, "steel_dark")
    m.ball(0.03, (0.2, 1.31, 0.12), "rubber", segs=6, rings=4)
    m.tube([(0.26, 1.42, 0), (0.42, 1.42, 0), (0.46, 1.2, 0), (0.44, 0.9, 0.02)], 0.022, "rubber")
    m.cyl(0.03, 0.08, (0.44, 0.87, 0.02), "steel", segs=6)
    return m


def wrench():
    """Lies along z, jaws forward: matches the wrench item's 0.14 x 0.1 x 0.6 collider."""
    m = Model("wrench")
    m.box((0.075, 0.045, 0.44), (0, 0, -0.03), "steel", bevel=0.01)
    m.box((0.09, 0.06, 0.2), (0, 0, -0.12), "jerry_red", bevel=0.012)
    m.box((0.17, 0.05, 0.1), (0, 0, 0.23), "steel", bevel=0.012)
    for sx in (-1, 1):
        m.box((0.05, 0.05, 0.09), (sx * 0.06, 0, 0.31), "steel", bevel=0.01)
    m.cyl(0.06, 0.045, (0, 0, -0.215), "steel", segs=10)
    m.cyl(0.03, 0.05, (0, 0, -0.215), "steel_dark", segs=8)
    return m


def spare_belt():
    m = Model("spare_belt")
    """A V-belt: a long black loop with a paper sleeve (fits the item's 0.32 x 0.08 x 0.32 collider)."""
    m.torus(0.135, 0.026, (0, 0, 0), "rubber", segs=16, sides=5, squash=(1, 1, 0.6))
    m.box((0.075, 0.06, 0.05), (0, 0, 0.081), "lamp")
    m.box((0.075, 0.062, 0.016), (0, 0, 0.081), "night")
    return m


def spare_crate():
    """The spare-parts crate (0.75 x 0.5 x 0.55, origin at its centre): open, with belts standing in it."""
    m = Model("spare_crate")
    m.box((0.75, 0.04, 0.55), (0, -0.23, 0), "wood_dark")
    for sz in (-1, 1):
        for y in (-0.14, 0.02, 0.18):
            m.box((0.75, 0.13, 0.035), (0, y, sz * 0.258), "wood")
    for sx in (-1, 1):
        for y in (-0.14, 0.02, 0.18):
            m.box((0.035, 0.13, 0.5), (sx * 0.358, y, 0), "wood")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.06, 0.52, 0.06), (sx * 0.35, 0.01, sz * 0.25), "wood_dark")
    for i, x in enumerate((-0.2, 0.0, 0.2)):
        m.torus(0.15, 0.024, (x, 0.12, 0.02 * (i - 1)), "rubber", axis="x", segs=14, sides=5)
    m.box((0.3, 0.12, 0.012), (0, 0.02, -0.282), "lamp")
    m.torus(0.035, 0.008, (0, 0.02, -0.29), "night", axis="z", segs=10, sides=4)
    return m


def cable_reel():
    """Sits on a generator outlet: its axis is the outlet's forward (z, pointing away from the housing)."""
    m = Model("cable_reel")
    for z in (-0.075, 0.075):
        m.cyl(0.15, 0.022, (0, 0, z), "steel_dark", axis="z", segs=12)
    m.cyl(0.11, 0.13, (0, 0, 0), "cable_black", axis="z", segs=12)
    for z in (-0.04, 0.0, 0.04):
        m.cyl(0.115, 0.012, (0, 0, z), "steel_dark", axis="z", segs=12)
    m.cyl(0.05, 0.03, (0, 0, 0.095), "lamp", axis="z", segs=8)
    m.box((0.03, 0.03, 0.08), (0.1, 0.1, 0.11), "steel")
    return m


# Two prongs per plug, side by side on x (Prompt 12 fix): 5 A flat blades, 10 A and 20 A round pins. Each socket has two holes of the same shape at the same
# place, HOLE_CLEARANCE bigger on every side, so a plug visibly fits its socket. Pins and holes are their own parts (Pin_L / Pin_R, Hole_L / Hole_R).
PIN_Z = {"blade": 0.1, "round": 0.105}   # the centre of each pin, which sticks out of the plug face along +z (5 A as it always was)
PIN_LENGTH = 0.07
HOLE_CLEARANCE = 0.002
PRONGS = {
    # tier: (shape, half spacing on x, size): blade size is (width x, height y); a round pin's size is its radius
    "5a": ("blade", 0.026, (0.014, 0.045)),
    "10a": ("round", 0.026 * 0.075 / 0.05, 0.013),    # the 5 A spacing scaled to the body: 0.026 of a 0.05 half width
    "20a": ("round", 0.026 * 0.095 / 0.05, 0.016),
}


def _pins(m, tier):
    shape, x, size = PRONGS[tier]
    for side, sx in (("L", -1), ("R", 1)):
        pin = m.part("Pin_" + side)
        if shape == "blade":
            pin.box((size[0], size[1], PIN_LENGTH), (sx * x, 0, PIN_Z[shape]), "steel_light")
        else:
            pin.cyl(size, PIN_LENGTH, (sx * x, 0, PIN_Z[shape]), "steel_light", axis="z", segs=8)


def _holes(m, tier, face_z):
    """Two dark holes whose front sits 1 mm in front of the socket face at face_z (a dark inset, like the 5 A slots always were)."""
    shape, x, size = PRONGS[tier]
    depth = 0.006
    z = face_z + 0.001 - depth / 2
    for side, sx in (("L", -1), ("R", 1)):
        hole = m.part("Hole_" + side)
        if shape == "blade":
            hole.box((size[0] + 2 * HOLE_CLEARANCE, size[1] + 2 * HOLE_CLEARANCE, depth), (sx * x, 0, z), "night")
        else:
            hole.cyl(size + HOLE_CLEARANCE, depth, (sx * x, 0, z), "night", axis="z", segs=8)


def _plug_back(m, radius, color):
    m.cyl(radius, 0.07, (0, 0, -0.125), color, axis="z", segs=8, radius2=radius * 0.55, rot=(-90, 0, 0))


def plug_5a():
    """White and thin (5 A). The plug points along z into the socket; the cable leaves at the back."""
    m = Model("plug_5a")
    m.box((0.1, 0.1, 0.17), (0, 0, -0.015), "white", bevel=0.015)
    _plug_back(m, 0.04, "white")
    _pins(m, "5a")
    return m


def plug_10a():
    """Orange, round, medium (10 A)."""
    m = Model("plug_10a")
    m.cyl(0.075, 0.18, (0, 0, -0.01), "plug_orange", axis="z", segs=10)
    m.cyl(0.085, 0.035, (0, 0, 0.05), "cream", axis="z", segs=10)
    _plug_back(m, 0.055, "plug_orange")
    _pins(m, "10a")
    return m


def plug_20a():
    """Black, thick, with a yellow ring and a grab bar (20 A)."""
    m = Model("plug_20a")
    m.cyl(0.095, 0.2, (0, 0, -0.01), "cable_black", axis="z", segs=10)
    m.cyl(0.105, 0.04, (0, 0, 0.05), "lamp", axis="z", segs=10)
    m.cyl(0.1, 0.02, (0, 0, -0.09), "steel_dark", axis="z", segs=10)
    _plug_back(m, 0.07, "cable_black")
    m.box((0.03, 0.05, 0.14), (0, 0.105, -0.01), "steel_dark", bevel=0.008)
    _pins(m, "20a")
    return m


def _socket_base(m):
    """The wall plate (0.45 x 0.55 x 0.12 collider at the origin, z out of the wall), the conduit and the lamp bracket above it."""
    m.box((0.45, 0.55, 0.05), (0, 0, -0.035), "steel_dark", bevel=0.012)
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.cyl(0.018, 0.012, (sx * 0.19, sy * 0.24, -0.006), "steel_light", axis="z", segs=6)
    m.box((0.04, 0.56, 0.04), (0, 0.55, -0.04), "steel")
    m.tube([(0, 0.83, -0.04), (0, 0.9, -0.04), (0, 0.92, 0.25)], 0.02, "steel")
    m.cyl(0.19, 0.1, (0, 0.9, 0.25), "olive_dark", segs=10, radius2=0.05)


def socket_5a():
    m = Model("socket_5a")
    _socket_base(m)
    m.box((0.22, 0.22, 0.05), (0, 0, 0.005), "white", bevel=0.015)
    _holes(m, "5a", 0.03)
    m.box((0.3, 0.07, 0.02), (0, 0.2, 0), "white")
    return m


def socket_10a():
    m = Model("socket_10a")
    _socket_base(m)
    m.cyl(0.115, 0.06, (0, 0, 0.01), "plug_orange", axis="z", segs=12)
    m.cyl(0.085, 0.012, (0, 0, 0.042), "cream", axis="z", segs=12)
    _holes(m, "10a", 0.048)
    m.box((0.3, 0.07, 0.02), (0, 0.2, 0), "plug_orange")
    return m


def socket_20a():
    m = Model("socket_20a")
    _socket_base(m)
    m.cyl(0.15, 0.07, (0, 0, 0.012), "cable_black", axis="z", segs=12)
    m.cyl(0.16, 0.02, (0, 0, -0.005), "lamp", axis="z", segs=12)
    m.cyl(0.105, 0.012, (0, 0, 0.05), "steel", axis="z", segs=12)
    _holes(m, "20a", 0.056)
    m.box((0.3, 0.07, 0.02), (0, 0.2, 0), "lamp")
    return m


CLIPBOARD_LEAN_BACK = 8   # degrees (Prompt 13 A1); BuildingsSetup uses the same angle for the collider


def clipboard_stand():
    """The shift clipboard on its stand: the board's centre is 1.05 m up, leaning back 8 degrees, its face towards -z."""
    m = Model("clipboard_stand")
    m.cyl(0.2, 0.04, (0, 0.02, 0.1), "steel_dark", segs=10)
    m.box((0.06, 0.96, 0.06), (0, 0.5, 0.13), "steel_dark")
    m.box((0.06, 0.06, 0.12), (0, 0.95, 0.09), "steel_dark")
    tilt = (CLIPBOARD_LEAN_BACK, 0, 0)   # +x tips the top away from the player (-12 leaned forward: the text faced the ground)
    m.box((0.55, 0.75, 0.04), (0, 1.05, 0), "wood", rot=tilt, bevel=0.012)
    m.box((0.45, 0.6, 0.012), (0, 1.03, -0.026), "cream", rot=tilt)
    m.box((0.2, 0.08, 0.05), (0, 1.39, -0.085), "steel", rot=tilt, bevel=0.01)
    for i, w in enumerate((0.34, 0.3, 0.34, 0.22)):
        m.box((w, 0.028, 0.008), (-(0.34 - w) / 2, 1.18 - i * 0.09, -0.062 + i * 0.019), "night", rot=tilt)
    m.box((0.18, 0.1, 0.01), (0.1, 0.83, 0.012), "lamp", rot=tilt)
    return m


clipboard_stand.view = (215.0, 15.0)   # the paper faces -z


def extinguisher():
    """A red extinguisher, about 0.5 m tall (origin at its middle): cylinder, valve, squeeze handle, hose."""
    m = Model("extinguisher")
    m.cyl(0.085, 0.36, (0, -0.05, 0), "jerry_red", segs=12)
    m.cyl(0.085, 0.05, (0, 0.155, 0), "jerry_red", segs=12, radius2=0.04)
    m.cyl(0.09, 0.03, (0, -0.22, 0), "red_dark", segs=12)
    m.cyl(0.03, 0.06, (0, 0.2, 0), "steel", segs=8)
    m.box((0.035, 0.022, 0.17), (0, 0.235, 0.05), "rubber", rot=(-12, 0, 0))
    m.box((0.035, 0.022, 0.14), (0, 0.205, 0.045), "rubber", rot=(8, 0, 0))
    m.cyl(0.028, 0.012, (0.03, 0.2, 0), "lamp", axis="x", segs=8)
    m.tube([(0, 0.2, -0.03), (0, 0.19, -0.1), (0, 0.02, -0.11), (0, -0.08, -0.105)], 0.016, "rubber")
    m.cyl(0.024, 0.09, (0, -0.12, -0.105), "rubber", segs=6, radius2=0.035, rot=(180, 0, 0))
    m.box((0.12, 0.1, 0.006), (0, -0.03, 0.086), "cream")
    return m


def sand_bucket():
    m = Model("sand_bucket")
    m.cyl(0.12, 0.26, (0, 0.13, 0), "jerry_red", segs=10, radius2=0.16)
    m.cyl(0.152, 0.03, (0, 0.262, 0), "sand", segs=10)
    m.torus(0.16, 0.008, (0, 0.3, 0), "steel", axis="z", segs=10, sides=4, squash=(1, 1, 1))
    return m


# ----- street dressing (also listed under slice C) -----

def water_tank():
    """A rooftop water tank on a steel frame (origin on the roof)."""
    m = Model("water_tank")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.07, 0.8, 0.07), (sx * 0.5, 0.4, sz * 0.5), "steel_dark")
    m.box((1.2, 0.07, 1.2), (0, 0.8, 0), "steel_dark")
    m.cyl(0.62, 1.0, (0, 1.34, 0), "tank_black", segs=12)
    for y in (1.0, 1.34, 1.68):
        m.cyl(0.635, 0.05, (0, y, 0), "steel_dark", segs=12)
    m.cyl(0.62, 0.16, (0, 1.92, 0), "tank_black", segs=12, radius2=0.2)
    m.cyl(0.2, 0.06, (0, 2.02, 0), "steel_dark", segs=8)
    m.tube([(0.62, 0.95, 0), (0.75, 0.95, 0), (0.75, 0.0, 0)], 0.03, "steel")
    return m


def satellite_dish():
    m = Model("satellite_dish")
    m.box((0.3, 0.04, 0.3), (0, 0.02, 0), "steel_dark")
    m.cyl(0.025, 0.6, (0, 0.3, 0), "steel", segs=6)
    m.cyl(0.45, 0.12, (0, 0.72, 0.08), "steel_light", segs=12, radius2=0.08, rot=(-125, 0, 0))
    m.tube([(0, 0.6, 0.02), (0, 0.5, 0.42), (0, 0.72, 0.42)], 0.012, "steel_dark")
    m.box((0.06, 0.06, 0.1), (0, 0.74, 0.42), "cream")
    return m


def ac_unit():
    """An outdoor AC unit on wall brackets (origin at the wall, z out of the wall)."""
    m = Model("ac_unit")
    m.box((0.8, 0.55, 0.3), (0, 0, 0.19), "white", bevel=0.02)
    m.cyl(0.21, 0.02, (-0.14, 0, 0.345), "steel_dark", axis="z", segs=12)
    m.cyl(0.05, 0.03, (-0.14, 0, 0.35), "steel_light", axis="z", segs=8)
    for i in range(5):
        m.box((0.2, 0.025, 0.012), (0.24, -0.16 + i * 0.08, 0.345), "steel")
    for sx in (-1, 1):
        m.box((0.04, 0.04, 0.36), (sx * 0.3, -0.3, 0.18), "steel_dark")
        m.box((0.04, 0.3, 0.04), (sx * 0.3, -0.45, 0.02), "steel_dark", rot=(0, 0, 0))
    m.tube([(0.4, 0.1, 0.1), (0.5, 0.1, 0.02), (0.5, -0.6, 0.02)], 0.015, "rubber")
    return m


def balcony_chair():
    """The white plastic chair of every balcony."""
    m = Model("balcony_chair")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.04, 0.42, 0.04), (sx * 0.2, 0.21, sz * 0.2), "white", rot=(sz * -5, 0, sx * 5))
    m.box((0.5, 0.04, 0.48), (0, 0.43, 0), "white", bevel=0.015)
    m.box((0.5, 0.42, 0.04), (0, 0.66, -0.24), "white", rot=(-10, 0, 0), bevel=0.015)
    for sx in (-1, 1):
        m.box((0.04, 0.04, 0.44), (sx * 0.25, 0.62, -0.02), "white")
        m.box((0.04, 0.2, 0.04), (sx * 0.25, 0.53, 0.18), "white")
    for i in range(3):
        m.box((0.05, 0.3, 0.05), (-0.13 + i * 0.13, 0.66, -0.245), "concrete_light", rot=(-10, 0, 0))
    return m


def plastic_stool():
    m = Model("plastic_stool")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box((0.045, 0.42, 0.045), (sx * 0.15, 0.21, sz * 0.15), "plastic_blue", rot=(sz * -8, 0, sx * 8))
    m.box((0.36, 0.045, 0.36), (0, 0.43, 0), "plastic_blue", bevel=0.02)
    m.box((0.34, 0.03, 0.03), (0, 0.2, 0.17), "plastic_blue")
    m.box((0.34, 0.03, 0.03), (0, 0.2, -0.17), "plastic_blue")
    return m


def traffic_cone():
    m = Model("traffic_cone")
    m.box((0.36, 0.035, 0.36), (0, 0.0175, 0), "cone_orange", bevel=0.01)
    m.cyl(0.13, 0.5, (0, 0.285, 0), "cone_orange", segs=10, radius2=0.035)
    m.cyl(0.098, 0.09, (0, 0.33, 0), "white", segs=10, radius2=0.075)
    return m


def trash_bin():
    """A wheeled street bin, lid a little open."""
    m = Model("trash_bin")
    m.box((0.55, 0.8, 0.6), (0, 0.5, 0), "plastic_green", bevel=0.03)
    m.box((0.6, 0.06, 0.66), (0, 0.93, 0.0), "leaf_dark", rot=(-8, 0, 0), bevel=0.02)
    m.box((0.5, 0.05, 0.05), (0, 0.86, -0.33), "leaf_dark")
    for sx in (-1, 1):
        m.cyl(0.09, 0.05, (sx * 0.25, 0.09, -0.24), "tire", axis="x", segs=10)
    m.box((0.3, 0.2, 0.012), (0, 0.55, 0.304), "leaf_dark")
    return m


def utility_pole():
    """A concrete pole with two crossarms, insulators and a transformer drum: the overhead cables hang from the Wire_* empties."""
    m = Model("utility_pole")
    m.cyl(0.14, 8.0, (0, 4.0, 0), "concrete", segs=8, radius2=0.09)
    for i, y in enumerate((7.4, 6.7)):
        w = 1.9 - i * 0.5
        m.box((w, 0.1, 0.1), (0, y, 0.12), "wood_dark")
        for k, x in enumerate((-w / 2 + 0.1, -w / 6, w / 6, w / 2 - 0.1)):
            m.cyl(0.035, 0.12, (x, y + 0.11, 0.12), "cream", segs=6)
            m.empty(f"Wire_{i * 4 + k}", (x, y + 0.18, 0.12))
    m.cyl(0.26, 0.7, (0.3, 5.7, -0.22), "steel_dark", segs=10)
    m.cyl(0.28, 0.05, (0.3, 6.05, -0.22), "steel", segs=10)
    m.box((0.5, 0.06, 0.4), (0.25, 5.33, -0.2), "steel_dark")
    m.box((0.34, 0.26, 0.18), (0, 3.2, 0.19), "steel_light", bevel=0.015)
    for k in range(3):
        m.empty(f"Wire_{8 + k}", (-0.1 + k * 0.1, 3.05, 0.25))
    m.cyl(0.03, 0.4, (0.1, 1.6, 0.13), "steel", segs=6)
    return m


def streetlight():
    """A street lamp on a curved arm; the Glow part and the Lamp empty are what the street lights up."""
    m = Model("streetlight")
    m.cyl(0.11, 0.5, (0, 0.25, 0), "steel_dark", segs=8)
    m.cyl(0.07, 5.4, (0, 2.9, 0), "steel_dark", segs=8, radius2=0.05)
    m.tube([(0, 5.6, 0), (0, 5.95, 0.25), (0, 6.0, 1.2)], 0.045, "steel_dark")
    m.box((0.26, 0.1, 0.6), (0, 5.98, 1.45), "steel_dark", bevel=0.02)
    glow = m.part("LampGlow")
    glow.box((0.18, 0.04, 0.46), (0, 5.92, 1.45), "Glow")
    m.empty("Lamp", (0, 5.85, 1.45), (90, 0, 0))
    return m


def _car(m, body, length, cabin_from, cabin_to, height):
    m.box((1.7, 0.55, length), (0, 0.55, 0), body, bevel=0.07)
    cl = cabin_to - cabin_from
    m.box((1.56, height, cl), (0, 0.82 + height / 2, (cabin_from + cabin_to) / 2), body, bevel=0.08)
    m.box((1.58, height * 0.62, cl * 0.9), (0, 0.85 + height / 2, (cabin_from + cabin_to) / 2), "glass_dark")
    m.box((1.4, height * 0.6, cl + 0.02), (0, 0.85 + height / 2, (cabin_from + cabin_to) / 2), "glass_dark")
    for sx in (-1, 1):
        for z in (-length / 2 + 0.75, length / 2 - 0.75):
            m.cyl(0.32, 0.22, (sx * 0.8, 0.32, z), "tire", axis="x", segs=10)
            m.cyl(0.16, 0.24, (sx * 0.8, 0.32, z), "steel_light", axis="x", segs=8)
        m.box((0.3, 0.14, 0.04), (sx * 0.6, 0.62, length / 2 + 0.005), "light_warm")
        m.box((0.3, 0.12, 0.04), (sx * 0.6, 0.64, -length / 2 - 0.005), "spark_red")
    m.box((1.74, 0.14, 0.12), (0, 0.36, length / 2 + 0.03), "steel_dark")
    m.box((1.74, 0.14, 0.12), (0, 0.36, -length / 2 - 0.03), "steel_dark")


def car_a():
    """A boxy old sedan."""
    m = Model("car_a")
    _car(m, "car_white", 4.2, -1.35, 0.75, 0.52)
    m.box((0.5, 0.08, 0.02), (0, 0.5, -2.12), "lamp")
    return m


def car_b():
    """A boxy hatchback with a roof rack and a gas bottle on it."""
    m = Model("car_b")
    _car(m, "car_red", 3.7, -1.6, 0.55, 0.58)
    for sz in (-1.3, -0.2):
        m.box((1.5, 0.04, 0.05), (0, 1.46, sz), "steel_dark")
    for sx in (-1, 1):
        m.box((0.05, 0.04, 1.2), (sx * 0.7, 1.46, -0.75), "steel_dark")
    m.cyl(0.16, 0.5, (0.2, 1.57, -0.75), "plastic_blue", axis="z", segs=10)
    return m


def shop_sign():
    """A blank sign board on two brackets (2.4 x 0.7 m, origin at the wall, z out): the text is put on it in Unity. The Glow strip lights up with the building."""
    m = Model("shop_sign")
    m.box((2.4, 0.7, 0.08), (0, 0, 0.12), "night", bevel=0.02)
    m.box((2.28, 0.58, 0.02), (0, 0, 0.165), "cream")
    for sx in (-1, 1):
        m.box((0.06, 0.06, 0.14), (sx * 0.9, 0.2, 0.04), "steel_dark")
    glow = m.part("SignGlow")
    glow.box((2.3, 0.05, 0.03), (0, -0.38, 0.14), "Glow")
    m.empty("Text", (0, 0, 0.18), (0, 180, 0))
    return m


def flower_pot():
    m = Model("flower_pot")
    m.cyl(0.13, 0.26, (0, 0.13, 0), "terracotta", segs=10, radius2=0.18)
    m.cyl(0.19, 0.04, (0, 0.27, 0), "terracotta", segs=10)
    m.ball(0.2, (0, 0.44, 0), "leaf", segs=7, rings=5, scale=(1, 0.8, 1))
    m.ball(0.13, (0.12, 0.56, 0.05), "leaf_dark", segs=6, rings=4)
    m.ball(0.12, (-0.11, 0.52, -0.06), "leaf", segs=6, rings=4)
    for p in ((0.05, 0.63, 0.1), (-0.14, 0.6, 0.02), (0.14, 0.5, -0.1)):
        m.ball(0.04, p, "awning_red", segs=5, rings=3)
    return m


MODELS = {
    "Props": [generator, jerrycan, fuel_drum, wrench, spare_belt, spare_crate, cable_reel, plug_5a, plug_10a, plug_20a,
              socket_5a, socket_10a, socket_20a, clipboard_stand, extinguisher, sand_bucket],
    "Street": [water_tank, satellite_dish, ac_unit, balcony_chair, plastic_stool, traffic_cone, trash_bin, utility_pole,
               streetlight, car_a, car_b, shop_sign, flower_pot],
}
