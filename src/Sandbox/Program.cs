using KPlat.Sandbox;
using Raylib_cs;
using static Raylib_cs.Raylib;

try {
  string root = Path.Combine(AppContext.BaseDirectory, "content");
  string saveRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "KPlat", "saves");
  string? game = null;
  string? legacy = null;
  bool validate = false;
  bool validateAll = false;
  HashSet<string> options = new(StringComparer.Ordinal);
  for (int i = 0; i < args.Length; i++) {
    string option = args[i];
    if (!options.Add(option)) throw new InvalidDataException($"Repeated option '{option}'.");
    switch (option) {
      case "--game":
      case "--save-root":
        if (++i == args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
          throw new InvalidDataException($"Missing value for '{option}'.");
        if (option == "--game") game = args[i];
        else saveRoot = Path.GetFullPath(args[i]);
        break;
      case "--validate-content": validate = true; break;
      case "--validate-all": validateAll = true; break;
      default:
        string? file = option switch {
          "--sandbox" => "game.json",
          "--characters" => "character-game.json",
          "--loadout" => "loadout-game.json",
          "--vehicles" => "vehicle-game.json",
          "--party" => "party-game.json",
          "--party-reserve" => "party-reserve-game.json",
          "--world" => "world-game.json",
          "--rpg" => "rpg-game.json",
          _ => null
        };
        if (file is null || legacy is not null) throw new InvalidDataException($"Unexpected option '{option}'.");
        legacy = file;
        break;
    }
  }
  if (game is not null && legacy is not null || validateAll && (validate || legacy is not null || game is not null))
    throw new InvalidDataException("Use --validate-all alone or choose a single game for --validate-content.");

  if (legacy is not null || validate && game is null) {
    var content = new SandboxContent(Path.Combine(root, legacy ?? "game.json"));
    var input = new DesktopInput(content.InputPath, content.JournalEnabled);
    if (validate) {
      Console.WriteLine($"Validated {legacy ?? "game.json"}.");
      return 0;
    }
    OpenWindow();
    try {
      var session = new SandboxSession(content);
      using var view = new SandboxView(content.ArtPath, input, content.CombatSprites,
        content.EnvironmentArt.Concat(content.PhysicalArt).Distinct(StringComparer.Ordinal).ToArray(),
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
  }

  var library = new GameLibrary(root);
  foreach (string error in library.Errors) Console.Error.WriteLine(error);
  if (validateAll) {
    foreach (var entry in library.Games) Console.WriteLine($"Validated {entry.Descriptor.Id}.");
    return library.Errors.Count == 0 && library.Games.Count > 0 ? 0 : 1;
  }
  if (game is not null) _ = library.Find(game);
  if (validate) {
    Console.WriteLine($"Validated {game}.");
    return 0;
  }
  OpenWindow();
  try {
    using var launcher = new GameLauncher(library, saveRoot);
    launcher.Run(game);
  } finally {
    CloseWindow();
  }
  return 0;
} catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
    UnauthorizedAccessException or ArgumentException or DllNotFoundException) {
  Console.Error.WriteLine(error.Message);
  return 1;
}

static void OpenWindow() {
  SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
  InitWindow(1280, 720, "K-Plat | Platforming Sandbox");
  if (!IsWindowReady()) throw new InvalidOperationException("Unable to initialize the raylib desktop window.");
  SetExitKey(KeyboardKey.Null);
  SetWindowMinSize(640, 360);
  SetTargetFPS(120);
}
