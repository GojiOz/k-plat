using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class TraversalView : IDisposable {
  private readonly Texture2D regions;
  private readonly Texture2D poses;
  private readonly SpriteSpec sprite;
  private readonly string help;

  public TraversalView(string root, DesktopInput input) {
    sprite = ContentJson.Read<SpriteSpec>(Path.Combine(root, "traversal-sprite.json"));
    regions = SandboxView.LoadArt(root, "traversal-regions.png", 128, 32);
    poses = SandboxView.LoadArt(root, "traversal-poses.png", sprite.Width * 6, sprite.Height);
    help = input.Help(Actions.Dash, Actions.Traversal);
  }

  public void Dispose() {
    UnloadTexture(regions);
    UnloadTexture(poses);
  }

  public bool DrawPose(Motor actor, bool flash) {
    int frame = actor.Locomotion?.Mode switch {
      "crouch" or "slide" or "charge" => 0,
      "climb" or "hang" or "mantle" or "wallSlide" => 1,
      "swim" => 2,
      "dash" or "slam" => 3,
      "glide" or "hover" => 4,
      "flight" => 5,
      _ => -1
    };
    if (frame < 0) return false;
    float footX = actor.Facing > 0 ? sprite.FootX : sprite.Width - sprite.FootX;
    DrawTexturePro(poses, new(frame * sprite.Width, 0, sprite.Width * actor.Facing, sprite.Height),
      new(actor.Feet.X - footX * sprite.Scale, actor.Feet.Y - sprite.FootY * sprite.Scale,
        sprite.Width * sprite.Scale, sprite.Height * sprite.Scale), Vector2.Zero, 0,
      flash ? Color.Orange : Color.White);
    return true;
  }

  public void DrawOverlay(SandboxSession session) {
    if (session.Actor.Locomotion is not { } state) return;
    var settings = state.Settings;
    if (session.Rules.ShowHud && session.Scene.Definition.Traversal?.ShowHud == true) {
      List<string> parts = [help];
      if (settings.AirJumps > 0) parts.Add($"Air jumps {state.Jumps}");
      if (settings.AirDashes > 0) parts.Add($"Air dashes {state.Dashes}");
      if (settings.Hover) parts.Add($"Hover {state.HoverRemaining}t");
      if (settings.Flight) parts.Add(settings.UnlimitedFlight ? "Flight unlimited" : $"Flight {state.FlightRemaining}t");
      if (settings.Charge && state.ChargeTicks > 0) parts.Add($"Charge {state.ChargeTicks}/{settings.ChargeTicks}t");
      DrawRectangle(18, 907, 1884, 34, new Color(13, 24, 32, 230));
      DrawText(string.Join("  |  ", parts), 34, 915, 18, Color.RayWhite);
    }
    if (!session.Debug) return;
    DrawRectangle(1040, 350, 862, 157, new Color(13, 24, 32, 240));
    DrawText($"{state.Mode}   region {state.Region?.Id ?? "-"}   current {state.Region?.Current ?? Vector2.Zero}", 1056, 363, 19, Color.RayWhite);
    DrawText($"Jumps {state.Jumps}   dashes {state.Dashes}   dash CD {state.Cooldown}   wall lock {state.SteeringLock}", 1056, 389, 19, Color.RayWhite);
    DrawText($"Hover {state.HoverRemaining}   flight {state.FlightRemaining} / CD {state.FlightCooldown}   charge {state.ChargeTicks}", 1056, 415, 19, Color.RayWhite);
    DrawText($"Collider {session.Actor.Collider.Height:0} hurt {session.Scene.Combat?.Player.Hurtbox.Height ?? session.Actor.Collider.Height:0}   ledge {state.LedgeTarget?.ToString() ?? "-"}   {state.Rejected ?? "clear"}", 1056, 441, 19, Color.RayWhite);
    string source = settings.Sources.Length == 0 ? "engine defaults" : settings.Sources;
    DrawText(source.Length > 94 ? source[..91] + "..." : source, 1056, 467, 16, Color.RayWhite);
  }

  public void DrawWorld(TraversalDefinition? definition) {
    if (definition?.Enabled != true) return;
    foreach (var region in definition.Regions) {
      int frame = region.Kind switch { "ladder" => 0, "rope" => 1, "vine" => 2, _ => 3 };
      var area = region.Area;
      for (float y = area.Y; y < area.Bottom; y += 32) {
        float height = Math.Min(32, area.Bottom - y);
        DrawTexturePro(regions, new(frame * 32, 0, 32, height),
          new(area.X, y, area.Width, height), Vector2.Zero, 0, Color.White);
      }
    }
  }
}
