"""Renders the Power Cut Crew logo (docs/brand/source/logo-main.dc.html and logo-icon.dc.html) to PNGs with Pillow only.

The SVG paths of the source are drawn by hand (cubic Beziers sampled and stroked with round caps), the letters with the project's Bowlby One and Lalezar
fonts, each letter rotated and nudged as in the source, with the hard extruded text-shadow and the soft glow. Arabic is shaped here (presentation forms and
right-to-left order) because Pillow on this machine has no raqm. Everything is drawn at 4x and scaled down.

python tools/brand/make_logo.py            writes Assets/_Project/Art/Brand/*.png and docs/brand/*.png
"""
import math
import re
import os
import sys
import unicodedata

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FONTS = os.path.join(ROOT, "Assets", "_Project", "Art", "Fonts")
OUT_UNITY = os.path.join(ROOT, "Assets", "_Project", "Art", "Brand")
OUT_DOCS = os.path.join(ROOT, "docs", "brand")

NIGHT = (0x0F, 0x16, 0x30)
LAMP = (0xFF, 0xC9, 0x3C)
EXTRUDE = (0xC2, 0x66, 0x1A)
CREAM = (0xFF, 0xF4, 0xDC)
CABLE = (0x05, 0x07, 0x0F)
SPARK = (0xFF, 0x4D, 0x3D)
GREY_DARK = (0x1C, 0x25, 0x47)
GREY_MID = (0x3A, 0x43, 0x66)
GREY_LIGHT = (0xC9, 0xCE, 0xDD)
BULB_SHADE = (0xB3, 0x70, 0x0E)

S = 4  # supersampling


# ---------- paths ----------

def parse_path(d):
    """M / C / L absolute commands (all the source uses) -> list of polylines (each a list of points)."""
    tokens = re.findall(r"[MCL]|-?\d+(?:\.\d+)?", d)
    lines, cur, i, cmd = [], [], 0, None
    pos = (0.0, 0.0)
    while i < len(tokens):
        t = tokens[i]
        if t in ("M", "C", "L"):
            cmd = t
            i += 1
            continue
        if cmd == "M":
            if cur:
                lines.append(cur)
            pos = (float(tokens[i]), float(tokens[i + 1]))
            cur = [pos]
            i += 2
            cmd = "L"  # implicit lineto after moveto
        elif cmd == "L":
            pos = (float(tokens[i]), float(tokens[i + 1]))
            cur.append(pos)
            i += 2
        elif cmd == "C":
            p1 = (float(tokens[i]), float(tokens[i + 1]))
            p2 = (float(tokens[i + 2]), float(tokens[i + 3]))
            p3 = (float(tokens[i + 4]), float(tokens[i + 5]))
            p0 = pos
            for k in range(1, 41):
                u = k / 40
                a = (1 - u) ** 3
                b = 3 * (1 - u) ** 2 * u
                c = 3 * (1 - u) * u * u
                e = u ** 3
                cur.append((a * p0[0] + b * p1[0] + c * p2[0] + e * p3[0], a * p0[1] + b * p1[1] + c * p2[1] + e * p3[1]))
            pos = p3
            i += 6
    if cur:
        lines.append(cur)
    return lines


def stroke(draw, d, color, width, ox=0.0, oy=0.0, scale=1.0, alpha=255):
    """Stroke an SVG path with round caps and joins (at S x scale, offset ox/oy in source px)."""
    w = width * scale * S
    for line in parse_path(d):
        pts = [((x + ox) * scale * S, (y + oy) * scale * S) for x, y in line]
        if len(pts) > 1:
            draw.line(pts, fill=color + (alpha,), width=max(1, int(round(w))))
        for x, y in pts:
            r = w / 2
            draw.ellipse((x - r, y - r, x + r, y + r), fill=color + (alpha,))


def glow(img, cx, cy, r, color, peak, scale=1.0):
    """A radial gradient from `peak` alpha at the centre to 0 at r (source px)."""
    R = int(r * scale * S)
    layer = Image.new("RGBA", (2 * R, 2 * R), (0, 0, 0, 0))
    px = layer.load()
    for y in range(2 * R):
        for x in range(2 * R):
            d = math.hypot(x - R, y - R) / R
            if d < 1:
                px[x, y] = color + (int(255 * peak * (1 - d)),)
    img.alpha_composite(layer, (int(cx * scale * S) - R, int(cy * scale * S) - R))


