using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class MapView : IDisposable {
  private static readonly Vector2[] Corners = [new(0, 0), new(0, 1), new(1, 1), new(1, 0)];
  private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);

  public void Dispose() {
    foreach (var texture in textures.Values) UnloadTexture(texture);
    textures.Clear();
  }

  public void Draw(MapVisuals map, SandboxSession session, bool front) {
    foreach (var layer in map.Layers) {
      if (layer.Front != front || !layer.Visible || layer.Opacity <= 0) continue;
      Vector2 shift = (session.RenderCamera.Center - map.Origin) * (Vector2.One - layer.Parallax);
      Box view = session.RenderViewport with { X = session.RenderViewport.X - shift.X, Y = session.RenderViewport.Y - shift.Y };
      Color tint = new(255, 255, 255, (int)MathF.Round(layer.Opacity * 255));
      if (layer.Image is { } image) DrawImage(image, view, shift, tint);
      foreach (var tile in layer.Tiles) {
        if (!tile.Area.Overlaps(view)) continue;
        DrawTile(tile, shift, tint);
      }
    }
  }

  public static void DrawDebug(MapVisuals map, SandboxSession session) {
    int y = 18;
    int x = 1350;
    DrawRectangle(x, y, 550, 75 + Math.Min(map.Layers.Count, 16) * 19, new Color(13, 24, 32, 235));
    DrawText(map.Source, x + 10, y + 8, 18, Color.White);
    foreach (var layer in map.Layers.Take(16)) {
      y += 19;
      DrawText($"{(layer.Front ? "Front" : "Back")} {(layer.Visible ? "on" : "off")}  {layer.Name}  p={layer.Parallax.X:g},{layer.Parallax.Y:g}",
        x + 10, y + 11, 16, Color.White);
    }
    Box fit = TrackingCamera.Letterbox(GetScreenWidth(), GetScreenHeight());
    Vector2 mouse = GetMousePosition();
    if (fit.Width <= 0 || fit.Height <= 0 || !fit.Overlaps(new(mouse.X, mouse.Y, 1, 1))) return;
    Box view = session.RenderViewport;
    Vector2 point = new(view.X + (mouse.X - fit.X) * view.Width / fit.Width,
      view.Y + (mouse.Y - fit.Y) * view.Height / fit.Height);
    DrawText($"World cell {MathF.Floor(point.X / 64)}, {MathF.Floor(point.Y / 64)}",
      x + 10, y + 30, 16, Color.White);
    foreach (var layer in map.Layers.OrderBy(l => l.Front).Reverse()) {
      if (!layer.Visible || layer.Opacity == 0) continue;
      Vector2 local = point - (session.RenderCamera.Center - map.Origin) * (Vector2.One - layer.Parallax);
      var tile = layer.Tiles.LastOrDefault(t => t.Area.Overlaps(new(local.X, local.Y, 0.01f, 0.01f)));
      if (tile is null) continue;
      DrawText($"{layer.Name}  GID {tile.Gid}  local {tile.LocalId}", x + 10, y + 49, 16, Color.White);
      break;
    }
  }

  public static void DrawWorldDebug(SceneDefinition scene, Box viewport) {
    foreach (var shape in scene.Geometry) {
      if (!shape.Bounds.Overlaps(viewport)) continue;
      Mark(shape.Id, shape.Bounds, Color.SkyBlue);
      if (shape.IsSlope)
        DrawLineEx(new(shape.Bounds.X, shape.Floor(shape.Bounds.X)),
          new(shape.Bounds.Right, shape.Floor(shape.Bounds.Right)), 3, Color.SkyBlue);
    }
    if (scene.Markers is not { } markers) return;
    foreach (var (name, point) in markers.Entries) {
      DrawCircleV(point, 7, Color.Lime);
      DrawText(name, (int)point.X + 8, (int)point.Y - 18, 16, Color.Lime);
    }
    foreach (var exit in markers.Exits) Mark($"{exit.Id} → {exit.Scene}/{exit.Entry}", exit.Area, Color.Yellow);
    foreach (var trigger in markers.Events ?? []) Mark($"{trigger.Id} → {trigger.Sequence}", trigger.Area, Color.SkyBlue);
    foreach (var (id, area) in markers.CameraZones) Mark(id, area, Color.Violet);
  }

  private void DrawImage(MapImage image, Box view, Vector2 shift, Color tint) {
    var area = image.Area;
    double startX = image.RepeatX ? area.X + Math.Floor(((double)view.X - area.X) / area.Width) * area.Width : area.X;
    double startY = image.RepeatY ? area.Y + Math.Floor(((double)view.Y - area.Y) / area.Height) * area.Height : area.Y;
    double endX = image.RepeatX ? view.Right : startX + area.Width;
    double endY = image.RepeatY ? view.Bottom : startY + area.Height;
    if (!image.RepeatX && !area.OverlapsX(view.X, view.Right) ||
        !image.RepeatY && !area.OverlapsY(view.Y, view.Bottom)) return;
    var texture = Texture(image.Path);
    for (double y = startY; y < endY; y += area.Height)
      for (double x = startX; x < endX; x += area.Width)
        DrawTextureV(texture, new((float)(x + shift.X), (float)(y + shift.Y)), tint);
  }

  private void DrawTile(MapTile tile, Vector2 shift, Color tint) {
    DrawTile(Texture(tile.Path), tile.Source, tile.Area with { X = tile.Area.X + shift.X, Y = tile.Area.Y + shift.Y },
      tile.Transform, tint);
  }

  internal static void DrawTile(Texture2D texture, Box source, Box area, TileTransform transform, Color tint,
    bool mirror = false) {
    Rlgl.CheckRenderBatchLimit(4);
    Rlgl.SetTexture(texture.Id);
    Rlgl.Begin((int)DrawMode.Quads);
    Rlgl.Color4ub(tint.R, tint.G, tint.B, tint.A);
    Rlgl.Normal3f(0, 0, 1);
    foreach (Vector2 corner in Corners) {
      Vector2 uv = transform.SourceAt(mirror ? new(1 - corner.X, corner.Y) : corner);
      Rlgl.TexCoord2f((source.X + uv.X * source.Width) / texture.Width,
        (source.Y + uv.Y * source.Height) / texture.Height);
      Rlgl.Vertex2f(area.X + corner.X * area.Width, area.Y + corner.Y * area.Height);
    }
    Rlgl.End();
    Rlgl.SetTexture(0);
  }

  private static void Mark(string id, Box area, Color color) {
    DrawRectangleLinesEx(new(area.X, area.Y, area.Width, area.Height), 2, color);
    DrawText(id, (int)area.X + 2, (int)area.Y + 2, 13, color);
  }

  private Texture2D Texture(string path) {
    if (textures.TryGetValue(path, out var texture)) return texture;
    texture = WorkbenchImages.Load(path);
    if (texture.Id == 0) throw new InvalidDataException($"{path}: could not decode PNG texture.");
    SetTextureFilter(texture, TextureFilter.Point);
    textures.Add(path, texture);
    return texture;
  }
}
