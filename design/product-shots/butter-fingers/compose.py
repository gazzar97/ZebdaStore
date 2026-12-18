# Composes three product-card images from cutout.png (run cutout.py first).
# Colours are Zebda design tokens only (design/tokens.json).
# Run:  py design/product-shots/butter-fingers/compose.py
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).parent
S = 1080  # square product image, 1:1 like the app's product cards
SS = 2    # supersample for smooth vector shapes

T = {  # design/tokens.json -> color.*
    "brand": "#F2B705",
    "primary": "#775A0B",
    "primaryContainer": "#FFDF9D",
    "onPrimaryContainer": "#5B4300",
    "primaryFixedDim": "#E9C16C",
    "onPrimaryFixed": "#251A00",
    "surface": "#FFF8F2",
    "surfaceContainerLowest": "#FFFFFF",
    "surfaceContainerLow": "#FCF2E5",
    "surfaceContainer": "#F6ECDF",
    "surfaceContainerHigh": "#F1E7D9",
    "surfaceDim": "#E2D9CC",
    "inverseSurface": "#353027",
    "inversePrimary": "#E9C16C",
    "secondaryContainer": "#F5E0BB",
    "tertiary": "#4A6547",
    "tertiaryContainer": "#CCEBC4",
}


def rgb(name):
    h = T[name].lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def radial(size, inner, outer, center=(0.5, 0.5), radius=0.75, power=1.4):
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.hypot(xx / w - center[0], yy / h - center[1]) / radius
    t = np.clip(d, 0, 1) ** power
    a, b = np.array(inner, float), np.array(outer, float)
    out = a * (1 - t[..., None]) + b * t[..., None]
    return Image.fromarray(out.astype(np.uint8), "RGB").convert("RGBA")


def grain(img, amount=4, seed=1):
    rng = np.random.default_rng(seed)
    a = np.asarray(img).astype(np.int16)
    n = rng.normal(0, amount, a.shape[:2])[..., None]
    a[..., :3] = np.clip(a[..., :3] + n, 0, 255)
    return Image.fromarray(a.astype(np.uint8), "RGBA")


def product(height, angle=0):
    p = Image.open(HERE / "cutout.png").convert("RGBA")
    p = p.resize((round(p.width * height / p.height), height), Image.LANCZOS)
    if angle:
        p = p.rotate(angle, resample=Image.BICUBIC, expand=True)
    return p


def shadow_from(p, color, blur, opacity):
    a = p.getchannel("A").point(lambda v: v * opacity)
    sh = Image.new("RGBA", p.size, color + (0,))
    sh.putalpha(a)
    pad = blur * 3
    big = Image.new("RGBA", (p.width + pad * 2, p.height + pad * 2), color + (0,))
    big.alpha_composite(sh, (pad, pad))
    return big.filter(ImageFilter.GaussianBlur(blur)), pad


def ellipse_layer(box, color, opacity, blur):
    L = Image.new("RGBA", (S, S), color + (0,))
    d = ImageDraw.Draw(L)
    d.ellipse(box, fill=color + (round(255 * opacity),))
    return L.filter(ImageFilter.GaussianBlur(blur))


def reflection(p, opacity=0.18, fade=0.35):
    r = p.transpose(Image.FLIP_TOP_BOTTOM)
    h = r.height
    grad = np.clip(1 - np.arange(h) / (h * fade), 0, 1) * opacity
    a = np.asarray(r.getchannel("A")).astype(float) * grad[:, None]
    r.putalpha(Image.fromarray(a.astype(np.uint8)))
    return r


def place(canvas, p, cx, bottom):
    x, y = round(cx - p.width / 2), round(bottom - p.height)
    canvas.alpha_composite(p, (x, y))
    return x, y


