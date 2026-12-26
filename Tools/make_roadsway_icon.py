"""Builds the Road Sway app icons and the loading-screen logo from a gameplay shot.

Usage:  python Tools/make_roadsway_icon.py [shot.png] [out-folder]
        (default shot: Branding-Source/IconShot.png)
Needs Pillow and numpy.

The shot is one of the close-up pictures of the player's car that the capture player takes
with -captureHero 1 (BuildWorkspace/Captures/<run>/hero-*.png, 2048 px squares). The script
finds the yellow car in it, crops a square around the car, and turns it into icon art in the
game's style: richer colour, a zoom blur on the road and sky (the car stays sharp), a navy
vignette like the UI's dark plates, and a gold streak of speed along the bottom edge.

Writes (relative to Car Game/Assets/RoadSway, unless an out-folder is given):
  Resources/Branding/LogoMark.png   rounded icon, transparent corners (loading screen)
  Branding/AppIcon.png              rounded icon, transparent corners (desktop / legacy Android)
  Branding/AdaptiveBackground.png   full-bleed art for Android adaptive icons (the launcher
                                    applies its own shape; the car sits in the safe middle)
  Branding/AdaptiveForeground.png   empty layer (the art lives in the background)
and Branding-Source/IconArt.png: the full-bleed square art (the Play Store icon is made
from it by make_store_graphics.py; Google Play rounds the corners itself).
"""
import os
import sys
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway")
SOURCE = os.path.join(HERE, "..", "Branding-Source")
SIZE = 1024
NAVY = (9, 13, 19)  # UiPaint.Outline


