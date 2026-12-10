using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class CombatLayout {
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (180, 615, "WARMUP  /  J MELEE   I TAP OR CHARGE   U QUICK SHOT"),
    (650, 730, "PATROL  /  TIMED RENEWAL"),
    (1260, 730, "TURRET  /  SHOTS STOP AT THIN WALL"),
    (2070, 730, "CHECKPOINT  /  JUMP THE PIT"),
    (2870, 730, "CAMERA RENEWAL  /  LEAVE AND RETURN"),
    (3530, 730, "PERMANENT PLACEMENT"),
    (4310, 730, "BOSS  /  STRIKE WHEN THE CORE GLOWS"),
    (5370, 730, "GOAL")
  ];

  public static SceneDefinition Build(string id, CombatCourse? combat) => new(id, new(0, 0, 5700, 1200), [
    new("west-wall", new(0, 0, 40, 900)),
    new("west-floor", new(0, 900, 2380, 100)),
    new("test-wall", new(1470, 795, 8, 105)),
    new("east-floor", new(2570, 900, 3130, 100)),
    new("east-wall", new(5660, 0, 40, 900)),
    new("air-deck", new(3150, 730, 160, 16), Surface.OneWay)
  ], new(180, 900), combat);
}
