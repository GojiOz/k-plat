"""Generate the original character-lab sprite sheets and initial editable Tiled rooms."""
import json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1] / "content"


def write(file, data):
  file.write_text(json.dumps(data, indent=2) + "\n")


def draw_character(draw, x, w, h, color, feature, pose):
  dark = "#142130"
  glass = "#d5fafd"
  cx = x + w // 2
  foot = h - 4
  top = max(7, h // 10)
  head = max(12, w // 4)
  chest = (foot - top) * 3 // 5 + top
  stride = (pose - 1) * 4
  draw.polygon([(cx - head, chest - 5), (cx + head, chest - 5), (cx + head + stride, foot),
                (cx + 3, foot), (cx, chest + 8), (cx - 4, foot), (cx - head + stride, foot)], fill=dark)
  draw.rounded_rectangle((cx - head - 2, top + head, cx + head + 2, chest + 5),
                         radius=5, fill=color, outline=dark, width=3)
  draw.rounded_rectangle((cx - head + 2, top, cx + head, top + head + 13),
                         radius=6, fill=color, outline=dark, width=3)
  draw.rectangle((cx - 2, top + 8, cx + head - 4, top + 14), fill=glass)
  if feature == "scarf":
    draw.polygon([(cx + head, top + 20), (x + 8, top + 21), (x + 3, top + 35 + stride),
                  (cx + 6, top + 28)], fill="#f3a35f")
  elif feature == "blade":
    draw.line((cx + 7, chest, x + w - 6, chest - 16 - pose * 4), fill=glass, width=6)
  elif feature == "shield":
    draw.polygon([(cx - 6, chest - 22), (x + w - 6, chest - 26), (x + w - 9, chest + 1),
                  (cx + head, chest + 16), (cx + 1, chest + 4)], fill="#f0bd57", outline=dark, width=3)
  elif feature == "wing":
    draw.polygon([(cx - 9, chest), (x + 3, top + 11), (x + 9, chest + 17),
                  (cx + 1, chest + 9)], fill="#c7e8ff", outline=dark)
    draw.line((cx + 8, chest - 5, x + w - 5, chest - 13), fill=glass, width=5)
  elif feature == "fin":
    draw.polygon([(cx - 8, chest + 3), (x + 3, chest - 9), (x + 8, foot - 5)],
                 fill="#76edef", outline=dark)
  else:
    draw.ellipse((cx - 7, chest - 18, cx + 7, chest - 4), fill=glass, outline=dark)


def sprites():
  art = ROOT / "art"
  metadata = json.loads((art / "combat-sprites.json").read_text())
  designs = [
    ("dockhand", 58, 113, "#dc845b", "blade"),
    ("swift", 60, 101, "#8cdf76", "scarf"),
    ("relay", 62, 105, "#b1a3ef", "badge"),
    ("bulwark", 102, 162, "#c78547", "shield"),
    ("kite", 93, 99, "#5cafec", "wing"),
    ("newt", 70, 63, "#50c8a5", "fin"),
  ]
  for name, width, height, color, feature in designs:
    key = "forms-" + name
    image = Image.new("RGBA", (width * 3, height))
    for pose in range(3):
      draw_character(ImageDraw.Draw(image), pose * width, width, height, color, feature, pose)
    image.save(art / (key + ".png"))
    metadata[key] = dict(width=width, height=height, footX=width // 2, footY=height - 4, frames=3)
    if name in ("dockhand", "swift", "relay"):
      portrait = image.crop((0, 0, width, height // 2))
      portrait.thumbnail((40, 40), Image.Resampling.NEAREST)
      frame = Image.new("RGBA", (48, 48), "#263754")
      frame.alpha_composite(portrait, ((48 - portrait.width) // 2, 8))
      frame.save(art / (key + "-portrait.png"))
      metadata[key + "-portrait"] = dict(width=48, height=48, footX=48, footY=48, frames=1)
  write(art / "combat-sprites.json", metadata)


class Room:
  def __init__(self):
    self.width = 40
    self.height = 14
    self.tiles = [0] * (self.width * self.height)
    self.objects = []

  def tiles_at(self, row, start, end, tile):
    for column in range(start, end):
      self.tiles[row * self.width + column] = tile

  def marker(self, cls, id, x, y, width=0, height=0, **props):
    types = {str: "string", bool: "bool", int: "int"}
    properties = [dict(name="id", type="string", value=id)]
    properties += [dict(name=k, type=types[type(v)], value=v) for k, v in props.items()]
    obj = dict(id=len(self.objects) + 1, name=id, type=cls, x=x, y=y, width=width,
               height=height, rotation=0, visible=True, properties=properties)
    if width == 0:
      obj["point"] = True
    self.objects.append(obj)
    return obj

  def save(self, name, signs, structures=()):
    width = self.width * 64
    height = self.height * 64
    image = Image.new("RGBA", (width, height))
    draw = ImageDraw.Draw(image)
    for x, y, w, h in structures:
      draw.rectangle((x, y, x + w - 1, y + h - 1), fill="#294354", outline="#7b9d9e", width=3)
      draw.line((x + 3, y + h - 9, x + w - 4, y + h - 9), fill="#d6ab69", width=3)
      for bolt in range(x + 10, x + w - 5, 24):
        draw.ellipse((bolt, y + 10, bolt + 4, y + 14), fill="#91b5ac")
    for x, y, label in signs:
      scale = 2
      glyphs = Image.new("RGBA", (len(label) * 7 + 10, 21))
      stamp = ImageDraw.Draw(glyphs)
      stamp.rectangle((0, 0, glyphs.width - 1, 18), fill="#1b3041", outline="#6c91a1")
      stamp.text((5, 3), label, fill="#e1f2da")
      image.alpha_composite(glyphs.resize((glyphs.width * scale, 42), Image.Resampling.NEAREST), (x, y))
    image.save(ROOT / "tiled" / "art" / (name + "-signs.png"))
    layers = [
      dict(id=1, name="Lab signs", type="imagelayer", image=f"../art/{name}-signs.png", x=0, y=0,
           opacity=1, visible=True),
      dict(id=2, name="Structural cells", type="tilelayer", x=0, y=0, width=self.width,
           height=self.height, data=self.tiles, opacity=1, visible=True,
           properties=[dict(name="role", type="string", value="collision")]),
      dict(id=3, name="Gameplay", type="objectgroup", x=0, y=0, opacity=1, visible=True,
           properties=[dict(name="role", type="string", value="gameplay")], objects=self.objects),
    ]
    write(ROOT / "tiled" / "maps" / (name + ".tmj"),
          dict(type="map", version="1.10", tiledversion="1.11.2", orientation="orthogonal",
               renderorder="right-down", infinite=False, width=self.width, height=self.height,
               tilewidth=64, tileheight=64, nextlayerid=4, nextobjectid=len(self.objects) + 1,
               tilesets=[dict(firstgid=1, source="../tilesets/structure.tsj")], layers=layers))


def rooms():
  hall = Room()
  hall.tiles_at(12, 0, 40, 1)
  hall.tiles_at(13, 0, 40, 2)
  hall.tiles_at(9, 6, 9, 2)
  hall.tiles_at(7, 27, 34, 4)
  hall.tiles_at(11, 16, 17, 3)
  hall.tiles_at(11, 17, 18, 1)
  hall.tiles_at(11, 18, 19, 0x80000003)
  hall.marker("Solid", "return-ceiling", 879, 640, 112, 54)
  hall.marker("Entry", "arrival", 150, 768, entry="default", default=True)
  hall.marker("Entry", "return", 2190, 768, entry="return")
  hall.marker("Unlock", "kite-license", 1152, 680, 56, 88, kind="form", target="kite")
  hall.marker("Unlock", "grapple-license", 1248, 680, 56, 88, kind="ability", target="winch")
  hall.marker("Traversal", "coolant", 1370, 662, 172, 106, kind="water", currentX=55)
  hall.marker("Grapple", "canopy-anchor", 1705, 415, mode="pull")
  hall.marker("Exit", "gantry-door", 1940, 340, 96, 108, scene="forms-foundry", entry="default", activation="interact")
  hall.marker("Exit", "floor-door", 2330, 650, 100, 118, scene="forms-foundry", entry="default", activation="interact")
  hall.marker("Prop", "relay-crate", 705, 768, catalog="crate")
  hall.save("forms-concourse", [(90, 588, "RELAY CONCOURSE"), (350, 538, "ARMOR CLEARANCE"),
    (850, 582, "NEWT RETURN TEST"), (1105, 606, "KITE / WINCH"), (1660, 308, "GRAPPLE CANOPY"),
    (1900, 306, "UPPER DOOR"), (2250, 585, "FLOOR DOOR")], [(879, 640, 112, 54)])

  foundry = Room()
  foundry.tiles_at(12, 0, 32, 1)
  foundry.tiles_at(13, 0, 32, 2)
  foundry.tiles_at(12, 37, 40, 1)
  foundry.tiles_at(13, 37, 40, 2)
  foundry.tiles_at(8, 11, 16, 4)
  foundry.tiles_at(11, 18, 19, 3)
  foundry.tiles_at(11, 19, 20, 1)
  foundry.tiles_at(11, 20, 21, 0x80000003)
  foundry.marker("Entry", "arrival", 180, 768, entry="default", default=True)
  foundry.marker("Exit", "concourse-door", 65, 650, 65, 118, scene="forms-concourse",
                 entry="return", activation="interact", held="drop")
  foundry.marker("Actor", "sparring-walker", 1410, 768, catalog="sandbox:walker")
  foundry.marker("Actor", "foundry-turret", 1770, 768, catalog="sandbox:turret")
  foundry.marker("Prop", "throw-barrel", 570, 768, catalog="barrel")
  foundry.marker("Prop", "heavy-block", 1550, 768, catalog="heavy")
  point = foundry.marker("Spawn", "watch-station", 1050, 768)
  cp = foundry.marker("Checkpoint", "watch-checkpoint", 1020, 610, 70, 158)
  cp["properties"].append(dict(name="spawn", type="object", value=point["id"]))
  mover = foundry.marker("Environment", "training-lift", 325, 580, 192, 22, catalog="shuttle")
  path = foundry.marker("Path", "lift-path", 325, 580)
  path.pop("point")
  path["polyline"] = [dict(x=0, y=0), dict(x=130, y=-156)]
  mover["properties"].append(dict(name="path", type="object", value=path["id"]))
  foundry.marker("Grapple", "deck-anchor", 1155, 442, mode="pull")
  foundry.save("forms-foundry", [(55, 570, "RETURN DOOR"), (292, 350, "MOVING LIFT"),
    (515, 598, "THROW PRACTICE"), (960, 552, "CHECKPOINT"), (1240, 565, "SPARRING"),
    (1720, 520, "TURRET"), (1900, 638, "RESPAWN PIT")])


if __name__ == "__main__":
  sprites()
  rooms()
