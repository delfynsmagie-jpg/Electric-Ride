"""Builds the game's logo files from the artwork in tools/art_src/logo_source.png.

The source is drawn on black. The badge (ring, text plate, lightning bolts) is cut out from
its bright outline: everything it encloses stays opaque, black outlines included, and the
glow around it turns into transparency (black -> clear, the light kept). Outputs:

  Assets/Resources/ElectricRide/Art/logo_electric_ride.png  1024 px, transparent (loading screen, splash)
  Assets/Art/Icon/AppIcon.png              1024 px, logo on the dark badge colour (legacy icon, Windows)
  Assets/Art/Icon/AppIconBackground.png    1024 px, Android adaptive icon background
  Assets/Art/Icon/AppIconForeground.png    1024 px, Android adaptive icon foreground (transparent)
  Assets/Art/Icon/AppIconRound.png         1024 px, round icon (transparent outside the circle)

usage: python3 tools/make_logo.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "tools", "art_src", "logo_source.png")
ART = os.path.join(ROOT, "Assets", "Resources", "ElectricRide", "Art")
ICON = os.path.join(ROOT, "Assets", "Art", "Icon")

BRIGHT = 85        # the outline that closes the badge is brighter than this
GLOW_FLOOR = 4     # the black of the background (JPEG-like noise below it)


def cut_out(rgb):
    """RGB on black -> straight (not premultiplied) RGBA."""
    mx = rgb.max(axis=2)
    bright = mx > BRIGHT
    yy, xx = np.mgrid[-5:6, -5:6]
    disk = (xx * xx + yy * yy) <= 25
    inside = ndi.binary_fill_holes(ndi.binary_closing(bright, structure=disk))
    # outside the badge: the light is the opacity (glow over black)
    alpha = np.clip((mx - GLOW_FLOOR) / (BRIGHT - GLOW_FLOOR), 0.0, 1.0)
    alpha[inside] = 1.0
    # a soft 1 px edge on the silhouette
    edge = ndi.gaussian_filter(inside.astype(np.float32), 0.7)
    alpha = np.maximum(alpha, np.clip(edge * 1.6 - 0.3, 0, 1) * (mx > GLOW_FLOOR))
    col = rgb.copy()
    out = ~inside & (alpha > 0)
    col[out] = np.clip(rgb[out] / alpha[out, None], 0, 255)
    return np.dstack([col, alpha * 255.0])


def resize_rgba(rgba, size):
    """Resizes with premultiplied alpha, so no dark fringe appears on the edges."""
    a = rgba[..., 3:4] / 255.0
    pre = np.dstack([rgba[..., :3] * a, rgba[..., 3:4]]).astype(np.float32)
    chans = [np.array(Image.fromarray(pre[..., i]).resize((size, size), Image.LANCZOS)) for i in range(4)]
    pre = np.dstack(chans)
    a = np.clip(pre[..., 3:4] / 255.0, 0, 1)
    rgb = np.where(a > 1e-4, pre[..., :3] / np.maximum(a, 1e-4), 0)
    return np.dstack([np.clip(rgb, 0, 255), np.clip(pre[..., 3:4], 0, 255)])


def place(rgba, canvas, scale):
    """Centres the logo at scale (fraction of the canvas width) on a transparent canvas."""
    s = int(round(canvas * scale))
    small = resize_rgba(rgba, s)
    out = np.zeros((canvas, canvas, 4), np.float32)
    o = (canvas - s) // 2
    if o >= 0:
        out[o:o + s, o:o + s] = small
    else:
        out = small[-o:-o + canvas, -o:-o + canvas]
    return out


def over(fg, bg):
    a = fg[..., 3:4] / 255.0
    rgb = fg[..., :3] * a + bg[..., :3] * (1 - a)
    alpha = np.maximum(fg[..., 3:4], bg[..., 3:4])
    return np.dstack([rgb, alpha])


def badge_background(size):
    """Deep night blue, lighter in the middle: the colour behind the logo's city."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    d = np.sqrt((xx - size / 2) ** 2 + (yy - size / 2) ** 2) / (size / 2)
    inner, outer = np.array([10, 32, 78], np.float32), np.array([2, 6, 18], np.float32)
    t = np.clip(d, 0, 1)[..., None] ** 1.2
    rgb = inner * (1 - t) + outer * t
    return np.dstack([rgb, np.full((size, size, 1), 255, np.float32)])


def save(arr, path, mode="RGBA"):
    img = Image.fromarray(np.clip(arr, 0, 255).round().astype(np.uint8), "RGBA")
    if mode == "RGB":
        img = img.convert("RGB")
    img.save(path)
    print("wrote", os.path.relpath(path, ROOT), img.size, img.mode)


def main():
    os.makedirs(ICON, exist_ok=True)
    src = np.array(Image.open(SRC).convert("RGB")).astype(np.float32)
    logo = cut_out(src)

    save(resize_rgba(logo, 1024), os.path.join(ART, "logo_electric_ride.png"))

    bg = badge_background(1024)
    # legacy / Windows icon: the badge nearly edge to edge on the night blue
    save(over(place(logo, 1024, 0.98), bg), os.path.join(ICON, "AppIcon.png"), "RGB")
    # Android adaptive icon: launchers show the middle 72 of 108 units through their mask,
    # so the ring (most of the picture) is set to about 69 units, just inside the circle
    save(bg, os.path.join(ICON, "AppIconBackground.png"), "RGB")
    save(place(logo, 1024, 0.655), os.path.join(ICON, "AppIconForeground.png"))
    # round icon: the badge on a night-blue disc, clear outside it
    yy, xx = np.mgrid[0:1024, 0:1024].astype(np.float32)
    disc = np.clip(512 - np.sqrt((xx - 511.5) ** 2 + (yy - 511.5) ** 2), 0, 1)
    round_bg = bg.copy()
    round_bg[..., 3] = disc * 255
    rnd = over(place(logo, 1024, 0.98), round_bg)
    rnd[..., 3] = np.maximum(rnd[..., 3] * disc, 0)
    save(rnd, os.path.join(ICON, "AppIconRound.png"))


if __name__ == "__main__":
    main()