def rounded_rect(draw, x, y, w, h, r, color, scale=1.0):
    draw.rounded_rectangle((x * scale * S, y * scale * S, (x + w) * scale * S, (y + h) * scale * S), radius=r * scale * S, fill=color + (255,))


def circle(draw, cx, cy, r, color, scale=1.0):
    draw.ellipse(((cx - r) * scale * S, (cy - r) * scale * S, (cx + r) * scale * S, (cy + r) * scale * S), fill=color + (255,))


# ---------- Arabic shaping (the logo's line only needs the basic forms) ----------

RIGHT_JOINING = set("اأإآدذرزوؤةى")


def shape_arabic(text):
    """Presentation forms + visual (left-to-right) order, for a line without digits or Latin."""
    def arabic(c):
        return "ء" <= c <= "ي"
    out = []
    for i, c in enumerate(text):
        if not arabic(c):
            out.append(c)
            continue
        prev = text[i - 1] if i > 0 else " "
        nxt = text[i + 1] if i + 1 < len(text) else " "
        joins_prev = arabic(prev) and prev not in RIGHT_JOINING
        joins_next = arabic(nxt) and c not in RIGHT_JOINING
        name = unicodedata.name(c)
        form = "MEDIAL" if joins_prev and joins_next else "FINAL" if joins_prev else "INITIAL" if joins_next else "ISOLATED"
        if form == "ISOLATED":
            out.append(c)   # the isolated form is the base letter (Lalezar has no separate isolated glyphs)
            continue
        try:
            out.append(unicodedata.lookup(f"{name} {form} FORM"))
        except KeyError:
            out.append(c)
    return "".join(reversed(out))


# ---------- letters ----------

def letters_row(spec, font, size, color, shadow, shadow_dy, gap, spacing, glow_rgba=None, scale=1.0):
    """
    A flex row of letters as in the source: spec = [(char or None for a spacer of `width`, deg, dy)]. Returns an RGBA image (S x scale) of the row with its
    shadows, and its width in source px. Rotation is about each letter's box centre (CSS transform-origin), positive degrees clockwise (CSS).
    """
    f = ImageFont.truetype(font, int(size * scale * S))
    asc, desc = f.getmetrics()
    line_h = size * scale * S
    baseline = (line_h - (asc + desc)) / 2 + asc
    widths = []
    for ch, deg, dy in spec:
        if ch is None:
            widths.append(deg * scale * S)  # spacer: deg holds its width
        else:
            widths.append(f.getlength(ch) + spacing * scale * S)
    total = sum(widths) + gap * scale * S * (len(spec) - 1)
    pad = int(30 * scale * S)
    W, H = int(total) + 2 * pad, int(line_h) + 2 * pad
    body = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    shad = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    x = pad
    for (ch, deg, dy), w in zip(spec, widths):
        if ch is not None:
            cell = Image.new("RGBA", (int(w) + 2 * pad, H), (0, 0, 0, 0))
            cs = Image.new("RGBA", cell.size, (0, 0, 0, 0))
            ImageDraw.Draw(cell).text((pad, pad + baseline + dy * scale * S), ch, font=f, fill=color + (255,), anchor="ls")
            ImageDraw.Draw(cs).text((pad, pad + baseline + dy * scale * S + shadow_dy * scale * S), ch, font=f, fill=shadow + (255,), anchor="ls")
            centre = (pad + (w - spacing * scale * S) / 2, pad + line_h / 2)
            cell = cell.rotate(-deg, resample=Image.BICUBIC, center=centre)
            cs = cs.rotate(-deg, resample=Image.BICUBIC, center=centre)
            body.alpha_composite(cell, (int(x) - pad, 0))
            shad.alpha_composite(cs, (int(x) - pad, 0))
        x += w + gap * scale * S
    row = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    if glow_rgba is not None:
        mask = body.split()[3].filter(ImageFilter.GaussianBlur(20 * scale * S))
        g = Image.new("RGBA", (W, H), glow_rgba[:3] + (0,))
        g.putalpha(mask.point(lambda a: int(a * glow_rgba[3])))
        row.alpha_composite(g)
    row.alpha_composite(shad)
    row.alpha_composite(body)
    return row, total / (scale * S), pad


