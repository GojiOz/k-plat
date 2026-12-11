"""Generate the original World Lab rooms, selector artwork and demonstration catalogs."""
import json
from PIL import Image, ImageDraw
from generate_character_lab import ROOT, Room, write


def read(path):
  return json.loads((ROOT / path).read_text())


def area(room, kind, name, x, target, hint, **extra):
  room.marker(kind, name, x, 616, 96, 152, target=target,
              activation="interact", hint=hint, **extra)


def exit_at(room, name, x, scene, entry="default", **extra):
  room.marker("Exit", name, x, 616, 96, 152, scene=scene,
              entry=entry, activation="interact", **extra)


def make_room(name, signs, combat=False, gaps=()):
  room = Room()
  room.tiles_at(12, 0, 40, 1)
  room.tiles_at(13, 0, 40, 2)
  for start, end in gaps:
    room.tiles_at(12, start, end, 0)
    room.tiles_at(13, start, end, 0)
  room.marker("Entry", "arrival", 180, 768, entry="default", default=True)
  patch = read("tiled/party-hub.json" if combat else "tiled/party-corridor.json")
  patch["map"] = f"maps/{name}.tmj"
  write(ROOT / f"tiled/{name}.json", patch)
  return room, signs


def rooms():
  name = "world-station"
  room, signs = make_room(name, [(100, 510, "Lantern Station"), (112, 568, "E: Coast map"),
    (460, 550, "Cart"), (730, 550, "Crate"), (988, 550, "E: Order board"),
    (1290, 550, "E: Arena grid"), (1655, 550, "E: Service walk"), (2050, 550, "E: Powered shortcut"), (2235, 480, "E: Reef portal")], True)
  room.marker("Companion", "rivet-start", 335, 768, member="rivet")
  room.marker("Companion", "beacon-start", 430, 768, member="beacon")
  room.marker("Vehicle", "station-cart", 580, 768, catalog="yard:cart")
  room.marker("Prop", "station-crate", 800, 768, catalog="crate")
  room.marker("Actor", "station-dummy", 1170, 768, catalog="power:dummy")
  room.marker("Entry", "service-arrival", 1660, 768, entry="service")
  area(room, "WorldMenu", "coast-board", 172, "coast", "Interact to open the Coast map")
  area(room, "WorldMenu", "order-board", 1020, "arcade", "Interact to open the order board")
  area(room, "WorldMenu", "arena-grid", 1330, "arena", "Interact to open the arena grid")
  exit_at(room, "safe-walk", 1690, "world-walk")
  exit_at(room, "power-shortcut", 2150, "world-vault", entry="shortcut", condition="ion-owned",
          hint="The controller needs the Ion weapon. Try the service walk.")
  area(room, "StagePortal", "reef-portal", 2320, "reef", "Interact to travel to the Hidden Reef")
  room.save(name, signs)

  name = "world-walk"
  room, signs = make_room(name, [(80, 560, "E: Station"), (385, 520, "Service walk"),
    (1040, 525, "Survey beacon"), (2135, 545, "E: Vault")])
  exit_at(room, "station-door", 60, "world-station", "service")
  room.marker("Progression", "survey-beacon", 1100, 650, 80, 118, target="survey")
  exit_at(room, "vault-door", 2210, "world-vault")
  room.save(name, signs)

  name = "world-vault"
  room, signs = make_room(name, [(70, 550, "E: Service walk"), (550, 510, "Coast survey relay"),
    (1620, 550, "E: Station shortcut (Ion)")])
  room.marker("Entry", "shortcut-arrival", 1900, 768, entry="shortcut")
  exit_at(room, "walk-door", 75, "world-walk")
  exit_at(room, "station-shortcut", 1745, "world-station", "service", condition="ion-owned",
          hint="Ion weapon required. Return through the west service door.")
  room.save(name, signs)

  name = "world-breakwater"
  room, signs = make_room(name, [(125, 525, "Breakwater"), (660, 560, "Use K / Space to jump"),
    (2115, 540, "E: Signal tower")], gaps=[(16, 18)])
  exit_at(room, "tower-door", 2230, "world-tower")
  room.save(name, signs)

  name = "world-tower"
  room, signs = make_room(name, [(65, 525, "E: Breakwater"), (545, 560, "Follow shoreline to the relay"),
    (1255, 385, "E: Lookout hatch"), (2155, 540, "E: Coast relay")])
  exit_at(room, "coast-door", 70, "world-breakwater")
  room.tiles_at(11, 13, 16, 4)
  room.tiles_at(10, 16, 19, 4)
  room.tiles_at(9, 19, 24, 4)
  room.marker("StageOutcome", "lookout-hatch", 1330, 442, 100, 134, target="lookout",
              activation="interact", hint="Interact at the lookout hatch")
  area(room, "StageOutcome", "coast-relay", 2250, "relay", "Interact to restore the coast relay")
  room.save(name, signs)

  name = "world-reef"
  room, signs = make_room(name, [(130, 525, "Hidden Reef"), (1020, 525, "One-way decks"),
    (2060, 545, "E: Record discovery")], gaps=[(17, 20)])
  room.tiles_at(11, 17, 20, 4)
  area(room, "StageOutcome", "reef-signal", 2160, "reef", "Interact to record the Hidden Reef")
  room.save(name, signs)

  name = "world-boiler"
  room, signs = make_room(name, [(140, 510, "Boiler Arena"), (730, 535, "Wait for the shield to open"),
    (1900, 535, "E: Claim Ion and return")], True, [(36, 40)])
  room.marker("Actor", "boiler-warden", 1380, 768, catalog="sandbox:core")
  room.marker("Goal", "boiler-goal", 1915, 630, 120, 138)
  area(room, "StageOutcome", "boiler-reward", 2070, "boiler", "Defeat the warden and cross the goal first",
       goal=True, boss="boiler-warden")
  room.save(name, signs)

  name = "world-runway"
  room, signs = make_room(name, [(130, 520, "Runway Trial"), (850, 545, "Cross the gap | E at finish"),
    (2165, 550, "E: Finish trial")], gaps=[(19, 21)])
  room.marker("Goal", "trial-goal", 2100, 620, 80, 148)
  area(room, "StageOutcome", "trial-finish", 2250, "finish", "Interact to record the trial", goal=True)
  room.save(name, signs)
  patch = read(f"tiled/{name}.json")
  patch["rules"]["environment"] = dict(enabled=True)
  write(ROOT / f"tiled/{name}.json", patch)


