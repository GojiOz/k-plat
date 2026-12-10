using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class PhysicalLayout {
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (112, 705, "Stand on the sprout and grab it"),
    (570, 680, "Low ceiling • drop, then push"),
    (1100, 700, "Heavy crate • push or hold Grab and back away"),
    (1775, 610, "Drop one crate atop another to reach the ledge"),
    (2590, 640, "Set a crate on the plate • the gate waits for clearance"),
    (3270, 650, "Ride the shuttle with a crate • test the conveyor"),
    (4210, 650, "Throw a jar or barrel at the walker and brick wall"),
    (5150, 650, "Grab the courier alive • throw it at the guard"),
    (6020, 620, "Land on the crawler and flier • Jump or Down + Jump to leave"),
    (7010, 650, "Test side contact and stomps on the plain walker"),
    (7660, 660, "Pit recovery • lost props return to their starting points"),
    (8170, 705, "Try the hazard with a fragile jar"),
    (8580, 640, "Finish")
  ];

  public static SceneDefinition Build(CombatCourse? combat) => new("physical", new(0, 0, 9200, 1250), [
    new("physical-west", new(0, 0, 64, 960)),
    new("physical-floor-a", new(64, 960, 3220, 160)),
    new("physical-floor-b", new(3610, 960, 4140, 160)),
    new("physical-floor-c", new(7960, 960, 1176, 160)),
    new("physical-east", new(9136, 0, 64, 960)),
    new("physical-ceiling", new(620, 739, 300, 70)),
    new("physical-ledge", new(2210, 635, 280, 16), Surface.OneWay),
    new("physical-safety-deck", new(3284, 1020, 326, 16), Surface.OneWay),
    new("physical-gate-cap", new(3050, 540, 48, 140)),
    new("physical-perch", new(6530, 760, 220, 16), Surface.OneWay)
  ], new(145, 960), combat);
}
