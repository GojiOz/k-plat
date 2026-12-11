using KPlat.Engine;
using KPlat.Sandbox;

internal static class SaveChecks {
  public static (string Name, Action Run)[] All => [
    ("game discovery, descriptor isolation and case collisions", Discovery),
    ("movement save disk roundtrip, safe refusal and resumed simulation", Roundtrip),
    ("slot isolation, backup, corruption, version and failed write", Storage)
  ];

  private static readonly string Content = Path.Combine(AppContext.BaseDirectory, "content");

  private static void Discovery() {
    var library = new GameLibrary(Content);
    Require(library.Errors.Count == 0 && library.Games.Count == 13);
    Require(library.Find("arcade").Descriptor.SavePolicy == "none");
    using var temp = new TemporaryDirectory();
    string games = Path.Combine(temp.Path, "games");
    Directory.CreateDirectory(Path.Combine(games, "broken"));
    File.WriteAllText(Path.Combine(games, "broken", "game.json"),
      """{"id":"broken","title":"Broken","description":"Invalid path","manifest":"../../../outside.json"}""");
    Directory.CreateDirectory(Path.Combine(games, "same"));
    Directory.CreateDirectory(Path.Combine(games, "duplicate"));
    File.WriteAllText(Path.Combine(games, "same", "game.json"),
      """{"id":"same","title":"First","description":"Duplicate","manifest":"missing.json"}""");
    File.WriteAllText(Path.Combine(games, "duplicate", "game.json"),
      """{"id":"same","title":"Second","description":"Duplicate","manifest":"missing.json"}""");
    var invalid = new GameLibrary(temp.Path);
    Require(invalid.Errors.Any(error => error.Contains("leaves content root")));
    Require(invalid.Errors.Any(error => error.Contains("Duplicate game ID")));
    Require(invalid.Games.Count == 0);
  }

  private static void Require(bool condition) {
    if (!condition) throw new Exception("Save check failed.");
  }

  private static void Reject(Action step) {
    try {
      step();
    } catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException) {
      return;
    }
    throw new Exception("Invalid save operation succeeded.");
  }

  private static void Roundtrip() {
    var game = new GameLibrary(Content).Find("movement");
    var content = new SandboxContent(game.ManifestPath, Content);
    var session = new SandboxSession(content);
    for (int i = 0; i < 20; i++) session.Advance(FixedStep.Seconds, Actions.Right, Actions.None, true);
    for (int i = 0; i < 20; i++) session.Advance(FixedStep.Seconds, Actions.None, Actions.None, true);
    var state = session.CaptureMovement();
    Require(state.Motor.X > 192 && state.ActiveTicks == 40);
    using var temp = new TemporaryDirectory();
    new SaveStore(temp.Path, Content, "movement", "test").Write(1, Snapshot(state), false);
    var read = new SaveStore(temp.Path, Content, "movement", "test").Read(1);
    var restored = SandboxSession.RestoreMovement(content, read.Movement!);
    Require(restored.CaptureMovement() == state);

    Reject(() => SandboxSession.RestoreMovement(content, state with { Profile = "missing" }));
    Reject(() => SandboxSession.RestoreMovement(content, state with { Motor = state.Motor with { Support = "missing" } }));
    Reject(() => SandboxSession.RestoreMovement(content, state with { Motor = state.Motor with { X = float.NaN } }));
    Require(restored.CaptureMovement() == state);
    restored.Advance(FixedStep.Seconds, Actions.Jump, Actions.Jump, true);
    session.Advance(FixedStep.Seconds, Actions.Jump, Actions.Jump, true);
    Require(restored.Actor.Feet == session.Actor.Feet && restored.Actor.Velocity == session.Actor.Velocity);
    var feet = restored.Actor.Feet;
    Reject(() => restored.CaptureMovement());
    Require(restored.Actor.Feet == feet);
    restored.Advance(FixedStep.Seconds, Actions.None, Actions.Reset, true);
    Require(new SaveStore(temp.Path, Content, "movement", "test").Read(1) == read);
  }

  private static SaveSnapshot Snapshot(MovementSave state) =>
    new(SaveStore.Schema, "movement", "test", DateTimeOffset.UtcNow, "Movement Save Lab", state);

  private static void Storage() {
    using var temp = new TemporaryDirectory();
    var store = new SaveStore(temp.Path, Content, "movement", "test");
    var first = Snapshot(new("course", "default", "precise", 20, new(192, 1536, 1, "runway", 0), 960, 1200));
    var second = first with { Movement = first.Movement! with { ActiveTicks = 30 } };
    store.Write(1, first, false);
    Reject(() => store.Write(1, second, false));
    Require(store.Read(1) == first);
    store.Write(2, first, false);
    store.Write(1, second, true);
    Require(store.Read(1) == second && store.Read(1, true) == first && store.Read(2) == first);
    string path = Path.Combine(temp.Path, "movement", "slot-1.json");
    using (var locked = new FileStream(path + ".lock", FileMode.Open, FileAccess.Write, FileShare.None))
      Reject(() => store.Write(1, first, true));
    Require(store.Read(1) == second && store.Read(1, true) == first);

    File.WriteAllText(path, "{");
    Reject(() => store.Read(1));
    Reject(() => store.Write(1, second, true));
    Require(File.ReadAllText(path) == "{" && store.Read(1, true) == first);
    File.WriteAllBytes(path, new byte[65537]);
    Reject(() => store.Read(1));
    Reject(() => new SaveStore(temp.Path, Content, "movement", "changed").Read(2));
    Reject(() => store.Write(3, first with { Schema = 0 }, false));
    Reject(() => store.Write(3, first with { Schema = SaveStore.Schema + 1 }, false));
    Reject(() => store.Write(3, first with { Game = "other" }, false));
    Require(!new SaveStore(temp.Path, Content, "other", "test").Exists(1));
    store.Delete(1);
    Require(!store.Exists(1) && !store.Exists(1, true) && store.Read(2) == first);
  }

  private sealed class TemporaryDirectory : IDisposable {
    public string Path { get; } = Directory.CreateTempSubdirectory("kplat-check-").FullName;
    public void Dispose() => Directory.Delete(Path, recursive: true);
  }
}
