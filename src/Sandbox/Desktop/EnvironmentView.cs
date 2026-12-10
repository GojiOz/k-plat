using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class EnvironmentView : IDisposable {
  private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);
  private readonly string help;

  public EnvironmentView(string art, IEnumerable<string> ids, DesktopInput input) {
    help = input.Help(Actions.Interact);
    foreach (string id in ids) {
      var texture = LoadTexture(Path.Combine(art, id + ".png"));
      if (texture.Id == 0 || texture.Width != EnvironmentArtwork.Size * EnvironmentArtwork.Frames ||
          texture.Height != EnvironmentArtwork.Size) throw new InvalidDataException($"Invalid texture {id}.");
      SetTextureFilter(texture, TextureFilter.Point);
      textures.Add(id, texture);
    }
  }

  public void Dispose() {
    foreach (Texture2D texture in textures.Values) UnloadTexture(texture);
  }

  public void DrawOverlay(EnvironmentScene environment, Motor actor, bool hud, bool debug) {
    if (hud) {
      string keys = environment.Objects.Any(o => o.Definition.Spec.Kind == "key") ? $"   Keys {environment.KeyCount}" : "";
      DrawText(help + keys, 1200, 1027, 20, Color.White);
    }
    if (debug) {
      DrawRectangle(18, 600, 480, 84, new Color(13, 24, 32, 235));
      DrawText($"Environment [{environment.Definition.Source}] tick {environment.TickIndex}", 34, 610, 17, Color.White);
      DrawText($"Signals {string.Join(", ", environment.Signals.Order(StringComparer.Ordinal))}", 34, 635, 17, Color.White);
      DrawText($"Belt {actor.Belt:F0}  traction {actor.Traction:F2}  wind {actor.Wind:F0}", 34, 660, 17, Color.White);
    }
    if (environment.Won) DrawText("ENVIRONMENT COURSE CLEAR", 700, 124, 32, Color.Lime);
  }

  public void DrawWorld(EnvironmentScene environment, Box view, Motor actor, bool debug) {
    foreach (var sign in EnvironmentLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Color.White);
    if (environment.Definition.Goal is Box finish)
      DrawRectangleLinesEx(Rect(finish), 4, environment.Won ? Color.Lime : Color.SkyBlue);
    foreach (var obj in environment.Objects) {
      Box area = obj.Area;
      var spec = obj.Definition.Spec;
      if (!view.Overlaps(area)) continue;
      int frame = obj.Phase switch {
        "warning" => 1,
        "active" => 2,
        "absent" or "recovery" => 3,
        _ => obj.Spent ? 3 : obj.Engaged ? 2 : obj.Blocked ? 1 : 0
      };
      if (spec.Kind != "key" || !obj.Spent)
        DrawTexturePro(textures[spec.Art], new(frame * 32, 0, 32, 32), Rect(area), Vector2.Zero, 0,
          obj.Collider is null && spec.Kind is "gate" or "block" or "crumble" ? Fade(Color.White, 0.35f) : Color.White);
      if (!debug) continue;
      if (obj.Collider is not null) DrawRectangleLinesEx(Rect(area), 2, Color.Lime);
      if (obj.Displacement != Vector2.Zero) {
        DrawRectangleLinesEx(Rect(obj.Previous), 2, Color.SkyBlue);
        DrawLineEx(new(obj.Previous.X, obj.Previous.Y), new(area.X, area.Y), 3, Color.Yellow);
      }
      var d = obj.Definition;
      int ticks = obj.Deadline == int.MaxValue ? -1 : Math.Max(0, obj.Deadline - environment.TickIndex);
      string hp = spec.Kind is "reward" or "block" ? $" hp {obj.Hp:0.#}" : "";
      DrawText($"{d.Placement.Id} {obj.Phase} {ticks}t{hp} {(obj.Spent ? "spent" : "")}",
        (int)area.X, (int)area.Y - 48, 16, Color.White);
      DrawText($"({obj.Previous.X:0},{obj.Previous.Y:0})->({area.X:0},{area.Y:0}) " +
        $"d({obj.Displacement.X:0.#},{obj.Displacement.Y:0.#}) " +
        $"{(obj.Blocked ? "blocked" : "")} {(obj.Occupied ? "occupied" : "")} {d.Placement.Signal}",
        (int)area.X, (int)area.Y - 32, 16, Color.SkyBlue);
      int cooldown = obj.HitCooldown(actor, environment.TickIndex);
      string hit = cooldown > 36000 ? "hit this activation" : cooldown > 0 ? $"hit {cooldown}t" : "";
      DrawText($"enabled [{d.Sources["enabled"]}]  reset {d.Reset} [{d.Sources["reset"]}] " +
        $"damage {d.Damage} [{d.Sources["damage"]}] {hit}" +
        (obj.ResetPending ? " reset waiting" : ""),
        (int)area.X, (int)area.Y - 16, 16, Color.LightGray);
    }
  }

  private static Rectangle Rect(Box area) => new(area.X, area.Y, area.Width, area.Height);
}
