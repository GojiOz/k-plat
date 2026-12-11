using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  private readonly List<(string Id, VehiclePolicy? Policy)> vehicleEligibility = [];
  private Dictionary<string, VehicleContent> ReadVehicles(string path) {
    var game = Rules.Vehicles;
    game?.Defaults?.Validate("vehicles");
    CombatValidation.Require(game?.Enabled != true || game.Available == true,
      "Vehicle activation requires game availability.");
    CombatValidation.Require(game?.Available != true || Manifest.Vehicles is not null,
      "Vehicle availability requires a catalog.");
    if (Manifest.Vehicles is not { } file) return [];
    var catalog = ContentJson.Read<Dictionary<string, VehicleContent>>(Resolve(path, file));
    foreach (var (id, spec) in catalog) {
      CombatValidation.Id(id);
      CombatValidation.Id(spec.Art);
      spec.Policy?.Validate(id);
      _ = spec.Abilities?.Create();
      CombatRuleResolver.Actor(false, null, null, spec.Health);
      if (spec.Movement is { } movement) RuleResolver.ValidateMovementPatch(movement);
      if (spec.Traversal is { } traversal) TraversalSettings.Validate(traversal, id);
      CombatValidation.Require(!string.IsNullOrWhiteSpace(spec.Name) && CombatSprites?.GetValueOrDefault(spec.Art)?.Frames == 3 &&
        spec.Width is >= 8 and <= 512 && spec.Height is >= 8 and <= 512 &&
        spec.Behavior is "stationary" or "patrol" or "airborne" && spec.Roam is >= 0 and <= 4096 &&
        spec.Ammo is null or >= 0 and <= 9999 &&
        (spec.Melee is null || Catalog?.Moves.GetValueOrDefault(spec.Melee)?.Volume is not null) &&
        (spec.Shot is null || Catalog?.Moves.GetValueOrDefault(spec.Shot)?.Projectile is not null), $"{id}: invalid vehicle definition.");
    }
    return catalog;
  }

  private VehicleSpawn[]? ResolveVehicles(string id, string path, ScenePatch patch, TiledMap? map,
    SceneDefinition layout, CombatRules combat, TraversalDefinition traversal, Dictionary<string, VehicleContent> catalog) {
    var game = Rules.Vehicles;
    var room = patch.Rules?.Vehicles;
    room?.Defaults?.Validate(id);
    CombatValidation.Require(room?.Available is null && (room?.Enabled != true || game?.Available == true),
      $"{id}: vehicle availability belongs to the game.");
    Exclusive(patch.VehicleCourse, map is { Vehicles.Length: > 0 } ? map.Vehicles : null, id, "vehicle");
    var placements = patch.VehicleCourse is { } file
      ? ContentJson.Read<VehiclePlacement[]>(Resolve(path, file)) : map?.Vehicles ?? [];
    bool enabled = game?.Available == true && (room?.Enabled ?? game.Enabled ?? false);
    CombatValidation.Require(placements.Length == 0 || catalog.Count > 0,
      $"{id}: vehicle placements require a catalog.");
    CombatValidation.Require(!enabled || combat.Enabled, $"{id}: active vehicles require a combat scene.");
    var ids = new HashSet<string>(StringComparer.Ordinal) { "player" };
    ids.UnionWith(layout.Geometry.Select(shape => shape.Id));
    var result = placements.Select(placement => {
      CombatValidation.Id(placement.Id);
      CombatValidation.Require(ids.Add(placement.Id) && catalog.ContainsKey(placement.Catalog),
        $"{placement.Id}: duplicate ID or unknown vehicle catalog entry.");
      var spec = catalog[placement.Catalog];
      placement.Patch?.Validate(placement.Id);
      var policy = (game?.Defaults ?? new()).Apply(room?.Defaults).Apply(spec.Policy).Apply(placement.Patch);
      var feet = new Vector2(placement.X, placement.Y);
      var size = new Vector2(spec.Width, spec.Height);
      CombatValidation.Require(CombatValidation.Safe(layout, feet, size) && (policy.SeatY ?? 0) <= size.Y &&
        (policy.Attacks != "split" || spec.Shot is not null), $"{placement.Id}: unsafe vehicle spawn, seat or attack policy.");
      var actor = new ActorSpec(Team: "player", Width: size.X, Height: size.Y, Art: spec.Art,
        Behavior: spec.Behavior, Roam: spec.Roam, Stompable: false, Melee: spec.Melee, Shot: spec.Shot,
        Ammo: spec.Ammo, DropPickup: spec.DropPickup, Abilities: spec.Abilities, MuzzleX: size.X / 2, MuzzleY: -size.Y / 2);
      var movement = RuleResolver.Resolve(Rules, patch.Rules ?? new(), spec.Movement ?? new(), new()).Movement;
      var capabilities = traversal.Resolve(false, spec.Traversal, height: size.Y);
      CombatValidation.ActorTraversal(placement.Id, actor, capabilities);
      CombatValidation.Require(capabilities is not { UsesExoticTraversal: true } &&
        (spec.Abilities?.Actions.ContainsKey(AbilityAction.Flight) != true || capabilities?.Flight == true),
        $"{placement.Id}: incompatible vehicle traversal.");
      vehicleEligibility.Add((placement.Id, policy));
      vehicleEligibility.Add((placement.Id, placement.Patch));
      return new VehicleSpawn(placement.Catalog, spec.Name, spec.Art, new(placement.Id, feet, actor,
        CombatRuleResolver.Actor(false, null, null, spec.Health), movement, Traversal: capabilities), policy);
    }).ToArray();
    return enabled ? result : null;
  }

  private void ValidateVehicleEligibility(Dictionary<string, VehicleContent> catalog) {
    Check(Rules.Vehicles?.Defaults, "game");
    foreach (var (id, scene) in Scenes) Check(scene.Rules?.Vehicles?.Defaults, id);
    foreach (var (id, spec) in catalog) {
      Check(spec.Policy, id);
      CombatValidation.Require(spec.DropPickup is null || Loadout?.Pickups?.ContainsKey(spec.DropPickup) == true,
        $"{id}: unknown vehicle drop pickup.");
    }
    foreach (var (id, policy) in vehicleEligibility) Check(policy, id);

    void Check(VehiclePolicy? policy, string id) {
      if (policy is null) return;
      CombatValidation.Require((policy.Characters ?? []).All(c => Characters?.Characters.ContainsKey(c) == true) &&
        (policy.Forms ?? []).All(f => Characters?.Forms.ContainsKey(f) == true) &&
        (policy.Characters is null || policy.Forms is null ||
          policy.Characters.Any(c => Characters!.Characters[c].Forms.Any(policy.Forms.Contains))),
        $"{id}: invalid vehicle pilot eligibility.");
    }
  }
}
