"""Characters (slice F): first-person arms, four crew members and the balcony neighbor. Unity space, facing +z.

No armature and no keyframes: every limb is its own rigid part with its pivot at the joint (Hips > Torso > Head / ArmL > ForearmL ..., Hips > LegL > ShinL),
and Unity swings the parts from replicated player state (Scripts/Characters). Shirts and sleeves use the "Tint" material (the player's slot colour),
skin uses "Skin" (one of three tones), so one mesh serves every player.
"""
from common import Model


def hands():
    """The first-person forearms: each is its own part, pivot at the elbow, pointing along +z, 0.46 m to the fingertips."""
    m = Model("hands", flat=True)
    for name, sx in (("ArmL", -1), ("ArmR", 1)):
        arm = m.part(name)
        arm.box((0.105, 0.105, 0.3), (0, 0, 0.15), "Tint", bevel=0.015)
        arm.box((0.115, 0.115, 0.05), (0, 0, 0.285), "Tint")
        arm.box((0.085, 0.07, 0.06), (0, 0, 0.33), "Skin")
        arm.box((0.105, 0.075, 0.13), (0, 0, 0.395), "Skin", bevel=0.02)          # the mitten
        arm.box((0.04, 0.05, 0.08), (-sx * 0.065, -0.005, 0.37), "Skin", rot=(0, -sx * 25, 0), bevel=0.012)   # the thumb, on the inside
    return m


hands.view = (150.0, 35.0)

CREW = [
    # torso width, height scale, hat (cap colour or None for hair), trousers, extra
    (0.42, 1.0, "cap_red", "jeans", "vest"),
    (0.52, 0.96, "cap_blue", "olive_dark", "belly"),
    (0.38, 1.06, None, "steel_dark", "moustache"),
    (0.44, 1.0, "cap_green", "wood_dark", "toolbelt"),
]


