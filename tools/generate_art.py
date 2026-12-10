"""Build the original sandbox placeholder PNGs with Pillow."""
import argparse
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1] / "content" / "art"


def actor():
    sheet = Image.new("RGBA", (96 * 7, 128))
    poses = [(0, 0), (-10, 9), (10, -9), (-21, 15), (15, -21), (-12, 20), (15, 4)]
    for frame, (back, front) in enumerate(poses):
        sprite = Image.new("RGBA", (96, 128))
        draw = ImageDraw.Draw(sprite)
        ink = "#152831"
        boot_y = 107 if frame == 5 else 116 if frame == 6 else 127
        draw.line([(37, 79), (38 + back // 2, 103), (42 + back, boot_y - 6)], ink, 17)
        draw.line([(53, 79), (53 + front // 2, 103), (55 + front, boot_y - 6)], "#335b61", 17)
        for x in (42 + back, 55 + front):
            draw.rounded_rectangle((x - 8, boot_y - 12, x + 11, boot_y), 4, "#20353b")
            draw.line((x - 5, boot_y - 2, x + 9, boot_y - 2), "#edd096", 2)
        draw.rounded_rectangle((20, 42, 41, 82), 7, "#4d6c67", ink, 3)
        draw.polygon([(32, 40), (64, 38), (69, 62), (60, 89), (36, 89), (27, 70)], "#cb582e")
        draw.polygon([(48, 41), (62, 41), (65, 59), (58, 78), (45, 75)], "#f1904a")
        hand = (70 + back // 2, 65 if frame != 5 else 48)
        draw.line([(53, 50), (56, 65), hand], ink, 12)
        draw.ellipse((hand[0] - 5, hand[1] - 6, hand[0] + 6, hand[1] + 5), "#f6dba8")
        draw.rounded_rectangle((30, 0, 71, 42), 12, ink)
        draw.rounded_rectangle((34, 2, 68, 36), 10, "#f29a4d")
        draw.polygon([(45, 12), (72, 12), (75, 21), (71, 31), (46, 29)], "#193842")
        draw.line((55, 16, 68, 16), "#b8f3d6", 3)
        sheet.paste(sprite, (frame * 96, 0))
    save(sheet, "actor.png")


def tiles():
    solid = Image.new("RGBA", (64, 64), "#34484d")
    draw = ImageDraw.Draw(solid)
    draw.rectangle((0, 0, 63, 63), outline="#20333c", width=2)
    draw.rectangle((2, 2, 61, 5), fill="#77948a")
    draw.line((5, 59, 58, 59), "#405960", 2)
    draw.line((10, 40, 29, 21, 49, 21), "#4b6568", 2)
    for x in (7, 55):
        draw.ellipse((x, 9, x + 3, 12), "#99ada0")
    save(solid, "solid.png")
    ledge = Image.new("RGBA", (64, 16), "#236863")
    draw = ImageDraw.Draw(ledge)
    draw.rectangle((0, 0, 63, 3), fill="#9bd9b4")
    for x in range(4, 56, 14):
        draw.polygon([(x, 12), (x + 6, 5), (x + 10, 5), (x + 4, 12)], "#6aae95")
    save(ledge, "one-way.png")
    slope = Image.new("RGBA", (64, 64))
    draw = ImageDraw.Draw(slope)
    draw.polygon([(0, 63), (63, 0), (63, 63)], "#34484d")
    draw.line((0, 63, 63, 0), "#9aab8e", 4)
    draw.line((34, 55, 54, 35), "#597575", 3)
    save(slope, "slope.png")


def save(image, filename):
    path = ROOT / filename
    try:
        with path.open("xb") as file:
            image.save(file, format="PNG")
    except FileExistsError:
        print(f"Preserved {path}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT)
    ROOT = parser.parse_args().output
    ROOT.mkdir(parents=True, exist_ok=True)
    actor()
    tiles()
