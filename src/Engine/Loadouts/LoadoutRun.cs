namespace KPlat.Engine;

public sealed partial class LoadoutRun {
  private sealed record Effect(string Id, PowerEffectSpec Spec, string Source, int Remaining, int Order, int Uses);

  private readonly LoadoutCatalog catalog;
  private readonly AbilityResources reserves;
  private readonly LoadoutPolicy character;
  private readonly IReadOnlyDictionary<string, LoadoutPolicy?> forms;
  private readonly HashSet<string> weapons;
  private readonly HashSet<string> equipment = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> slots = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> selected = new(StringComparer.Ordinal);
  private readonly List<Effect> effects = [];
  private readonly LoadoutClaims ledger;
  private readonly bool advanceLedger;
  private HashSet<string> blockedWeapons = new(StringComparer.Ordinal);
  private HashSet<string> blockedEquipment = new(StringComparer.Ordinal);
  private HashSet<string> blockedEffects = new(StringComparer.Ordinal);
  private int order;
  private RpgMember? progression;
  public bool Enabled { get; set; } = true;
  public bool ShowHud { get; set; } = true;
  public bool ShowWeapon { get; set; } = true;
  public bool ShowEffects { get; set; } = true;
  public bool ShowEquipment { get; set; } = true;
  public bool ShowSelector { get; set; } = true;
  public string? Denied { get; private set; }
  public IEnumerable<string> Diagnostics => weapons.Order(StringComparer.Ordinal).Select(id => $"Owned {id}")
    .Concat(equipment.Order(StringComparer.Ordinal).Select(id => $"Owned equipment {id}"))
    .Concat(slots.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}: {p.Value}"))
    .Concat(effects.Select(e => $"{e.Id}: {e.Remaining} ticks, {e.Uses} uses ({e.Source})")).Concat(reserves.PoolStatus)
    .Concat(ledger.Claims.Keys.Select(key => $"Claim: {key.Scene}/{key.Marker}"));

  public LoadoutRun(LoadoutCatalog catalog, LoadoutPolicy? character,
    IReadOnlyDictionary<string, LoadoutPolicy?> forms, IEnumerable<string> weapons, IEnumerable<string> equipment, LoadoutClaims? sharedClaims = null) {
    ledger = sharedClaims ?? new();
    advanceLedger = sharedClaims is null;
    this.catalog = catalog;
    this.character = character ?? new();
    this.forms = forms;
    this.weapons = new(weapons, StringComparer.Ordinal);
    reserves = new(catalog.Reserves ?? [], new Dictionary<string, AbilitySpec>(), []);
    foreach (string id in equipment) Equip(id);
  }

  public void Advance(bool supported) {
    if (!Enabled) return;
    if (advanceLedger) ledger.Advance();
    reserves.Tick(supported);
    for (int i = effects.Count - 1; i >= 0; i--) {
      var effect = effects[i];
      if (effect.Spec.Lifetime != "timed") continue;
      if (effect.Remaining <= 1) effects.RemoveAt(i);
      else effects[i] = effect with { Remaining = effect.Remaining - 1 };
    }
  }

  private void Apply(string id, PowerEffectSpec spec, string source) {
    var same = effects.Where(e => e.Id == id).ToArray();
    if (spec.Repeat == "replace") effects.RemoveAll(e => e.Id == id || spec.Group is not null && e.Spec.Group == spec.Group);
    if (same.Length == 0 || spec.Repeat == "replace" || spec.Repeat == "stack") {
      effects.Add(new(id, spec, source, spec.Duration + (spec.Lifetime == "timed" ? 1 : 0), order++, spec.Uses));
    } else if (spec.Repeat == "refresh") {
      effects[effects.IndexOf(same[0])] = same[0] with { Remaining = spec.Duration + (spec.Lifetime == "timed" ? 1 : 0), Source = source, Uses = spec.Uses };
    }
  }

  internal bool Grants(string id) => Enabled && effects.Any(e => !blockedEffects.Contains(e.Id) && e.Spec.Ability == id);

  internal bool Blocks(string type) => Enabled && effects.Any(e => !blockedEffects.Contains(e.Id) && e.Spec.Invulnerable?.Contains(type) == true);

