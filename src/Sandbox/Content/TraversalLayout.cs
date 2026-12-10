using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class TraversalLayout {
  public static IReadOnlyList<(int X, int Y, string Text)> Signs { get; } = [
    (120, 730, "F4 profiles  |  Jump twice across the gap"),
    (920, 655, "Air dash  |  Stop against the barrier"),
    (1510, 680, "Down + Dash  |  Crawl beneath the roof"),
    (2180, 510, "Wall jump shaft  |  Hold toward the wall, then Jump"),
    (2800, 660, "Ledge  |  Approach while falling, then Up"),
    (3490, 560, "Ladder / rope / vine  |  Up / Down"),
    (4320, 670, "Current pool  |  Swim up and Jump at the surface"),
    (5310, 620, "Down + Traversal  |  Hold to charge, release to leap"),
    (6000, 705, "Airborne Down + Traversal  |  Slam the orange block"),
    (6550, 560, "Glide pit  |  Hold Traversal, steer across"),
    (7540, 650, "Hover without steering  |  Fly with direction"),
    (8180, 635, "Carry lab  |  Jump and throw, ride the deck, test low clearance"),
    (9340, 755, "Finish")
  ];

  public static SceneDefinition Build(CombatCourse? combat) => new("traversal", new(0, 0, 9800, 1300), [
    new("west", new(0, 0, 64, 960)),
    new("start", new(64, 960, 500, 128)),
    new("jump-safety", new(564, 1050, 340, 16), Surface.OneWay),
    new("dash-runway", new(904, 960, 340, 128)),
    new("dash-gap-safety", new(1244, 1030, 210, 16), Surface.OneWay),
    new("dash-gap-return", new(1345, 952, 92, 16), Surface.OneWay),
    new("main-floor", new(1454, 960, 2966, 128)),
    new("dash-stop", new(1454, 826, 16, 134), Traversable: false),
    new("tunnel", new(1650, 814, 280, 72), Traversable: false),
    new("tunnel-bypass", new(1490, 875, 112, 16), Surface.OneWay),
    new("shaft-west", new(2220, 620, 32, 340)),
    new("shaft-east", new(2440, 560, 32, 400)),
    new("shaft-step-a", new(2050, 804, 136, 16), Surface.OneWay),
    new("shaft-step-b", new(2040, 666, 148, 16), Surface.OneWay),
    new("shaft-bypass", new(2305, 570, 120, 16), Surface.OneWay),
    new("shaft-step-c", new(2260, 726, 156, 16), Surface.OneWay),
    new("mantle", new(2880, 790, 140, 170)),
    new("covered-ledge", new(3140, 790, 104, 170)),
    new("mantle-cap", new(3080, 655, 164, 62), Traversable: false),
    new("climb-top", new(3510, 660, 615, 16), Surface.OneWay),
    new("pool-floor", new(4420, 1100, 772, 128)),
    new("pool-step-a", new(4630, 1040, 190, 16), Surface.OneWay),
    new("pool-step-b", new(4860, 995, 230, 16), Surface.OneWay),
    new("east-floor", new(5192, 960, 1668, 128)),
    new("charge-ledge", new(5670, 630, 205, 16), Surface.OneWay),
    new("glide-start", new(6600, 740, 260, 16), Surface.OneWay),
    new("glide-step", new(6440, 850, 150, 16), Surface.OneWay),
    new("glide-safety", new(6860, 1040, 710, 16), Surface.OneWay),
    new("finish-floor", new(7570, 960, 2166, 128)),
    new("flight-high", new(7780, 605, 230, 16), Surface.OneWay),
    new("lab-roof", new(8530, 745, 240, 105), Traversable: false),
    new("east", new(9736, 0, 64, 960))
  ], new(145, 960), combat);
}
