"""Particle sprites for Power Cut Crew (ours: no license, no attribution). Stand-ins for the Kenney Particle Pack.

    python tools/vfx/sprites.py            # writes Assets/_Project/Art/Textures/Vfx/*.png (64 x 64 RGBA, white, alpha is the shape)

The game tints them, so every sprite is white with its shape in the alpha channel. numpy only; the PNG writer is the standard library.
"""
import os
import struct
import sys
import zlib

import numpy as np

SIZE = 64


def grid():
    a = (np.arange(SIZE) + 0.5) / SIZE * 2 - 1
    x, y = np.meshgrid(a, -a)
    return x, y, np.sqrt(x * x + y * y)


def soft_circle():
    _, _, r = grid()
    return np.clip(1 - r, 0, 1) ** 2


def glow():
    """A lamp halo: a small hot core and a long soft falloff."""
    _, _, r = grid()
    return np.clip(np.exp(-(r * 3.2) ** 2) * 0.9 + np.clip(1 - r, 0, 1) ** 3 * 0.45, 0, 1)


def smoke():
    """A lumpy puff: a soft disc broken up by a few blobs."""
    x, y, r = grid()
    rng = np.random.default_rng(7)
    a = np.clip(1 - r * 1.15, 0, 1) ** 1.5
    for _ in range(9):
        cx, cy, s = rng.uniform(-0.45, 0.45), rng.uniform(-0.45, 0.45), rng.uniform(0.25, 0.45)
        a += 0.35 * np.exp(-(((x - cx) ** 2 + (y - cy) ** 2) / (s * s)))
    edge = np.clip((1 - r) * 4, 0, 1)
    return np.clip(a * 0.75, 0, 1) * edge


def spark():
    """A four-point star: a bright dot with thin streaks."""
    x, y, r = grid()
    streak = np.exp(-(np.abs(x) * 14)) * np.clip(1 - np.abs(y), 0, 1) ** 2 + np.exp(-(np.abs(y) * 14)) * np.clip(1 - np.abs(x), 0, 1) ** 2
    return np.clip(streak * 0.8 + np.exp(-(r * 5) ** 2), 0, 1)


def drip():
    """A teardrop, point up."""
    x, y, _ = grid()
    yy = y + 0.25
    body = np.clip(1 - np.sqrt(x * x + yy * yy) / 0.5, 0, 1)
    tail = np.clip(1 - np.abs(x) / np.clip(0.42 - (y + 0.2) * 0.42, 0.001, 1), 0, 1) * ((y > -0.2) & (y < 0.8))
    return np.clip(np.maximum(body, tail * 0.9) * 2.2, 0, 1)


def coin():
    """A disc with a rim and a bar in the middle."""
    x, y, r = grid()
    disc = np.clip((0.86 - r) * 14, 0, 1)
    rim = np.clip((0.86 - r) * 14, 0, 1) * np.clip((r - 0.66) * 14, 0, 1)
    bar = (np.abs(x) < 0.09) & (np.abs(y) < 0.4)
    return np.clip(disc * 0.72 + rim * 0.28 + bar * 0.28, 0, 1)


def flame():
    """A flame tongue: wide at the bottom, a soft point at the top."""
    x, y, _ = grid()
    width = np.clip(0.55 * (1 - (y + 1) / 2) ** 0.7 + 0.05, 0.02, 1)
    a = np.clip(1 - np.abs(x) / width, 0, 1) ** 1.3
    base = np.clip((y + 1) * 3.5, 0, 1)
    return np.clip(a * base * 1.2, 0, 1)


def arc():
    """A jagged electric arc from left to right."""
    x, y, _ = grid()
    rng = np.random.default_rng(3)
    knots = np.concatenate([[0], rng.uniform(-0.45, 0.45, 7), [0]])
    path = np.interp((x[0] + 1) / 2 * 8, np.arange(9), knots)
    d = np.abs(y - path[None, :])
    return np.clip(np.exp(-(d * 16)) + np.exp(-(d * 5)) * 0.35, 0, 1) * np.clip((1 - np.abs(x)) * 6, 0, 1)


SPRITES = {"soft_circle": soft_circle, "glow": glow, "smoke": smoke, "spark": spark, "drip": drip, "coin": coin, "flame": flame, "arc": arc}


def write_png(path, alpha):
    a = np.clip(alpha * 255 + 0.5, 0, 255).astype(np.uint8)
    rgba = np.dstack([np.full_like(a, 255)] * 3 + [a])
    raw = b"".join(b"\x00" + row.tobytes() for row in rgba)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 6, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)


def main():
    out = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Art", "Textures", "Vfx")
    for name, make in SPRITES.items():
        alpha = make()
        # the smallest check that fails when a shape breaks: something is drawn, it fades out before the border, nothing is out of range
        assert alpha.shape == (SIZE, SIZE) and np.all(np.isfinite(alpha)), name
        assert alpha.max() > 0.6 and alpha.mean() > 0.01, f"{name}: nothing drawn"
        border = max(alpha[0].max(), alpha[-1].max(), alpha[:, 0].max(), alpha[:, -1].max())
        assert border < 0.12 or name in ("flame", "arc"), f"{name}: touches the border ({border:.2f})"
        write_png(os.path.join(out, name + ".png"), alpha)
    print(f"wrote {len(SPRITES)} sprites into {os.path.abspath(out)}")


if __name__ == "__main__":
    sys.exit(main())
