using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

[Flags]
internal enum WorkbenchOverlay { Geometry = 1, Bodies = 2, Attacks = 4, Support = 8, Traversal = 16, Camera = 32, Markers = 64 }

internal static class WorkbenchInspection {
  public static Vector2? CanvasPoint(Vector2 pointer, Box fit) {
    if (fit.Width <= 0 || fit.Height <= 0 || !Contains(fit, pointer)) return null;
    return new((pointer.X - fit.X) * TrackingCamera.Width / fit.Width,
      (pointer.Y - fit.Y) * TrackingCamera.Height / fit.Height);
  }

  public static Vector2 WorldPoint(Vector2 canvas, Box viewport) =>
    new(viewport.X + canvas.X * viewport.Width / TrackingCamera.Width,
      viewport.Y + canvas.Y * viewport.Height / TrackingCamera.Height);

  public static string[] Find(SandboxSession run, Vector2 point) {
    List<string> rows = [];
    foreach (var target in Targets(run))
      if (Contains(target.Area, point)) rows.Add(target.Text);
    if (run.Map is { } map) {
      foreach (var layer in map.Layers.Reverse()) {
        if (!layer.Visible || layer.Opacity == 0) continue;
        var local = point - (run.RenderCamera.Center - map.Origin) * (Vector2.One - layer.Parallax);
        foreach (var tile in layer.Tiles.Where(t => Contains(t.Area, local)).Reverse())
          rows.Add($"Tile {layer.Name} | GID {tile.Gid} | local {tile.LocalId} | {tile.Transform} | {Path.GetFileName(tile.Path)}");
      }
    }
    return rows.ToArray();
  }

  public static void Draw(SandboxSession run, WorkbenchOverlay enabled) {
    if (enabled == 0) return;
    foreach (var target in Targets(run)) {
      if ((enabled & target.Layer) == 0 || !target.Area.Overlaps(run.RenderViewport)) continue;
      var b = target.Area;
      DrawRectangleLinesEx(new(b.X, b.Y, b.Width, b.Height), 2 / run.CameraSettings.Zoom, target.Tint);
      if (target.Slope is { } slope) DrawLineEx(new(b.X, slope.Floor(b.X)),
        new(b.Right, slope.Floor(b.Right)), 3, target.Tint);
    }
    if (enabled.HasFlag(WorkbenchOverlay.Traversal) &&
        run.Controller.Locomotion?.Exotic is { Anchor: { } anchor } exotic &&
        run.Scene.GrapplePosition(anchor) is { } anchorPosition)
      DrawLineEx(exotic.AttachPoint(run.Controller), anchorPosition, 3, Color.Violet);
    if (enabled.HasFlag(WorkbenchOverlay.Support)) {
      var motor = run.Controller;
      DrawCircleV(motor.Feet, 5, Color.Lime);
      DrawLineEx(motor.Feet, motor.Feet + motor.SupportNormal * 48, 3, Color.Lime);
      var ignored = motor.IgnoredPlatformIds.ToHashSet(StringComparer.Ordinal);
      foreach (var surface in run.Scene.Geometry.Where(s => ignored.Contains(s.Id) || s.Id == motor.Support?.Id)) {
        var area = surface.Bounds;
        float Start(float x) => motor.GravitySign < 0 ? area.Bottom : surface.Floor(x);
        DrawLineEx(new(area.X, Start(area.X)), new(area.Right, Start(area.Right)), 3,
          ignored.Contains(surface.Id) ? Color.Orange : Color.Lime);
      }
    }
  }

  private static bool Contains(Box b, Vector2 p) => p.X >= b.X && p.X < b.Right && p.Y >= b.Y && p.Y < b.Bottom;

