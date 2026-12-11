using KPlat.Sandbox;
using Raylib_cs;
using static Raylib_cs.Raylib;

try {
  if (args.Any(arg => arg is not ("--validate-content" or "--characters" or "--loadout" or "--vehicles" or "--party" or "--party-reserve" or "--world" or "--rpg")) || args.Distinct().Count() != args.Length || args.Count(arg => arg != "--validate-content") > 1)
    throw new InvalidDataException("Usage: Sandbox [--characters|--loadout|--vehicles|--party|--party-reserve|--world|--rpg] [--validate-content]");
  var content = new SandboxContent(Path.Combine(AppContext.BaseDirectory, "content",
    args.Contains("--rpg") ? "rpg-game.json" : args.Contains("--world") ? "world-game.json" : args.Contains("--party") ? "party-game.json" : args.Contains("--party-reserve") ? "party-reserve-game.json" :
    args.Contains("--vehicles") ? "vehicle-game.json" : args.Contains("--loadout") ? "loadout-game.json" : args.Contains("--characters") ? "character-game.json" : "game.json"));
  var input = new DesktopInput(content.InputPath);
  if (args.Contains("--validate-content")) {
    Console.WriteLine("Sandbox manifest, rules, profiles, scenes, bindings, combat, environment, physical placements, traversal, Tiled maps, tilesets, travel graph, camera zones, characters, form and ability references, unlock markers, loadouts, vehicles, parties, world progression, RPG progression and artwork headers validated.");
    return 0;
  }

  SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
  InitWindow(1280, 720, "K-Plat | Platforming Sandbox");
  if (!IsWindowReady()) throw new InvalidOperationException("Unable to initialize the raylib desktop window.");
  try {
    SetExitKey(KeyboardKey.Null);
    SetWindowMinSize(640, 360);
    SetTargetFPS(120);
    var session = new SandboxSession(content);
    using var view = new SandboxView(content.ArtPath, input, content.CombatSprites, content.EnvironmentArt.Concat(content.PhysicalArt).Distinct(StringComparer.Ordinal).ToArray(),
      content.Definitions.Values.Any(scene => scene.Traversal?.Enabled == true), content.HasExoticArt);
    while (!WindowShouldClose()) {
      var (held, taps) = input.Poll();
      session.Advance(GetFrameTime(), held, taps);
      view.Draw(session);
    }
  } finally {
    CloseWindow();
  }
  return 0;
} catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or DllNotFoundException) {
  Console.Error.WriteLine(error.Message);
  return 1;
}
