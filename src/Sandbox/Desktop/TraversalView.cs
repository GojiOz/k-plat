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
  private readonly SpriteSpec? exoticSprite;
  private readonly Texture2D exoticPoses;
  private readonly Texture2D markers;
  private readonly DesktopInput input;

  public TraversalView(string root, DesktopInput input, bool exotic) {
    this.input = input;
    sprite = ContentJson.Read<SpriteSpec>(Path.Combine(root, "traversal-sprite.json"));
    help = input.Help(Actions.Dash, Actions.Traversal);
    try {
      regions = SandboxView.LoadArt(root, "traversal-regions.png", 128, 32);
      poses = SandboxView.LoadArt(root, "traversal-poses.png", sprite.Width * 6, sprite.Height);
      if (exotic) {
        exoticSprite = ContentJson.Read<SpriteSpec>(Path.Combine(root, "exotic-sprite.json"));
        exoticPoses = SandboxView.LoadArt(root, "exotic-poses.png", exoticSprite.Width * 4, exoticSprite.Height);
        markers = SandboxView.LoadArt(root, "exotic-markers.png", 128, 32);
      }
    } catch {
      Dispose();
      throw;
    }
  }

  public void Dispose() {
    if (regions.Id != 0) UnloadTexture(regions);
    if (poses.Id != 0) UnloadTexture(poses);
    if (exoticPoses.Id != 0) UnloadTexture(exoticPoses);
    if (markers.Id != 0) UnloadTexture(markers);
  }

  public bool DrawPose(Motor actor, bool flash) {
    if (DrawExoticPose(actor, flash)) return true;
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

  public bool DrawExoticPose(Motor actor, bool flash) {
    var exotic = actor.Locomotion?.Exotic;
    if (exoticSprite is not { } pose || exotic?.Mode is not { } mode) return false;
    int frame = mode switch { "pull" => 0, "swing" => 1, "inverted" => 2, _ => 3 };
    float angle = exotic.Normal.X switch { > 0 => 90, < 0 => -90, _ => 0 };
    bool upsideDown = actor.GravitySign < 0 || exotic.Normal.Y > 0;
    Vector2 anchor = actor.LocalPoint(Vector2.Zero);
    float x = actor.Facing > 0 ? pose.FootX : pose.Width - pose.FootX;
    float y = upsideDown ? pose.Height - pose.FootY : pose.FootY;
    if (exotic.Normal.X != 0) {
      anchor = actor.Center;
      y -= pose.Height / 2f;
    }
    DrawTexturePro(exoticPoses, new(frame * pose.Width, 0, pose.Width * actor.Facing,
        upsideDown ? -pose.Height : pose.Height),
      new(anchor.X, anchor.Y, pose.Width * pose.Scale, pose.Height * pose.Scale),
      new(x * pose.Scale, y * pose.Scale), angle, flash ? Color.Orange : Color.White);
    return true;
  }

  public void DrawOverlay(SandboxSession session) {
    if (session.Actor.Locomotion is not { } state) return;
    var settings = state.Settings;
    if (session.Rules.ShowHud && session.Scene.Definition.Traversal?.ShowHud == true) {
      List<string> parts = settings.UsesExoticTraversal ? [] : [help];
      if (settings.GrapplePull || settings.GrappleSwing)
        parts.Add(input.Help(Actions.Grapple) + (state.Exotic.Anchor is not null ? " / Jump releases" :
          settings.GrapplePull && settings.GrappleSwing ? " / Run selects pull" : " / Aim first"));
      if (settings.GravityFlip) parts.Add(input.Help(Actions.GravityFlip));
      if (settings.SurfaceCrawl) parts.Add(input.Help(Actions.Traversal) + " / Cling");
      if (settings.AirJumps > 0) parts.Add($"Air jumps {state.Jumps}");
      if (settings.AirDashes > 0) parts.Add($"Air dashes {state.Dashes}");
      if (settings.Hover) parts.Add($"Hover {state.HoverRemaining}t");
      if (settings.Flight) parts.Add(settings.UnlimitedFlight ? "Flight unlimited" : $"Flight {state.FlightRemaining}t");
      if (settings.Charge && state.ChargeTicks > 0) parts.Add($"Charge {state.ChargeTicks}/{settings.ChargeTicks}t");
      DrawRectangle(18, 907, 1884, 34, new Color(13, 24, 32, 230));
      DrawText(string.Join("  |  ", parts), 34, 915, 18, Color.RayWhite);
    }
    if (!session.Debug) return;
    if (settings.UsesExoticTraversal) {
      var motor = session.Actor;
      var exotic = state.Exotic;
      var body = motor.Collider;
      DrawRectangle(1040, 514, 862, 181, new Color(13, 24, 32, 240));
      DrawText($"Bounds {body.X:0.0},{body.Y:0.0} {body.Width:0}x{body.Height:0}  Attach {exotic.AttachPoint(motor):F1}  Gravity Y {motor.GravitySign}",
        1056, 526, 17, Color.RayWhite);
      DrawText($"Support {motor.Support?.Id ?? exotic.Face?.Id ?? "-"}  Normal {motor.SupportNormal}  Zone {exotic.Zone?.Id ?? "-"}",
        1056, 550, 17, Color.RayWhite);
      DrawText($"Visible {exotic.Candidate?.Id ?? "-"}  Occluded {exotic.Occluded?.Id ?? "-"}  Attached {exotic.Anchor?.Id ?? "-"}  Move {exotic.AnchorDelta:F1}",
        1056, 574, 17, Color.RayWhite);
      DrawText($"Rope {exotic.RopeLength:0.0}  Slack {Math.Max(0, exotic.Slack):0.0}  {(exotic.Slack <= 0.002f && exotic.Anchor is not null && exotic.Swinging ? "taut" : "")}  Correction {exotic.Correction:0.0}  Contact {motor.WallNormal} / {motor.CeilingNormal}",
        1056, 598, 17, Color.RayWhite);
      DrawText($"Uses G/F/C {exotic.GrappleUsed}/{exotic.FlipsUsed}/{exotic.SurfacesUsed}  CD {exotic.GrappleCooldown}/{exotic.FlipCooldown}/{exotic.SurfaceCooldown}  Attached {exotic.AttachedTicks}t  Lock {exotic.SurfaceLock}t",
        1056, 622, 17, Color.RayWhite);
      DrawText($"Tangent {(exotic.Face is null ? Vector2.Zero : exotic.Tangent)}  Corner {exotic.Corner ?? "-"}  {exotic.Rejected ?? "clear"}",
        1056, 646, 17, Color.RayWhite);
    }
    DrawRectangle(1040, 350, 862, 157, new Color(13, 24, 32, 240));
    DrawText($"{state.Mode}   region {state.Region?.Id ?? "-"}   current {state.Region?.Current ?? Vector2.Zero}", 1056, 363, 19, Color.RayWhite);
    DrawText($"Jumps {state.Jumps}   dashes {state.Dashes}   dash CD {state.Cooldown}   wall lock {state.SteeringLock}", 1056, 389, 19, Color.RayWhite);
    DrawText($"Hover {state.HoverRemaining}   flight {state.FlightRemaining} / CD {state.FlightCooldown}   charge {state.ChargeTicks}", 1056, 415, 19, Color.RayWhite);
    DrawText($"Collider {session.Actor.Collider.Height:0} hurt {session.Scene.Combat?.Player.Hurtbox.Height ?? session.Actor.Collider.Height:0}   ledge {state.LedgeTarget?.ToString() ?? "-"}   {state.Rejected ?? "clear"}", 1056, 441, 19, Color.RayWhite);
    string source = settings.Sources.Length == 0 ? "engine defaults" : settings.Sources;
    DrawText(source.Length > 94 ? source[..91] + "..." : source, 1056, 467, 16, Color.RayWhite);
  }

  private void DrawExoticWorld(SandboxSession session, TraversalDefinition definition) {
    var exotic = session.Actor.Locomotion?.Exotic;
    foreach (var zone in definition.GravityZones) {
      var a = zone.Area;
      DrawRectangleRec(new(a.X, a.Y, a.Width, a.Height), Fade(Color.SkyBlue, exotic?.Zone == zone ? 0.22f : 0.10f));
      DrawRectangleLinesEx(new(a.X, a.Y, a.Width, a.Height), 2, Fade(Color.Blue, 0.38f));
      DrawTextureRec(markers, new(zone.Up ? 64 : 96, 0, 32, 32), new(a.X + a.Width / 2 - 16, a.Y + 46), Color.White);
    }
    foreach (var point in definition.GrapplePoints)
      if (session.Scene.GrapplePosition(point) is { } position) {
        DrawTextureRec(markers, new(point.Mode == "pull" ? 32 : 0, 0, 32, 32),
          position - new Vector2(16), Color.White);
        if (point == exotic?.Candidate || point == exotic?.Anchor)
          DrawCircleLines((int)position.X, (int)position.Y, 22, Color.DarkGreen);
        if (session.Debug) DrawText(point.Id, (int)position.X + 22, (int)position.Y - 11, 18, Color.SkyBlue);
      }
    if (exotic?.Anchor is not null && session.Scene.GrapplePosition(exotic.Anchor) is { } current)
      DrawLineEx(current, exotic.AttachPoint(session.Actor), 3, Color.DarkBlue);
  }

  public void DrawWorld(SandboxSession session) {
    var definition = session.Scene.Definition.Traversal;
    if (definition?.Enabled != true) return;
    if (exoticSprite is not null) DrawExoticWorld(session, definition);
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
