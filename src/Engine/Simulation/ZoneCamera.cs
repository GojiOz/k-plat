using System.Numerics;

namespace KPlat.Engine;

public sealed class ZoneCamera {
  public TrackingCamera Camera { get; } = new();
  public CameraZone? Zone { get; private set; }
  public CameraSettings Settings { get; private set; } = new();
  public Box Bounds { get; private set; }
  public float Progress { get; private set; }
  public Box Viewport {
    get {
      Vector2 half = new(TrackingCamera.Width / (2 * Settings.Zoom), TrackingCamera.Height / (2 * Settings.Zoom));
      return new(Camera.Center.X - half.X, Camera.Center.Y - half.Y, 2 * half.X, 2 * half.Y);
    }
  }
  private Vector2 forced;

  public void Update(SceneDefinition scene, Motor actor, CameraSettings baseline, float? liveZoom,
    bool snap, bool tick) {
    var zone = (scene.Markers?.Zones ?? []).Where(z => z.Area.Overlaps(new(actor.Center.X, actor.Center.Y, 0, 0)))
      .OrderByDescending(z => z.Priority).ThenBy(z => z.Id, StringComparer.Ordinal).FirstOrDefault();
    bool changed = snap || Zone != zone;
    Zone = zone;
    Bounds = zone?.Bounds ?? scene.Bounds;
    var patch = zone?.Settings;
    Settings = new(liveZoom ?? patch?.Zoom ?? baseline.Zoom, patch?.DeadX ?? baseline.DeadX,
      patch?.DeadY ?? baseline.DeadY, patch?.LookAhead ?? baseline.LookAhead);
    Vector2 target = actor.Locomotion?.Exotic.BlocksPhysical == true ? actor.Center : actor.Feet - new Vector2(0, 64);
    if (changed) Progress = 0;
    if (zone?.Mode == "fixed") {
      Camera.Update(Bounds, new(Bounds.X + Bounds.Width / 2, Bounds.Y + Bounds.Height / 2), 0, Settings, true);
    } else if (zone?.Mode == "forced") {
      if (changed) {
        Camera.Update(Bounds, target, 0, Settings, true);
        forced = Camera.Center;
      } else if (tick) {
        Vector2 before = Camera.Center;
        forced += Vector2.Normalize(zone.Direction) * zone.Speed * (float)FixedStep.Seconds;
        Camera.Update(Bounds, forced, 0, Settings, true);
        forced = Camera.Center;
        Progress += Vector2.Distance(before, forced);
      } else Camera.Update(Bounds, forced, 0, Settings, true);
    } else Camera.Update(Bounds, target, changed ? 0 : actor.Velocity.X, Settings, changed);
  }
}