def artwork():
  folder = ROOT / "world-art"
  folder.mkdir(exist_ok=True)
  terrain = Image.new("RGBA", (480, 270), "#152f45")
  draw = ImageDraw.Draw(terrain)
  for y in range(10, 266, 15):
    for x in range(15 + (y % 2) * 8, 480, 22):
      draw.line((x, y, x + 7, y), fill="#27485e")
  shore = [(0, 60), (45, 76), (84, 70), (131, 94), (173, 86), (200, 107), (259, 84),
           (296, 104), (337, 130), (385, 126), (448, 149), (479, 150), (479, 270), (0, 270)]
  draw.polygon(shore, fill="#31565a", outline="#648178", width=2)
  for x, y, label in [(82, 112, "WEST BANK"), (330, 163, "LANTERN COAST")]:
    draw.text((x, y), label, fill="#8eae9e")
  terrain.save(folder / "coast.png")
  for name, shape, color in [("station", "house", "#97d7bd"), ("relay", "beacon", "#f1c77f"),
                              ("reef", "diamond", "#efad9c"), ("arena", "diamond", "#d0cbf0")]:
    image = Image.new("RGBA", (32, 32))
    icon = ImageDraw.Draw(image)
    if shape == "house":
      icon.polygon([(4, 15), (16, 5), (28, 15), (25, 15), (25, 27), (7, 27), (7, 15)], fill=color)
      icon.rectangle((14, 19, 18, 27), fill="#29464b")
    elif shape == "beacon":
      icon.polygon([(16, 4), (25, 26), (7, 26)], fill=color)
      icon.line((5, 11, 10, 13), fill=color, width=2)
      icon.line((27, 11, 22, 13), fill=color, width=2)
    else:
      icon.polygon([(16, 3), (29, 15), (16, 28), (3, 15)], fill=color)
      icon.line((9, 15, 23, 15), fill="#29464b", width=2)
    image.save(folder / f"{name}.png")


