namespace KPlat.Engine;

public static class TravelValidation {
  public static void Graph(IEnumerable<SceneDefinition> definitions, TravelRules? game) {
    var scenes = definitions.ToDictionary(s => s.Id, StringComparer.Ordinal);
    var travel = new SceneTravel(game);
    Lifecycle(game, "game");
    CombatValidation.Require(game?.Enabled != true || game.Available == true,
      "Travel must be available before the game can enable it.");
    foreach (var scene in scenes.Values) {
      Lifecycle(scene.Travel, scene.Id);
      CombatValidation.Require(scene.Travel?.Enabled != true || game?.Available == true,
        $"{scene.Id}: travel must be available before the scene can enable it.");
      CombatValidation.Require(scene.Travel?.Available is null, $"{scene.Id}: travel availability belongs to the game.");
      if (scene.Markers is not { } markers) continue;
      CombatValidation.Require(markers.Entries.TryGetValue(markers.DefaultEntry, out var entry) && entry == scene.Entry,
        $"{scene.Id}: default entry must match scene entry.");
      foreach (var name in markers.Entries.Keys) CombatValidation.Id(name);
      foreach (var (name, facing) in markers.EntryFacing ?? new Dictionary<string, int>())
        CombatValidation.Require(markers.Entries.ContainsKey(name) && facing is >= -1 and <= 1,
          $"{scene.Id}/{name}: invalid entry facing.");
      Unique(markers.Exits.Select(e => e.Id).Concat((markers.Zones ?? []).Select(z => z.Id)));
      Unique((markers.LoadoutPickups ?? []).Select(p => p.Id));
      foreach (var pickup in markers.LoadoutPickups ?? []) {
        Area(pickup.Area, scene.Bounds, pickup.Id);
        CombatValidation.Id(pickup.Pickup);
        CombatValidation.Require(pickup.Activation is "overlap" or "interact", $"Invalid pickup activation '{pickup.Id}'.");
      }
      foreach (var zone in markers.Zones ?? []) {
        Area(zone.Area, scene.Bounds, zone.Id);
        Area(zone.Bounds, scene.Bounds, zone.Id);
        CombatValidation.Require(zone.Mode is "track" or "fixed" or "forced" &&
          (zone.Mode == "forced" ? float.IsFinite(zone.Direction.LengthSquared()) &&
            zone.Direction.LengthSquared() > 0 && zone.Speed is > 0 and <= 2400 :
            zone.Direction == default && zone.Speed == 0), $"{scene.Id}/{zone.Id}: invalid camera mode or scroll settings.");
        RuleResolver.Resolve(new(), new(Camera: zone.Settings), new(), new());
      }
      foreach (var exit in markers.Exits) {
        string label = $"{scene.Id}/{exit.Id}";
        Area(exit.Area, scene.Bounds, label);
        CombatValidation.Require(scenes.TryGetValue(exit.Scene, out var destination) &&
          SceneTravel.TryEntry(destination, exit.Entry, out _), $"{label}: unknown destination '{exit.Scene}/{exit.Entry}'.");
        CombatValidation.Require(!travel.Enabled(scene) || destination != scene && travel.Enabled(destination!),
          $"{label}: active exits must link to a different travel-enabled scene.");
        CombatValidation.Require(exit.Activation is "interact" or "overlap" && exit.Facing is >= -1 and <= 1 &&
          exit.Held is "reject" or "drop" or "transfer" &&
          exit.Party is null or "follow" or "park" or "reject" &&
          exit.Mounted is "reject" or "leave" or "transfer" && (!exit.ConsumeKey || exit.Key is not null),
          $"{label}: invalid exit policy.");
        var objects = scene.Environment?.Objects ?? [];
        CombatValidation.Require(exit.Signal is null || scene.Environment?.Enabled == true &&
          objects.Any(o => o.Enabled && o.Placement.Signal == exit.Signal && o.Spec.Kind is "plate" or "switch"),
          $"{label}: unknown signal '{exit.Signal}'.");
        CombatValidation.Require(exit.Key is null || scene.Environment?.Enabled == true &&
          objects.Any(o => o.Enabled && o.Placement.Key == exit.Key && o.Spec.Kind == "key"),
          $"{label}: unknown key '{exit.Key}'.");
        CombatValidation.Require(!exit.Goal || scene.Combat?.Goal is not null || scene.Environment?.Goal is not null,
          $"{label}: goal gate requires a local goal.");
        CombatValidation.Require(exit.Held != "transfer" || scene.Physical?.Enabled == true &&
          destination?.Physical?.Enabled == true, $"{label}: transfer requires physical scenes.");
        CombatValidation.Require(!travel.Enabled(scene) || exit.Mounted != "transfer" ||
          scene.Vehicles is not null && destination?.Vehicles is not null,
          $"{label}: mounted transfer requires vehicle-enabled scenes.");
      }
    }
  }

  private static void Area(Box area, Box bounds, string id) =>
    CombatValidation.Require(area.Width > 0 && area.Height > 0 && area.X >= bounds.X &&
      area.Right <= bounds.Right && area.Y >= bounds.Y && area.Bottom <= bounds.Bottom,
      $"{id}: expected positive area within scene bounds.");

  private static void Lifecycle(TravelRules? rules, string id) =>
    CombatValidation.Require(rules?.Lifecycle is null or "retain" or "resetOnReentry",
      $"{id}: unknown travel lifecycle.");

  private static void Unique(IEnumerable<string> ids) {
    HashSet<string> seen = new(StringComparer.Ordinal);
    foreach (string id in ids) {
      CombatValidation.Id(id);
      CombatValidation.Require(seen.Add(id), $"Duplicate marker '{id}'.");
    }
  }
}