  internal bool CanPay(WeaponSpec weapon, int amount) =>
    weapon.Reserve is null || reserves.Value(weapon.Reserve) >= amount || Reject($"Insufficient reserve '{weapon.Reserve}'.");

  internal void AttackStarted() {
    if (!Enabled) return;
    for (int i = effects.Count - 1; i >= 0; i--) {
      var effect = effects[i];
      if (effect.Spec.Lifetime != "attacks" || blockedEffects.Contains(effect.Id)) continue;
      if (effect.Uses <= 1) effects.RemoveAt(i);
      else effects[i] = effect with { Uses = effect.Uses - 1 };
    }
  }

  internal void Checkpoint(string scene) {
    if (!Enabled) return;
    reserves.Checkpoint();
    Renew(scene, "checkpoint");
  }

  internal void Enter(string scene) => Renew(scene, "reentry");

  public IEnumerable<string> Compatible(string form) => weapons.Append(Intrinsic(form)).OfType<string>()
    .Distinct(StringComparer.Ordinal).Where(id => !blockedWeapons.Contains(id) && Compatible(form, id)).Order(StringComparer.Ordinal);

  internal void Configure(string form) {
    var active = Enabled ? ActiveEquipment(form).ToArray() : [];
    foreach (var (id, pool) in catalog.Reserves ?? []) {
      long capacity = pool.Max + active.Sum(item => (long)(item.ReserveMax?.GetValueOrDefault(id) ?? 0));
      reserves.SetCapacity(id, (int)Math.Clamp(capacity, 1, 1000000));
    }
  }

  private IEnumerable<EquipmentSpec> ActiveEquipment(string form, string? toggle = null) {
    IEnumerable<KeyValuePair<string, string>> selectedSlots = slots;
    if (toggle is not null && catalog.Equipment?.GetValueOrDefault(toggle) is { } item) {
      selectedSlots = selectedSlots.Where(pair => pair.Key != item.Slot);
      if (!IsEquipped(toggle)) selectedSlots = selectedSlots.Append(new(item.Slot, toggle));
    }
    return selectedSlots.OrderBy(pair => pair.Key, StringComparer.Ordinal)
      .Where(pair => CanEquip(form, pair.Value))
      .Select(pair => catalog.Equipment![pair.Value]);
  }

  private bool Compatible(string form, string id) {
    var policy = forms.GetValueOrDefault(form);
    if (id == Intrinsic(form)) return true;
    var spec = catalog.Weapons![id];
    return (policy?.Weapons ?? character.Weapons)?.Contains(id) != false &&
      (policy?.Categories ?? character.Categories)?.Contains(spec.Category) != false;
  }

  internal bool Cycle(string form, int step, bool attacking, bool carrying, bool traversal) {
    if (!Enabled || !Switching(form)) return false;
    var policy = forms.GetValueOrDefault(form);
    if (attacking && !(policy?.SwitchDuringAttack ?? character.SwitchDuringAttack ?? true) ||
        carrying && !(policy?.SwitchWhileCarrying ?? character.SwitchWhileCarrying ?? false) ||
        traversal && !(policy?.SwitchDuringTraversal ?? character.SwitchDuringTraversal ?? false))
      return Reject("Weapon switching is restricted in the current state.");
    string[] choices = Compatible(form).ToArray();
    if (choices.Length < 2) return false;
    int index = Array.IndexOf(choices, Selected(form));
    selected[form] = choices[(Math.Max(0, index) + step + choices.Length) % choices.Length];
    Denied = null;
    return true;
  }

  internal void Damage() => effects.RemoveAll(e => e.Spec.Lifetime == "damage");

  internal void Death() {
    reserves.Death();
    effects.RemoveAll(e => e.Spec.Lifetime is "damage" or "death");
  }

  internal void Drop(string scene, string actor, string pickup, Box area) {
    if (actor.StartsWith("vehicle:", StringComparison.Ordinal) &&
        (ledger.Drops.Keys.Any(k => k.Actor == actor) ||
          ledger.Claims.Any(p => p.Key.Marker == $"drop/{actor}" && p.Value == long.MaxValue))) return;
    ledger.Drops.TryAdd((scene, actor), new(actor, area, pickup, Origin: "drop"));
  }

