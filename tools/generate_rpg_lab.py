"""Generate original RPG Lab maps, item icons and demonstration catalogs."""
from PIL import Image, ImageDraw
from generate_character_lab import ROOT, write
from generate_world_lab import area, exit_at, make_room, read


def maps():
  room, signs = make_room("rpg-hub", [(120, 500, "Copperline Station"), (100, 553, "P: character sheet"),
    (425, 540, "E: Rivet"), (630, 540, "E: Beacon"), (815, 540, "Supply locker"), (1610, 540, "E: Survey path"),
    (2100, 540, "E: Warden lift")], True)
  area(room, "Progression", "recruit-rivet", 460, "rivet", "Recruit Rivet into reserve for 3 brass")
  area(room, "Progression", "recruit-beacon", 630, "beacon", "Recruit Beacon as a companion for 3 brass")
  for index, item in enumerate(("salve", "treads", "tonic", "cells", "ore")):
    room.marker("RpgPickup", f"supply-{item}", 820 + index * 100, 705, 40, 63, pickup=f"rpg:{item}")
  room.marker("Entry", "lift-return", 1950, 768, entry="lift")
  exit_at(room, "survey-door", 1700, "rpg-path")
  area(room, "StagePortal", "warden-lift", 2210, "vault", "Interact to enter the vault")
  room.save("rpg-hub", signs)

  room, signs = make_room("rpg-path", [(60, 550, "E: Station"), (390, 500, "Survey Path"),
    (820, 540, "Calibration beacon"), (2110, 540, "E: Training field")])
  exit_at(room, "station-door", 75, "rpg-hub")
  area(room, "Progression", "calibration", 875, "calibration", "Calibrate for XP and brass")
  exit_at(room, "field-door", 2220, "rpg-field")
  room.save("rpg-path", signs)

  room, signs = make_room("rpg-field", [(50, 540, "E: Survey path"), (640, 530, "Scrap sentry"),
    (1630, 535, "E: Lift bypass"), (2100, 540, "E: Station shortcut")], True)
  exit_at(room, "path-door", 75, "rpg-path")
  room.marker("Actor", "sentry", 780, 768, catalog="rpg:sentry")
  area(room, "StagePortal", "vault-bypass", 1700, "vault", "Use the training-field lift")
  exit_at(room, "station-shortcut", 2200, "rpg-hub", "lift", condition="trained",
          hint="Requires level 3 and Ion Training. The survey path stays open.")
  room.save("rpg-field", signs)

  room, signs = make_room("rpg-vault", [(130, 510, "Copperline Vault"), (610, 535, "Strike while the shield opens"),
    (2070, 535, "E: Warden seal")], True)
  area(room, "StagePortal", "return-lift", 60, "station", "Return to Copperline Station")
  room.marker("Actor", "warden", 1310, 768, catalog="sandbox:core")
  area(room, "StageOutcome", "warden-seal", 2130, "seal", "Defeat the Warden to claim the seal", boss="warden")
  room.save("rpg-vault", signs)


def icons():
  folder = ROOT / "rpg-art"
  folder.mkdir(exist_ok=True)
  for name, color in (("salve", "#6fd0a0"), ("treads", "#e9a86a"), ("tonic", "#bba2ff"),
                      ("cells", "#7db8f2"), ("ore", "#c9977c"), ("seal", "#f1d478")):
    icon = Image.new("RGBA", (32, 32))
    draw = ImageDraw.Draw(icon)
    draw.rounded_rectangle((2, 2, 29, 29), radius=5, fill="#1c3044", outline=color, width=2)
    if name == "treads":
      draw.polygon([(9, 7), (18, 7), (19, 17), (25, 19), (25, 24), (8, 24)], fill=color)
    elif name == "seal":
      draw.polygon([(16, 5), (24, 16), (16, 26), (8, 16)], fill=color)
    else:
      draw.rectangle((12, 7, 19, 12), fill=color)
      draw.rounded_rectangle((9, 12, 22, 24), radius=3, fill=color)
      draw.line((12, 18, 19, 18), fill="#1c3044", width=2)
    icon.save(folder / f"{name}.png")