def catalog():
  manifest = read("party-game.json")
  names = ("station", "walk", "vault", "breakwater", "tower", "reef", "boiler", "runway")
  manifest["scenes"] = {f"world-{name}": f"tiled/world-{name}.json" for name in names}
  manifest.update(entry="world-station", input="world-input.json", world="world.json", rules="world-rules.json")
  party = read("party-catalog.json")
  party["defeat"] = "respawn"
  manifest["party"] = "world-party.json"
  write(ROOT / "world-party.json", party)
  write(ROOT / "world-game.json", manifest)
  inputs = read("party-input.json")
  inputs["keyboard"]["WorldRetry"] = ["F5"]
  inputs["chords"]["WorldRetry"] = ["MiddleLeft", "RightFaceDown"]
  write(ROOT / "world-input.json", inputs)
  rules = read("party-rules.json")
  rules["party"]["enabled"] = True
  write(ROOT / "world-rules.json", rules)
  nodes, stages = {}, {}

  def node(id, title, region, stage, pos, icon, **extra):
    nodes[id] = dict(name=title, region=region, stage=stage, x=pos[0], y=pos[1],
                     icon=f"world-art/{icon}.png", **extra)

  def stage(id, rooms, outcomes, **extra):
    stages[id] = dict(scene=f"world-{rooms[0]}", rooms=[f"world-{r}" for r in rooms],
                      outcomes=outcomes, **extra)

  node("station", "Lantern Station", "coast", "station", (360, 565), "station",
       unlocked=True, links=["breakwater"], kind="hub")
  node("breakwater", "Breakwater", "coast", "breakwater", (865, 565), "relay",
       unlocked=True, links=["station", "boiler", "reef"])
  node("boiler", "Boiler Arena", "coast", "boiler", (1385, 415), "arena",
       hint="Restore the coast relay to open the arena.", condition="relay-clear",
       links=["breakwater", "grid-boiler"])
  node("reef", "Hidden Reef", "shoal", "reef", (1335, 730), "reef",
       hidden=True, links=["breakwater"])
  node("trial", "01  Runway Trial", "arcade", "runway", (435, 390), "relay", unlocked=True)
  node("follow-up", "02  Breakwater", "arcade", "arcade-breakwater", (845, 390), "relay",
       hint="Finish the Runway Trial.", condition="trial-clear", order=1)
  node("grid-boiler", "Boiler Arena", "arena", "boiler", (1605, 415), "arena",
       unlocked=True, condition="relay-clear", hint="Restore the coast relay to open the arena.", order=1)
  node("grid-trial", "Runway Trial", "arena", "runway", (330, 405), "relay", unlocked=True)
  stage("station", ["station", "walk", "vault"], {}, hint="Open a board, or explore the service walk.")
  coast_outcomes = dict(
    relay=dict(name="Coast relay restored", destination="map", grant=dict(unlock=["boiler"])),
    lookout=dict(name="Secret lookout", kind="secret", clear=False, destination="map",
                 grant=dict(unlock=["reef"], flags={"lookout": True})))
  stage("breakwater", ["breakwater", "tower"], coast_outcomes, hint="Find the relay beyond the tower door.")
  stage("arcade-breakwater", ["breakwater", "tower"], coast_outcomes, hint="Find the relay beyond the tower door.")
  stage("reef", ["reef"], dict(reef=dict(name="Reef charted", destination="map")),
        attempt="fresh", hint="Cross the decks and signal the discovery.")
  stage("boiler", ["boiler"], dict(
    boiler=dict(name="Ion weapon recovered", destination="hub", node="station", entry="service",
                grant=dict(weapon="power:ion")),
    blackout=dict(name="Boiler blackout", kind="failure", clear=False, destination="map")),
    attempt="fresh", failure="blackout", refillLives=4, refillHp=6,
    hint="Defeat the warden to reclaim the Ion weapon.")
  stage("runway", ["runway"], dict(finish=dict(name="Trial finished", destination="map",
    grant=dict(unlock=["follow-up"], add={"trials": 1}))), hint="Cross the runway and step onto the finish goal.")
  world = dict(start="station", flags=["surveyed", "lookout"], counters=["trials"], regions=dict(
    coast=dict(name="Lantern Coast", presentation="map", background="world-art/coast.png"),
    arcade=dict(name="Order Board", presentation="list"),
    arena=dict(name="Arena Grid", presentation="grid"),
    shoal=dict(name="Outer Shoal", presentation="map", background="world-art/coast.png")),
    nodes=nodes, stages=stages,
    conditions={"relay-clear": dict(kind="any", terms=[
      dict(kind="outcome", id=s, outcome="relay") for s in ("breakwater", "arcade-breakwater")]),
      "trial-clear": dict(kind="stageCleared", id="runway"),
      "ion-owned": dict(kind="all", terms=[dict(kind="weapon", id="power:ion", scope="controlled")])},
    discoveries=dict(survey=dict(flags={"surveyed": True})))
  write(ROOT / "world.json", world)


if __name__ == "__main__":
  rooms()
  artwork()
  catalog()
