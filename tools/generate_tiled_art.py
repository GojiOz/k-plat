"""Create original Tiled atlas and layer artwork. Existing images are preserved."""
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1] / "content" / "tiled" / "art"


def save(image, name):
    path = ROOT / (name + ".png")
    try:
        with path.open("xb") as stream:
            image.save(stream, format="PNG")
    except FileExistsError:
        print(f"Preserved {path}")


def structure():
    atlas = Image.new("RGBA", (266, 134))
    for index in range(8):
        tile = Image.new("RGBA", (64, 64))
        draw = ImageDraw.Draw(tile)
        if index in (0, 1, 4):
            fill = "#254752" if index == 4 else "#356568"
            draw.rectangle((0, 0, 63, 63), fill, "#19313e", 2)
            draw.rectangle((3, 3, 60, 6), "#a6c7a3" if index != 4 else "#476877")
            draw.line((5, 53, 59, 53), "#567981", 2)
            draw.line([(17, 45), (28, 23), (48, 23)], "#4d8990", 3)
            for x in (8, 54):
                draw.rectangle((x, 10, x + 3, 13), "#d1ba86")
            if index == 1:
                draw.rectangle((22, 26, 42, 39), "#244855", "#76b7a8", 2)
        elif index == 2:
            draw.polygon([(0, 63), (63, 0), (63, 63)], "#356568")
            draw.line((0, 63, 63, 0), "#a6c7a3", 4)
            draw.line((29, 60, 58, 31), "#6ea5a2", 2)
        elif index == 3:
            draw.rectangle((0, 0, 63, 15), "#2c7379", "#19313e", 2)
            draw.line((0, 1, 63, 1), "#b3e0c3", 3)
            for x in (7, 25, 43):
                draw.line((x, 12, x + 8, 5), "#83b99d", 2)
        elif index == 5:
            draw.rounded_rectangle((9, 4, 55, 59), 5, "#234552", "#4d8491", 3)
            draw.line((16, 50, 46, 14), "#567984", 4)
        elif index == 6:
            draw.rectangle((0, 0, 63, 63), "#263744", "#151f2b", 3)
            draw.line((5, 6, 59, 6), "#cb895d", 4)
        else:
            draw.line([(1, 58), (15, 42), (51, 42), (63, 58)], "#7dbab1", 4)
            draw.rectangle((26, 46, 38, 62), "#e8a65e")
        atlas.paste(tile, (2 + index % 4 * 66, 2 + index // 4 * 66))
    save(atlas, "structure")


def signals():
    atlas = Image.new("RGBA", (128, 64))
    draw = ImageDraw.Draw(atlas)
    draw.rounded_rectangle((3, 3, 60, 60), 7, "#273742", "#87a9a5", 2)
    draw.polygon([(17, 15), (48, 15), (48, 24), (27, 24), (27, 48), (17, 48)], "#eeba68")
    draw.ellipse((40, 38, 49, 47), "#79e6c8")
    draw.rectangle((9, 9, 12, 12), "#ff777e")
    draw.line([(67, 9), (121, 9), (121, 56), (67, 56), (67, 9)], "#5da6a3", 3)
    draw.polygon([(78, 26), (102, 26), (102, 18), (115, 32), (102, 47), (102, 39), (78, 39)], "#edb36a")
    save(atlas, "signals")


def skyline():
    art = Image.new("RGBA", (768, 1024))
    draw = ImageDraw.Draw(art)
    towers = [(23, 334, 95), (152, 460, 70), (251, 230, 124),
              (421, 490, 112), (572, 304, 142), (727, 591, 40)]
    for i, (x, y, width) in enumerate(towers):
        draw.polygon([(x, 1023), (x, y + 36), (x + width // 2, y),
                      (x + width, y + 36), (x + width, 1023)], "#243949")
        draw.line((x + width // 2, y, x + width // 2, y - 38), "#4b666e", 3)
        for row in range(y + 68, 1024, 51):
            draw.rectangle((x + 12, row, x + width - 12, row + 4), "#36585e")
            if (row // 51 + i) % 3 == 0:
                draw.rectangle((x + 17, row + 9, x + 25, row + 16), "#a08058")
    save(art, "skyline")
    art = Image.new("RGBA", (224, 352))
    draw = ImageDraw.Draw(art)
    draw.polygon([(0, 0), (224, 0), (224, 27), (65, 27), (49, 49), (49, 352), (18, 352), (18, 29), (0, 29)],
                 "#152a36")
    draw.line([(8, 7), (214, 7)], "#7aada3", 5)
    draw.line([(27, 37), (27, 349)], "#416673", 5)
    for y in range(61, 350, 58):
        draw.rectangle((34, y, 43, y + 9), "#cf905c")
    save(art, "gantry")


def pump_conduits():
    art = Image.new("RGBA", (768, 896), "#242434")
    draw = ImageDraw.Draw(art)
    for y, color in [(60, "#333148"), (265, "#433b55"), (480, "#333148"), (680, "#584656")]:
        draw.rectangle((0, y, 767, y + 46), color)
        draw.line((0, y + 7, 768, y + 7), "#77677b", 3)
        for x in range(0, 768, 96):
            draw.rectangle((x + 22, y - 3, x + 36, y + 50), "#534b62", "#272433", 2)
    for x, y in [(80, 146), (364, 349), (617, 132)]:
        draw.rounded_rectangle((x, y, x + 82, y + 63), 11, "#57445b", "#8e7786", 3)
        draw.ellipse((x + 15, y + 12, x + 53, y + 50), "#272c3b", "#dbac81", 3)
        draw.line((x + 34, y + 31, x + 43, y + 21), "#ffd69f", 3)
        draw.ellipse((x + 61, y + 26, x + 70, y + 35), "#adcfac")
    save(art, "pump-conduits")


if __name__ == "__main__":
    ROOT.mkdir(parents=True, exist_ok=True)
    structure()
    signals()
    skyline()
    pump_conduits()
