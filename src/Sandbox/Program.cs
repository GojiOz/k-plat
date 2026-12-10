using KPlat.Sandbox;
using Raylib_cs;
using static Raylib_cs.Raylib;

try {
  var content = new SandboxContent(Path.Combine(AppContext.BaseDirectory, "content", "game.json"));
  var input = new DesktopInput(content.InputPath);
  if (args is ["--validate-content"]) {
    Console.WriteLine("Sandbox manifest, rules, profiles, scenes, bindings, combat, environment, physical placements, traversal, Tiled maps, tilesets, travel graph, camera zones and artwork headers validated.");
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
