namespace KPlat.Engine;

public sealed partial class RpgMember {
  private readonly Dictionary<string, int> ranks;
  private readonly int startingLevel;
  private int pendingHeal;
  private readonly Dictionary<string, int> pendingRefills = new(StringComparer.Ordinal);
  private readonly HashSet<string> learned = new(StringComparer.Ordinal);
  public RpgRun Run { get; }
  public RpgInventory Inventory { get; }
  public RpgCatalog Catalog => Run.Catalog;
  public bool Enabled { get; set; } = true;
  public int Level { get; private set; }
  public int Experience { get; private set; }
  public int? Next => Level < Catalog.Thresholds.Count ? Catalog.Thresholds[Level] : null;
  public int AttributePoints { get; private set; }
  public int SkillPoints { get; private set; }
  public int AbilityPoints { get; private set; }
  public int SpentAttributes { get; private set; }
  public int SpentSkills { get; private set; }
  public int SpentAbilities { get; private set; }
  public string? Denied { get; private set; }

  public RpgMember(RpgRun run, string character) {
    Run = run;
    Enabled = run.Catalog.Available;
    Inventory = run.Inventory();
    var start = Catalog.Starts?.GetValueOrDefault(character);
    Level = startingLevel = start?.Level ?? 1;
    Experience = Catalog.Thresholds[Level - 1];
    ranks = (Catalog.Ranks ?? new Dictionary<string, RpgRank>()).ToDictionary(p => p.Key,
      p => start?.Ranks?.GetValueOrDefault(p.Key, p.Value.Initial) ?? p.Value.Initial, StringComparer.Ordinal);
  }

  public bool Allocate(string id) {
    if (!Enabled || !Catalog.Attributes || Catalog.Ranks?.TryGetValue(id, out var rank) != true ||
        Rank(id) >= rank!.Max || !Meets(rank.Requires)) return Reject("Rank capped, unavailable or prerequisite unmet.");
    int cost = Cost(id);
    if (rank.Kind == "skill") {
      if (SkillPoints < cost) return Reject("Insufficient skill points.");
      SkillPoints -= cost;
      SpentSkills += cost;
    } else {
      if (AttributePoints < cost) return Reject("Insufficient attribute points.");
      AttributePoints -= cost;
      SpentAttributes += cost;
    }
    ranks[id]++;
    Denied = null;
    return true;
  }

  public void ClearDenial() => Denied = null;

  public int Cost(string id) {
    var rank = Catalog.Ranks![id];
    return rank.Costs is { } costs && Rank(id) < rank.Max ? costs[Rank(id) - rank.Min] : rank.Cost;
  }

  internal void Gain(int amount) {
    if (!Catalog.Experience || amount <= 0) return;
    Experience = (int)Math.Min(Catalog.Thresholds[^1], (long)Experience + amount);
    while (Next is int threshold && Experience >= threshold) {
      Level++;
      pendingHeal = (int)Math.Min(100000, (long)pendingHeal + Catalog.LevelHeal);
      foreach (var (pool, amountPerLevel) in Catalog.LevelRefills ?? new Dictionary<string, int>())
        pendingRefills[pool] = (int)Math.Min(1000000, (long)pendingRefills.GetValueOrDefault(pool) + amountPerLevel);
      AbilityPoints += Catalog.AbilityPoints;
      if (!Catalog.Attributes) continue;
      AttributePoints += Catalog.AttributePoints;
      SkillPoints += Catalog.SkillPoints;
      foreach (var (id, rank) in Catalog.Ranks ?? new Dictionary<string, RpgRank>())
        ranks[id] = Math.Min(rank.Max, ranks[id] + rank.Automatic);
    }
  }

  internal void ApplyResources(CharacterRun run) {
    run.Resources.Configure(this);
    if (!Enabled || !run.AbilitiesEnabled) return;
    foreach (var (pool, amount) in pendingRefills)
      if (run.Resources.HasPool(pool)) run.Resources.Grant(pool, amount);
    pendingRefills.Clear();
  }

  internal void ApplyHealth(CombatActor actor) {
    actor.Hp = Math.Min(actor.Hp, actor.MaxHp);
    if (!Enabled || !actor.Alive) return;
    actor.Hp = Math.Min(actor.MaxHp, actor.Hp + pendingHeal);
    pendingHeal = 0;
  }

  public bool Learned(string id) => learned.Contains(id);