def _crew(index):
    width, tall, hat, trousers, extra = CREW[index]
    m = Model(f"crew_{index}", flat=True)
    s = tall
    hips_y, shoulder_y, neck_y = 0.95 * s, 1.5 * s, 1.56 * s
    m.empty("Root", (0, 0, 0))
    hips = m.part("Hips", pivot=(0, hips_y, 0))
    hips.box((width * 0.82, 0.2, 0.22), (0, hips_y, 0), trousers)

    torso = m.part("Torso", pivot=(0, hips_y + 0.07, 0), parent="Hips")
    torso.box((width, 0.52 * s, 0.25), (0, hips_y + 0.07 + 0.26 * s, 0), "Tint", bevel=0.03)
    torso.box((width * 0.5, 0.08, 0.2), (0, neck_y - 0.01, 0), "Skin")
    if extra == "vest":
        for sx in (-1, 1):
            torso.box((width * 0.28, 0.44 * s, 0.27), (sx * width * 0.3, hips_y + 0.09 + 0.24 * s, 0), "lamp")
            torso.box((width * 0.3, 0.05, 0.275), (sx * width * 0.3, hips_y + 0.2 * s, 0), "steel_light")
    elif extra == "belly":
        torso.box((width * 0.8, 0.26, 0.12), (0, hips_y + 0.22, 0.14), "Tint", bevel=0.04)
    elif extra == "toolbelt":
        torso.box((width + 0.03, 0.07, 0.28), (0, hips_y + 0.11, 0), "wood")
        torso.box((0.1, 0.14, 0.07), (width * 0.38, hips_y + 0.04, 0.12), "wood_dark")
        torso.box((0.03, 0.2, 0.03), (-width * 0.42, hips_y + 0.02, 0.1), "steel")

    head = m.part("Head", pivot=(0, neck_y, 0), parent="Torso")
    hy = neck_y + 0.15
    head.box((0.25, 0.27, 0.25), (0, hy, 0), "Skin", bevel=0.03)
    head.box((0.05, 0.05, 0.02), (-0.06, hy + 0.03, 0.127), "night")
    head.box((0.05, 0.05, 0.02), (0.06, hy + 0.03, 0.127), "night")
    head.box((0.05, 0.07, 0.05), (0, hy - 0.02, 0.14), "Skin")
    if extra == "moustache":
        head.box((0.16, 0.035, 0.03), (0, hy - 0.065, 0.13), "hair")
    if hat:
        head.box((0.27, 0.1, 0.27), (0, hy + 0.15, 0), hat, bevel=0.02)
        back = index == 1                                        # the stocky one wears it backwards
        head.box((0.2, 0.025, 0.14), (0, hy + 0.115, -0.19 if back else 0.19), hat)
    else:
        head.box((0.27, 0.09, 0.27), (0, hy + 0.14, -0.01), "hair", bevel=0.02)
        head.box((0.27, 0.16, 0.06), (0, hy + 0.06, -0.12), "hair")

    for name, sx in (("L", -1), ("R", 1)):
        x = sx * (width / 2 + 0.06)
        arm = m.part("Arm" + name, pivot=(x, shoulder_y - 0.04, 0), parent="Torso")
        arm.box((0.11, 0.3 * s, 0.11), (x, shoulder_y - 0.04 - 0.13 * s, 0), "Tint", bevel=0.02)
        elbow = shoulder_y - 0.04 - 0.28 * s
        fore = m.part("Forearm" + name, pivot=(x, elbow, 0), parent="Arm" + name)
        fore.box((0.095, 0.27 * s, 0.095), (x, elbow - 0.13 * s, 0), "Skin", bevel=0.015)
        fore.box((0.105, 0.11, 0.115), (x, elbow - 0.3 * s, 0.005), "Skin", bevel=0.02)

        lx = sx * width * 0.24
        leg = m.part("Leg" + name, pivot=(lx, hips_y - 0.05, 0), parent="Hips")
        leg.box((0.15, 0.44 * s, 0.17), (lx, hips_y - 0.05 - 0.21 * s, 0), trousers, bevel=0.02)
        knee = hips_y - 0.05 - 0.43 * s
        shin = m.part("Shin" + name, pivot=(lx, knee, 0), parent="Leg" + name)
        shin.box((0.135, knee - 0.08, 0.15), (lx, 0.08 + (knee - 0.08) / 2, 0), trousers, bevel=0.02)
        shin.box((0.15, 0.1, 0.27), (lx, 0.05, 0.045), "shoe", bevel=0.02)
    m.empty("NameTag", (0, neck_y + 0.55, 0))
    m.empty("HandR", (width / 2 + 0.06, shoulder_y - 0.04 - 0.6 * s, 0), parent="ForearmR")
    return m


def crew_0():
    return _crew(0)


def crew_1():
    return _crew(1)


def crew_2():
    return _crew(2)


def crew_3():
    return _crew(3)


def neighbor():
    """A neighbor from the waist up, for balconies and windows: the body turns at the waist, the arms at the shoulders."""
    m = Model("neighbor", flat=True)
    body = m.part("Body", pivot=(0, 0, 0))
    body.box((0.44, 0.56, 0.26), (0, 0.3, 0), "Tint", bevel=0.03)
    body.box((0.2, 0.08, 0.18), (0, 0.6, 0), "Skin")
    body.box((0.26, 0.28, 0.26), (0, 0.76, 0), "Skin", bevel=0.03)
    body.box((0.28, 0.1, 0.28), (0, 0.9, -0.01), "hair_grey", bevel=0.02)
    body.box((0.05, 0.05, 0.02), (-0.06, 0.79, 0.132), "night")
    body.box((0.05, 0.05, 0.02), (0.06, 0.79, 0.132), "night")
    for name, sx in (("ArmL", -1), ("ArmR", 1)):
        x = sx * 0.28
        arm = m.part(name, pivot=(x, 0.52, 0), parent="Body")
        arm.box((0.11, 0.32, 0.11), (x, 0.38, 0), "Tint", bevel=0.02)
        arm.box((0.095, 0.26, 0.095), (x, 0.12, 0), "Skin", bevel=0.015)
        arm.box((0.11, 0.11, 0.11), (x, -0.04, 0), "Skin", bevel=0.02)
    return m


MODELS = {"Characters": [hands, crew_0, crew_1, crew_2, crew_3, neighbor]}
