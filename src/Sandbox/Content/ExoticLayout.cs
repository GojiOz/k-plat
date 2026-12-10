using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class ExoticLayout {
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (110, 740, "F4: Grappler (swing), Puller, Gravity, Crawler or Exotic Lab"),
    (110, 780, "Grapple: aim up-right  |  Hold Run for pull on Exotic Lab"),
    (825, 710, "Swing across  |  Up reels in, Down pays out  |  Jump releases"),
    (1730, 750, "Moving anchor  |  Throw a shot while attached"),
    (2440, 785, "Use switch to open gate  |  Closed gate blocks the anchor"),
    (3200, 748, "Flip under the roof  |  Jump away from ceiling"),
    (4130, 800, "One-way and slope supply no underside support"),
    (4750, 735, "Moving ceiling  |  Flip underneath and ride"),
    (5400, 805, "Automatic gravity zone  |  Walk out of its sides to return"),
    (6270, 748, "Crawl: get close to the wall and press Traversal"),
    (6270, 785, "Up to the roof, Left across, Down along the other wall  |  Jump detaches"),
    (7335, 745, "Physical lab  |  Lift and throw while running or jumping"),
    (7920, 800, "Hazard interrupts special movement"),
    (8450, 790, "Finish")
  ];

  public static SceneDefinition Build(CombatCourse? combat) => new("exotic", new(0, 0, 8800, 1340), [
    new("lab-west", new(0, 0, 64, 960), Traversable: false),
    new("pull-runway", new(64, 960, 1120, 180)),
    new("pull-landing", new(540, 745, 200, 28), Surface.OneWay),
    new("pit-bottom", new(1184, 1090, 540, 32)),
    new("pit-step-west", new(1200, 1014, 124, 12), Surface.OneWay),
    new("pit-step-east", new(1560, 1008, 150, 12), Surface.OneWay),
    new("middle-floor", new(1724, 960, 4476, 180)),
    new("blocked-decoy-wall", new(230, 540, 160, 96), Traversable: false),
    new("static-roof", new(3230, 465, 780, 52)),
    new("gravity-oneway", new(4050, 624, 225, 14), Surface.OneWay),
    new("gravity-slope", new(4380, 590, 128, 128), Surface.RiseRight),
    new("slope-access", new(4270, 718, 110, 18)),
    new("zone-roof", new(5290, 510, 680, 40)),
    new("crawl-step-in", new(6100, 864, 160, 12), Surface.OneWay),
    new("crawl-floor", new(6200, 960, 2536, 180)),
    new("crawl-west-wall", new(6260, 455, 34, 391)),
    new("crawl-roof", new(6260, 412, 840, 43)),
    new("crawl-east-wall", new(7066, 455, 34, 400)),
    new("lab-east", new(8736, 0, 64, 960), Traversable: false)
  ], new(145, 960), combat);
}