  public IEnumerable<LoadoutMarker> Drops(string scene) =>
    ledger.Drops.Where(pair => pair.Key.Scene == scene).Select(pair => pair.Value);

  public bool AvailableAt(string scene, string id, string origin = "marker") =>
    Enabled && ledger.Claims.GetValueOrDefault((scene, $"{origin}/{id}")) <= ledger.Tick;

  private void Equip(string id) {
    equipment.Add(id);
    slots[catalog.Equipment![id].Slot] = id;
  }

  internal bool CanApplyEffect(CharacterRun run, string id) =>
    Enabled && !blockedEffects.Contains(id) && catalog.Effects?.GetValueOrDefault(id) is { } effect &&
    (effect.Ability is null || run.CanGrantAbility(effect.Ability)) &&
    (effect.Repeat is "replace" or "refresh" || effects.Count(e => e.Id == id) < effect.Cap);

  internal void ApplyItemEffect(string id, string item) => Apply(id, catalog.Effects![id], $"item/{item}");

  internal bool CanRefill(string id) => Enabled && reserves.CanGrant(id);

  internal void Refill(string id, int amount) => reserves.Grant(id, amount);

  public IEnumerable<string> OwnedEquipment => equipment.Order(StringComparer.Ordinal);

  public bool IsEquipped(string id) => slots.ContainsValue(id);

  internal void BindRpg(RpgMember? member) => progression = member;

  public bool CanEquip(string form, string id) => Enabled && !blockedEquipment.Contains(id) &&
    catalog.Equipment?.ContainsKey(id) == true && EquipmentCompatible(form, id) &&
    (progression?.Catalog.Items?.Values.FirstOrDefault(item => item.Equipment == id) is not { } item ||
      progression.Permits(item));

  public bool ToggleEquipment(string form, string id) => ToggleEquipment(form, id, false);

  internal bool ToggleEquipment(string form, string id, bool inventoryOwned) {
    if ((!inventoryOwned && !equipment.Contains(id)) || catalog.Equipment?.GetValueOrDefault(id) is not { } spec)
      return Reject("Equipment is not owned.");
    if (slots.GetValueOrDefault(spec.Slot) == id) slots.Remove(spec.Slot);
    else {
      if (!CanEquip(form, id)) return Reject("Equipment is restricted in this form or scene.");
      slots[spec.Slot] = id;
    }
    Configure(form);
    Denied = null;
    return true;
  }

  public IEnumerable<string> ActiveEffects => effects.Where(e => !blockedEffects.Contains(e.Id)).Select(e => e.Spec.Lifetime == "timed"
    ? $"{e.Id}: {Math.Ceiling(Math.Min(e.Remaining, e.Spec.Duration) * FixedStep.Seconds)}s" : e.Id);

  public string? Icon(string form) => Weapon(form)?.Icon;

  private bool EquipmentCompatible(string form, string id) {
    var policy = forms.GetValueOrDefault(form);
    return (policy?.Equipment ?? character.Equipment)?.Contains(id) != false &&
      (policy?.EquipmentCategories ?? character.EquipmentCategories)?.Contains(catalog.Equipment![id].Category) != false;
  }

  public IEnumerable<string> EquipmentStatus(string form) => ActiveEquipment(form).Select(item => $"{item.Slot}: {item.Name}");

  public string? Equipped(string form) => Selected(form) is { } id ? catalog.Weapons![id].Name : null;

  private string? Intrinsic(string form) => forms.GetValueOrDefault(form)?.Intrinsic ?? character.Intrinsic;

