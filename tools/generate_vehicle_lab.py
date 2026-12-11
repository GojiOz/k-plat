"""Generate original vehicle art and editable Tiled training rooms."""
import json
from PIL import Image, ImageDraw
from generate_character_lab import ROOT, Room, write


def sprites():
    art = ROOT / "art"
    metadata = json.loads((art / "combat-sprites.json").read_text())
    designs = [
        ("roo", 96, 112, "#75cb7a"),
        ("cart", 116, 56, "#eca45b"),
        ("skiff", 128, 76, "#56c9e9"),
        ("rig", 104, 130, "#ad93e2"),
    ]
    ink = "#172332"
    for name, width, height, paint in designs:
        key = "vehicle-" + name
        image = Image.new("RGBA", (width * 3, height))
        for frame in range(3):
            part = Image.new("RGBA", (width, height))
            d = ImageDraw.Draw(part)
            if name == "roo":
                d.polygon([(4, 84), (24, 57), (71, 66), (88, 44), (95, 64), (76, 92), (31, 93)],
                          fill=paint, outline=ink, width=3)
                d.ellipse((71, 40, 90, 66), fill=paint, outline=ink, width=2)
                d.polygon([(76, 47), (69, 22), (78, 26), (83, 46)], fill=paint, outline=ink)
                d.ellipse((83, 49, 87, 53), fill=ink)
                d.rounded_rectangle((35, 62, 68, 73), 4, fill="#e7ae55", outline=ink)
                for x in (33, 65):
                    d.line((x, 85, x - 6 + frame * 3, 105, x + 7, 108), fill=ink, width=8)
            elif name == "cart":
                d.polygon([(5, 19), (35, 19), (51, 5), (83, 5), (95, 23), (111, 24), (113, 42),
                           (9, 43)], fill=paint, outline=ink, width=3)
                d.polygon([(55, 10), (80, 10), (88, 23), (44, 23)], fill="#294255")
                for x in (26, 91):
                    d.ellipse((x - 12, 31, x + 12, 55), fill=ink, outline="#445468", width=3)
                    d.line((x - 5, 40 + frame, x + 5, 46 - frame), fill="#d9dbb4", width=3)
                d.rectangle((101, 28, 110, 32), fill="#fff4b1")
            elif name == "skiff":
                d.ellipse((32, 8, 92, 54), fill="#daedfb", outline=ink, width=3)
                d.polygon([(4, 40), (44, 27), (85, 31), (121, 51), (105, 65), (21, 62)],
                          fill=paint, outline=ink, width=3)
                d.line((26, 50, 92, 51, 107, 56), fill="#d8f7f6", width=4)
                for x in (37, 88):
                    d.rounded_rectangle((x - 12, 59, x + 12, 73), 4, fill=ink)
                    d.line((x - 6, 67 + frame, x + 6, 67 + frame), fill="#f6b75d", width=2)
            else:
                d.rounded_rectangle((26, 6, 83, 73), 8, fill=paint, outline=ink, width=4)
                d.rectangle((39, 18, 77, 36), fill="#354564", outline=ink, width=2)
                d.line((45, 24, 72, 24), fill="#99edf6", width=5)
                d.rounded_rectangle((9, 44, 34, 86), 4, fill="#8470bb", outline=ink, width=3)
                d.rectangle((70, 50, 98 + frame * 2, 68), fill="#8470bb", outline=ink, width=3)
                for x in (32, 65):
                    d.line((x + 4, 72, x, 110, x + 16, 123), fill=ink, width=15)
                    d.rectangle((x - 9, 117, x + 18, 128), fill=paint, outline=ink, width=3)
            image.alpha_composite(part, (frame * width, 0))
        image.save(art / (key + ".png"))
        metadata[key] = dict(width=width, height=height, footX=width // 2, footY=height, frames=3)
    write(art / "combat-sprites.json", metadata)


def rooms():
    yard = Room()
    bay = Room()
    for room in (yard, bay):
        room.tiles_at(12, 0, 40, 1)
        room.tiles_at(13, 0, 40, 2)
    for room in (yard, bay):
        room.marker("Solid", "west-wall", 0, 0, 32, 768)
        room.marker("Solid", "east-wall", 2528, 0, 32, 768)
        room.marker("Solid", "ceiling", 32, 0, 2496, 32)
    yard.tiles_at(11, 19, 20, 3)
    yard.tiles_at(11, 20, 22, 1)
    yard.tiles_at(11, 22, 23, 0x80000003)
    yard.tiles_at(8, 12, 20, 4)
    yard.marker("Entry", "arrival", 150, 768, entry="default", default=True)
    yard.marker("Entry", "return", 2050, 768, entry="return")
    yard.marker("Vehicle", "roo", 326, 768, catalog="yard:roo")
    yard.marker("Vehicle", "cart", 652, 768, catalog="yard:cart", transferable=True)
    yard.marker("Vehicle", "skiff", 1550, 768, catalog="yard:skiff")
    yard.marker("Prop", "yard-crate", 862, 650, catalog="crate")
    yard.marker("Solid", "low-roof", 778, 650, 168, 53)
    yard.marker("Exit", "transfer-door", 2320, 644, 115, 124, scene="vehicle-bay",
                entry="dock", activation="interact", mounted="transfer")
    yard.marker("Exit", "foot-door", 1725, 644, 92, 124, scene="vehicle-bay",
                entry="default", activation="interact", mounted="reject")
    yard.save("vehicle-yard", [
        (125, 581, "C / BACK + RIGHT FACE  Board"),
        (283, 500, "Hopper  Jump and patrol"),
        (544, 590, "Cart  Shift accelerate / Down brake"),
        (1455, 534, "Skiff  Jump then Q + direction"),
        (1660, 595, "Walk-only exit"),
        (2247, 595, "E  Transfer cart"),
    ], [(778, 650, 168, 53)])

    bay.tiles_at(7, 10, 18, 4)
    bay.marker("Entry", "arrival", 155, 768, entry="default", default=True)
    bay.marker("Entry", "dock", 350, 768, entry="dock")
    bay.marker("Exit", "cart-return", 65, 640, 64, 128, scene="vehicle-yard",
               entry="return", activation="interact", mounted="transfer")
    bay.marker("Exit", "leave-door", 2300, 640, 110, 128, scene="vehicle-yard",
               entry="return", activation="interact", mounted="leave")
    bay.marker("Vehicle", "rig", 560, 768, catalog="yard:rig")
    bay.marker("Environment", "plate", 770, 748, 105, 20, catalog="plate", signal="bay-door")
    bay.marker("Environment", "gate", 910, 654, 48, 114, catalog="door", signal="bay-door")
    bay.marker("Environment", "lift", 1050, 757, 192, 11, catalog="physical-shuttle")
    path = bay.marker("Path", "lift-path", 1050, 757)
    path.pop("point")
    path["polyline"] = [dict(x=0, y=0), dict(x=0, y=-272)]
    bay.objects[-2]["properties"].append(dict(name="path", type="object", value=path["id"]))
    spawn = bay.marker("Spawn", "bay-spawn", 1320, 768)
    checkpoint = bay.marker("Checkpoint", "bay-checkpoint", 1290, 630, 60, 138)
    checkpoint["properties"].append(dict(name="spawn", type="object", value=spawn["id"]))
    bay.marker("Environment", "spikes", 1650, 752, 96, 16, catalog="spike")
    bay.marker("Actor", "range-target", 1940, 768, catalog="power:guard")
    bay.save("vehicle-bay", [
        (85, 590, "E  Return cart"),
        (454, 564, "Rig  I fires / armor absorbs hits"),
        (741, 592, "Plate and gate"),
        (1018, 570, "Lift / Down + Jump to drop"),
        (1287, 565, "Checkpoint"),
        (1575, 590, "Damage range"),
        (2208, 590, "E  Park and leave"),
    ])


if __name__ == "__main__":
    sprites()
    rooms()