# ------------------------------------------------------------------ 1. Clean studio
def studio():
    c = radial((S, S), rgb("surfaceContainerLowest"), rgb("surfaceContainerHigh"),
               center=(0.5, 0.38), radius=0.85, power=1.6)
    # soft horizon: floor slightly darker than wall
    floor = Image.new("RGBA", (S, S), rgb("surfaceContainer") + (0,))
    fa = np.zeros((S, S)); horizon = 800
    fa[horizon:] = np.linspace(0.0, 0.55, S - horizon)[:, None]
    floor.putalpha(Image.fromarray((fa * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(30)))
    c.alpha_composite(floor)

    p = product(760)
    bottom, cx = 905, S // 2
    c.alpha_composite(ellipse_layer((cx - 290, bottom - 60, cx + 290, bottom + 0), rgb("onPrimaryFixed"), 0.20, 26))
    c.alpha_composite(ellipse_layer((cx - 200, bottom - 34, cx + 200, bottom - 12), rgb("onPrimaryFixed"), 0.30, 10))
    r = reflection(p, 0.09, 0.25)
    c.alpha_composite(r, (round(cx - r.width / 2), bottom - 26))
    place(c, p, cx, bottom)
    return grain(c, 2.5)


# ------------------------------------------------------------------ 2. Butter sunshine (brand pop)
def sunshine():
    c = radial((S, S), rgb("primaryContainer"), rgb("brand"), center=(0.5, 0.5), radius=0.7, power=0.9)

    # sunburst rays
    big = S * SS
    rays = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(rays)
    cx = cy = big / 2
    n = 24
    for i in range(n):
        if i % 2:
            continue
        a0 = 2 * math.pi * i / n
        a1 = 2 * math.pi * (i + 1) / n
        R = big
        d.polygon([(cx, cy), (cx + R * math.cos(a0), cy + R * math.sin(a0)),
                   (cx + R * math.cos(a1), cy + R * math.sin(a1))], fill=rgb("surface") + (46,))
    rays = rays.resize((S, S), Image.LANCZOS).rotate(4, resample=Image.BICUBIC)
    c.alpha_composite(rays)

    # cream disc + dashed ring behind the bag
    disc = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(disc)
    r = 390 * SS
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=rgb("surface") + (255,))
    r2 = 425 * SS
    for i in range(72):
        a0, a1 = 360 * i / 72, 360 * i / 72 + 2.6
        d.arc((cx - r2, cy - r2, cx + r2, cy + r2), a0, a1, fill=rgb("surface") + (255,), width=6 * SS)
    disc = disc.resize((S, S), Image.LANCZOS)
    sh, pad = shadow_from(disc, rgb("onPrimaryContainer"), 22, 0.35)
    c.alpha_composite(sh, (-pad, -pad + 14))
    c.alpha_composite(disc)

    # floating butter pats + sparkles
    deco = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    d = ImageDraw.Draw(deco)

    def pat(x, y, w, h, rot):
        L = Image.new("RGBA", (w * SS + 40, h * SS + 40), (0, 0, 0, 0))
        dd = ImageDraw.Draw(L)
        dd.rounded_rectangle((20, 20, 20 + w * SS, 20 + h * SS), radius=h * SS // 2.2,
                             fill=rgb("primaryContainer") + (255,), outline=rgb("primaryFixedDim") + (255,), width=3 * SS)
        dd.rounded_rectangle((20 + 10 * SS, 20 + 6 * SS, 20 + w * SS * 0.55, 20 + 12 * SS),
                             radius=4 * SS, fill=rgb("surfaceContainerLowest") + (200,))
        L = L.rotate(rot, resample=Image.BICUBIC, expand=True)
        deco.alpha_composite(L, (x * SS - L.width // 2, y * SS - L.height // 2))

    def sparkle(x, y, s, col):
        x, y, s = x * SS, y * SS, s * SS
        w = s * 0.22
        d.polygon([(x, y - s), (x + w, y - w), (x + s, y), (x + w, y + w),
                   (x, y + s), (x - w, y + w), (x - s, y), (x - w, y - w)], fill=col + (255,))

    pat(150, 210, 120, 58, 24)
    pat(935, 850, 130, 62, -18)
    pat(905, 215, 90, 44, -35)
    pat(165, 880, 96, 46, 12)
    sparkle(250, 120, 26, rgb("surface"))
    sparkle(860, 110, 18, rgb("onPrimaryContainer"))
    sparkle(980, 520, 24, rgb("surface"))
    sparkle(90, 560, 20, rgb("onPrimaryContainer"))
    sparkle(820, 980, 16, rgb("surface"))
    sparkle(300, 990, 22, rgb("surface"))
    deco = deco.resize((S, S), Image.LANCZOS)
    dsh, pad = shadow_from(deco, rgb("onPrimaryContainer"), 8, 0.3)
    c.alpha_composite(dsh, (-pad + 4, -pad + 8))
    c.alpha_composite(deco)

    p = product(700, angle=-6)
    sh, pad = shadow_from(p, rgb("onPrimaryContainer"), 18, 0.35)
    x, y = round(S / 2 - p.width / 2), round(S / 2 - p.height / 2) + 10
    c.alpha_composite(sh, (x - pad + 18, y - pad + 22))
    c.alpha_composite(p, (x, y))
    return grain(c, 2)


# ------------------------------------------------------------------ 3. Golden hour (premium dark)
def golden():
    c = radial((S, S), rgb("inverseSurface"), rgb("onPrimaryFixed"), center=(0.5, 0.42), radius=0.8, power=1.1)

    # warm spotlight cone from above
    cone = Image.new("RGBA", (S, S), rgb("primaryFixedDim") + (0,))
    d = ImageDraw.Draw(cone)
    d.polygon([(S * 0.42, -20), (S * 0.58, -20), (S * 0.86, S * 0.9), (S * 0.14, S * 0.9)],
              fill=rgb("primaryFixedDim") + (34,))
    c.alpha_composite(cone.filter(ImageFilter.GaussianBlur(60)))

    # glow halo behind the bag
    c.alpha_composite(ellipse_layer((S / 2 - 330, 170, S / 2 + 330, 900), rgb("brand"), 0.32, 120))

    # bokeh
    rnd = random.Random(7)
    bok = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(bok)
    for _ in range(26):
        x, y = rnd.uniform(0, S), rnd.uniform(0, S * 0.75)
        if abs(x - S / 2) < 250 and 150 < y < 800:
            continue
        r = rnd.uniform(8, 38)
        col = rgb(rnd.choice(["brand", "inversePrimary", "primaryContainer"]))
        d.ellipse((x - r, y - r, x + r, y + r), fill=col + (rnd.randint(30, 90),))
    c.alpha_composite(bok.filter(ImageFilter.GaussianBlur(5)))

    # glossy floor
    floor = Image.new("RGBA", (S, S), rgb("onPrimaryFixed") + (0,))
    fa = np.zeros((S, S)); horizon = 870
    fa[horizon:] = 0.6
    floor.putalpha(Image.fromarray((fa * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(8)))
    c.alpha_composite(floor)

    p = product(740)
    bottom, cx = 900, S // 2
    # rim light: blurred silhouette in gold behind the bag
    rim, pad = shadow_from(p, rgb("inversePrimary"), 26, 0.3)
    c.alpha_composite(rim, (round(cx - p.width / 2) - pad, bottom - p.height - pad))
    c.alpha_composite(ellipse_layer((cx - 260, bottom - 26, cx + 260, bottom + 22), (0, 0, 0), 0.55, 16))
    r = reflection(p, 0.13, 0.3)
    c.alpha_composite(r, (round(cx - r.width / 2), bottom - 6))
    # warm light falling on the bag (screen-ish lift)
    lit = p.copy()
    la = np.asarray(lit).astype(float)
    la[..., :3] = np.clip(la[..., :3] * np.array([1.04, 1.0, 0.9]), 0, 255)
    lit = Image.fromarray(la.astype(np.uint8), "RGBA")
    place(c, lit, cx, bottom)

    # vignette
    v = np.hypot(*(np.mgrid[0:S, 0:S] / S - 0.5)) / 0.71
    va = (np.clip(v - 0.45, 0, 1) / 0.55) ** 1.5 * 0.65
    vig = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    vig.putalpha(Image.fromarray((va * 255).astype(np.uint8)))
    c.alpha_composite(vig)
    return grain(c, 3.5)


if __name__ == "__main__":
    out = HERE / "out"
    out.mkdir(exist_ok=True)
    for name, fn in [("1-clean-studio", studio), ("2-butter-sunshine", sunshine), ("3-golden-hour", golden)]:
        img = fn().convert("RGB")
        img.save(out / f"{name}.png", optimize=True)
        img.save(out / f"{name}.webp", quality=88, method=6)
        print("wrote", name)