  public ModifierSpec Modifiers(string form, string? previewToggle = null) {
    if (!Enabled) return new();
    var modifiers = ActiveEquipment(form, previewToggle).Select(item => item.Modifiers)
      .Concat(effects.Where(e => !blockedEffects.Contains(e.Id)).OrderBy(e => e.Spec.Priority).ThenBy(e => e.Id, StringComparer.Ordinal)
        .ThenBy(e => e.Order).Select(e => e.Spec.Modifiers));
    var result = new ModifierSpec();
    foreach (var m in modifiers.OfType<ModifierSpec>())
      result = new(
        Apply(result.Speed, m.Speed, m.Add?.Speed, m.Override?.Speed, 0.125f, 4),
        Apply(result.Acceleration, m.Acceleration, m.Add?.Acceleration, m.Override?.Acceleration, 0.125f, 4),
        Apply(result.Jump, m.Jump, m.Add?.Jump, m.Override?.Jump, 0.125f, 4),
        Apply(result.Damage, m.Damage, m.Add?.Damage, m.Override?.Damage, 0, 8),
        Apply(result.Resistance, m.Resistance, m.Add?.Resistance, m.Override?.Resistance, 0, 8));
    return result;

    static float Apply(float current, float multiplier, float? add, float? replace, float min, float max) =>
      Math.Clamp(replace ?? (current + (add ?? 0)) * multiplier, min, max);
  }

  internal void Pay(WeaponSpec weapon, int amount) {
    if (weapon.Reserve is { } pool) reserves.TrySpend(pool, amount);
  }

  private bool Reject(string reason) {
    Denied = reason;
    return false;
  }

  private void Renew(string scene, string policy) {
    foreach (var key in ledger.Renewals.Where(p => p.Value == policy && p.Key.Scene == scene).Select(p => p.Key).ToArray()) {
      ledger.Claims.Remove(key);
      ledger.Renewals.Remove(key);
    }
  }

  internal bool CanLearnWeapon(string id) =>
    !OwnsWeapon(id) && CanOwnWeapon(id) && forms.Keys.Any(form => Compatible(form, id));

  public void ClearDenial() => Denied = null;

  internal bool CanOwnWeapon(string id) => OwnsWeapon(id) ||
    Enabled && catalog.Weapons?.ContainsKey(id) == true && !blockedWeapons.Contains(id);

  internal bool GrantWeapon(string id) => weapons.Add(id);

  public bool OwnsWeapon(string id) => weapons.Contains(id);

  public bool OwnsEquipment(string id) => equipment.Contains(id);

  public void Restrict(IEnumerable<string> weapons, IEnumerable<string> equipment, IEnumerable<string> effects) {
    blockedWeapons = new(weapons, StringComparer.Ordinal);
    blockedEquipment = new(equipment, StringComparer.Ordinal);
    blockedEffects = new(effects, StringComparer.Ordinal);
  }

  public string? ReserveStatus(string form) => Weapon(form) is { } weapon
    ? weapon.Reserve is { } pool ? $"{reserves.Value(pool)}/{reserves.Max(pool)}" : weapon.LegacyCost ? null : "Unlimited"
    : null;

  public string? Selected(string form) {
    if (!Enabled) return null;
    string? intrinsic = Intrinsic(form);
    if (!Switching(form) && intrinsic is not null) return blockedWeapons.Contains(intrinsic) ? null : intrinsic;
    var compatible = Compatible(form).ToArray();
    string? preferred = forms.GetValueOrDefault(form)?.Default ?? character.Default ?? intrinsic;
    if (selected.TryGetValue(form, out string? current) && compatible.Contains(current)) return current;
    return compatible.Contains(preferred) ? preferred : compatible.FirstOrDefault();
  }

  public bool Switching(string form) => forms.GetValueOrDefault(form)?.Switching ?? character.Switching ?? true;

