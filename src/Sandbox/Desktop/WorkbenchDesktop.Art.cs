using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed partial class WorkbenchDesktop {
  private static readonly string[] ArtSizes = ["Fit", "1×", "2×", "4×"];
  private WorkbenchArt? selectedArt;
  private int frame;
  private int artSize;
  private bool mirror;
  private bool anchor = true;
  private bool artGrid;
  private bool artBodies;
  private bool atlasSheet;
  private bool animate;
  private bool runCycle;
  private double frameDue;

  private void DrawArt() {
    SearchLine("Sprite and atlas preview", assets.Length);
    ListRows(assets, a => a.Label + "  •  " + Path.GetRelativePath(root, a.Path), SelectArt,
      26, 202, 640, 745, a => selectedArt == a);
    if (selectedArt is not { } art || artTexture.Id == 0) return;
    var path = Path.GetRelativePath(root, art.Path);
    Write(path, 695, 191, 21, Ink, 1180);
    Button("Copy path", 1720, 225, 167, () => SetClipboardText(path));
    Button("Prev frame", 695, 225, 146, () => ChangeFrame(-1), enabled: art.Count > 1);
    Button("Next frame", 849, 225, 146, () => ChangeFrame(1), enabled: art.Count > 1);
    Button(mirror ? "Facing left" : "Facing right", 1003, 225, 170, () => mirror = !mirror, mirror);
    Button(ArtSizes[artSize], 1181, 225, 108, () => artSize = (artSize + 1) % ArtSizes.Length);
    Button("Anchor", 1297, 225, 115, () => anchor = !anchor, anchor, art.Sprite is not null);
    Button("Grid", 1420, 225, 100, () => artGrid = !artGrid, artGrid);
    Button("Body / muzzle", 1528, 225, 184, () => artBodies = !artBodies, artBodies, art.Actor is not null);
    if (art.Label == "actor" && art.Poses?.Length == 7) {
      Button(animate ? "Pause cycle" : "Play cycle", 695, 276, 169, () => {
        animate = !animate;
        frame = runCycle ? 3 : 1;
        frameDue = GetTime() + 1d / 9;
      }, animate);
      Button(runCycle ? "Run cycle" : "Walk cycle", 872, 276, 161, () => { runCycle = !runCycle; frame = runCycle ? 3 : 1; });
      if (animate && GetTime() >= frameDue) {
        int first = runCycle ? 3 : 1;
        frame = (frame == first) ? first + 1 : first;
        frameDue = GetTime() + 1d / 9;
      }
    }
    if (art.Atlas is not null)
      Button(atlasSheet ? "Atlas sheet" : "Tile sample", 695, 276, 172, () => atlasSheet = !atlasSheet, atlasSheet);
    var source = atlasSheet ? new Box(0, 0, artTexture.Width, artTexture.Height) :
      art.Source(frame, artTexture.Width, artTexture.Height);
    string pose = art.Poses?[frame] ?? (art.Atlas is { } atlas
      ? art.TileExample(frame) is { } sample ? $"GID {sample.Gid} | {sample.Transform}"
        : $"GID {atlas.First + (uint)frame} | local {frame}"
      : "Static image");
    Write($"{artTexture.Width}×{artTexture.Height} PNG   •   {frame + 1}/{art.Count}  {pose}   " +
      $"{(art.Label == "actor" ? "Walk/run 9 fps" : "")}", 1050, 287, 21, Muted, 832);
    DrawPreview(art, source);
    Write($"Source rect  {source.X:g}, {source.Y:g}, {source.Width:g}, {source.Height:g}" +
      (art.Sprite is { } sprite ? $"  |  anchor {art.Anchor(mirror)}  |  world scale {sprite.Scale:g}" : art.Atlas is { } a ? $"  |  margin {a.Margin}  spacing {a.Spacing}  offset {a.Offset}" : ""),
      695, 959, 21, Muted, 1185);
  }

  private void DrawPreview(WorkbenchArt art, Box source) {
    const int x = 695, y = 330, width = 1192, height = 607;
    for (int sy = 0; sy < height; sy += 28)
      for (int sx = 0; sx < width; sx += 28)
        DrawRectangle(x + sx, y + sy, Math.Min(28, width - sx), Math.Min(28, height - sy),
          ((sx + sy) / 28) % 2 == 0 ? new Color(33, 45, 58, 255) : new Color(40, 53, 67, 255));
    float fit = Math.Min((width - 40) / source.Width, (height - 40) / source.Height);
    float scale = artSize == 0 ? fit : 1 << (artSize - 1);
    Vector2 origin = new(x + (width - scale * source.Width) / 2, y + (height - scale * source.Height) / 2);
    Rectangle destination = new(origin.X, origin.Y, source.Width * scale, source.Height * scale);
    BeginScissorMode(x, y, width, height);
    if (!atlasSheet && art.Atlas is not null)
      MapView.DrawTile(artTexture, source, new(destination.X, destination.Y, destination.Width, destination.Height),
        art.TileExample(frame)?.Transform ?? default, Color.White, mirror);
    else
      DrawTexturePro(artTexture, new(source.X, source.Y, source.Width * (mirror ? -1 : 1), source.Height),
        destination, Vector2.Zero, 0, Color.White);
    if (artGrid && scale >= 2 && source.Width * source.Height <= 1_000_000) {
      for (int i = 0; i <= source.Width; i++) DrawLineV(origin + new Vector2(i * scale, 0),
        origin + new Vector2(i * scale, destination.Height), new Color(140, 170, 182, 100));
      for (int i = 0; i <= source.Height; i++) DrawLineV(origin + new Vector2(0, i * scale),
        origin + new Vector2(destination.Width, i * scale), new Color(140, 170, 182, 100));
    }
    if (art.Sprite is { } spec) {
      Vector2 foot = origin + art.Anchor(mirror) * scale;
      if (anchor) {
        DrawLineEx(foot - new Vector2(12, 0), foot + new Vector2(12, 0), 2, Color.Yellow);
        DrawLineEx(foot - new Vector2(0, 12), foot + new Vector2(0, 12), 2, Color.Yellow);
      }
      if (artBodies && art.Actor is { } actor) {
        float ratio = scale / spec.Scale;
        DrawRectangleLinesEx(new(foot.X - actor.Width * ratio / 2, foot.Y - actor.Height * ratio,
          actor.Width * ratio, actor.Height * ratio), 2, Color.SkyBlue);
        var hurt = actor.Hurt ?? new Box(-actor.Width / 2, -actor.Height, actor.Width, actor.Height);
        DrawRectangleLinesEx(new(foot.X + (mirror ? -hurt.Right : hurt.X) * ratio,
          foot.Y + hurt.Y * ratio, hurt.Width * ratio, hurt.Height * ratio), 2, Color.Lime);
        DrawCircleV(foot + new Vector2(actor.MuzzleX * (mirror ? -1 : 1), actor.MuzzleY) * ratio, 5, Color.Orange);
      }
    }
    EndScissorMode();
  }

  private void ChangeFrame(int direction) {
    animate = false;
    atlasSheet = false;
    if (selectedArt is { } art) frame = (frame + direction + art.Count) % art.Count;
  }

  private void ReleaseArt() {
    if (artTexture.Id != 0) UnloadTexture(artTexture);
    artTexture = default;
  }

  private void SelectArt(WorkbenchArt art) {
    Texture2D next;
    WorkbenchImages.Current = game!.Images;
    try {
      next = WorkbenchImages.Load(art.Path);
    } finally {
      WorkbenchImages.Current = null;
    }
    if (!IsTextureValid(next)) throw new InvalidDataException($"{art.Path}: could not open preview texture.");
    SetTextureFilter(next, TextureFilter.Point);
    ReleaseArt();
    artTexture = next;
    selectedArt = art;
    frame = 0;
    animate = atlasSheet = false;
  }
}
