"""Makes the Google Play store graphics in GooglePlay/Graphics.

Usage:  python Tools/make_store_graphics.py <capture folder>
Needs Pillow. The capture folder comes from the game playing itself at phone size:

    RoadSway.exe -capture <folder> -captureSeconds 50 -mobileProfile -screen-width 1080 -screen-height 1920 -screen-fullscreen 0

(a capture build: RoadSway.Editor.BuildTools.BuildCaptureWindows).

Writes:
  app-icon-512.png             512 x 512 app icon
  feature-graphic-1024x500.png  the banner at the top of the store page (no transparency)
  screenshot-1..4-*.png         phone screenshots, 1080 x 1920
"""
import os
import sys

from PIL import Image, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
GAME = os.path.join(ROOT, "Car Game", "Assets", "RoadSway")
OUT = os.path.join(ROOT, "GooglePlay", "Graphics")

SCREENSHOTS = [
    ("01-menu.png", "screenshot-1-menu.png"),
    ("run-8s.png", "screenshot-2-driving.png"),
    ("run-25s.png", "screenshot-3-traffic.png"),
    ("run-45s.png", "screenshot-4-highway.png"),
]


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    captures = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)

    # App icon: the phone icon's full-bleed art (Google Play rounds the corners itself).
    icon = Image.open(os.path.join(HERE, "..", "Branding-Source", "IconArt.png")).convert("RGBA")
    icon.resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "app-icon-512.png"))

    # Phone screenshots, straight from the game.
    for source, name in SCREENSHOTS:
        shot = Image.open(os.path.join(captures, source)).convert("RGB")
        shot.save(os.path.join(OUT, name))

    # Feature graphic: a band of the highway (trees and sky), softened, with the title on top.
    scene = Image.open(os.path.join(captures, "run-25s.png")).convert("RGB")
    scale = 1024 / scene.width
    scene = scene.resize((1024, round(scene.height * scale)), Image.LANCZOS)
    top = round(scene.height * .27)
    banner = scene.crop((0, top, 1024, top + 500))
    banner = banner.filter(ImageFilter.GaussianBlur(3))
    banner = ImageEnhance.Brightness(banner).enhance(.85)
    title = Image.open(os.path.join(GAME, "Resources", "Branding", "TitleLogo.png")).convert("RGBA")
    height = 420
    title = title.resize((round(title.width * height / title.height), height), Image.LANCZOS)
    banner.paste(title, ((1024 - title.width) // 2, (500 - height) // 2), title)
    banner.save(os.path.join(OUT, "feature-graphic-1024x500.png"))

    for name in sorted(os.listdir(OUT)):
        with Image.open(os.path.join(OUT, name)) as image:
            print(name, image.size, image.mode)


if __name__ == "__main__":
    main()
