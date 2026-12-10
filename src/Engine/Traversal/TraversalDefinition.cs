namespace KPlat.Engine;

public sealed class TraversalDefinition {
  public bool Available { get; }
  public bool Enabled { get; }
  public bool ShowHud { get; }
  public IReadOnlyList<TraversalRegion> Regions { get; }
  private readonly TraversalRules? game;
  private readonly TraversalRules? scene;

  public TraversalDefinition(TraversalRules? game, TraversalRules? scene,
    IEnumerable<TraversalRegion> regions, Box bounds) {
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
  }

  public TraversalSettings? Resolve(bool player, TraversalPatch? actor = null,
    TraversalPatch? profile = null, TraversalPatch? placement = null, float height = float.MaxValue) {
    var gameRole = player ? game?.Player : game?.Enemies;
    var sceneRole = player ? scene?.Player : scene?.Enemies;
    if (!Available && (gameRole is not null || sceneRole is not null || actor is not null ||
        profile is not null || placement is not null))
      throw new InvalidDataException("Traversal tuning requires game availability.");
    var settings = TraversalSettings.Resolve(("game", gameRole), ("scene", sceneRole),
      ("actor", actor), ("profile", profile), ("placement", placement));
    if (settings.CrouchHeight >= height || settings.CrouchHurtHeight > height ||
        settings.CrouchHurtHeight > 0 && settings.CrouchHeight == 0)
      throw new InvalidDataException("Traversal crouch dimensions must fit the standing actor.");
    return Enabled ? settings : null;
  }
}
