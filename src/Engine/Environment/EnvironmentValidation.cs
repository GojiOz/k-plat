namespace KPlat.Engine;

internal static class EnvironmentValidation {
  public static void Area(Box area, Box bounds, string id) =>
    CombatValidation.Require(area.Width > 0 && area.Height > 0 &&
      area.X >= bounds.X && area.Right <= bounds.Right && area.Y >= bounds.Y && area.Bottom <= bounds.Bottom,
      $"{id}: invalid or out-of-bounds area.");

  private static bool HasReward(EnvironmentSpec spec) => spec.RewardHp > 0 || spec.RewardAmmo > 0 || spec.RewardScore > 0 || spec.RewardPickup is not null;

  public static void Placement(EnvironmentPlacement p, EnvironmentSpec spec, Box bounds) {
    Area(p.Area, bounds, p.Id);
    if (p.Signal is string signal) CombatValidation.Id(signal);
    if (p.Key is string key) CombatValidation.Id(key);
    bool mobile = spec.Kind is "platform" or "crusher";
    CombatValidation.Require(mobile == (p.Path is not null) && (!mobile || p.Path!.Count >= 2),
      $"{p.Id}: moving objects require at least two waypoints; other kinds cannot have paths.");
    if (p.Path is { } path) {
      CombatValidation.Require(path[0] == new EnvironmentPoint(p.Area.X, p.Area.Y) &&
        path.Distinct().Count() == path.Count, $"{p.Id}: path must start at area and use distinct waypoints.");
      foreach (var point in path) Area(p.Area with { X = point.X, Y = point.Y }, bounds, p.Id);
    }

    bool reward = HasReward(spec);
    CombatValidation.Require((p.Drop is not null) == reward,
      $"{p.Id}: a drop area is required exactly when the object dispenses a reward.");
    if (p.Drop is Box drop) {
      Area(drop, bounds, p.Id);
      CombatValidation.Require(!drop.Overlaps(p.Area), $"{p.Id}: reward area intersects its block.");
    }

    bool emits = spec.Kind is "switch" or "plate";
    bool needsSignal = emits || mobile && spec.Travel == "signal" || spec.Kind == "trap" && spec.Mode == "signal" ||
      spec.Hits?.Contains("signal") == true || spec.Kind == "gate" && p.Key is null;
    CombatValidation.Require((p.Signal is not null) == needsSignal &&
      (p.Key is not null) == (spec.Kind == "key" || spec.Kind == "gate" && p.Signal is null),
      $"{p.Id}: unsupported signal/key combination.");
  }

  public static void References(List<EnvironmentObject> objects) {
    var signals = objects.Where(o => o.Spec.Kind is "switch" or "plate").Select(o => o.Placement.Signal).ToHashSet();
    var keys = objects.Where(o => o.Spec.Kind == "key").Select(o => o.Placement.Key).ToHashSet();
    foreach (var obj in objects) {
      var p = obj.Placement;
      CombatValidation.Require(p.Signal is null || signals.Contains(p.Signal), $"{p.Id}: unknown signal '{p.Signal}'.");
      CombatValidation.Require(p.Key is null || keys.Contains(p.Key), $"{p.Id}: unknown key '{p.Key}'.");
    }
  }

  public static void Spec(string id, EnvironmentSpec s) {
    CombatValidation.Id(id);
    CombatValidation.Id(s.Art);
    CombatValidation.Id(s.DamageType);
    CombatValidation.Require(!s.Art.Contains(':') &&
      s.Kind is "platform" or "crusher" or "conveyor" or "ice" or "wind" or "spring" or "crumble" or
        "block" or "reward" or "switch" or "plate" or "key" or "gate" or "hazard" or "trap" &&
      s.Surface is "solid" or "oneWay" &&
      s.Speed is > 0 and <= 2400 && s.Dwell is >= 0 and <= 36000 &&
      s.Travel is "loop" or "pingPong" or "signal" &&
      s.Belt is >= -2400 and <= 2400 && s.Traction is >= 0 and <= 4 && s.Wind is >= -2400 and <= 2400 &&
      s.Cooldown is >= 0 and <= 36000 && s.Delay is >= 0 and <= 36000 &&
      s.Launch.X is >= -2400 and <= 2400 && s.Launch.Y is >= -2400 and <= 0 &&
      s.Regenerate is null or >= 0 and <= 36000 && s.Hp is > 0 and <= 10000 &&
      s.RewardHp is >= 0 and <= 10000 && s.RewardAmmo is >= 0 and <= 9999 &&
      s.RewardScore is >= 0 and <= 100000 && s.Damage is >= 0 and <= 10000 &&
      s.KnockX is >= 0 and <= 2400 && s.KnockY is >= 0 and <= 2400 &&
      s.Warning is >= 0 and <= 36000 && s.Active is >= 1 and <= 36000 && s.Recovery is >= 0 and <= 36000,
      $"{id}: invalid environment kind, dimensions, mode or numeric range.");
    CombatValidation.Require(s.Kind switch {
      "switch" => s.Mode is "toggle" or "once",
      "plate" => s.Mode is "momentary" or "latched",
      "trap" => s.Mode is "momentary" or "signal",
      _ => s.Mode == "momentary"
    }, $"{id}: unsupported mode '{s.Mode}' for {s.Kind}.");
    CombatValidation.Require(s.Activation == "support" || s.Kind == "spring" && s.Activation == "trigger" ||
      s.Kind == "crumble" && s.Activation == "first", $"{id}: unsupported activation.");
    CombatValidation.Require(s.Kind != "spring" || s.Launch.Y < 0, $"{id}: spring requires upward launch.");
    CombatValidation.Require(s.Kind is not ("reward" or "block") || s.Hits is { Count: > 0 } && s.Surface == "solid",
      $"{id}: blocks require solid collision and at least one hit type.");
    CombatValidation.Require(s.Kind != "crusher" || s.Surface == "solid", $"{id}: crushers must be solid.");
    CombatValidation.Require(!HasReward(s) || s.Kind is "block" or "reward", $"{id}: only blocks dispense rewards.");
    CombatValidation.Require(s.Regenerate is null || s.Kind is "block" or "crumble",
      $"{id}: only destructible and crumbling blocks regenerate.");
    CombatValidation.Require(s.MinMass is >= 0 and <= 10000 &&
      (s.Kind == "plate" || !s.AcceptProps && s.MinMass == 0) &&
      (s.AcceptProps || s.MinMass == 0), $"{id}: prop mass filters require a prop-enabled plate.");
    if (s.Hits is { } hits)
      CombatValidation.Require(s.Kind is "reward" or "block" && hits.Distinct().Count() == hits.Count &&
        hits.All(h => h is "head" or "melee" or "projectile" or "throw" or "slam" or "signal"), $"{id}: invalid block hit types.");
    if (s.Teams is { } teams) {
      foreach (string team in teams) CombatValidation.Id(team);
      CombatValidation.Require(teams.Distinct().Count() == teams.Count, $"{id}: duplicate team.");
    }
  }
}
