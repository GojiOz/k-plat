using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class EnvironmentView : IDisposable {
  private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);
  private readonly string help;
  private readonly string grab;

  public EnvironmentView(string art, IEnumerable<string> ids, DesktopInput input) {
    help = input.Help(Actions.Interact, Actions.Context);
    grab = input.Help(Actions.Grab, Actions.Context, Actions.Interact);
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

  public void DrawOverlay(EnvironmentScene environment, Motor actor, bool hud, bool debug, bool physical) {
    if (hud && !physical) {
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

  public void DrawPhysicalOverlay(PhysicalScene physical, bool hud, bool debug, int promptY = 135) {
    if (hud || debug) {
      DrawRectangle(520, promptY, 880, 64, new Color(13, 24, 32, 235));
      DrawText(physical.Prompt, 537, promptY + 9, 23, Color.White);
      DrawText(grab, 537, promptY + 41, 16, Color.SkyBlue);
    }
    if (debug) {
      var settings = physical.PlayerSettings;
      DrawText($"Physical tick {physical.TickIndex} [{physical.Definition.Source}]", 34, 696, 18, Color.SkyBlue);
      DrawText($"Grab {settings.Values.Enabled} [{settings.Sources["Enabled"]}]  Strength {settings.Values.Strength} " +
        $"[{settings.Sources["Strength"]}]", 34, 720, 18, Color.SkyBlue);
    }
  }

  public void DrawPhysicalWorld(PhysicalScene physical, Box view, bool debug) {
    foreach (var target in physical.Targets) {
      Box area = target.Motor.Collider;
      if (!view.Overlaps(area)) continue;
      if (target.Prop is { } prop && target.Present) {
        int frame = target.Held ? 1 : target.Thrown ? 2 : target.Rooted ? 3 : 0;
        DrawTexturePro(textures[prop.Spec.Art], new(frame * 32, 0, 32, 32), Rect(area), Vector2.Zero, 0, Color.White);
      }
      if (target.Settings.Values.Rideable == true && target.Actor is not null && !target.Held && !target.Settling)
        DrawLineEx(new(area.X, area.Y), new(area.Right, area.Y), 3, Color.SkyBlue);
      if (!debug) continue;
      if (target.Present) DrawRectangleLinesEx(Rect(area), 2, target.Held ? Color.Yellow : Color.SkyBlue);
      var rule = target.Settings.Values;
      string phase = target.Held ? "held by player" : target.Thrown ? $"thrown by {target.Thrower} ({target.Flight}t)" :
        target.ResetPending ? "reset pending" : target.Rooted ? "rooted" : target.Present ? "free" : "removed";
      DrawText($"{target.Id}/{target.Lifetime}  {phase}  ({area.X:F0},{area.Y:F0})",
        (int)area.X, (int)area.Y - 66, 16, Color.Yellow);
      DrawText($"v {target.Motor.Velocity.X:F0},{target.Motor.Velocity.Y:F0}  support {target.Motor.Support?.Id ?? "-"}  rearm {target.Rearm}t",
        (int)area.X, (int)area.Y - 50, 16, Color.SkyBlue);
      DrawText($"mass {rule.Mass} [{target.Settings.Sources["Mass"]}]  {rule.WeightClass}  push {rule.Push}  pull {rule.Pull}",
        (int)area.X, (int)area.Y - 34, 16, Color.White);
      DrawText($"HP {target.Actor?.Hp ?? target.Hp}  reset {rule.Reset}  hits {string.Join(", ", target.Hits)}",
        (int)area.X, (int)area.Y - 18, 16, Color.White);
    }
  }

  private static Rectangle Rect(Box area) => new(area.X, area.Y, area.Width, area.Height);
}