  public bool Learn(CharacterRun character, string id) {
    if (character.Rpg != this || !Enabled || Catalog.Learn?.TryGetValue(id, out var skill) != true || Learned(id) ||
        Level < skill!.Level || AbilityPoints < skill.Cost || !Meets(skill.Requires) ||
        skill.Prior is { } prior && !Learned(prior)) return Reject("Learn requirements unmet or already learned.");
    bool granted = skill.Kind switch {
      "ability" => character.Available && character.CanGrantAbility(skill.Target) && !character.Resources.Owned(skill.Target) &&
        character.ChangeUnlock(new(UnlockKind.Ability, skill.Target)),
      "form" => character.CanGrantForm(skill.Target) && character.ChangeUnlock(new(UnlockKind.Form, skill.Target)),
      "weapon" => character.Loadout is { Enabled: true } loadout && loadout.CanLearnWeapon(skill.Target) && loadout.GrantWeapon(skill.Target),
      _ => false
    };
    if (!granted) return Reject("This member cannot receive the unlock or already owns it.");
    learned.Add(id);
    AbilityPoints -= skill.Cost;
    SpentAbilities += skill.Cost;
    Denied = null;
    return true;
  }

  internal bool Permits(RpgItem item) => Enabled && Catalog.Inventory && Level >= item.Level && Meets(item.Requires);

  private bool Meets(IReadOnlyDictionary<string, int>? requirements) =>
    requirements?.All(p => Catalog.Attributes && Rank(p.Key) >= p.Value) != false;

  public int Rank(string id) => ranks.GetValueOrDefault(id);

  private bool Reject(string reason) {
    Denied = reason;
    return false;
  }

  public float Resolve(string target, float value, float min, float max) {
    if (!Enabled || !Catalog.Attributes) return value;
    foreach (var mapping in Catalog.Mappings ?? []) {
      if (mapping.Target != target || Rank(mapping.Rank) < mapping.Threshold) continue;
      float term = mapping.Offset + Rank(mapping.Rank) * mapping.Coefficient;
      value = Math.Clamp(mapping.Operation switch {
        "multiply" => value * term,
        "override" => term,
        _ => value + term
      }, min, max);
    }
    return value;
  }

  public bool Use(CharacterRun character, string id, CombatActor? body) {
    if (character.Rpg != this || !Enabled || !Catalog.Inventory || Inventory.Count(id) == 0 ||
        Catalog.Items?.TryGetValue(id, out var item) != true || item!.Category != "consumable" || !Permits(item) ||
        body is { Alive: false } ||
        item.Heal > 0 && (body is null || body.Hp >= body.MaxHp) ||
        item.Pool is { } pool && (!character.AbilitiesEnabled || !character.Resources.CanGrant(pool)) ||
        item.Ammo is { } ammo && character.Loadout?.CanRefill(ammo) != true ||
        item.Effect is { } effect && character.Loadout?.CanApplyEffect(character, effect) != true ||
        item.Experience > 0 && (!Catalog.Experience || Next is null) ||
        item.Form is { } form && !character.CanGrantForm(form) ||
        item.Ability is { } ability && (!character.Available || !character.CanGrantAbility(ability) || character.Resources.Owned(ability)) ||
        item.Weapon is { } weapon && (character.Loadout is not { Enabled: true } gear ||
          !gear.CanLearnWeapon(weapon)))
      return Reject("Item is unavailable, incompatible or already full.");
    Inventory.Commit(new Dictionary<string, int> { [id] = -1 });
    if (item.Heal > 0) body!.Hp = Math.Min(body.MaxHp, body.Hp + item.Heal);
    if (item.Pool is { } refill) character.Resources.Grant(refill, item.Refill);
    if (item.Ammo is { } reserve) character.Loadout!.Refill(reserve, item.Refill);
    if (item.Effect is { } power) character.Loadout!.ApplyItemEffect(power, id);
    if (item.Form is { } unlockedForm) character.CommitWorldUnlock(new(UnlockKind.Form, unlockedForm));
    if (item.Ability is { } unlockedAbility) character.CommitWorldUnlock(new(UnlockKind.Ability, unlockedAbility));
    if (item.Weapon is { } unlockedWeapon) character.Loadout!.GrantWeapon(unlockedWeapon);
    Gain(item.Experience);
    Denied = null;
    return true;
  }
}
