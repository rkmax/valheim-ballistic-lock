"""Draws package/thunderstore/icon.png (256x256, the size Thunderstore asks for)."""
import math
from pathlib import Path

from PIL import Image, ImageDraw

S, K = 256, 4  # drawn at 4x and scaled down, for smooth edges
INK = (10, 12, 16, 255)
img = Image.new("RGBA", (S * K, S * K), (38, 44, 52, 255))
d = ImageDraw.Draw(img)


def xy(pts):
    return [(x * K, y * K) for x, y in pts]


def stroke(pts, color, w, border=10):
    """Bright line over a dark border, with round ends."""
    for c, width in ((INK, w + border), (color, w)):
        d.line(xy(pts), fill=c, width=round(width * K), joint="curve")
        for x, y in (pts[0], pts[-1]):
            r = width / 2
            d.ellipse(xy([(x - r, y - r), (x + r, y + r)]), fill=c)


def disc(cx, cy, rx, color, ry=None):
    ry = rx if ry is None else ry
    d.ellipse(xy([(cx - rx, cy - ry), (cx + rx, cy + ry)]), fill=color, outline=INK, width=5 * K)


def ring(cx, cy, rx, color, w, ry=None, start=0, end=360):
    """Ring of width w centred on the radius, over a dark border."""
    ry = rx if ry is None else ry
    for c, width in ((INK, w + 10), (color, w)):
        ax, ay = rx + width / 2, ry + width / 2
        d.arc(xy([(cx - ax, cy - ay), (cx + ax, cy + ay)]), start, end, fill=c, width=round(width * K))


# map grid
for i in range(0, S, 32):
    d.line(xy([(i, 0), (i, S)]), fill=(52, 60, 70, 255), width=2 * K)
    d.line(xy([(0, i), (S, i)]), fill=(52, 60, 70, 255), width=2 * K)

RED = (232, 76, 61, 255)
WHITE = (236, 239, 244, 255)
tx, ty, r = 178, 152, 46

# shot arc: dashes along a curve from the shooter, stopping at the reticle
p0, p1, p2 = (30, 226), (86, 0), (tx, ty)
arc = []
for i in range(61):
    t = i / 60
    x = (1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0]
    y = (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]
    if math.hypot(x - tx, y - ty) < r + 14:
        break
    arc.append((x, y))
for i in range(0, len(arc) - 4, 8):
    stroke(arc[i:i + 5], WHITE, 11)

# lock reticle: ring, four ticks, centre dot
ring(tx, ty, r, RED, 12)
for a in (0, 90, 180, 270):
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    stroke([(tx + c * (r - 18), ty + s * (r - 18)), (tx + c * (r + 22), ty + s * (r + 22))], RED, 10)
disc(tx, ty, 9, RED)

out = Path(__file__).resolve().parent.parent / "package" / "thunderstore" / "icon.png"
out.parent.mkdir(parents=True, exist_ok=True)
img.resize((S, S), Image.LANCZOS).save(out)
print(out)
