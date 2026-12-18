# Cuts the butter-fingers bag out of the red studio backdrop.
# The bag is clear plastic, so the red shows through it: we model each pixel as
#   P = a*F + (1-a)*B   (B = red backdrop, fitted as a smooth 2-D field)
# and solve for alpha + un-premultiplied foreground, which keeps the plastic as a
# soft translucent sheen instead of a red-tinted film.
# Run:  py design/product-shots/butter-fingers/cutout.py
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).parent
src = np.asarray(Image.open(HERE / "source.jpg").convert("RGB")).astype(np.float64)
H, W, _ = src.shape
yy, xx = np.mgrid[0:H, 0:W]

# bag bounding box (generous) -- everything outside is pure backdrop
BX0, BY0, BX1, BY1 = 120, 150, 665, 860
outside = ~((xx > BX0) & (xx < BX1) & (yy > BY0) & (yy < BY1))
fitmask = outside & (xx < 770)  # ignore the dark prop at the far right edge

# fit backdrop: 2-D cubic polynomial per channel
def basis(x, y):
    x = x / W; y = y / H
    return np.stack([np.ones_like(x), x, y, x*x, x*y, y*y, x**3, x*x*y, x*y*y, y**3], -1)

A = basis(xx[fitmask], yy[fitmask])
bg = np.zeros_like(src)
Ball = basis(xx.ravel().astype(float), yy.ravel().astype(float))
for c in range(3):
    coef, *_ = np.linalg.lstsq(A, src[..., c][fitmask], rcond=None)
    bg[..., c] = (Ball @ coef).reshape(H, W)

# "redness" key: backdrop is strongly red-dominant, product/plastic is not
def key(img):
    return img[..., 0] - np.maximum(img[..., 1], img[..., 2]) * 0.98

k = key(src)
kb = np.maximum(key(bg), 1.0)
alpha = 1.0 - np.clip(k / kb, 0, 1)
# soften: plastic film over red reads as faint white sheen -> keep it translucent
alpha = np.clip((alpha - 0.06) / 0.94, 0, 1)

# hard zero outside the bag box with a feathered margin
m = Image.fromarray(((~outside) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))
alpha *= np.asarray(m) / 255.0

# un-premultiply foreground colour
a3 = np.maximum(alpha[..., None], 1e-3)
fg = (src - (1 - alpha[..., None]) * bg) / a3
fg = np.clip(fg, 0, 255)
# spill suppression: red can't exceed the max of the other channels by much
spill = fg[..., 0] - np.maximum(fg[..., 1], fg[..., 2])
low = alpha < 0.6
fg[..., 0] = np.where(low & (spill > 20), np.maximum(fg[..., 1], fg[..., 2]) + 20, fg[..., 0])

# the butter itself is opaque: protect yellow pixels from the key so they keep
# their real colour (un-premultiplying them would strip the red and turn them green)
butter_box = (xx > 215) & (xx < 575) & (yy > 370) & (yy < 835)
seed = (k < 70) & (src[..., 1] > 130) & butter_box
pm = Image.fromarray((seed * 255).astype(np.uint8))
pm = pm.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.MaxFilter(5))      # open: drop glare speckle
pm = pm.filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))    # close: fill butter texture
pm = pm.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(2))
prod = np.asarray(pm) / 255.0
LUM = np.array([0.3, 0.59, 0.11])

# butter: original pixels, red bounce pulled out, a touch more saturation
butter = src.copy()
butter[..., 0] -= np.clip(butter[..., 0] - butter[..., 1] - 18, 0, None) * 0.6
bl = (butter @ LUM)[..., None]
butter = np.clip(bl + (butter - bl) * 1.2, 0, 255)
butter[..., 0] = np.minimum(butter[..., 0], butter[..., 1] + 30)   # no pink fringe at butter edges
butter[..., 2] = np.minimum(butter[..., 2], butter[..., 1] - 25)

# gaps between the fingers: shadowed butter tone, nearly opaque
hull = Image.fromarray((prod * 255).astype(np.uint8))
hull = hull.filter(ImageFilter.MaxFilter(31)).filter(ImageFilter.MinFilter(31)).filter(ImageFilter.MinFilter(7)).filter(ImageFilter.GaussianBlur(2))
hull = np.asarray(hull) / 255.0
srcl = (src @ LUM)[..., None]
gap_col = np.clip(np.array([196, 160, 92]) * (srcl / 170.0), 0, 255)
gap = np.clip(hull - prod, 0, 1)
hull = np.maximum(hull, prod)

# clear plastic: faint neutral film + bright glints/seams (where the photo is lighter than the backdrop)
bagmask = Image.fromarray(((alpha > 0.08) * 255).astype(np.uint8))
bagmask = bagmask.filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))   # close holes
bagmask = bagmask.filter(ImageFilter.MinFilter(7)).filter(ImageFilter.MaxFilter(7))     # drop specks
bagmask = bagmask.filter(ImageFilter.GaussianBlur(7)).point(lambda v: 255 if v > 128 else 0)  # smooth contour
bagmask = bagmask.filter(ImageFilter.GaussianBlur(1.2))
bagmask = np.asarray(bagmask) / 255.0 * (np.asarray(m) / 255.0)
excess = (src @ LUM) - (bg @ LUM)
gl = np.clip((excess - 26) / 30, 0, 1)
plastic_a = bagmask * (0.16 + 0.74 * gl)
plastic_col = np.array([226, 226, 230]) * (1 - gl[..., None]) + np.array([252, 251, 248]) * gl[..., None]

# layer: plastic film, then gap shadow, then butter (premultiplied "over")
def over(c_top, a_top, c_bot, a_bot):
    a = a_top + a_bot * (1 - a_top)
    c = (c_top * a_top[..., None] + c_bot * (a_bot * (1 - a_top))[..., None]) / np.maximum(a, 1e-4)[..., None]
    return c, a
# plastic edges refract: a soft grey rim makes the clear bag readable on light backgrounds
er = Image.fromarray((bagmask * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(9)).filter(ImageFilter.GaussianBlur(3))
rim = np.clip(bagmask - np.asarray(er) / 255.0, 0, 1)
fg, alpha = over(np.broadcast_to(np.array([150., 148., 145.]), src.shape), rim * 0.4, plastic_col, plastic_a)
fg, alpha = over(gap_col, 0.92 * gap, fg, alpha)
fg, alpha = over(butter, prod, fg, alpha)
alpha = np.clip(alpha, 0, 1)

alpha = np.where(alpha < 0.04, 0, alpha)
out = np.dstack([np.clip(fg, 0, 255), alpha * 255]).astype(np.uint8)
img = Image.fromarray(out, "RGBA")
img = img.crop(img.getbbox())
img.save(HERE / "cutout.png")
print("cutout", img.size)
