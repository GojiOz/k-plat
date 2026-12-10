using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class Course {
  public static IReadOnlyList<string> Ids { get; } = ["course", "practice", "combat-hp", "combat-arcade", "environment", "physical", "traversal", "exotic"];
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (128, 1380, "01   WALK / RUN / STOP"),
    (930, 1260, "02   LOW CEILING / SHORT JUMP"),
    (1504, 1380, "03   COYOTE GAP / PIT RESET"),
    (2160, 1310, "04   SLOPES / WALK BOTH WAYS"),
    (2870, 1230, "05   ONE-WAY / DOWN + JUMP"),
    (3530, 1360, "06   SHAFT / HEIGHT & DISTANCE"),
    (4140, 760, "07   NARROW LANDING / WALL"),
    (128, 1510, "0"), (488, 1510, "+360"), (748, 1510, "+620")
  ];

  public static SceneDefinition Build(string id, CombatCourse? combat = null, EnvironmentDefinition? environment = null) {
    if (id == "exotic") return ExoticLayout.Build(combat);
    if (id == "traversal") return TraversalLayout.Build(combat);
    if (id == "physical") return PhysicalLayout.Build(combat);
    if (id == "environment") return EnvironmentLayout.Build(id, combat, environment);
    if (id is "combat-hp" or "combat-arcade") return CombatLayout.Build(id, combat);
    Shape[] geometry = [
      new("west", new(0, 0, 64, 1536)),
      new("runway", new(0, 1536, 1792, 128)),
      new("ceiling", new(960, 1312, 320, 64)),
      new("landing", new(1984, 1536, 320, 128)),
      new("up", new(2304, 1408, 128, 128), Surface.RiseRight),
      new("ridge", new(2432, 1408, 192, 128)),
      new("down", new(2624, 1408, 128, 128), Surface.RiseLeft),
      new("east-floor", new(2752, 1536, 2112, 128)),
      new("drop-deck", new(2880, 1328, 384, 16), Surface.OneWay),
      new("shaft-a", new(3456, 1360, 192, 16), Surface.OneWay),
      new("shaft-b", new(3648, 1184, 192, 16), Surface.OneWay),
      new("shaft-c", new(3840, 1008, 192, 16), Surface.OneWay),
      new("shaft-d", new(4032, 832, 128, 16), Surface.OneWay),
      new("shaft-e", new(4224, 656, 64, 16), Surface.OneWay),
      new("shaft-f", new(4352, 480, 192, 16), Surface.OneWay),
      new("wall", new(4480, 288, 64, 192)),
      new("summit", new(4544, 384, 320, 64)),
      new("east", new(4800, 0, 64, 1536))
    ];
    Box bounds = id == "practice" ? new(2752, 0, 2112, 1856) : new(0, 0, 4864, 1856);
    Vector2 entry = id == "practice" ? new(3072, 1328) : new(192, 1536);
    if (id == "practice") {
      geometry = geometry.Where(shape => shape.Bounds.X >= bounds.X)
        .Append(new Shape("practice-west", new(2752, 0, 64, 1536))).ToArray();
    }
    return new(id, bounds, geometry, entry);
  }
}