  private static IEnumerable<(Box Area, string Text, WorkbenchOverlay Layer, Color Tint, Shape? Slope)> Targets(SandboxSession run) {
    var scene = run.Scene;
    var motor = run.Controller;
    yield return (motor.Collider, $"Controller | {run.Identity?.Name ?? run.Profile.Name} / {run.Character?.Form ?? run.Profile.Id} | " +
      $"feet {motor.Feet:F1} | support {motor.Support?.Id ?? "-"} {motor.SupportNormal:F2} | ignored {string.Join(", ", motor.IgnoredPlatformIds)}",
      WorkbenchOverlay.Bodies, Color.SkyBlue, null);
    foreach (var vehicle in scene.Vehicles?.Vehicles ?? [])
      yield return (vehicle.Motor.Collider, $"Vehicle {vehicle.Definition.Body.Id} / {vehicle.Definition.Catalog} | " +
        $"seat {vehicle.Seat} | occupied {scene.Vehicles!.Occupied == vehicle} | {scene.Vehicles.Denied}",
        WorkbenchOverlay.Bodies, Color.SkyBlue, null);
    if (scene.Combat is { } combat) {
      foreach (var entity in combat.Spawns) {
        if (entity.Actor is not { } actor) continue;
        yield return (actor.Motor.Collider, $"{entity.Definition.Id} | {run.InspectSpawn(entity.Definition)} | HP {actor.Hp:F1}/{actor.MaxHp} | " +
          $"{actor.Policy.Respawn} | {(entity.Defeated ? $"defeated / {entity.Remaining}" : "active")} | aggro {actor.Aggro}",
          WorkbenchOverlay.Bodies, Color.SkyBlue, null);
      }
      var actors = combat.Spawns.Select(s => s.Actor).OfType<CombatActor>().Concat(combat.Allies.Select(m => m.Body!))
        .Concat(scene.Vehicles?.Vehicles.Select(v => v.Actor) ?? []).Prepend(combat.Player).Distinct();
      foreach (var actor in actors.Where(a => a.Alive)) {
        yield return (actor.Motor.Collider, $"{actor.Spawn.Id} body | feet {actor.Motor.Feet:F1}",
          WorkbenchOverlay.Bodies, Color.SkyBlue, null);
        yield return (actor.Hurtbox, $"{actor.Spawn.Id} hurtbox | HP {actor.Hp:F1} | facing {actor.Motor.Facing}",
          WorkbenchOverlay.Bodies, Color.Lime, null);
        if (actor.Hitbox is { } attack)
          yield return (attack, $"{actor.Spawn.Id} attack {actor.Attack?.Id} / {actor.Attack?.Phase}", WorkbenchOverlay.Attacks, Color.Red, null);
      }
      foreach (var projectile in combat.Projectiles)
        yield return (projectile.Bounds, $"{projectile.Owner} projectile | {projectile.Remaining} ticks",
          WorkbenchOverlay.Attacks, Color.Orange, null);
    }
    foreach (var checkpoint in scene.Definition.Combat?.Checkpoints ?? [])
      yield return (checkpoint.Area, $"Checkpoint {checkpoint.Id} | active {scene.Combat?.Checkpoint?.Id == checkpoint.Id}",
        WorkbenchOverlay.Markers, Color.SkyBlue, null);
    foreach (var pickup in scene.Definition.Combat?.Pickups ?? [])
      yield return (pickup.Area, $"Pickup {pickup.Id} | HP {pickup.Hp} ammo {pickup.Ammo} | collected {scene.Combat?.Collected.Contains(pickup.Id)}",
        WorkbenchOverlay.Markers, Color.Gold, null);
    foreach (var prop in scene.Physical?.Targets ?? [])
      if (prop.Present) yield return (prop.Motor.Collider, $"{prop.Origin}/{prop.Id} | {prop.Prop?.Placement.Prop ?? prop.Actor?.Spec.Art} | " +
        $"lifetime {prop.Lifetime} | held {prop.Held} | HP {prop.Hp}", WorkbenchOverlay.Bodies, Color.Gold, null);
    foreach (var obj in scene.Environment?.Objects ?? []) {
      var p = obj.Definition.Placement;
      yield return (obj.Area, $"Environment {p.Id} | {obj.Definition.Spec.Kind} | signals {string.Join(", ", scene.Environment!.Signals)}",
        WorkbenchOverlay.Markers, Color.Yellow, null);
    }
    if (scene.Definition.Traversal is { } traversal) {
      foreach (var region in traversal.Regions)
        yield return (region.Area, $"Traversal {region.Id} / {region.Kind}", WorkbenchOverlay.Traversal, Color.Violet, null);
      foreach (var zone in traversal.GravityZones)
        yield return (zone.Area, $"Gravity {zone.Id}", WorkbenchOverlay.Traversal, Color.Violet, null);
      foreach (var point in traversal.GrapplePoints)
        if (scene.GrapplePosition(point) is { } position)
          yield return (Around(position), $"Grapple {point.Id} | {point.Mode ?? "pull/swing"} | parent {point.Platform ?? "-"}",
            WorkbenchOverlay.Traversal, Color.Violet, null);
    }
    if (scene.Definition.Markers is { } markers) {
      foreach (var (id, feet) in markers.Entries)
        yield return (Around(feet), $"Entry {id} | feet {feet} | facing {markers.EntryFacing?.GetValueOrDefault(id)}",
          WorkbenchOverlay.Markers, Color.Yellow, null);
      foreach (var exit in markers.Exits)
        yield return (exit.Area, $"Exit {exit.Id} -> {exit.Scene}/{exit.Entry} | {exit.Activation} | " +
          $"condition {exit.Condition ?? "-"} | signal {exit.Signal ?? "-"} | key {exit.Key ?? "-"} | goal {exit.Goal} | {exit.Hint} {run.InspectExit(exit)}",
          WorkbenchOverlay.Markers, Color.Yellow, null);
      foreach (var npc in markers.Dialogue ?? [])
        yield return (npc.Area, $"Dialogue {npc.Id} | NPC {npc.Npc} | graph {npc.Conversation} | condition {npc.Condition} | visible {run.VisibleDialogue.Any(n => n.Id == npc.Id)}", WorkbenchOverlay.Markers, Color.Yellow, null);
      foreach (var trigger in markers.Events ?? [])
        yield return (trigger.Area, $"Event {trigger.Id} -> {trigger.Sequence} | {trigger.Activation} | {run.EventStatus}",
          WorkbenchOverlay.Markers, Color.Yellow, null);
      foreach (var post in markers.SavePoints ?? [])
        yield return (post.Area, $"Save {post.Id} / {post.Title} | {post.Trigger} | test run saves disabled",
          WorkbenchOverlay.Markers, Color.SkyBlue, null);
      foreach (var marker in markers.Progression ?? [])
        yield return (marker.Area, $"World {marker.Id} | {marker.Kind} / {marker.Target} | {marker.Condition} {marker.Hint}",
          WorkbenchOverlay.Markers, Color.Yellow, null);
      foreach (var (id, area) in markers.CameraZones)
        yield return (area, $"Camera zone {id}", WorkbenchOverlay.Camera, Color.Violet, null);
    }
    foreach (var shape in scene.Geometry)
      yield return (shape.Bounds, $"{shape.Surface} {shape.Id} | {shape.Bounds}",
        WorkbenchOverlay.Geometry, shape.Surface == Surface.OneWay ? Color.Yellow : Color.SkyBlue, shape.IsSlope ? shape : null);
    var center = run.RenderCamera.Center;
    var settings = run.CameraSettings;
    float x = settings.DeadX / settings.Zoom, y = settings.DeadY / settings.Zoom;
    yield return (new(center.X - x, center.Y - y, 2 * x, 2 * y), "Tracking dead zone",
      WorkbenchOverlay.Camera, Color.Violet, null);
    yield return (run.WorkbenchCameraBounds, run.CameraDebug, WorkbenchOverlay.Camera, Color.Violet, null);
    var view = run.RenderViewport;
    float inset = 4 / settings.Zoom;
    yield return (new(view.X + inset, view.Y + inset, view.Width - 2 * inset, view.Height - 2 * inset),
      "Visible viewport", WorkbenchOverlay.Camera, Color.SkyBlue, null);

    static Box Around(Vector2 p) => new(p.X - 12, p.Y - 12, 24, 24);
  }
}