def catalogs():
  manifest = read("world-game.json")
  manifest.update(entry="rpg-hub", input="rpg-input.json", world="rpg-world.json", party="rpg-party.json",
                  loadout="rpg-loadouts.json", combat="combat/rpg-catalog.json", rpg="rpg.json")
  manifest["scenes"] = {f"rpg-{name}": f"tiled/rpg-{name}.json" for name in ("hub", "path", "field", "vault")}
  write(ROOT / "rpg-game.json", manifest)
  inputs = read("world-input.json")
  inputs["keyboard"]["RpgMenu"] = ["P"]
  inputs["chords"]["RpgMenu"] = ["MiddleLeft", "RightFaceLeft"]
  write(ROOT / "rpg-input.json", inputs)
  write(ROOT / "rpg-party.json", dict(leader="switchback", maxSize=2, defeat="respawn", members=[
    dict(id="switchback", character="relay", companion=False),
    dict(id="rivet", character="rivet", companion=False, candidate=True),
    dict(id="beacon", character="beacon", companion=True, controllable=False, candidate=True,
         policy=dict(aggressive=False, enemyTarget=False))]))
  loadouts = read("loadout-catalog.json")
  loadouts["equipment"]["rpg:treads"] = dict(name="Copper Treads", slot="feet", category="gear", modifiers=dict(speed=1.12))
  for name in ("salve", "treads", "tonic", "cells", "ore"):
    loadouts["pickups"][f"rpg:{name}"] = dict(rpg=dict(items={name: 2 if name == "salve" else 1}))
  write(ROOT / "rpg-loadouts.json", loadouts)
  combat = read("combat/power-catalog.json")
  combat["actors"]["rpg:sentry"] = dict(combat["actors"]["sandbox:walker"],
    rules=dict(hp=3, respawn="never"), dropPickup="rpg:ore")
  write(ROOT / "combat/rpg-catalog.json", combat)
  items = dict(
    ore=dict(name="Copper ore", category="material", stack=8, description="Practice material."),
    salve=dict(name="Green salve", category="consumable", stack=5, heal=3, description="Restore 3 HP."),
    treads=dict(name="Copper treads", category="equipment", stack=1, equipment="rpg:treads", description="12% movement speed."),
    tonic=dict(name="Surge tonic", category="consumable", stack=3, effect="power:surge", description="Temporary surge effect."),
    cells=dict(name="Flux vial", category="consumable", stack=3, pool="flux", refill=100, description="Restore 100 flux."),
    seal=dict(name="Warden seal", category="key", stack=1, description="Vault completion token."))
  for name, item in items.items():
    item["icon"] = f"rpg-art/{name}.png"
  write(ROOT / "rpg.json", dict(thresholds=[0, 10, 25, 60, 100, 180], slots=4, currencyName="Brass", currencyCap=999,
    attributePoints=2, skillPoints=1, abilityPoints=1, items=items,
    ranks=dict(grit=dict(name="Grit", max=5, automatic=1, description="+1 maximum HP per rank."),
               drive=dict(name="Drive", max=6, description="+20 walk/run, +1 damage per rank.", order=1),
               ion=dict(name="Ion Handling", kind="skill", max=3, requires=dict(drive=1), order=2)),
    learn=dict(ion=dict(name="Ion Training", kind="weapon", target="power:ion", level=3, cost=1, requires=dict(ion=1))),
    starts=dict(rivet=dict(level=2, ranks=dict(grit=2))),
    mappings=[dict(rank="grit", target="hp"), dict(rank="drive", target="damage"),
              dict(rank="drive", target="walk", coefficient=20), dict(rank="drive", target="run", coefficient=20),
              dict(rank="grit", target="pool/flux", coefficient=10), dict(rank="grit", target="lift", coefficient=0.5)],
    defeats={"rpg-field/sentry": dict(experience=30, currency=2), "rpg-vault/warden": dict(experience=55, recipient="recruited")}))
  write(ROOT / "rpg-world.json", dict(start="station",
    regions=dict(copperline=dict(name="Copperline", presentation="direct")),
    nodes=dict(station=dict(name="Copperline Station", stage="station", region="copperline", x=340, y=400,
              kind="hub", unlocked=True, links=["vault"]),
               vault=dict(name="Copperline Vault", stage="vault", region="copperline", x=860, y=400,
              unlocked=True, links=["station"])),
    conditions=dict(trained=dict(kind="all", terms=[dict(kind="level", minimum=3), dict(kind="learned", id="ion")])),
    discoveries=dict(calibration=dict(rpg=dict(experience=25, currency=5)), rivet=dict(rpg=dict(recruit="rivet", currency=-3)),
                     beacon=dict(rpg=dict(recruit="beacon", currency=-3))),
    stages=dict(station=dict(scene="rpg-hub", rooms=["rpg-hub", "rpg-path", "rpg-field"], outcomes={}),
                vault=dict(scene="rpg-vault", rooms=["rpg-vault"], attempt="fresh", outcomes=dict(
                  seal=dict(name="Warden seal secured", destination="hub", node="station", entry="lift",
                    grant=dict(rpg=dict(experience=15, items=dict(seal=1), currency=8))))))))


if __name__ == "__main__":
  maps()
  icons()
  catalogs()
