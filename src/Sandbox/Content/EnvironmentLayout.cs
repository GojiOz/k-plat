using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class EnvironmentLayout {
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (145, 655, "SHUTTLE / RIDE ACROSS OR JUMP"),
    (1120, 645, "INTERACT TO CALL THE LIFT / DOWN + JUMP TO DROP"),
    (1780, 470, "DIAGONAL DECK"),
    (2210, 735, "CONVEYOR / WALK AGAINST THE BELT"),
    (2780, 735, "ICE / WIND"),
    (3300, 675, "SPRING / CRUMBLE AND REFORM"),
    (4020, 665, "BUMP CACHE / BREAK WALL"),
    (4445, 635, "SHUTTER / SHOTS STOP HERE"),
    (4750, 700, "COLLECT KEY / INTERACT AT THE GATE"),
    (5420, 680, "PRESSURE PLATE / WATCH THE TRAP"),
    (5970, 685, "SPIKES / LAVA"),
    (6590, 675, "CRUSHER / WAIT FOR THE RETURN"),
    (7230, 730, "FINISH")
  ];

  public static SceneDefinition Build(string id, CombatCourse? combat, EnvironmentDefinition? environment) =>
    new(id, new(0, 0, 7600, 1250), [
      new("west", new(0, 0, 40, 900)),
      new("west-floor", new(40, 900, 690, 120)),
      new("east-bank", new(1060, 900, 1140, 120)),
      new("belt-base", new(2200, 924, 1140, 96)),
      new("spring-base", new(3340, 900, 2790, 120)),
      new("lava-base", new(6130, 990, 260, 55)),
      new("finish-floor", new(6390, 900, 1170, 120)),
      new("east", new(7560, 0, 40, 900))
    ], new(150, 900), combat, environment);
}
