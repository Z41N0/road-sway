"""Makes the cartoon grass texture for the ground beside the road: flat greens in big soft
patches with a few small grass marks, instead of a photo-like texture.

Usage:  python Tools/make_grass_texture.py
Needs Pillow and numpy.

Writes Car Game/Assets/RoadSway/Resources/Surfaces/Grass.png (512 x 512, repeats seamlessly).
The texture is light on purpose: the game multiplies it with the grass colour
(HighwayWorld.cs, "Valley grass").
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Car Game", "Assets", "RoadSway", "Resources", "Surfaces", "Grass.png")
SIZE = 512
# Three tones of the same green (as multipliers of the grass colour): light, middle, dark.
TONES = [(1.0, 1.0, .92), (.86, .93, .8), (.72, .84, .7)]


def main():
    rng = np.random.default_rng(5)
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE
    # Waves with whole numbers of repeats, so the picture tiles without a seam.
    noise = np.zeros((SIZE, SIZE))
    for _ in range(14):
        fx, fy = rng.integers(-4, 5, 2)
        if fx == 0 and fy == 0:
            continue
        noise += np.sin(2 * np.pi * (fx * x + fy * y) + rng.uniform(0, 6.28)) / (abs(fx) + abs(fy))
    noise = (noise - noise.min()) / (noise.max() - noise.min())
    # Three flat tones with soft borders between them.
    image = np.zeros((SIZE, SIZE, 3))
    for (low, high), (a, b) in (((.0, .42), (TONES[2], TONES[1])), ((.42, 1.0), (TONES[1], TONES[0]))):
        edge = .42 if high == .42 else .62
        t = np.clip((noise - (edge - .02)) / .04, 0, 1)[..., None]
        part = np.array(a) * (1 - t) + np.array(b) * t
        mask = ((noise >= low) & (noise <= high))[..., None]
        image = np.where(mask, part, image)
    picture = Image.fromarray((np.clip(image, 0, 1) * 255).astype(np.uint8), "RGB")
    # A few small "v" grass marks, drawn three times around the edges so they wrap too.
    draw = ImageDraw.Draw(picture)
    for _ in range(70):
        cx, cy = rng.integers(0, SIZE, 2)
        tone = (255, 255, 235) if rng.random() < .5 else (150, 190, 150)
        for ox in (-SIZE, 0, SIZE):
            for oy in (-SIZE, 0, SIZE):
                px, py = cx + ox, cy + oy
                draw.line([(px - 5, py - 7), (px, py), (px + 5, py - 8)], fill=tone, width=2)
    picture = picture.filter(ImageFilter.GaussianBlur(.6))
    picture.save(OUT)
    print("grass", picture.size, "->", OUT)


if __name__ == "__main__":
    main()