  internal bool Take(CharacterRun run, CombatScene? combat, string scene, LoadoutMarker marker, Func<string, bool>? activateForm = null) {
    var key = (scene, $"{marker.Origin}/{marker.Id}");
    if (!Enabled || ledger.Claims.GetValueOrDefault(key) > ledger.Tick) return false;
    var pickup = catalog.Pickups![marker.Pickup];
    var effect = pickup.Effect is { } id ? catalog.Effects![id] : null;
    bool duplicateWeapon = pickup.Weapon is { } weaponId && weapons.Contains(weaponId);
    string? duplicateReserve = duplicateWeapon && pickup.RefillDuplicate ? catalog.Weapons![pickup.Weapon!].Reserve : null;
    bool eligible = (pickup.Rpg is null || run.Rpg?.Run.CanGrant(run, pickup.Rpg, combat?.Party, null) == true) &&
      (pickup.Weapon is null || !blockedWeapons.Contains(pickup.Weapon)) &&
      (pickup.Equipment is null || !blockedEquipment.Contains(pickup.Equipment)) &&
      (pickup.Effect is null || !blockedEffects.Contains(pickup.Effect)) &&
      (pickup.Weapon is not { } grant || forms.Keys.Any(form => Compatible(form, grant))) &&
      (pickup.Equipment is not { } gear || forms.Keys.Any(form => EquipmentCompatible(form, gear))) &&
      (!duplicateWeapon || duplicateReserve is { } refill && reserves.Value(refill) < reserves.Max(refill)) &&
      (pickup.Equipment is not { } item || !equipment.Contains(item)) &&
      (effect?.Ability is not { } temporary || run.CanGrantAbility(temporary)) &&
      (effect is null || effect.Repeat is "replace" or "refresh" ||
        effects.Count(e => e.Id == pickup.Effect) < effect.Cap) &&
      (pickup.Reserve is not { } reserve || reserves.Value(reserve) < reserves.Max(reserve)) &&
      (pickup.AbilityPool is not { } pool || run.AbilitiesEnabled && run.Resources.CanGrant(pool)) &&
      (pickup.Form is not { } form || (pickup.ActivateForm ? activateForm is not null : run.CanGrantForm(form))) &&
      (pickup.Ability is not { } ability || run.Available && run.CanGrantAbility(ability) && !run.Resources.Owned(ability)) &&
      (pickup.Health == 0 || combat is not null && combat.Player.Hp < combat.Player.MaxHp) &&
      (pickup.Lives == 0 || combat is { Rules.Lives: > 0 } && combat.Lives < 9999) &&
      (pickup.Score == 0 || combat is not null);
    if (eligible && pickup.ActivateForm) eligible = activateForm!(pickup.Form!);
    if (!eligible && !pickup.ConsumeOnFailure) return Reject(
      (pickup.Rpg is { } rpgPickup ? run.Rpg?.Run.Denial(run, rpgPickup, combat?.Party, null) : null) ??
      $"Pickup '{marker.Pickup}' is ineligible or full.");
    ledger.Claims[key] = pickup.RenewTicks == 0 ? long.MaxValue : ledger.Tick + pickup.RenewTicks;
    if (pickup.Renew is "reentry" or "checkpoint") ledger.Renewals[key] = pickup.Renew;
    if (!eligible) return true;
    if (pickup.Rpg is { } reward) run.Rpg!.Run.Commit(run, reward, combat?.Party, $"pickup:{scene}/{marker.Origin}/{marker.Id}", renewable: true);
    if (pickup.Weapon is { } weapon) weapons.Add(weapon);
    if (duplicateReserve is { } family) reserves.Grant(family, reserves.Max(family));
    if (pickup.Equipment is { } equipmentId) {
      Equip(equipmentId);
      Configure(run.Form);
    }
    if (effect is not null) Apply(pickup.Effect!, effect, $"{scene}/{marker.Origin}/{marker.Id}");
    if (pickup.Reserve is { } poolId) reserves.Grant(poolId, pickup.Amount);
    if (pickup.AbilityPool is { } abilityPool) run.Resources.Grant(abilityPool, pickup.Amount);
    if (!pickup.ActivateForm && pickup.Form is { } formId) run.ChangeUnlock(new(UnlockKind.Form, formId));
    if (pickup.Ability is { } abilityId) run.ChangeUnlock(new(UnlockKind.Ability, abilityId));
    combat?.GrantPickup(pickup);
    Denied = null;
    return true;
  }

  public Tuning Tune(string form, Tuning tuning, TuningPatch? session = null) {
    var m = Modifiers(form);
    float walk = session?.WalkSpeed ?? Math.Min(2400, tuning.WalkSpeed * m.Speed);
    float run = session?.RunSpeed ?? Math.Min(2400, tuning.RunSpeed * m.Speed);
    return tuning with { WalkSpeed = Math.Min(walk, run), RunSpeed = run,
      Acceleration = session?.Acceleration ?? Math.Min(24000, tuning.Acceleration * m.Acceleration),
      JumpSpeed = session?.JumpSpeed ?? Math.Min(2400, tuning.JumpSpeed * m.Jump) };
  }

  internal WeaponSpec? Weapon(string form) => Selected(form) is { } id ? catalog.Weapons![id] : null;
}
