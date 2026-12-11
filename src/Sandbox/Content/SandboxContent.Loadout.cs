using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  private LoadoutCatalog? Loadout { get; set; }

  public bool LoadoutEnabled(string scene) => Rules.Loadout?.Available == true &&
    (Scenes[scene].Rules?.Loadout?.Enabled ?? Rules.Loadout.Enabled ?? true);

  public bool LoadoutHud(string scene, Func<LoadoutRules, bool?> field) =>
    field(Scenes[scene].Rules?.Loadout ?? new()) ?? field(Rules.Loadout ?? new()) ?? true;

  public IEnumerable<string> LoadoutRestrictions(string scene, Func<LoadoutRules, string[]?> field) =>
    (field(Rules.Loadout ?? new()) ?? []).Concat(field(Scenes[scene].Rules?.Loadout ?? new()) ?? []);

  private void LoadLoadout(string manifest, IReadOnlyDictionary<string, EnvironmentSpec> environment) {
    bool available = Rules.Loadout?.Available == true;
    CombatValidation.Require(available == (Manifest.Loadout is not null) &&
      (!available || Manifest.Characters is not null) && (available || Rules.Loadout?.Enabled != true),
      "Loadout availability requires a loadout catalog and characters.");
    if (Manifest.Loadout is { } path) {
      var data = ContentJson.Read<LoadoutCatalog>(ContentPath.Resolve(Path.GetDirectoryName(manifest)!, manifest, path));
      Loadout = data;
      _ = new AbilityResources(data.Reserves ?? [], new Dictionary<string, AbilitySpec>(), []);
      foreach (var (id, weapon) in data.Weapons ?? []) {
        CombatValidation.Id(id);
        CombatValidation.Id(weapon.Category);
        CombatValidation.Require(!string.IsNullOrWhiteSpace(weapon.Name) && weapon.ChargeTicks is > 0 and <= 216000 &&
          (weapon.Reserve is null || data.Reserves?.ContainsKey(weapon.Reserve) == true) &&
          (weapon.ReplaceMelee || weapon.Melee is null && weapon.AirMelee is null) &&
          (weapon.ReplaceRanged || weapon.Shot is null && weapon.Charged is null && weapon.Special is null) &&
          (weapon.Charged is null || weapon.Shot is not null) &&
          (weapon.Actions is null ||
            (weapon.ReplaceMelee || !weapon.Actions.ContainsKey(AbilityAction.Melee)) &&
            (weapon.ReplaceRanged || !weapon.Actions.ContainsKey(AbilityAction.Shot) && !weapon.Actions.ContainsKey(AbilityAction.ChargedShot))) &&
          (weapon.ReplaceMelee || weapon.ReplaceRanged) &&
          (weapon.MuzzleX is null or >= -512 and <= 512) && (weapon.MuzzleY is null or >= -512 and <= 512),
          $"Invalid weapon '{id}'.");
        Move(id, weapon, weapon.Melee, false);
        Move(id, weapon, weapon.AirMelee, false);
        Move(id, weapon, weapon.Shot, true);
        Move(id, weapon, weapon.Charged, true);
        Move(id, weapon, weapon.Special, true);
        if (weapon.Icon is { } icon)
          CombatValidation.Require(CombatSprites?.GetValueOrDefault(icon)?.Frames == 1, $"Invalid weapon icon '{icon}'.");
      }
      foreach (var (id, item) in data.Equipment ?? []) {
        CombatValidation.Id(id);
        CombatValidation.Id(item.Slot);
        CombatValidation.Id(item.Category);
        CombatValidation.Require(!string.IsNullOrWhiteSpace(item.Name), $"Invalid equipment name '{id}'.");
        ValidateModifier(id, item.Modifiers);
        foreach (var (pool, amount) in item.ReserveMax ?? [])
          CombatValidation.Require(data.Reserves?.ContainsKey(pool) == true && amount is >= -1000000 and <= 1000000,
            $"{id}: invalid reserve maximum modifier '{pool}'.");
      }
      foreach (var (id, effect) in data.Effects ?? []) {
        CombatValidation.Id(id);
        if (effect.Group is not null) CombatValidation.Id(effect.Group);
        ValidateModifier(id, effect.Modifiers);
        CombatValidation.Require(effect.Lifetime is "run" or "timed" or "damage" or "death" or "attacks" &&
          (effect.Lifetime == "attacks" ? effect.Uses is > 0 and <= 10000 : effect.Uses == 0) &&
          (effect.Lifetime == "timed" ? effect.Duration > 0 && AbilityResources.ValidTicks(effect.Duration) : effect.Duration == 0) &&
          effect.Repeat is "refresh" or "replace" or "ignore" or "stack" && effect.Cap is >= 1 and <= 8 &&
          (effect.Repeat == "stack" || effect.Cap == 1) &&
          (effect.Modifiers is not null || effect.Invulnerable is { Length: > 0 } || effect.Ability is not null), $"Invalid effect '{id}'.");
        foreach (string type in effect.Invulnerable ?? []) CombatValidation.Id(type);
      }
      foreach (var (id, pickup) in data.Pickups ?? []) {
        CombatValidation.Id(id);
        CombatValidation.Require((pickup.Weapon is null || data.Weapons?.ContainsKey(pickup.Weapon) == true) &&
          (pickup.Equipment is null || data.Equipment?.ContainsKey(pickup.Equipment) == true) &&
          (pickup.Effect is null || data.Effects?.ContainsKey(pickup.Effect) == true) &&
          (pickup.Reserve is null || data.Reserves?.ContainsKey(pickup.Reserve) == true) &&
          (pickup.Reserve is not null || pickup.AbilityPool is not null ? pickup.Amount is > 0 and <= 1000000 : pickup.Amount == 0) &&
          (!pickup.ActivateForm || pickup.Form is not null) &&
          (!pickup.RefillDuplicate || pickup.Weapon is not null && data.Weapons![pickup.Weapon].Reserve is not null) &&
          pickup.Health is >= 0 and <= 100000 && pickup.Lives is >= 0 and <= 9999 && pickup.Score >= 0 &&
          AbilityResources.ValidTicks(pickup.RenewTicks) &&
          (pickup.Renew is null || pickup.RenewTicks == 0 && pickup.Renew is "once" or "reentry" or "checkpoint") &&
          (pickup.Weapon is not null || pickup.Equipment is not null || pickup.Effect is not null ||
          pickup.Reserve is not null || pickup.AbilityPool is not null || pickup.Form is not null || pickup.Ability is not null ||
          pickup.Health > 0 || pickup.Lives > 0 || pickup.Score > 0 || pickup.Rpg is not null), $"Invalid pickup '{id}'.");
      }
    }
    foreach (var (id, actor) in Catalog?.Actors ?? [])
      if (actor.DropPickup is { } drop)
        ValidateDropReference(id, drop, actor.Team == "player");
    foreach (var (id, obj) in environment)
      if (obj.RewardPickup is { } reward)
        ValidateDropReference(id, reward, obj.RewardHp > 0 || obj.RewardAmmo > 0 || obj.RewardScore > 0);
    foreach (var (scene, definition) in Definitions) {
      var rules = Scenes[scene].Rules?.Loadout;
      CombatValidation.Require(rules?.Available is null && (available || rules?.Enabled != true),
        $"{scene}: loadout availability is game-only.");
      CombatValidation.Require(LoadoutRestrictions(scene, r => r.BlockedWeapons).All(id => Loadout?.Weapons?.ContainsKey(id) == true) &&
        LoadoutRestrictions(scene, r => r.BlockedEquipment).All(id => Loadout?.Equipment?.ContainsKey(id) == true) &&
        LoadoutRestrictions(scene, r => r.BlockedEffects).All(id => Loadout?.Effects?.ContainsKey(id) == true),
        $"{scene}: unknown loadout restriction.");
      foreach (var marker in definition.Markers?.LoadoutPickups ?? [])
        CombatValidation.Require(LoadoutEnabled(scene) && Loadout?.Pickups?.TryGetValue(marker.Pickup, out var spec) == true &&
          (!marker.RequiresRpg || spec.Rpg is not null),
          $"{scene}/{marker.Id}: disabled or unknown pickup '{marker.Pickup}'.");
    }
  }

  private void Move(string id, WeaponSpec weapon, string? moveId, bool projectile) {
    if (moveId is null) return;
    var seen = new HashSet<string>(StringComparer.Ordinal);
    for (string? current = moveId; current is not null && seen.Add(current);) {
      var move = Catalog?.Moves.GetValueOrDefault(current);
      CombatValidation.Require(move is not null && (move.Projectile is not null) == projectile &&
        (weapon.Reserve is null || move.AmmoCost <= Loadout!.Reserves![weapon.Reserve].Max),
        $"{id}: incompatible move '{current}'.");
      current = move!.Chain;
    }
  }

  private void ValidateLoadoutCharacters() {
    foreach (var (id, spec) in Characters?.Characters ?? []) {
      ValidatePolicy(id, spec.Loadout);
      CombatValidation.Require((spec.StartingEquipment ?? []).All(item => Loadout?.Equipment?.ContainsKey(item) == true) &&
        (spec.StartingWeapons ?? []).All(weapon => Loadout?.Weapons?.ContainsKey(weapon) == true) &&
        (spec.StartingWeapons ?? []).Distinct(StringComparer.Ordinal).Count() == (spec.StartingWeapons?.Length ?? 0) &&
        (spec.StartingEquipment ?? []).Distinct(StringComparer.Ordinal).Count() == (spec.StartingEquipment?.Length ?? 0), $"{id}: invalid starting loadout.");
    }
    foreach (var (id, form) in Characters?.Forms ?? []) ValidatePolicy(id, form.Loadout);
    foreach (var (id, spec) in Characters?.Characters ?? [])
      foreach (string formId in spec.Forms) {
        var policy = Characters!.Forms[formId].Loadout;
        string? preferred = policy?.Default ?? spec.Loadout?.Default;
        string? intrinsic = policy?.Intrinsic ?? spec.Loadout?.Intrinsic;
        if (policy?.Default is not null && preferred != intrinsic)
          CombatValidation.Require((policy.Weapons ?? spec.Loadout?.Weapons)?.Contains(preferred!) != false &&
            (policy.Categories ?? spec.Loadout?.Categories)?.Contains(Loadout!.Weapons![preferred!].Category) != false,
            $"{id}/{formId}: default weapon '{preferred}' is incompatible.");
      }
    foreach (var (id, weapon) in Loadout?.Weapons ?? [])
      foreach (var (action, ability) in weapon.Actions ?? [])
        CombatValidation.Require((action is AbilityAction.Melee or AbilityAction.Shot or AbilityAction.ChargedShot) &&
          Characters?.Abilities?.GetValueOrDefault(ability)?.Action == action,
          $"{id}: invalid weapon binding '{ability}' for {action}.");
    foreach (var (id, effect) in Loadout?.Effects ?? [])
      CombatValidation.Require(effect.Ability is null ||
        Characters!.Abilities?.GetValueOrDefault(effect.Ability)?.Action is AbilityAction.Dash or AbilityAction.Flight or AbilityAction.Grapple,
        $"{id}: unknown or unsupported temporary traversal ability.");
    foreach (var (scene, spawns) in Enemies)
      foreach (var spawn in spawns)
        ValidateDrop(scene, spawn.Spec.DropPickup, false);
    foreach (var (scene, definition) in Definitions)
      foreach (var obj in definition.Environment?.Objects ?? [])
        ValidateDrop(scene, obj.Spec.RewardPickup, obj.Spec.RewardHp > 0 || obj.Spec.RewardAmmo > 0 || obj.Spec.RewardScore > 0);
    foreach (var (id, pickup) in Loadout?.Pickups ?? [])
      CombatValidation.Require((pickup.Form is null || Characters!.Characters.Values.Any(c => c.BaseForm != pickup.Form && c.Forms.Contains(pickup.Form) &&
        (!pickup.ActivateForm || Characters.Forms[pickup.Form].Startup == 0))) &&
        (pickup.Ability is null || Characters!.Abilities?.ContainsKey(pickup.Ability) == true) &&
        (pickup.AbilityPool is null || Characters!.Characters.Values.Any(c => c.Pools?.ContainsKey(pickup.AbilityPool) == true)),
        $"{id}: unknown character pickup target.");
  }

  private void ValidateDrop(string scene, string? id, bool legacy) {
    if (id is null) return;
    CombatValidation.Require(LoadoutEnabled(scene), $"{scene}: disabled typed rewards.");
    ValidateDropReference(scene, id, legacy);
  }

  private void ValidateDropReference(string source, string id, bool invalid) {
    CombatValidation.Require(!invalid && Loadout?.Pickups?.TryGetValue(id, out var pickup) == true &&
      pickup.RenewTicks == 0 && (pickup.Renew is null or "once") && !pickup.ActivateForm, $"{source}: invalid typed reward or drop '{id}'.");
  }

  private static void ValidateModifier(string id, ModifierSpec? value) {
    if (value is null) return;
    CombatValidation.Require(value.Speed is >= 0.125f and <= 4 && value.Jump is >= 0.125f and <= 4 &&
      value.Acceleration is >= 0.125f and <= 4 && value.Damage is >= 0 and <= 8 && value.Resistance is >= 0 and <= 8,
      $"{id}: modifiers are out of range.");
    if (value.Add is { } add)
      CombatValidation.Require(new[] { add.Speed, add.Acceleration, add.Jump, add.Damage, add.Resistance }
        .All(n => n is null or >= -8 and <= 8), $"{id}: additive modifier out of range.");
    if (value.Override is { } replace)
      CombatValidation.Require(new[] { replace.Speed, replace.Acceleration, replace.Jump }
        .All(n => n is null or >= 0.125f and <= 4) &&
        new[] { replace.Damage, replace.Resistance }.All(n => n is null or >= 0 and <= 8),
        $"{id}: override modifier out of range.");
  }

  private void ValidatePolicy(string id, LoadoutPolicy? policy) {
    if (policy is null) return;
    CombatValidation.Require(Loadout is not null &&
      (policy.Weapons ?? []).All(w => Loadout.Weapons?.ContainsKey(w) == true) &&
      (policy.Equipment ?? []).All(e => Loadout.Equipment?.ContainsKey(e) == true) &&
      (policy.EquipmentCategories ?? []).All(category => Loadout.Equipment?.Values.Any(e => e.Category == category) == true) &&
      (policy.Categories ?? []).All(category => Loadout.Weapons?.Values.Any(w => w.Category == category) == true) &&
      (policy.Intrinsic is null || Loadout.Weapons?.ContainsKey(policy.Intrinsic) == true) &&
      (policy.Default is null || Loadout.Weapons?.ContainsKey(policy.Default) == true),
      $"{id}: invalid loadout policy.");
  }
}
