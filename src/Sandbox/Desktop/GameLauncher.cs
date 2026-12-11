using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class GameLauncher : IDisposable {
  private readonly GameLibrary library;
  private readonly string saveRoot;
  private readonly RenderTexture2D target;
  private DiscoveredGame? game;
  private SandboxContent? content;
  private SaveStore? store;
  private string? storageError;
  private string? revision;
  private SandboxSession? session;
  private SandboxView? view;
  private DesktopInput? input;
  private Texture2D cover;
  private bool menu = true;
  private int selection;
  private string status = "";
  private string? confirmation;
  private Action? confirmedAction;
  private string? slotMode;
  private int currentSlot = 1;
  private bool previouslyFocused;
  private bool resumeInput;
  private (int Id, bool Backup, SaveSnapshot? Snapshot, string? Error)[]? slotRows;

  public GameLauncher(GameLibrary library, string saveRoot) {
    this.library = library;
    this.saveRoot = saveRoot;
    target = LoadRenderTexture(TrackingCamera.Width, TrackingCamera.Height);
  }

  private void Begin(SandboxSession candidate) {
    var loaded = content!;
    if (view is null) {
      input = new(loaded.InputPath, loaded.JournalEnabled);
      view = new(loaded.ArtPath, input, loaded.CombatSprites,
        loaded.EnvironmentArt.Concat(loaded.PhysicalArt).Distinct(StringComparer.Ordinal).ToArray(),
        loaded.Definitions.Values.Any(scene => scene.Traversal?.Enabled == true), loaded.HasExoticArt);
    }
    session = candidate;
    candidate.Autosave = Autosave;
    if (storageError is not null) candidate.SaveStatus = storageError;
    menu = false;
    slotMode = null;
    resumeInput = true;
  }

  private void Confirm(string prompt, Action action) {
    confirmation = prompt;
    confirmedAction = action;
    selection = 0;
  }

  public void Dispose() {
    view?.Dispose();
    if (cover.Id != 0) UnloadTexture(cover);
    UnloadRenderTexture(target);
  }

  private void DrawMenu(string heading, List<(string Label, Action Action)> rows, bool focused) {
    selection = Math.Clamp(selection, 0, Math.Max(0, rows.Count - 1));
    int first = Math.Clamp(selection - 6, 0, Math.Max(0, rows.Count - 8));
    var fit = TrackingCamera.Letterbox(GetScreenWidth(), GetScreenHeight());
    var mouse = GetMousePosition();
    var pointer = new Vector2((mouse.X - fit.X) * TrackingCamera.Width / fit.Width,
      (mouse.Y - fit.Y) * TrackingCamera.Height / fit.Height);
    int hover = -1;
    Action? click = null;
    BeginTextureMode(target);
    ClearBackground(new(20, 26, 36, 255));
    DrawText(heading, 100, 70, 52, Color.RayWhite);
    if (game is { } current && confirmation is null) {
      DrawText(current.Descriptor.Description, 100, 148, 25, Color.LightGray);
      if (current.Descriptor.Author is not null || current.Descriptor.Version is not null)
        DrawText(string.Join("  ·  ", new[] { current.Descriptor.Author, current.Descriptor.Version }.OfType<string>()),
          100, 185, 23, Color.LightGray);
      if (cover.Id != 0) {
        float scale = Math.Min(540f / cover.Width, 510f / cover.Height);
        DrawTextureEx(cover, new(1260, 260), 0, scale, Color.White);
      }
    }
    for (int i = first; i < Math.Min(first + 8, rows.Count); i++) {
      int y = 245 + (i - first) * 74;
      Rectangle area = new(100, y, cover.Id == 0 ? 1670 : 1120, 64);
      if (focused && CheckCollisionPointRec(pointer, area)) hover = i;
      DrawRectangleRec(area, i == selection || i == hover ? new(46, 74, 104, 255) : new(30, 41, 55, 255));
      DrawText(rows[i].Label, 126, y + 16, 30, Color.RayWhite);
    }
    if (first > 0 || first + 8 < rows.Count) DrawText($"{selection + 1} / {rows.Count}", 102, 850, 23, Color.LightGray);
    if (status.Length > 0) DrawText(status.Length > 145 ? status[..142] + "..." : status, 100, 910, 24, Color.Orange);
    DrawText("Up / Down or D-pad   •   Enter / bottom face / click   •   Esc / right face to go back", 100, 995, 25, Color.LightGray);
    EndTextureMode();
    BeginDrawing();
    ClearBackground(Color.Black);
    DrawTexturePro(target.Texture, new(0, 0, TrackingCamera.Width, -TrackingCamera.Height),
      new(fit.X, fit.Y, fit.Width, fit.Height), Vector2.Zero, 0, Color.White);
    EndDrawing();
    if (!focused) return;
    if (hover >= 0 && IsMouseButtonPressed(MouseButton.Left)) click = rows[hover].Action;
    if (rows.Count > 0 && (IsKeyPressed(KeyboardKey.Enter) || Pad(GamepadButton.RightFaceDown)))
      click ??= rows[selection].Action;
    if (click is not null) Try(click);
  }

  private void EnterGame(DiscoveredGame entry) {
    var loaded = new SandboxContent(entry.ManifestPath, library.Root);
    SaveStore? slots = null;
    storageError = null;
    revision = null;
    if (entry.Descriptor.SavePolicy != "none") {
      try {
        revision = ContentRevision.Compute(library.Root);
        slots = new SaveStore(saveRoot, library.Root, entry.Descriptor.Id, revision);
      } catch (Exception error) when (Recoverable(error)) {
        storageError = $"Save storage unavailable: {error.Message}";
      }
    }
    cover = entry.CoverPath is { } image ? LoadTexture(image) : default;
    game = entry;
    content = loaded;
    store = slots;
    currentSlot = 1;
    slotRows = null;
    selection = 0;
    status = storageError ?? (store is null ? "This game does not use saves." : "");
  }

  private void Leave() {
    view?.Dispose();
    view = null;
    session = null;
    input = null;
    game = null;
    content = null;
    store = null;
    slotRows = null;
    slotMode = null;
    menu = true;
    selection = 0;
    status = "";
    if (cover.Id != 0) UnloadTexture(cover);
    cover = default;
  }

  private SandboxSession Load(int slot, bool backup) {
    var snapshot = store!.Read(slot, backup);
    if (ContentRevision.Compute(library.Root) != snapshot.Revision)
      throw new InvalidDataException("Content changed while this game was selected. Select it again.");
    return Restore(snapshot);
  }

  private void Autosave(SavePoint point) {
    try {
      WriteAdventure(SaveStore.AutoSlot, point, true);
    } catch (Exception error) when (Recoverable(error)) {
      session!.SaveStatus = $"Autosave failed at {point.Title}: {error.Message}";
      Console.Error.WriteLine(session.SaveStatus);
    }
  }

  private SandboxSession Restore(SaveSnapshot snapshot) => snapshot.Adventure is { } adventure
    ? SandboxSession.RestoreAdventure(content!, game!.Descriptor.SavePolicy, adventure)
    : SandboxSession.RestoreMovement(content!, snapshot.Movement ??
      throw new InvalidDataException("Missing legacy movement data."), game!.Descriptor.SavePolicy);

  private static bool Pad(GamepadButton button) => IsGamepadAvailable(0) && IsGamepadButtonPressed(0, button);

  private void Resume() {
    session?.ClearManualSave();
    menu = false;
    resumeInput = true;
  }

  public void Run(string? initialGame) {
    if (initialGame is not null) EnterGame(library.Find(initialGame));
    while (!WindowShouldClose()) {
      bool focused = IsWindowFocused();
      bool controls = focused && previouslyFocused;
      previouslyFocused = focused;
      if (controls && menu && IsKeyPressed(KeyboardKey.F11)) ToggleBorderlessWindowed();
      bool opened = false;
      if (!menu) {
        bool openPad = IsGamepadAvailable(0) &&
          IsGamepadButtonDown(0, GamepadButton.MiddleLeft) && Pad(GamepadButton.MiddleRight);
        if (controls && (IsKeyPressed(KeyboardKey.Escape) || openPad)) {
          opened = true;
          session!.OpenLauncherMenu();
          menu = true;
          selection = 0;
          status = "";
        } else {
          var (held, taps) = input!.Poll();
          if (resumeInput) {
            session!.SuppressLauncherInput(held);
            resumeInput = false;
          } else session!.Advance(GetFrameTime(), held, taps);
          if (session!.PendingManualSave is { } point) {
            session.OpenLauncherMenu();
            menu = true;
            opened = true;
            if (store is null) {
              session.SaveStatus = storageError ?? "Save storage unavailable.";
              Resume();
            } else {
              status = $"Save at {point.Title}";
              ChooseSlots("save");
            }
          }
          if (!menu) {
            view!.Draw(session);
            continue;
          }
        }
      }
      controls &= !opened;
      while (GetKeyPressed() != 0) { }
      if (controls && (IsKeyPressed(KeyboardKey.Up) || Pad(GamepadButton.LeftFaceUp))) selection--;
      if (controls && (IsKeyPressed(KeyboardKey.Down) || Pad(GamepadButton.LeftFaceDown))) selection++;
      if (controls && (IsKeyPressed(KeyboardKey.Escape) || Pad(GamepadButton.RightFaceRight))) {
        if (confirmation is not null) {
          confirmation = null;
          confirmedAction = null;
        } else if (slotMode is not null) slotMode = null;
        else if (session is not null) Resume();
        else if (game is not null) Leave();
        selection = 0;
      }
      List<(string Label, Action Action)> rows = [];
      if (confirmation is not null) {
        rows.Add(("Cancel", () => { confirmation = null; confirmedAction = null; }));
        rows.Add(("Confirm", () => {
          var action = confirmedAction!;
          confirmation = null;
          confirmedAction = null;
          action();
        }));
      } else if (game is null) {
        foreach (var entry in library.Games) rows.Add((entry.Descriptor.Title, () => EnterGame(entry)));
        if (library.Errors.Count > 0 && status.Length == 0) status = $"{library.Errors.Count} content errors. See the terminal for details.";
      } else if (slotMode is not null) {
        AddSlots(rows);
        rows.Add(("Back", () => { slotMode = null; selection = 0; }));
      } else if (session is not null) {
        rows.Add(("Resume", Resume));
        rows.Add(("Return to game selection", () => Confirm("Return to selection? Unsaved progress will be lost.", Leave)));
      } else {
        rows.Add(("New Game", () => Begin(new(content!, game!.Descriptor.SavePolicy))));
        if (store is not null) {
          var latest = Slots().Where(row => !row.Backup && row.Snapshot is not null)
            .OrderByDescending(row => row.Snapshot!.SavedUtc).FirstOrDefault();
          if (latest.Snapshot is not null) rows.Add((latest.Id == SaveStore.AutoSlot ? "Continue from autosave" : $"Continue from slot {latest.Id}", () => SelectLoad(latest.Id, false)));
          rows.Add(("Load", () => ChooseSlots("load")));
          rows.Add(("Delete slot", () => ChooseSlots("delete")));
        }
        rows.Add(("Back", Leave));
      }
      if (menu) DrawMenu(confirmation ?? game?.Descriptor.Title ?? "Select a game", rows, controls);
      else view!.Draw(session!);
    }
  }

  private void AddSlots(List<(string Label, Action Action)> rows) {
    foreach (var row in Slots()) {
      if (slotMode == "save" && (row.Backup || row.Id == SaveStore.AutoSlot) || slotMode == "delete" && row.Backup) continue;
      string label = (row.Id == SaveStore.AutoSlot ? "Autosave" : $"Slot {row.Id}") + (row.Backup ? " backup" : "");
      if (row.Snapshot?.Adventure is { } adventure)
        label += $"   {adventure.Scene} / {adventure.Entry}   {adventure.ActiveTicks / 60}s   {row.Snapshot.SavedUtc:u}";
      else if (row.Snapshot is { Movement: { } movement } save)
        label += $"   {movement.Scene} / {movement.Profile}   {movement.ActiveTicks / 60}s   {save.SavedUtc:u}   v{save.Schema}";
      else label += row.Error is null ? "   Empty" : "   Unavailable";
      rows.Add((label, () => {
        if (slotMode != "delete" && row.Error is { } error) throw new InvalidDataException(error);
        if (slotMode == "load") SelectLoad(row.Id, row.Backup);
        else if (slotMode == "delete") Confirm($"Delete slot {row.Id} and its backup?", () => {
          store!.Delete(row.Id);
          slotRows = null;
          status = $"Deleted slot {row.Id}.";
        });
        else if (slotMode is null) return;
        else if (row.Snapshot is not null) Confirm($"Overwrite slot {row.Id}?", () => Save(row.Id, true));
        else Save(row.Id, false);
      }));
    }
  }

  private void ChooseSlots(string mode) {
    slotRows = null;
    slotMode = mode;
    selection = mode == "save" ? currentSlot - 1 : 0;
  }

  private void Save(int slot, bool overwrite) {
    if (session!.PendingManualSave is { } point) {
      WriteAdventure(slot, point, overwrite);
      currentSlot = slot;
      Resume();
      return;
    }
    throw new InvalidOperationException("Interact at a save point first.");
  }

  private void SelectLoad(int slot, bool backup) {
    var candidate = Load(slot, backup);
    candidate.LastSaveLocation = $"{candidate.Scene.Definition.Id} / {candidate.WorldEntry}";
    candidate.SaveStatus = "Save loaded.";
    Begin(candidate);
    currentSlot = slot == SaveStore.AutoSlot ? 1 : slot;
  }

  private (int Id, bool Backup, SaveSnapshot? Snapshot, string? Error)[] Slots() => slotRows ??= InspectSlots().ToArray();

  private IEnumerable<(int Id, bool Backup, SaveSnapshot? Snapshot, string? Error)> InspectSlots() {
    for (int id = 1; id <= (SandboxContent.AutomaticSave(game!.Descriptor.SavePolicy) ? SaveStore.AutoSlot : SaveStore.SlotCount); id++) {
      yield return InspectSlot(id, false);
      var backup = InspectSlot(id, true);
      if (backup.Snapshot is not null || backup.Error is not null) yield return backup;
    }
  }

  private (int Id, bool Backup, SaveSnapshot? Snapshot, string? Error) InspectSlot(int id, bool backup) {
    try {
      if (!store!.Exists(id, backup)) return (id, backup, null, null);
      var snapshot = store.Read(id, backup);
      _ = Restore(snapshot);
      return (id, backup, snapshot, null);
    } catch (Exception error) when (Recoverable(error)) {
      return (id, backup, null, error.Message);
    }
  }

  private void WriteAdventure(int slot, SavePoint point, bool overwrite) {
    if (store is null) throw new InvalidOperationException(storageError ?? "Save storage unavailable.");
    if (revision != ContentRevision.Compute(library.Root))
      throw new InvalidDataException("Content changed while this game was selected. Select it again.");
    var adventure = session!.CaptureAdventure(point);
    _ = SandboxSession.RestoreAdventure(content!, game!.Descriptor.SavePolicy, adventure);
    store.Write(slot, new(SaveStore.AdventureSchema, game!.Descriptor.Id, revision!,
      DateTimeOffset.UtcNow, game.Descriptor.Title, null, adventure), overwrite,
      previous => { _ = Restore(previous); });
    slotRows = null;
    session.LastSaveLocation = $"{point.Title} ({adventure.Scene} / {adventure.Entry})";
    session.SaveStatus = slot == SaveStore.AutoSlot ? "Autosave complete." : $"Saved slot {slot}.";
  }

  private static bool Recoverable(Exception error) =>
    error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException;

  private void Try(Action action) {
    try {
      status = "";
      action();
    } catch (Exception error) when (Recoverable(error)) {
      status = error.Message;
      Console.Error.WriteLine(status);
    }
  }
}
