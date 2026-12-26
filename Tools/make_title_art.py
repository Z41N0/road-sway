"""Renders the ROAD SWAY title image for the menu, in the same style as the PLAY button and the
distance badge.

Usage:  python Tools/make_title_art.py
Needs Pillow and numpy.

Same font as every other text in the game (Lilita One), leaning forward a little like the buttons,
"ROAD" in white and "SWAY" in the Play button's yellow-to-gold gradient, one dark outline
around both words (the buttons' outline colour) and a soft shadow. Nothing else.

Writes Car Game/Assets/RoadSway/Resources/Branding/TitleLogo.png (transparent background).
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway", "Fonts", "LilitaOne.ttf")
OUT = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway", "Resources", "Branding", "TitleLogo.png")

W, H = 1800, 1300
SIZE = 400          # letter size
SLANT = .12         # a slight forward lean, like the slanted PLAY button
WIDEN = 1.0         # the font's own width
OUTLINE = 18        # dark outline width
OUTLINE_COLOUR = (9, 13, 19)                 # UiPaint.Outline
WHITE = [(0, (255, 255, 255)), (1, (235, 238, 243))]
GOLD = [(0, (255, 227, 66)), (.5, (255, 194, 18)), (1, (255, 148, 10))]   # UiPaint.GoldTop/Mid/Bottom


def word(text, y):
    """Mask of one word, centred horizontally, top at y."""
    font = ImageFont.truetype(FONT, SIZE)
    mask = Image.new("L", (W, H), 0)
    draw = ImageDraw.Draw(mask)
    left, top, right, bottom = draw.textbbox((0, 0), text, font=font)
    draw.text(((W - (right - left)) / 2 - left, y - top), text, font=font, fill=255)
    wide = mask.resize((int(W * WIDEN), H), Image.LANCZOS)
    x = (wide.width - W) // 2
    return wide.crop((x, 0, x + W, H))


def slant(img):
    # x' = x + SLANT * (H - y): the tops lean right, like italic text.
    return img.transform(img.size, Image.AFFINE, (1, SLANT, -SLANT * H, 0, 1, 0), resample=Image.BICUBIC)


def gradient(stops, top, bottom):
    rows = np.zeros((H, 3), np.float32)
    for y in range(H):
        t = np.clip((y - top) / max(1, bottom - top), 0, 1)
        for (a, ca), (b, cb) in zip(stops, stops[1:]):
            if a <= t <= b:
                u = (t - a) / max(1e-6, b - a)
                rows[y] = np.array(ca) * (1 - u) + np.array(cb) * u
                break
    return np.repeat(rows[:, None, :], W, axis=1)


def main():
    road = slant(word("ROAD", 120))
    # SWAY starts just below the bottom of ROAD, leaving room for both outlines.
    road_bottom = np.nonzero(np.asarray(road) > 128)[0].max()
    sway = slant(word("SWAY", road_bottom + OUTLINE * 2 + 14))
    both = Image.fromarray(np.maximum(np.asarray(road), np.asarray(sway)))
    outline = both.filter(ImageFilter.MaxFilter(OUTLINE * 2 + 1)).filter(ImageFilter.GaussianBlur(1))

    canvas = np.zeros((H, W, 4), np.float32)   # premultiplied colour + coverage

    def over(rgb, alpha):
        a = alpha[..., None]
        canvas[..., :3] = rgb * a + canvas[..., :3] * (1 - a)
        canvas[..., 3:] = a + canvas[..., 3:] * (1 - a)

    shadow = np.asarray(outline.filter(ImageFilter.GaussianBlur(8)), np.float32) / 255
    shadow = np.roll(shadow, (12, 4), axis=(0, 1)) * .5
    over(np.zeros((H, W, 3), np.float32), shadow)
    over(np.full((H, W, 3), OUTLINE_COLOUR, np.float32), np.asarray(outline, np.float32) / 255)
    for mask, stops in ((road, WHITE), (sway, GOLD)):
        ys = np.nonzero(np.asarray(mask) > 128)[0]
        over(gradient(stops, ys.min(), ys.max()), np.asarray(mask, np.float32) / 255)

    alpha = canvas[..., 3:]
    rgb = canvas[..., :3] / np.maximum(alpha, 1e-4)
    out = Image.fromarray(np.clip(np.dstack([rgb, alpha * 255]), 0, 255).astype(np.uint8), "RGBA")
    box = out.getbbox()
    pad = 10
    out = out.crop((max(0, box[0] - pad), max(0, box[1] - pad), min(W, box[2] + pad), min(H, box[3] + pad)))
    out.save(OUT)
    print("title", out.size, "->", OUT)


if __name__ == "__main__":
    main()
