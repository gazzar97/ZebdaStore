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
outside &= xx < 770  # ignore the dark prop at the far right edge

# fit backdrop: 2-D cubic polynomial per channel
def basis(x, y):
    x = x / W; y = y / H
    return np.stack([np.ones_like(x), x, y, x*x, x*y, y*y, x**3, x*x*y, x*y*y, y**3], -1)

A = basis(xx[outside], yy[outside])
bg = np.zeros_like(src)
Ball = basis(xx.ravel().astype(float), yy.ravel().astype(float))
for c in range(3):
    coef, *_ = np.linalg.lstsq(A, src[..., c][outside], rcond=None)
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
yellow = src[..., 1] - src[..., 2]
prod = np.clip((yellow - 30) / 30, 0, 1) * np.clip((src[..., 1] - 110) / 40, 0, 1)
prod = np.asarray(Image.fromarray((prod * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))) / 255.0
prod *= np.asarray(m) / 255.0
alpha = np.maximum(alpha, prod)
fg = fg * (1 - prod[..., None]) + src * prod[..., None]
# remove the red bounce light from the butter: pull it to a warm butter tone
fg[..., 0] = fg[..., 0] - prod * np.clip(fg[..., 0] - fg[..., 1] - 18, 0, None) * 0.6

alpha = np.where(alpha < 0.04, 0, alpha)
out = np.dstack([fg, alpha * 255]).astype(np.uint8)
img = Image.fromarray(out, "RGBA")
img = img.crop(img.getbbox())
img.save(HERE / "cutout.png")
print("cutout", img.size)