def car_box(image):
    """Bounding box of the biggest yellow blob (the player's car) in the shot."""
    small = image.resize((256, 256), Image.BILINEAR)
    a = np.asarray(small).astype(np.int32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    yellow = (r > 170) & (g > 110) & (b < 110) & (r - b > 110)
    seen = np.zeros_like(yellow)
    best = []
    for y0 in range(256):
        for x0 in range(256):
            if not yellow[y0, x0] or seen[y0, x0]:
                continue
            blob, queue = [], deque([(y0, x0)])
            seen[y0, x0] = True
            while queue:
                y, x = queue.popleft()
                blob.append((y, x))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < 256 and 0 <= nx < 256 and yellow[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        queue.append((ny, nx))
            if len(blob) > len(best):
                best = blob
    ys = [p[0] for p in best]
    xs = [p[1] for p in best]
    k = image.width / 256
    return min(xs) * k, min(ys) * k, (max(xs) + 1) * k, (max(ys) + 1) * k


def crop_around_car(image, fill=.56, lift=.2):
    x0, y0, x1, y1 = car_box(image)
    # The dark bumper, wheels and exhausts hang below the yellow body.
    y1 += (y1 - y0) * .12
    side = min(image.width, image.height, (x1 - x0) / fill)
    cx = (x0 + x1) / 2
    # The car sits in the lower part, so the road ahead, the trees and the sky show above it.
    cy = (y0 + y1) / 2 - side * lift
    left = min(max(cx - side / 2, 0), image.width - side)
    top = min(max(cy - side / 2, 0), image.height - side)
    box = (round(left), round(top), round(left + side), round(top + side))
    crop = image.crop(box).resize((SIZE, SIZE), Image.LANCZOS)
    s = SIZE / side
    car = ((x0 - left) * s, (y0 - top) * s, (x1 - left) * s, (y1 - top) * s)
    return crop, car


def radial(size, centre, inner, outer):
    """0 inside radius `inner` around `centre`, rising smoothly to 1 at `outer`."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    d = np.hypot(xx - centre[0], yy - centre[1])
    t = np.clip((d - inner) / (outer - inner), 0, 1)
    return t * t * (3 - 2 * t)


def zoom_blur(image, focus, strength=.035, steps=10):
    acc = np.zeros((SIZE, SIZE, 3), np.float32)
    for i in range(steps):
        scale = 1 + strength * i / (steps - 1)
        w = round(SIZE * scale)
        big = image.resize((w, w), Image.BILINEAR)
        ox = round(focus[0] * scale - focus[0])
        oy = round(focus[1] * scale - focus[1])
        acc += np.asarray(big.crop((ox, oy, ox + SIZE, oy + SIZE)), np.float32)
    return acc / steps


def icon_art(shot, fill=.56, lift=.2):
    art, (x0, y0, x1, y1) = crop_around_car(shot, fill, lift)
    art = ImageEnhance.Color(art).enhance(1.2)
    art = ImageEnhance.Contrast(art).enhance(1.08)
    car_centre = ((x0 + x1) / 2, (y0 + y1) / 2)
    car_radius = max(x1 - x0, y1 - y0) * .5
    # Speed: the road and sky streak out from the road ahead; the car stays sharp.
    focus = ((x0 + x1) / 2, y0 - (y1 - y0) * .35)
    sharp = np.asarray(art, np.float32)
    blurred = zoom_blur(art, focus)
    mask = radial(SIZE, car_centre, car_radius * 1.05, car_radius * 2.2)[..., None] * .8
    out = sharp * (1 - mask) + blurred * mask
    # A navy vignette, like the edges of the UI's dark plates.
    vignette = radial(SIZE, (SIZE / 2, SIZE * .55), SIZE * .42, SIZE * .85)[..., None] * .4
    out = out * (1 - vignette) + np.array(NAVY, np.float32) * vignette
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))


def rounded_mask(size, radius, supersample=4):
    big = Image.new("L", (size * supersample, size * supersample), 0)
    ImageDraw.Draw(big).rounded_rectangle(
        (0, 0, size * supersample - 1, size * supersample - 1), radius=radius * supersample, fill=255
    )
    return big.resize((size, size), Image.LANCZOS)


def framed(art):
    """The rounded icon: the art inside a thick near-black rim with a thin gold line, the same
    outline-and-gold look as the game's buttons and title."""
    radius = SIZE * .2
    icon = Image.new("RGBA", (SIZE, SIZE), NAVY + (255,))
    gold = rounded_mask(SIZE - 2 * 22, radius - 22)
    ring = Image.new("RGBA", gold.size, (255, 194, 18, 255))
    icon.paste(ring, (22, 22), gold)
    inner = SIZE - 2 * 30
    picture = art.resize((inner, inner), Image.LANCZOS).convert("RGBA")
    icon.paste(picture, (30, 30), rounded_mask(inner, radius - 30))
    icon.putalpha(rounded_mask(SIZE, radius))
    return icon


def placed(image, fraction):
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    side = round(SIZE * fraction)
    small = image.resize((side, side), Image.LANCZOS)
    canvas.alpha_composite(small, ((SIZE - side) // 2, (SIZE - side) // 2))
    return canvas


def main():
    shot_path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(SOURCE, "IconShot.png")
    out = sys.argv[2] if len(sys.argv) > 2 else None
    shot = Image.open(shot_path).convert("RGB")
    art = icon_art(shot)
    icon = framed(art)
    if out:
        os.makedirs(out, exist_ok=True)
        art.save(os.path.join(out, "IconArt.png"))
        icon.save(os.path.join(out, "AppIcon.png"))
        return
    art.save(os.path.join(SOURCE, "IconArt.png"))
    placed(icon, .96).save(os.path.join(ROOT, "Resources", "Branding", "LogoMark.png"))
    icon.save(os.path.join(ROOT, "Branding", "AppIcon.png"))
    # Adaptive icon: launchers show only the middle 72/108 of the layer, in their own shape, so
    # this layer is a wider crop (no rim) that keeps the whole car inside that middle part.
    wide = icon_art(shot, .4, .1)
    wide.convert("RGBA").save(os.path.join(ROOT, "Branding", "AdaptiveBackground.png"))
    Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0)).save(
        os.path.join(ROOT, "Branding", "AdaptiveForeground.png")
    )
    print("icon art from", os.path.basename(shot_path))


if __name__ == "__main__":
    main()
