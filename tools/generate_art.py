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


def combat():
    frames = {
        "blade": (144, 128, "#e98142"), "gunner": (144, 128, "#48a9bf"),
        "walker": (76, 64, "#91b762"), "pursuer": (84, 104, "#be674c"),
        "turret": (88, 84, "#9c889d"), "flier": (96, 58, "#b680c6"),
        "core": (164, 160, "#b35262"),
        "physical-courier": (76, 64, "#e7a74d"), "physical-crawler": (76, 64, "#47bca1"),
        "physical-flier": (96, 58, "#8bc9f6"),
    }
    ink = "#182933"
    glow = "#ffdc87"
    for name, (w, h, color) in frames.items():
        sheet = Image.new("RGBA", (w * 3, h))
        x = w // 2
        for phase in range(3):
            frame = Image.new("RGBA", (w, h))
            d = ImageDraw.Draw(frame)
            if name in {"blade", "gunner"}:
                d.line([(x - 12, 81), (x - 16, 117), (x - 26, 123)], ink, 15)
                d.line([(x + 5, 81), (x + 12, 117), (x + 23, 123)], "#346271", 15)
                d.rounded_rectangle((x - 23, 30, x + 21, 90), 12, color, ink, 4)
                d.rounded_rectangle((x - 23, 1, x + 20, 39), 10, color, ink, 4)
                d.rectangle((x - 5, 12, x + 22, 25), fill=ink)
                d.line((x + 1, 16, x + 18, 16), "#b9eee1", 3)
                hand = [(x + 18, 69), (x + 21, 46), (x + 40, 59)][phase]
                d.line([(x + 4, 47), (x + 11, 61), hand], ink, 12)
                if name == "blade":
                    tip = [(x + 31, 99), (x - 2, 13), (w - 2, 33)][phase]
                    d.line([hand, tip], "#ffe5aa" if phase else "#91c2b9", 7)
                else:
                    hx, hy = hand
                    d.rounded_rectangle((hx - 5, hy - 9, hx + 23, hy + 4), 3, ink)
                    d.line((hx + 5, hy - 6, hx + 19, hy - 6), glow if phase else color, 4)
            else:
                d.rounded_rectangle((x - w // 4, h // 3, x + w // 4, h - 3), 10, ink)
                d.polygon([(x - w // 3, h * 2 // 3), (x - w // 4, h // 3), (x, 3),
                           (x + w // 4, h // 3), (x + w // 3, h * 2 // 3)], color)
                if name in {"flier", "physical-flier"}:
                    d.polygon([(2, h // 3), (x, h // 2), (w - 3, h // 4), (x, h - 9)], color)
                if name in {"turret", "core"}:
                    d.rectangle((x + 4, h // 2, w - 3, h // 2 + 10), fill=ink)
                radius = 16 if name == "core" else 8
                d.ellipse((x - radius, h // 2 - radius, x + radius, h // 2 + radius),
                          fill=glow if phase else "#c0e6dd", outline=ink, width=3)
                d.line((x + 3, h // 2 - 2, x + radius // 2, h // 2 - 2), "#ffffff", 2)
                if phase == 2:
                    d.line((w - 20, h // 2, w - 2, h // 2 - 9), glow, 4)
            sheet.paste(frame, (phase * w, 0))
        save(sheet, f"{name}.png")

    for name, size, color in [
        ("bolt", (24, 24), "#92ecda"), ("pulse", (32, 32), "#83d4fc"),
        ("enemy-bolt", (24, 24), "#ff805e"), ("hit", (48, 48), "#fff1a8"),
        ("death", (64, 64), "#ff9a68"), ("checkpoint", (64, 96), "#a4efd2"),
        ("pickup", (44, 44), "#e6f0bd"),
    ]:
        w, h = size
        frame = Image.new("RGBA", size)
        d = ImageDraw.Draw(frame)
        x, y = w // 2, h // 2
        if name == "checkpoint":
            d.rectangle((x - 4, 15, x + 3, h - 1), fill="#496b75")
            d.polygon([(x, 2), (w - 4, 13), (x, 37)], color, outline=ink, width=2)
            d.rectangle((x - 13, h - 8, x + 13, h - 1), fill=ink)
        elif name == "pickup":
            d.rounded_rectangle((2, 4, w - 3, h - 4), 8, color, ink, 3)
            d.rectangle((x - 3, 11, x + 3, h - 12), fill="#3c826f")
            d.rectangle((11, y - 3, w - 12, y + 3), fill="#3c826f")
        elif name in {"hit", "death"}:
            d.polygon([(x, 1), (x + 5, y - 6), (w - 2, y), (x + 5, y + 6),
                       (x, h - 2), (x - 5, y + 6), (2, y), (x - 5, y - 6)], color)
        else:
            d.ellipse((2, 2, w - 3, h - 3), color, ink, 2)
            d.ellipse((x - 4, y - 4, x + 4, y + 4), "#fff7df")
        save(frame, f"{name}.png")


def environment():
    palette = {
        "shuttle": ("#527f9b", "rail"), "lift": ("#62bfab", "up"),
        "diagonal": ("#6c9cc8", "rise"), "belt": ("#c27945", "left"),
        "ice": ("#7dbfdf", "ice"), "wind": ("#608eaf", "air"),
        "spring": ("#e54987", "spring"), "crumble": ("#b3936a", "crack"),
        "reward": ("#d9ab4c", "reward"), "wall": ("#ae7582", "brick"),
        "toggle": ("#75a2c8", "switch"), "shutter": ("#937cbc", "rail"), "key": ("#ffd260", "key"),
        "door": ("#728ab4", "rail"), "plate": ("#b687d5", "plate"),
        "latch": ("#ad9fe1", "plate"), "spike": ("#e1a99e", "teeth"),
        "lava": ("#ec5b44", "lava"), "trap": ("#7f9a9e", "teeth"),
        "pulse": ("#ae82a9", "teeth"), "crusher": ("#d06663", "press")
    }
    ink = "#162432"
    light = "#f7e6bc"
    for name, (color, mark) in palette.items():
        sheet = Image.new("RGBA", (128, 32))
        for phase, tint in enumerate((color, "#f9bc55", "#ff745e", "#536175")):
            tile = Image.new("RGBA", (32, 32))
            d = ImageDraw.Draw(tile)
            if mark == "air":
                for y in (6, 15, 24):
                    d.line((2, y, 28, y), fill=(123, 202, 222, 135), width=2)
                    d.line((24, y - 3, 28, y, 24, y + 3), fill=(123, 202, 222, 135), width=2)
            elif mark == "key":
                d.ellipse((3, 7, 17, 21), outline=tint, width=4)
                d.line((15, 15, 28, 15, 28, 21), fill=tint, width=4)
                d.line((22, 15, 22, 19), fill=tint, width=3)
            else:
                d.rounded_rectangle((0, 1, 31, 31), 3, tint, ink, 2)
                d.line((4, 4, 27, 4), light, 2)
                if mark in {"up", "rise", "left"}:
                    arrows = {"up": [(9, 17), (16, 10), (23, 17)], "rise": [(13, 10), (23, 10), (23, 20)],
                              "left": [(16, 9), (8, 16), (16, 23)]}
                    d.line(arrows[mark], ink, 3)
                elif mark in {"teeth", "press"}:
                    base, tip = (26, 8) if mark == "teeth" else (10, 27)
                    if name in {"trap", "pulse"} and phase != 2:
                        tip = base - 4
                    for x in (4, 12, 20):
                        d.polygon([(x, base), (x + 4, tip), (x + 8, base)], light, ink)
                elif mark == "reward":
                    d.ellipse((8, 8, 23, 24), fill=ink, outline=light, width=2)
                    d.line((10, 15, 21, 15), light, 2)
                elif mark == "spring":
                    d.line((7, 24, 24, 21, 7, 17, 24, 13, 7, 9), light, 3)
                elif mark in {"crack", "ice", "lava"}:
                    d.line((3, 22, 9, 12, 15, 19, 20, 9, 28, 15), light, 2)
                elif mark in {"plate", "switch"}:
                    d.rounded_rectangle((7, 9, 25, 23), 4, ink)
                    d.ellipse((10 + (phase == 2) * 8, 12, 17 + (phase == 2) * 8, 20), light)
                else:
                    for y in (10, 18, 26):
                        d.line((4, y, 27, y), ink, 2)
                    if mark == "brick":
                        d.line((13, 4, 13, 10, 21, 18, 21, 26), light, 2)
            sheet.paste(tile, (phase * 32, 0))
        save(sheet, f"env-{name}.png")


def physical():
    ink = "#1b2839"
    cream = "#f3e3b3"
    for name, tint in (
        ("heavy", "#828d9f"), ("crate", "#b8794d"), ("barrel", "#c9954d"),
        ("sprout", "#e98269"), ("jar", "#90bde1"), ("stone", "#9293cd"),
    ):
        sheet = Image.new("RGBA", (128, 32))
        for frame, color in enumerate((tint, "#8ed3ab", "#f9ac55", "#67768c")):
            tile = Image.new("RGBA", (32, 32))
            d = ImageDraw.Draw(tile)
            if name in {"heavy", "crate"}:
                d.rounded_rectangle((1, 1, 30, 31), 3, color, ink, 2)
                d.rectangle((6, 6, 25, 26), outline=ink, width=2)
                if name == "heavy":
                    for x in (7, 23):
                        for y in (8, 23):
                            d.rectangle((x - 2, y - 2, x + 2, y + 2), cream, ink)
                else:
                    d.line((7, 24, 25, 8), cream, 3)
            elif name == "barrel":
                d.ellipse((1, 1, 30, 31), color, ink, 2)
                d.ellipse((5, 5, 26, 27), outline=cream, width=2)
                d.line((9, 9, 23, 23), ink, 4)
            elif name == "sprout":
                d.polygon([(7, 11), (25, 11), (21, 27), (16, 31), (9, 24)], color, ink, 2)
                d.polygon([(16, 13), (7, 7), (6, 1), (15, 5), (19, 9), (25, 2), (26, 7)], "#77c769", ink)
            elif name == "jar":
                d.rounded_rectangle((5, 9, 26, 31), 7, color, ink, 2)
                d.rectangle((8, 3, 23, 10), cream, ink, 2)
                d.line((13, 12, 17, 18, 13, 22, 19, 29), ink, 2)
            else:
                d.polygon([(2, 22), (7, 7), (21, 3), (30, 15), (27, 28), (12, 31)], color, ink, 2)
                d.polygon([(8, 10), (21, 6), (24, 13), (13, 18)], cream)
            sheet.paste(tile, (frame * 32, 0))
        save(sheet, f"prop-{name}.png")


def traversal():
    sheet = Image.new("RGBA", (128, 32))
    ink, brass, leaf = "#233233", "#dcaa70", "#85c775"
    for frame in range(4):
        tile = Image.new("RGBA", (32, 32))
        d = ImageDraw.Draw(tile)
        if frame == 0:
            for x in (5, 24):
                d.rectangle((x, 0, x + 3, 31), brass, ink)
            for y in (6, 22):
                d.rectangle((8, y, 24, y + 3), brass, ink)
        elif frame in (1, 2):
            d.line((15, 0, 17, 8, 14, 18, 17, 25, 15, 31), brass if frame == 1 else leaf, 4)
            if frame == 2:
                for x, y, side in ((16, 5, -1), (15, 16, 1), (16, 26, -1)):
                    d.ellipse((min(x, x + side * 10), y, max(x, x + side * 10), y + 5), leaf)
        else:
            d.rectangle((0, 0, 31, 31), (35, 132, 170, 105))
            d.line((3, 8, 10, 8, 15, 6, 23, 6), (107, 209, 224, 170), 2)
            d.line((20, 25, 28, 25), (107, 209, 224, 170), 2)
        sheet.paste(tile, (32 * frame, 0))
    save(sheet, "traversal-regions.png")

    poses = Image.new("RGBA", (576, 128))
    # Head center, chest, hands and boots for each foot-anchored silhouette.
    layouts = [
        ((62, 76), (44, 96), [(27, 107), (69, 103)], [(27, 123), (58, 121)]),
        ((56, 30), (45, 66), [(72, 19), (73, 51)], [(36, 124), (60, 101)]),
        ((70, 72), (43, 83), [(90, 90), (65, 101)], [(9, 94), (18, 110)]),
        ((64, 42), (45, 66), [(18, 54), (78, 68)], [(22, 117), (57, 124)]),
        ((53, 46), (48, 74), [(7, 61), (89, 61)], [(36, 117), (57, 123)]),
        ((65, 37), (48, 65), [(23, 78), (84, 46)], [(20, 104), (54, 124)]),
    ]
    for i, (head, chest, hands, boots) in enumerate(layouts):
        frame = Image.new("RGBA", (96, 128))
        d = ImageDraw.Draw(frame)
        for point in hands + boots:
            d.line([chest, point], ink, 14)
            d.line([chest, point], "#478c89", 9)
        x, y = chest
        d.rounded_rectangle((x - 17, y - 16, x + 17, y + 18), 7, "#377573", ink, 3)
        x, y = head
        d.ellipse((x - 14, y - 15, x + 14, y + 15), "#f1b97e", ink, 3)
        d.rectangle((x + 1, y - 4, x + 12, y + 2), "#d4f0d6", ink)
        poses.paste(frame, (96 * i, 0))
    save(poses, "traversal-poses.png")

    slab = Image.new("RGBA", (128, 32))
    for i in range(4):
        d = ImageDraw.Draw(slab)
        x = 32 * i
        d.rectangle((x, 0, x + 31, 31), "#a15c45", ink, 2)
        d.polygon([(x + 7, 10), (x + 16, 24), (x + 25, 10), (x + 20, 10),
                   (x + 16, 17), (x + 12, 10)], "#fad485")
        if i:
            d.line((x + 5, 2, x + 12, 12, x + 8, 18, x + 14, 30), ink, 2)
    save(slab, "environment-slam.png")



def exotic():
    ink = "#182d3a"
    cyan = "#73e9dc"
    orange = "#ffb764"
    poses = Image.new("RGBA", (384, 128))
    for index, (hand, knee, boot) in enumerate([
        ((72, 6), (50, 90), (36, 109)),
        ((58, 8), (39, 91), (20, 108)),
        ((76, 58), (61, 91), (60, 123)),
        ((73, 49), (63, 94), (71, 121)),
    ]):
        frame = Image.new("RGBA", (96, 128))
        draw = ImageDraw.Draw(frame)
        draw.line([(44, 67), (36, 96), (46, 121)], ink, 16)
        draw.line([(49, 69), knee, boot], "#477287", 13)
        draw.line([boot, (boot[0] + 10, boot[1])], ink, 12)
        draw.rounded_rectangle((29, 42, 65, 82), 8, "#ce6245", ink, 3)
        draw.polygon([(35, 51), (60, 48), (54, 63), (38, 65)], orange)
        draw.line([(55, 52), hand], ink, 10)
        draw.ellipse((hand[0] - 5, hand[1] - 5, hand[0] + 5, hand[1] + 5), cyan)
        draw.rounded_rectangle((31, 17, 68, 45), 11, ink)
        draw.polygon([(48, 23), (70, 24), (67, 34), (48, 34)], cyan)
        poses.paste(frame, (96 * index, 0))
    save(poses, "exotic-poses.png")

    markers = Image.new("RGBA", (128, 32))
    draw = ImageDraw.Draw(markers)
    for index, color in enumerate([cyan, orange]):
        x = 32 * index
        draw.polygon([(x + 16, 1), (x + 30, 16), (x + 16, 30), (x + 1, 16)], ink)
        draw.polygon([(x + 16, 5), (x + 26, 16), (x + 16, 26), (x + 5, 16)], color)
        draw.ellipse((x + 12, 12, x + 20, 20), ink)
    for index, sign in [(2, -1), (3, 1)]:
        x = 32 * index
        draw.rounded_rectangle((x + 1, 1, x + 30, 30), 5, ink, cyan, 2)
        draw.polygon([(x + 16, 15 + sign * 11), (x + 7, 15), (x + 12, 15),
                      (x + 12, 15 - sign * 9), (x + 20, 15 - sign * 9),
                      (x + 20, 15), (x + 25, 15)], cyan)
    save(markers, "exotic-markers.png")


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
    combat()
    environment()
    physical()
    traversal()
    exotic()