def text_line(text, font, size, color, shadow, shadow_dy, scale=1.0):
    f = ImageFont.truetype(font, int(size * scale * S))
    asc, desc = f.getmetrics()
    w = f.getlength(text)
    pad = int(30 * scale * S)
    line_h = size * 1.25 * scale * S
    baseline = (line_h - (asc + desc)) / 2 + asc
    img = Image.new("RGBA", (int(w) + 2 * pad, int(line_h) + 2 * pad), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.text((pad, pad + baseline + shadow_dy * scale * S), text, font=f, fill=shadow + (255,), anchor="ls")
    d.text((pad, pad + baseline), text, font=f, fill=color + (255,), anchor="ls")
    return img, w / (scale * S), pad


# ---------- the main lockup ----------

BOWLBY = os.path.join(FONTS, "BowlbyOne-Regular.ttf")
LALEZAR = os.path.join(FONTS, "Lalezar-Regular.ttf")

POWER_CUT = [("P", -4, 0), ("O", 3, 4), ("W", -2, 0), ("E", 4, -3), ("R", -3, 2), (None, 40, 0), ("C", 3, 0), ("U", -4, 5), ("T", 6, -2)]
CREW = [("C", 3, 0), ("R", -3, 3), ("E", 4, 0), ("W", -5, 2)]

SWAG = [("M-20 34 C 250 120, 420 150, 600 128 C 780 106, 960 30, 1220 70", CABLE, 9), ("M-20 70 C 300 40, 520 96, 760 60 C 960 30, 1080 110, 1220 26", GREY_DARK, 5),
        ("M600 128 C 596 140, 604 148, 600 160", CABLE, 6)]


def main_layers(accent=LAMP, scale=1.0):
    """The lockup as separate layers on one 1200 x 675 canvas (x scale): swag cables, bulb, text (both lines and the CREW row's plug cable), spark."""
    W, H = int(1200 * scale * S), int(675 * scale * S)
    layers = {k: Image.new("RGBA", (W, H), (0, 0, 0, 0)) for k in ("swag", "bulb", "text", "spark")}
    d = ImageDraw.Draw(layers["swag"])
    for path, color, width in SWAG:
        stroke(d, path, color, width, scale=scale)
    glow(layers["bulb"], 600, 196, 70, accent, 0.55, scale)
    db = ImageDraw.Draw(layers["bulb"])
    rounded_rect(db, 588, 158, 24, 18, 3, GREY_MID, scale)
    circle(db, 600, 196, 22, accent, scale)
    stroke(db, "M592 194 L596 186 L600 196 L604 186 L608 194", BULB_SHADE, 2.5, scale=scale)

    # row 1: POWER CUT (top 236, font 124, line-height 1, letter-spacing 2, gap 2)
    row, w, pad = letters_row(POWER_CUT, BOWLBY, 124, accent, EXTRUDE, 7, 2, 2, glow_rgba=(255, 201, 60, 0.35), scale=scale)
    layers["text"].alpha_composite(row, (int((600 - w / 2) * scale * S) - pad, int(236 * scale * S) - pad))
    # row 2: plug cable, CREW, snapped cable (top 236 + 124 + 6 + 4 = 370, height 96, items centred, gaps 10)
    crew, cw, cpad = letters_row(CREW, BOWLBY, 96, CREAM, CABLE, 6, 2, 0, scale=scale)
    total = 230 + 10 + cw + 10 + 230
    left = 600 - total / 2
    top = 370
    dt = ImageDraw.Draw(layers["text"])
    ox, oy = left, top + 8
    stroke(dt, "M0 40 C 40 10, 70 70, 110 40 C 135 22, 150 40, 168 40", CABLE, 10, ox, oy, scale)
    rounded_rect(dt, ox + 166, oy + 22, 40, 36, 7, CREAM, scale)
    rounded_rect(dt, ox + 206, oy + 28, 18, 6, 2, GREY_LIGHT, scale)
    rounded_rect(dt, ox + 206, oy + 46, 18, 6, 2, GREY_LIGHT, scale)
    layers["text"].alpha_composite(crew, (int((left + 240) * scale * S) - cpad, int(top * scale * S) - cpad))
    ox = left + 240 + cw + 10
    stroke(dt, "M8 40 C 50 70, 80 8, 125 38 C 150 54, 160 44, 172 42", CABLE, 10, ox, oy, scale)
    stroke(dt, "M172 42 L184 34 M172 42 L186 46 M172 42 L182 52", EXTRUDE, 3, ox, oy, scale)
    ds = ImageDraw.Draw(layers["spark"])
    stroke(ds, "M196 18 L206 36 L198 38 L212 60", SPARK, 5, ox, oy, scale)
    stroke(ds, "M214 28 L224 22 M216 44 L228 46", SPARK, 4, ox, oy, scale)
    # row 3: the Arabic name (top 370 + 96 + 6 + 6 = 478, Lalezar 76, line-height 1.25)
    ar, aw, apad = text_line(shape_arabic("شباب الموتور"), LALEZAR, 76, accent, EXTRUDE, 5, scale)
    layers["text"].alpha_composite(ar, (int((600 - aw / 2) * scale * S) - apad, int(478 * scale * S) - apad))
    return layers


def flatten(layers, order=("swag", "bulb", "text", "spark"), background=None):
    first = layers[order[0]]
    out = Image.new("RGBA", first.size, background + (255,) if background else (0, 0, 0, 0))
    for k in order:
        out.alpha_composite(layers[k])
    return out


def down(img, width):
    return img.resize((width, round(img.height * width / img.width)), Image.LANCZOS)


# ---------- the icon ----------

def icon(accent=LAMP, size=512):
    scale = size / 512
    W = int(512 * scale * S)
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    mask = Image.new("L", (W, W), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, W - 1), radius=104 * scale * S, fill=255)
    bg = Image.new("RGBA", (W, W), NIGHT + (255,))
    img.paste(bg, (0, 0), mask)
    d = ImageDraw.Draw(img)
    stroke(d, "M-10 118 C 90 200, 170 230, 236 196 C 300 160, 330 230, 280 250 C 230 270, 196 214, 250 182 C 300 152, 360 150, 418 116", CABLE, 22, scale=scale)
    stroke(d, "M418 116 L438 102 M418 116 L442 120 M418 116 L434 136", EXTRUDE, 6, scale=scale)
    stroke(d, "M452 64 L468 96 L454 100 L476 140", SPARK, 9, scale=scale)
    stroke(d, "M480 84 L496 74 M484 112 L502 116", SPARK, 7, scale=scale)
    stroke(d, "M262 256 C 256 276, 268 290, 262 310", CABLE, 12, scale=scale)
    glow(img, 262, 378, 120, accent, 0.6, scale)
    d = ImageDraw.Draw(img)
    rounded_rect(d, 238, 302, 48, 34, 6, GREY_MID, scale)
    circle(d, 262, 380, 50, accent, scale)
    stroke(d, "M244 378 L252 360 L262 382 L272 360 L280 378", BULB_SHADE, 5, scale=scale)
    # the rounded corners clip everything (overflow: hidden)
    out = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    out.paste(img, (0, 0), mask)
    return out


