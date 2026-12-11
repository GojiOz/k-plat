using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class WorldView : IDisposable {
  private static readonly Color Night = new(11, 25, 39, 255);
  private static readonly Color Panel = new(21, 44, 60, 255);
  private static readonly Color Paper = new(227, 240, 231, 255);
  private static readonly Color Mint = new(112, 220, 180, 255);
  private static readonly Color Amber = new(255, 197, 112, 255);
  private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);

  private void Art(string? path, Rectangle destination) {
    if (path is null) return;
    if (!textures.TryGetValue(path, out var texture)) {
      texture = WorkbenchImages.Load(path);
      SetTextureFilter(texture, TextureFilter.Point);
      textures.Add(path, texture);
    }
    DrawTexturePro(texture, new(0, 0, texture.Width, texture.Height), destination, Vector2.Zero, 0, Color.White);
  }

  private static void Center(string text, int x, int y, int size, Color color) =>
    DrawText(text, x - MeasureText(text, size) / 2, y, size, color);

  public void Dispose() {
    foreach (var texture in textures.Values) UnloadTexture(texture);
  }

  public void Draw(SandboxSession session) {
    if (session.World is not { } world) return;
    if (session.WorldMode == "play") {
      if (session.Rules.ShowHud && session.WorldHud) {
        var stage = world.Catalog.Nodes[world.Node];
        DrawRectangle(595, 25, 730, 84, Night);
        Center(stage.Name, 960, 36, 29, Mint);
        Center(session.WorldError ?? session.WorldPrompt?.Hint ?? world.Stage.Hint ?? "", 960, 72, 21, Paper);
      }
      if (session.Debug) {
        var node = world.Catalog.Nodes[world.Node];
        DrawText($"{node.Region}/{world.Node}/{world.StageId} | {session.Scene.Definition.Id}/{session.WorldEntry} | {world.Stage.Attempt} | attempt {world.Attempts(world.Node)} | visits {world.Visits(session.Scene.Definition.Id, session.WorldEntry)}",
          36, 818, 18, Mint);
        DrawText($"Ticks {world.Ticks} from {world.StartTick} | Score baseline {world.ScoreBaseline} | Outcomes {string.Join(", ", world.Earned)}",
          36, 842, 18, Paper);
        DrawText($"Flags {string.Join(", ", world.Flags.Concat(world.Counters))} | Claims {string.Join(", ", world.Claims)}", 36, 866, 18, Paper);
        DrawText(session.WorldError ?? session.ExitError ?? "", 36, 889, 18, Amber);
      }
      return;
    }

    DrawRectangle(0, 0, 1920, 1080, Night);
    if (session.WorldMode == "map") {
      Map(session, world);
      return;
    }
    var result = world.Result;
    string title = session.WorldMode switch {
      "end" => result?.Definition.Name ?? "Run ended",
      "failed" => "Stage failed",
      _ => result?.Definition.Name ?? "Stage results"
    };
    DrawRectangle(435, 240, 1050, 555, Panel);
    Center(title, 960, 308, 58, Mint);
    if (result is { } r) {
      Center($"{r.Id}    /    {r.Ticks * FixedStep.Seconds:0.00}s    /    Score {r.Score}    /    Deaths {r.Deaths}",
        960, 437, 30, Paper);
      if (world.Record(r.Stage) is { } best)
        Center($"Best  {best.BestTicks * FixedStep.Seconds:0.00}s    /    Score {best.BestScore}    /    Deaths {best.FewestDeaths}",
          960, 496, 22, Paper);
    }
    Center(session.WorldError ?? "", 960, 562, 25, Amber);
    if (session.WorldMode != "end")
      Center(session.CanRetry ? "Confirm to continue    /    F5 or Back + bottom face to retry" : "Confirm to continue",
        960, 656, 26, Paper);
    Center("F2   Fresh run", 960, 710, 22, Paper);
  }

  private void Map(SandboxSession session, WorldRun world) {
    string regionId = session.WorldRegionId!;
    var region = world.Catalog.Regions[regionId];
    var nodes = world.Visible(regionId).ToArray();
    Art(session.WorldArt(region.Background), new(0, 0, 1920, 1080));
    DrawRectangle(0, 0, 1920, 130, Night);
    DrawText(region.Name, 80, 44, 48, Paper);
    DrawRectangle(0, 907, 1920, 173, Night);
    string? selected = session.SelectedNode;
    if (selected is not null) {
      string status = session.WorldError ?? session.NodeDenial(selected) ??
        world.Catalog.Stages[world.Catalog.Nodes[selected].Stage].Hint ?? "Ready";
      Center(status, 960, 934, 29, Amber);
    }
    Center("Move  WASD / D-pad / stick     Confirm  Space / bottom face     Back  J / left face / Start     Click to select", 960, 1003, 24, Paper);
    if (region.Presentation == "map") {
      foreach (string id in nodes) {
        var node = world.Catalog.Nodes[id];
        foreach (string route in (node.Links ?? []).Where(world.Discovered)) {
          var to = world.Catalog.Nodes[route];
          DrawLineEx(new(node.X, node.Y), new(to.X, to.Y), 7,
            session.NodeDenial(route) is null ? Mint : new Color(93, 112, 132, 255));
          if (to.Region != regionId) {
            DrawCircle(to.X, to.Y, 12, Amber);
            Center(world.Catalog.Regions[to.Region].Name, to.X, to.Y + 20, 22, Paper);
          }
        }
      }
    }
    foreach (var (id, box) in WorldMenuLayout.Entries(world, regionId, selected)) {
      var node = world.Catalog.Nodes[id];
      Color color = id == selected ? Amber : session.NodeDenial(id) is null ? Mint : new(141, 161, 178, 255);
      string state = world.Cleared(id) ? "Cleared" : session.NodeDenial(id) is not null ? "Locked" : node.Hidden ? "Secret" : "Ready";
      if (region.Presentation == "map") {
        DrawCircle(node.X, node.Y, 30, Night);
        DrawCircleLines(node.X, node.Y, 28, color);
        Art(session.WorldArt(node.Icon), new(node.X - 19, node.Y - 19, 38, 38));
        Center(node.Name, node.X, node.Y + 36, 24, color);
        Center(state, node.X, node.Y + 66, 19, Paper);
      } else {
        bool list = region.Presentation == "list";
        int x = (int)box.X, y = (int)box.Y;
        int width = (int)box.Width, height = (int)box.Height;
        DrawRectangle(x, y, width, height, Panel);
        DrawRectangleLinesEx(new(x, y, width, height), id == selected ? 4 : 2, color);
        Art(session.WorldArt(node.Icon), new(x + 17, y + 16, 42, 42));
        DrawText(node.Name, x + 76, y + 21, 26, color);
        DrawText(state, list ? x + 900 : x + 76, list ? y + 24 : y + 66, 22, Paper);
      }
    }
  }

  public void Markers(SandboxSession session) {
    if (session.World is null) return;
    foreach (var marker in session.Scene.Definition.Markers?.Progression ?? []) {
      if (!session.Debug && (!session.WorldHud || marker.Kind == "Progression")) continue;
      DrawRectangleLinesEx(new(marker.Area.X, marker.Area.Y, marker.Area.Width, marker.Area.Height),
        2, marker.Kind == "StageOutcome" ? Amber : Mint);
      if (session.Debug)
        DrawText($"{marker.Id}: {marker.Target} {marker.Condition}", (int)marker.Area.X, (int)marker.Area.Y - 20, 16, Paper);
    }
  }
}
