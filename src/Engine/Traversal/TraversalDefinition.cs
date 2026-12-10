namespace KPlat.Engine;

public sealed class TraversalDefinition {
  public bool Available { get; }
  public bool Enabled { get; }
  public bool ShowHud { get; }
  public IReadOnlyList<TraversalRegion> Regions { get; }
  public IReadOnlyList<GrapplePoint> GrapplePoints { get; }
  public IReadOnlyList<GravityZone> GravityZones { get; }
  private readonly TraversalRules? game;
  private readonly TraversalRules? scene;

  public TraversalDefinition(TraversalRules? game, TraversalRules? scene,
    IEnumerable<TraversalRegion> regions, Box bounds, IEnumerable<GrapplePoint>? points = null,
    IEnumerable<GravityZone>? gravityZones = null) {
    this.game = game;
    this.scene = scene;
    Available = game?.Available == true;
    Enabled = scene?.Enabled ?? game?.Enabled ?? false;
    ShowHud = scene?.ShowHud ?? game?.ShowHud ?? true;
    if (scene?.Available is not null || !Available && (game?.Enabled == true || Enabled))
      throw new InvalidDataException("Traversal availability is game-only and required for activation.");
    TraversalRegion[] ordered = regions.OrderByDescending(r => r.Priority)
      .ThenBy(r => r.Id, StringComparer.Ordinal).ToArray();
    if (ordered.Length > 0 && !Available)
      throw new InvalidDataException("Traversal regions require game availability.");
    var ids = new HashSet<string>(StringComparer.Ordinal);
    foreach (var region in ordered) {
      Box a = region.Area;
      CombatValidation.Id(region.Id);
      if (!ids.Add(region.Id) ||
          region.Kind is not ("ladder" or "rope" or "vine" or "water") ||
          !float.IsFinite(a.X + a.Y + a.Width + a.Height) || a.Width < 4 || a.Height < 4 ||
          a.X < bounds.X || a.Y < bounds.Y || a.Right > bounds.Right || a.Bottom > bounds.Bottom ||
          region.Priority is < -1000 or > 1000 || !float.IsFinite(region.Current.LengthSquared()) ||
          Math.Abs(region.CurrentX) > 1200 || Math.Abs(region.CurrentY) > 1200 ||
          (region.Kind == "water" ? region.Align || region.Automatic || !region.TopEntry || !region.BottomEntry :
            region.Current != System.Numerics.Vector2.Zero))
        throw new InvalidDataException($"Invalid traversal region '{region.Id}'.");
    }
    Regions = Array.AsReadOnly(ordered);
    GrapplePoints = Array.AsReadOnly((points ?? []).OrderBy(p => p.Id, StringComparer.Ordinal).ToArray());
    GravityZones = Array.AsReadOnly((gravityZones ?? []).OrderByDescending(z => z.Priority)
      .ThenBy(z => z.Id, StringComparer.Ordinal).ToArray());
    foreach (var point in GrapplePoints) {
      CombatValidation.Id(point.Id);
      if (point.Tag is string tag) CombatValidation.Id(tag);
      if (!Available || !ids.Add(point.Id) || !float.IsFinite(point.X) || !float.IsFinite(point.Y) ||
          point.Mode is not (null or "pull" or "swing") || point.Platform is null && !Inside(point.Position))
        throw new InvalidDataException($"Invalid grapple point '{point.Id}'.");
    }
    foreach (var zone in GravityZones) {
      CombatValidation.Id(zone.Id);
      if (!Available || !ids.Add(zone.Id) || zone.Priority is < -1000 or > 1000 ||
          zone.Area.Width < 4 || zone.Area.Height < 4 || !Inside(new(zone.Area.X, zone.Area.Y)) ||
          !Inside(new(zone.Area.Right, zone.Area.Bottom)))
        throw new InvalidDataException($"Invalid gravity zone '{zone.Id}'.");
    }

    bool Inside(System.Numerics.Vector2 p) =>
      p.X >= bounds.X && p.X <= bounds.Right && p.Y >= bounds.Y && p.Y <= bounds.Bottom;
  }

  internal void ValidateGeometry(SceneDefinition scene) {
    foreach (var point in GrapplePoints) {
      if (point.Platform is null) {
        if (scene.Geometry.Any(s => s.Surface == Surface.Solid &&
            point.X > s.Bounds.X && point.X < s.Bounds.Right && point.Y > s.Bounds.Y && point.Y < s.Bounds.Bottom))
          throw new InvalidDataException($"Grapple point '{point.Id}' is inside solid terrain.");
        continue;
      }
      var platform = scene.Environment?.Objects.FirstOrDefault(o => o.Placement.Id == point.Platform);
      if (platform?.Spec.Kind != "platform" || platform.Placement.Path is not { } path ||
          point.X < -128 || point.X > platform.Placement.Area.Width + 128 ||
          point.Y < -128 || point.Y > platform.Placement.Area.Height + 128 ||
          platform.Spec.Surface == "solid" && point.X > 0 && point.X < platform.Placement.Area.Width &&
            point.Y > 0 && point.Y < platform.Placement.Area.Height ||
          path.Any(p => p.X + point.X < scene.Bounds.X || p.X + point.X > scene.Bounds.Right ||
            p.Y + point.Y < scene.Bounds.Y || p.Y + point.Y > scene.Bounds.Bottom))
        throw new InvalidDataException($"Invalid platform attachment for grapple point '{point.Id}'.");
    }
  }

  public TraversalSettings? Resolve(bool player, TraversalPatch? actor = null,
    TraversalPatch? profile = null, TraversalPatch? placement = null, float height = float.MaxValue, TraversalPatch? form = null) {
    var gameRole = player ? game?.Player : game?.Enemies;
    var sceneRole = player ? scene?.Player : scene?.Enemies;
    if (!Available && (gameRole is not null || sceneRole is not null || actor is not null ||
        profile is not null || form is not null || placement is not null))
      throw new InvalidDataException("Traversal tuning requires game availability.");
    var settings = TraversalSettings.Resolve(("game", gameRole), ("scene", sceneRole),
      ("actor", actor), ("profile", profile), ("form", form), ("placement", placement));
    if (settings.CrouchHeight >= height || settings.CrouchHurtHeight > height ||
        settings.CrouchHurtHeight > 0 && settings.CrouchHeight == 0)
      throw new InvalidDataException("Traversal crouch dimensions must fit the standing actor.");
    return Enabled ? settings : null;
  }
}