def main():
    os.makedirs(OUT_UNITY, exist_ok=True)
    os.makedirs(OUT_DOCS, exist_ok=True)
    layers = main_layers()
    full = flatten(layers)
    down(full, 2048).save(os.path.join(OUT_UNITY, "logo_main.png"))
    for k in ("swag", "bulb", "text", "spark"):
        down(layers[k], 2048).save(os.path.join(OUT_UNITY, f"logo_layer_{k}.png"))
    on_night = flatten(layers, background=NIGHT)
    down(on_night, 1200).save(os.path.join(OUT_DOCS, "logo_main_render.png"))
    ic = icon()
    big = down(ic, 512)
    big.save(os.path.join(OUT_UNITY, "logo_icon.png"))
    big.save(os.path.join(OUT_DOCS, "logo_icon_render.png"))
    for px in (64, 32):
        down(ic, px).save(os.path.join(OUT_UNITY, f"logo_icon_{px}.png"))
    # a sheet to look at: the lockup, the icon and its small sizes side by side
    sheet = Image.new("RGBA", (1200 + 40 + 512, 675), NIGHT + (255,))
    sheet.alpha_composite(down(on_night, 1200), (0, 0))
    sheet.alpha_composite(big, (1240, 0))
    sheet.alpha_composite(down(ic, 64), (1240, 540))
    sheet.alpha_composite(down(ic, 32), (1320, 556))
    sheet.save(os.path.join(OUT_DOCS, "logo_sheet.png"))
    print("logo written:", OUT_UNITY)


if __name__ == "__main__":
    sys.exit(main())
