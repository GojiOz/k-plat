using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed partial class WorkbenchDesktop {
  private void DrawPlay() {
    if (!uiVisible || run is not { } session) return;
    DrawHeader();
    DrawRectangle(0, 108, 1920, 88, Panel);
    Button(running ? "Pause" : "Run", 26, 115, 110, ToggleRun, running);
    Button("Step", 145, 115, 100, () => step = true, enabled: !running);
    Button("Queue jump", 254, 115, 158, () => queued ^= Actions.Jump, queued.HasFlag(Actions.Jump), !running);
    Button("Queue attack", 421, 115, 176, () => queued ^= Actions.Primary, queued.HasFlag(Actions.Primary), !running);
    Button($"{Rates[rate]:0.##}× speed", 606, 115, 152, () => {
      rate = (rate + 1) % Rates.Length;
      session.SuspendWorkbench(game!.Input.Poll().Held);
    });
    Button("Fresh restart / clear spawns", 767, 115, 314, () => Start(activeStart!));
    Button("Inspect / spawn", 1090, 115, 246, () => inspect = !inspect, inspect);
    Button("Full debug", 1345, 115, 174, () => session.DebugOverlay(!session.Debug), session.Debug);
    Button("Hide toolbar", 1528, 115, 171, () => uiVisible = false);
    Write($"{session.SceneId} / {session.WorldEntry}    tick {session.WorkbenchTicks}    active {session.WorkbenchActiveTicks / 60d:F2}s    " +
      $"{session.WorkbenchTickState ?? (running ? "Running" : "Paused")}    Esc browser{(game!.Input.Uses(KeyboardKey.F10) ? "" : "   F10 toolbar")}",
      26, 166, 22, Accent, 1868);
    string[] keys = [(game.Input.Uses(KeyboardKey.F5) ? "" : "F5 Run/Pause"),
      (game.Input.Uses(KeyboardKey.F6) ? "" : "F6 Step"),
      (game.Input.Uses(KeyboardKey.F7) ? "" : "F7 Restart"),
      (game.Input.Uses(KeyboardKey.F8) ? "" : "F8 Reload")];
    Write(string.Join("  ·  ", keys.Where(k => k.Length != 0)), 1320, 169, 17, Muted, 565);
    if (!inspect) {
      if (status.Length > 0) {
        DrawRectangle(846, 1033, 1074, 47, Panel);
        Write(status, 862, 1046, 19, failed ? Color.Orange : Accent, 1029);
      }
      return;
    }

    DrawRectangle(1080, 200, 840, 880, Panel);
    var groups = Enum.GetValues<WorkbenchOverlay>();
    for (int i = 0; i < groups.Length; i++) {
      var group = groups[i];
      Button(group.ToString(), 1100 + i % 4 * 197, 220 + i / 4 * 49, 186,
        () => overlays ^= group, overlays.HasFlag(group));
    }
    if (mouse.X >= 0 && mouse.X < 1080 && mouse.Y >= 200) {
      var point = WorkbenchInspection.WorldPoint(mouse, session.RenderViewport);
      if (click) {
        inspected = spawnPoint = point;
        inspectionIndex = 0;
      }
      if (inspected is null) DrawInspection(session, point);
    }
    if (inspected is { } selected) DrawInspection(session, selected);
    Button("Unpin inspector", 1100, 509, 240, () => inspected = null, enabled: inspected is not null);
    Button("Cycle overlap", 1349, 509, 222, () => inspectionIndex++, enabled: inspected is not null);
    Button(spawnProp ? "Props" : "Enemies", 1100, 569, 185, () => {
      spawnProp = !spawnProp;
      spawnCatalog = null;
      scroll = 0;
    });
    Button("Spawn at point", 1294, 569, 230, () => {
      string id = session.SpawnWorkbench(spawnCatalog!, spawnPoint!.Value, spawnProp);
      status = $"Spawned {id}. Rewards are confined to this test.";
    }, enabled: !running && spawnPoint is not null && spawnCatalog is not null);
    Write(spawnPoint is { } spawn ? $"World point {spawn:F1}" : "Click a world point to place a test entity.", 1100, 624, 21, Muted, 785);
    var ids = spawnProp ? session.Scene.Physical?.Definition.PropIds ?? [] :
      (session.Scene.Combat is not null && game.Content.Catalog is { } catalog
        ? catalog.Actors.Where(p => p.Value.Team != "player" && p.Value.Phases is null).Select(p => p.Key) : []);
    if (!ids.Any()) Write("This spawn category is unavailable in this scene.", 1100, 668, 21, Muted, 785);
    ListRows(ids.Order(StringComparer.Ordinal), id => id, id => spawnCatalog = id, 1100, 663, 785, 300,
      id => id == spawnCatalog, filter: false);
    Write(status, 1100, 1009, 20, failed ? Color.Orange : Accent, 785);
  }

  private void DrawInspection(SandboxSession session, System.Numerics.Vector2 point) {
    var hits = WorkbenchInspection.Find(session, point);
    string source = session.Map is { } map ? System.IO.Path.GetFileName(map.Source) : game!.Content.Manifest.Scenes[session.SceneId];
    Write($"{session.SceneId}  /  {source}   •   {point:F1}", 1100, 331, 22, Accent, 785);
    Write(hits.Length == 0 ? "No entity or marker here." : $"Candidate {inspectionIndex % hits.Length + 1} / {hits.Length}",
      1100, 369, 20, Muted, 785);
    Detail(hits.Length == 0 ? [] : [hits[inspectionIndex % hits.Length]], 1100, 400, 785, 99);
  }

  private void ToggleRun() {
    running = !running;
    queued = Actions.None;
    run!.SuspendWorkbench(game!.Input.Poll().Held);
    status = "";
  }
}
