using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed partial class WorkbenchDesktop : IDisposable {
  private static readonly Color Ink = new(233, 241, 248, 255);
  private static readonly Color Muted = new(165, 185, 200, 255);
  private static readonly Color Panel = new(22, 35, 49, 250);
  private static readonly Color Accent = new(123, 224, 195, 255);
  private static readonly Color Surface = new(30, 50, 67, 255);
  private static readonly Color Hover = new(47, 76, 95, 255);
  private static readonly string[] Tabs = ["Start", "Playtest", "Content", "Art", "Tuning", "Validation"];
  private static readonly double[] Rates = [0.25, 0.5, 1, 2];
  private readonly string root;
  private readonly RenderTexture2D target;
  private GameLibrary library;
  private WorkbenchGame? game;
  private WorkbenchStart? selection;
  private WorkbenchStart? activeStart;
  private SandboxSession? run;
  private SandboxView? view;
  private WorkbenchRecord[] records = [];
  private string[] legacyValidation = [];
  private readonly Dictionary<string, string> imageValidation = new(StringComparer.Ordinal);
  private WorkbenchArt[] assets = [];
  private Vector2 mouse;
  private bool click;
  private bool focused;
  public bool OpenNormalLauncher { get; private set; }
  private bool running;
  private bool inspect;
  private bool uiVisible = true;
  private bool step;
  private Actions queued;
  private Action? command;
  private int rate = 2;
  private string tab = "Start";
  private string selector = "Games";
  private string status = "";
  private bool failed;
  private string query = "";
  private int scroll;
  private int rowCursor = -1;
  private int detailScroll;
  private WorkbenchRecord? record;
  private WorkbenchOverlay overlays;
  private Vector2? spawnPoint;
  private string? spawnCatalog;
  private bool spawnProp;
  private int inspectionIndex;
  private Vector2? inspected;
  private Texture2D artTexture;

  public WorkbenchDesktop(string root, string? id) {
    this.root = Path.GetFullPath(root);
    library = new(this.root);
    ReadLegacyValidation();
    target = LoadRenderTexture(TrackingCamera.Width, TrackingCamera.Height);
    if (!IsRenderTextureValid(target)) throw new InvalidOperationException("Could not create the workbench canvas.");
    SetTextureFilter(target.Texture, TextureFilter.Point);
    if (id is not null) Try(() => SelectGame(id, library));
  }

  private void Activate(string nextTab) {
    tab = nextTab;
    if (nextTab == "Playtest") uiVisible = true;
    scroll = detailScroll = 0;
    rowCursor = -1;
    query = "";
    running = false;
    queued = Actions.None;
    if (run is not null && game is not null) run.SuspendWorkbench(game.Input.Poll().Held);
  }

  private void Button(string label, int x, int y, int width, Action action, bool active = false, bool enabled = true) {
    var area = new Rectangle(x, y, width, 42);
    bool over = CheckCollisionPointRec(mouse, area);
    DrawRectangleRec(area, enabled && (active || over) ? Hover : Surface);
    if (active) DrawRectangle(x, y + 39, width, 3, Accent);
    Write(label, x + 12, y + 10, 21, !enabled ? Muted : active ? Accent : Ink, width - 24);
    if (over && click && enabled) command = action;
  }

  public void Dispose() {
    ReleaseArt();
    view?.Dispose();
    UnloadRenderTexture(target);
  }

  private void DrawBrowser(Box fit) {
    BeginTextureMode(target);
    ClearBackground(new(15, 25, 37, 255));
    DrawHeader();
    switch (tab) {
      case "Start": DrawStart(); break;
      case "Content": DrawContent(); break;
      case "Art": DrawArt(); break;
      case "Tuning": DrawTuning(); break;
      case "Validation": DrawValidation(); break;
    }
    DrawFooter();
    EndTextureMode();
    BeginDrawing();
    ClearBackground(Color.Black);
    DrawTexturePro(target.Texture, new(0, 0, TrackingCamera.Width, -TrackingCamera.Height),
      new(fit.X, fit.Y, fit.Width, fit.Height), Vector2.Zero, 0, Color.White);
    EndDrawing();
  }

  private void DrawFooter() {
    DrawRectangle(0, 1000, 1920, 80, Panel);
    Write(status, 26, 1010, 22, failed ? Color.Orange : Accent, 1868);
    Write("Click tabs and rows  ·  Scroll lists and details  ·  Type to filter  ·  Esc returns to Start",
      26, 1044, 20, Muted, 1868);
  }

  private void DrawHeader() {
    DrawRectangle(0, 0, 1920, 108, Panel);
    Write("Development workbench", 26, 13, 30, Ink, 550);
    Write("Test run / saving disabled", 26, 56, 23, Accent, 550);
    for (int i = 0; i < Tabs.Length; i++) {
      string next = Tabs[i];
      Button(next, 550 + i * 185, 28, 175, () => Activate(next), tab == next, next != "Playtest" || run is not null);
    }
    Button("Reload", 1680, 28, 205, Reload);
  }

  private void FilterText() {
    if (IsKeyPressed(KeyboardKey.Backspace) && query.Length > 0) {
      query = query[..^1];
      scroll = 0;
    }
    for (int key = GetCharPressed(); key != 0; key = GetCharPressed()) {
      if (key is < 32 or > 126 || query.Length >= 70) continue;
      query += (char)key;
      scroll = 0;
    }
    while (GetKeyPressed() != 0) { }
  }

  private void HandlePlay((Actions Held, Actions Taps) input, bool focusChanged) {
    if (run is null) return;
    if (focusChanged || !focused) {
      running = false;
      step = false;
      queued = Actions.None;
      run.SuspendWorkbench(input.Held);
      return;
    }
    if (click && uiVisible && mouse.Y < 200) {
      if (running) run.SuspendWorkbench(input.Held);
      return;
    }
    if (step) {
      step = false;
      const Actions movement = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Run;
      if (!run.StepWorkbench(input.Held & movement, queued))
        status = run.WorkbenchBlock is { } modal ? $"Step blocked by {modal}. Resume to interact." : "No fixed tick ran.";
      queued = Actions.None;
    } else if (running) {
      if (!(click && mouse.X >= 0 && mouse.Y >= 0 && (!uiVisible || !inspect || mouse.X < 1080) &&
          run.SelectWorkbenchWorldPoint(mouse)))
        run.AdvanceWorkbench(GetFrameTime() * Rates[rate], input.Held, input.Taps, true);
    }
  }

  private void ListRows<T>(IEnumerable<T> all, Func<T, string> label, Action<T> choose, int x, int y, int width, int height,
    Func<T, bool>? selected = null, bool filter = true) {
    var rows = (filter ? all.Where(row => label(row).Contains(query, StringComparison.OrdinalIgnoreCase)) : all).ToArray();
    int count = height / 46;
    if (mouse.X >= x && mouse.X < x + width && mouse.Y >= y && mouse.Y < y + height)
      scroll -= (int)MathF.Sign(GetMouseWheelMove()) * 3;
    if (tab != "Playtest" && focused && rows.Length > 0) {
      if (IsKeyPressed(KeyboardKey.PageDown)) scroll += count;
      if (IsKeyPressed(KeyboardKey.PageUp)) scroll -= count;
      int move = (IsKeyPressed(KeyboardKey.Down) ? 1 : 0) - (IsKeyPressed(KeyboardKey.Up) ? 1 : 0);
      if (move != 0) {
        rowCursor = rowCursor < 0 ? (move > 0 ? scroll : scroll + count - 1) : rowCursor + move;
        rowCursor = Math.Clamp(rowCursor, 0, rows.Length - 1);
        scroll = Math.Clamp(scroll, Math.Max(0, rowCursor - count + 1), rowCursor);
      }
      if (IsKeyPressed(KeyboardKey.Enter) && rowCursor >= 0 && rowCursor < rows.Length) {
        T row = rows[rowCursor];
        command ??= () => choose(row);
      }
    }
    scroll = Math.Clamp(scroll, 0, Math.Max(0, rows.Length - count));
    for (int i = scroll; i < Math.Min(rows.Length, scroll + count); i++) {
      T row = rows[i];
      int index = i;
      Button(label(row), x, y + (i - scroll) * 46, width, () => { rowCursor = index; choose(row); },
        selected?.Invoke(row) == true || tab != "Playtest" && rowCursor == i);
    }
    Write($"{rows.Length} matches  ·  {Math.Min(rows.Length, scroll + count)} last visible row", x, y + height, 18, Muted, width);
  }

  private void Reload() {
    var fresh = new GameLibrary(root);
    library = fresh;
    imageValidation.Clear();
    ReadLegacyValidation();
    if (game is null) {
      status = $"{fresh.Games.Count} valid games, {fresh.Errors.Count} discovery errors.";
      return;
    }
    try {
      var candidate = new WorkbenchGame(fresh, game.Id);
      var next = activeStart ?? selection ?? candidate.DefaultStart();
      Publish(candidate, next, run is not null);
      status = $"Reloaded {candidate.Id}. Selection retained. Scratch state and tuning reset.";
    } catch (Exception error) when (Recoverable(error)) {
      string diagnostic = fresh.Errors.FirstOrDefault(e => e.Contains($"/{game.Id}/", StringComparison.Ordinal) ||
        e.Contains($"\\{game.Id}\\", StringComparison.Ordinal)) ?? error.Message;
      imageValidation[game.Id] = $"Reload failed  •  {diagnostic}";
      throw new InvalidDataException($"Reload rejected. Last working game retained. {diagnostic}", error);
    }
  }

  private static bool Recoverable(Exception error) => error is IOException or InvalidDataException or ArgumentException or
    InvalidOperationException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException;

  private void Publish(WorkbenchGame candidate, WorkbenchStart next, bool start) {
    candidate.Images.Decode();
    var nextRecords = WorkbenchCatalog.Read(candidate, root);
    var nextAssets = WorkbenchArt.Read(candidate);
    SandboxSession? nextRun = start ? SandboxSession.CreateWorkbench(candidate.Content, next) : null;
    SandboxView nextView;
    WorkbenchImages.Current = candidate.Images;
    try {
      nextView = candidate.OpenView();
    } finally {
      WorkbenchImages.Current = null;
    }
    view?.Dispose();
    ReleaseArt();
    game = candidate;
    imageValidation[candidate.Id] = "PNG decode passed";
    selection = next;
    activeStart = nextRun is null ? null : next;
    records = nextRecords;
    assets = nextAssets;
    record = null;
    selectedArt = null;
    run = nextRun;
    view = nextView;
    ResetPlayControls();
  }

  private void ResetPlayControls() {
    running = step = false;
    queued = Actions.None;
    rate = 2;
    inspected = spawnPoint = null;
    spawnCatalog = null;
    run?.SuspendWorkbench(game!.Input.Poll().Held);
  }

  public void Run() {
    while (!OpenNormalLauncher && !WindowShouldClose()) {
      bool hasFocus = IsWindowFocused();
      bool changed = focused != hasFocus;
      focused = hasFocus;
      var fit = TrackingCamera.Letterbox(GetScreenWidth(), GetScreenHeight());
      mouse = WorkbenchInspection.CanvasPoint(GetMousePosition(), fit) ?? new(-1, -1);
      click = hasFocus && !changed && IsMouseButtonPressed(MouseButton.Left);
      if (hasFocus && !changed) {
        if (IsKeyPressed(KeyboardKey.Escape)) Activate(tab == "Playtest" ? "Start" : run is null ? "Start" : "Playtest");
        if (IsKeyPressed(KeyboardKey.F11) && tab != "Playtest") ToggleBorderlessWindowed();
        if (tab == "Playtest" && game is { } g) {
          if (Shortcut(g, KeyboardKey.F5)) command = ToggleRun;
          if (Shortcut(g, KeyboardKey.F6) && !running) step = true;
          if (Shortcut(g, KeyboardKey.F7)) command = () => Start(activeStart!);
          if (Shortcut(g, KeyboardKey.F8)) command = Reload;
          if (Shortcut(g, KeyboardKey.F10)) uiVisible = !uiVisible;
        }
      }
      if (tab == "Playtest" && run is not null && view is not null && game is not null) {
        HandlePlay(game.Input.Poll(), changed);
        WorkbenchImages.Current = game.Images;
        try {
          view.Draw(run, () => WorkbenchInspection.Draw(run, overlays), DrawPlay);
        } finally {
          WorkbenchImages.Current = null;
        }
      } else {
        if (hasFocus) FilterText();
        DrawBrowser(fit);
      }
      if (command is { } action) {
        command = null;
        Try(action);
      }
    }
  }

  private void SelectGame(string id, GameLibrary source) {
    var candidate = new WorkbenchGame(source, id);
    Publish(candidate, candidate.DefaultStart(), false);
    selector = "Scenes";
    scroll = 0;
    query = "";
    status = $"Selected {candidate.Title}. Choose a scene and entry, then start a fresh test.";
  }

  private static bool Shortcut(WorkbenchGame game, KeyboardKey key) => !game.Input.Uses(key) && IsKeyPressed(key);

  private void Start(WorkbenchStart next) {
    if (game is null) return;
    var candidate = SandboxSession.CreateWorkbench(game.Content, next);
    run = candidate;
    activeStart = next;
    Activate("Playtest");
    ResetPlayControls();
    status = candidate.WorkbenchWorldContext.Length > 0 ? candidate.WorkbenchWorldContext : "Ready. Press Run or Step.";
  }

  private void Try(Action action) {
    try {
      failed = false;
      action();
    } catch (Exception error) when (Recoverable(error)) {
      status = error.Message;
      failed = true;
    }
  }

  private static void Write(string text, int x, int y, int size, Color color, int width) {
    if (MeasureText(text, size) > width) {
      int low = 0, high = text.Length;
      while (low < high) {
        int mid = (low + high + 1) / 2;
        if (MeasureText(text[..mid] + "…", size) <= width) low = mid;
        else high = mid - 1;
      }
      text = text[..low] + "…";
    }
    DrawText(text, x, y, size, color);
  }
}
