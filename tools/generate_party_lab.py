"""Generate original expedition sprites, portraits, and editable Tiled party rooms."""
import json
from PIL import Image, ImageDraw
from generate_character_lab import ROOT, Room, draw_character, write


def read(path):
  return json.loads((ROOT / path).read_text())


def sprites():
  metadata = read("art/combat-sprites.json")
  for name, width, height, color, feature in [
      ("rivet", 92, 138, "#e69d4d", "shield"),
      ("beacon", 54, 92, "#65dcc6", "badge")]:
    key = "party-" + name
    image = Image.new("RGBA", (width * 3, height))
    for pose in range(3):
      draw_character(ImageDraw.Draw(image), pose * width, width, height, color, feature, pose)
    image.save(ROOT / "art" / (key + ".png"))
    metadata[key] = dict(width=width, height=height, footX=width // 2, footY=height - 4, frames=3)
    portrait = image.crop((0, 0, width, height // 2))
    portrait.thumbnail((32, 32), Image.Resampling.NEAREST)
    frame = Image.new("RGBA", (36, 36), "#24364c")
    frame.alpha_composite(portrait, ((36 - portrait.width) // 2, (36 - portrait.height) // 2))
    frame.save(ROOT / "art" / (key + "-portrait.png"))
    metadata[key + "-portrait"] = dict(width=36, height=36, footX=18, footY=18, frames=1)
  write(ROOT / "art/combat-sprites.json", metadata)


def checkpoint(room, x):
  spawn = room.marker("Spawn", "checkpoint-feet", x, 768)
  marker = room.marker("Checkpoint", "recovery", x - 28, 635, 56, 133)
  marker["properties"].append(dict(name="spawn", type="object", value=spawn["id"]))


def door(room, name, x, scene, entry, policy):
  room.marker("Exit", name, x, 636, 90, 132, scene=scene, entry=entry, activation="interact", party=policy)


def rooms(reserve):
  prefix = "reserve" if reserve else "party"
  hub, range_id, corridor = [f"{prefix}-{suffix}" for suffix in ("hub", "range", "corridor")]
  for name in (hub, range_id, corridor):
    room = Room()
    room.tiles_at(12, 0, 40, 1)
    room.tiles_at(13, 0, 40, 2)
    room.marker("Solid", "west-wall", 0, 0, 32, 768)
    room.marker("Solid", "east-wall", 2528, 0, 32, 768)
    room.marker("Entry", "arrival", 170, 768, entry="default", default=True)
    room.marker("Entry", "regroup-entry", 2225 if name == range_id else 2120, 768, entry="return")
    signs, structures = [], []
    if name == hub:
      if not reserve:
        room.marker("Companion", "rivet-start", 355, 768, member="rivet")
        room.marker("Companion", "beacon-start", 470, 768, member="beacon")
      room.marker("Vehicle", "cart", 650, 768, catalog="yard:cart")
      room.marker("Prop", "crate", 900, 768, catalog="crate")
      room.marker("Solid", "low-canopy", 1010, 620, 156, 38)
      structures.append((1010, 620, 156, 38))
      checkpoint(room, 1250)
      door(room, "reject-door", 1450, range_id, "default", "reject")
      door(room, "park-door", 1730, corridor, "default", "park")
      door(room, "follow-door", 2320, range_id, "default", "follow")
      signs = [(128, 548, "Reserve Lab" if reserve else "Expedition Lab"),
               (124, 586, "N/M  Switch member   H  Orders"),
               (575, 593, "C  Cart"), (930, 565, "Low canopy / jump over"),
               (1170, 582, "Checkpoint"), (1420, 590, "E  Solo only"), (1690, 590, "E  Park"),
               (2245, 590, "E  Follow")]
    elif name == range_id:
      if not reserve:
        room.marker("Companion", "rivet-regroup", 342, 768, member="rivet", entry="default")
        room.marker("Companion", "beacon-regroup", 500, 768, member="beacon", entry="default")
      door(room, "return-door", 70, hub, "return", "follow")
      room.marker("Solid", "step", 630, 742, 78, 26)
      structures.append((630, 742, 78, 26))
      room.tiles_at(9, 10, 15, 4)
      room.tiles_at(8, 14, 20, 4)
      room.marker("Environment", "plate", 985, 748, 100, 20, catalog="plate", signal="party-gate")
      room.marker("Environment", "gate", 1170, 654, 42, 114, catalog="door", signal="party-gate")
      room.marker("Actor", "guard", 1450, 768, catalog="power:guard")
      room.marker("Actor", "dummy", 1780, 768, catalog="power:dummy")
      room.marker("Environment", "damage-test", 1880, 752, 72, 16, catalog="spike")
      room.tiles_at(12, 32, 33, 0)
      room.tiles_at(10, 31, 34, 4)
      checkpoint(room, 555)
      door(room, "corridor-door", 2300, corridor, "return", "follow")
      signs = [(65, 580, "E  Return"), (620, 565, "Step / decks"), (950, 590, "Hold on plate"),
               (1275, 555, "Jump over gate for bypass"), (1460, 602, "Guard and dummy"),
               (1870, 580, "Damage / gap"), (2260, 590, "E  Corridor")]
    else:
      door(room, "hub-door", 65, hub, "return", "follow")
      door(room, "range-door", 2330, range_id, "return", "follow")
      room.marker("Solid", "low-beam", 1170, 608, 138, 52)
      structures.append((1170, 608, 138, 52))
      signs = [(65, 580, "E  Hub / regroup parked party"), (1010, 550, "Movement-only corridor"),
               (2270, 590, "E  Range")]
    room.save(name, signs, structures)
    patch = read("tiled/vehicle-yard.json" if name != corridor else "tiled/power-corridor.json")
    patch["map"] = f"maps/{name}.tmj"
    write(ROOT / f"tiled/{name}.json", patch)
  return hub, range_id, corridor


def content():
  characters = read("loadout-characters.json")
  characters.pop("roster")
  for name in ("rivet", "beacon"):
    characters["characters"][name] = dict(name=name.title(), baseForm=name, forms=[name],
                                          portrait=f"party-{name}-portrait")
  characters["characters"]["rivet"]["startingEquipment"] = ["power:boots"]
  characters["forms"]["rivet"] = dict(name="Shield", profile="hybrid", actor="sandbox:hybrid",
    art="party-rivet", width=72, height=128, hurt=dict(x=-34, y=-124, width=68, height=124),
    rules=dict(hp=13), melee="bulwark-breaker", rangedEnabled=False,
    movement=dict(walkSpeed=280, runSpeed=380, jumpSpeed=610), resistance=dict(contact=0.65))
  characters["forms"]["beacon"] = dict(name="Scout", profile="hybrid", actor="sandbox:gunner",
    art="party-beacon", width=42, height=88, hurt=dict(x=-18, y=-84, width=36, height=84),
    rules=dict(hp=3))
  write(ROOT / "party-characters.json", characters)

  rules = read("vehicle-rules.json")
  rules["combat"]["lives"] = 4
  rules["party"] = dict(available=True, travel="follow")
  write(ROOT / "party-rules.json", rules)
  inputs = read("vehicle-input.json")
  for action, key, button in [("NextMember", "M", "RightTrigger1"), ("PreviousMember", "N", "LeftTrigger1"),
                              ("PartyOrder", "H", "RightFaceUp")]:
    inputs["keyboard"][action] = [key]
    inputs["chords"][action] = ["MiddleLeft", button]
  write(ROOT / "party-input.json", inputs)
  for reserve in (False, True):
    names = rooms(reserve)
    name = "party-reserve" if reserve else "party"
    manifest = read("vehicle-game.json")
    manifest.update(rules="party-rules.json", input="party-input.json", entry=names[0],
                    scenes={room: f"tiled/{room}.json" for room in names},
                    characters="party-characters.json", party=f"{name}-catalog.json")
    write(ROOT / f"{name}-game.json", manifest)
    members = [dict(id="switchback", character="relay", companion=not reserve,
                    policy=dict(ranged=True, attackRange=320)),
               dict(id="rivet", character="rivet", companion=not reserve, policy=dict(speed=280))]
    if not reserve:
      members.append(dict(id="beacon", character="beacon", controllable=False,
                          policy=dict(aggressive=False, enemyTarget=False, formation=85)))
    write(ROOT / f"{name}-catalog.json", dict(leader="switchback", maxSize=3, defeat="checkpoint", members=members))


if __name__ == "__main__":
  sprites()
  content()
