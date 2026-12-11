namespace KPlat.Engine;

public sealed partial class AbilityResources {
  private sealed class Pool(PoolSpec spec) {
    public PoolSpec Spec { get; } = spec;
    public int Value { get; set; } = spec.Initial;
    public int Capacity { get; set; } = spec.Max;
    public int Delay { get; set; }
  }

  private sealed class Ability(AbilitySpec spec) {
    public AbilitySpec Spec { get; } = spec with {
      Cost = spec.Cost is null ? null : new(spec.Cost, StringComparer.Ordinal),
      Drain = spec.Drain is null ? null : new(spec.Drain, StringComparer.Ordinal)
    };
    public int Cooldown { get; set; }
    public int UntilCharge { get; set; }
    public int Charges { get; set; } = spec.Charges;
  }

  private readonly Dictionary<string, Pool> pools;
  private readonly Dictionary<string, Ability> abilities;
  private readonly HashSet<string> owned;
  public string? Denied { get; private set; }
  public string? LastPurchase { get; private set; }
  public IEnumerable<string> PoolStatus => pools.Select(p => $"{p.Key} {p.Value.Value}/{p.Value.Capacity} (+{p.Value.Spec.Regen}/tick, delay {p.Value.Delay})");
  public IEnumerable<string> AbilityIds => abilities.Keys;
  public IEnumerable<(int Value, int Max)> MeterValues => pools.Values.Select(p => (p.Value, p.Capacity));

  public string Status(string id) {
    var ability = abilities[id];
    string charges = ability.Spec.Charges == 0 ? "-" : $"{ability.Charges}/{ability.Spec.Charges}";
    return $"{id}   CD {ability.Cooldown}   charges {charges}" +
      (ability.UntilCharge > 0 ? $"   recharge {ability.UntilCharge}" : "");
  }

  public AbilityResources(IReadOnlyDictionary<string, PoolSpec> pools, IReadOnlyDictionary<string, AbilitySpec> abilities,
    IEnumerable<string> unlocked) {
    this.pools = pools.ToDictionary(p => p.Key, p => new Pool(p.Value), StringComparer.Ordinal);
    this.abilities = abilities.ToDictionary(p => p.Key, p => new Ability(p.Value), StringComparer.Ordinal);
    owned = new(unlocked, StringComparer.Ordinal);
    foreach (var (id, pool) in pools) {
      CombatValidation.Id(id);
      CombatValidation.Require(pool.Max is > 0 and <= 1000000 && pool.Initial >= 0 && pool.Initial <= pool.Max &&
        pool.Regen is >= 0 && pool.Regen <= pool.Max && ValidTicks(pool.Delay), $"Pool '{id}': invalid capacity, refill or delay.");
    }
    foreach (var (id, ability) in abilities) {
      CombatValidation.Id(id);
      CombatValidation.Require(Enum.IsDefined(ability.Action) && ValidTicks(ability.Cooldown) && ValidTicks(ability.Recharge) &&
        ability.Charges is >= 0 and <= 10000 &&
        (ability.Charges > 0 || ability.Recharge == 0 && !ability.ChargeOnSupport && !ability.ChargeOnDeath && !ability.ChargeOnCheckpoint) &&
        (ability.Drain is null || ability.Action == AbilityAction.Flight), $"Ability '{id}': invalid action, cooldown, charges or drain.");
      foreach (var (pool, amount) in (ability.Cost ?? []).Concat(ability.Drain ?? []))
        CombatValidation.Require(pools.TryGetValue(pool, out var spec) && amount >= 0 && amount <= spec.Max,
          $"Ability '{id}': invalid amount or unknown pool '{pool}'.");
    }
    foreach (string id in owned)
      CombatValidation.Require(abilities.ContainsKey(id), $"Unknown initial ability '{id}'.");
  }

  public bool CanGrant(string id) => pools.TryGetValue(id, out var pool) && pool.Value < pool.Capacity;

  internal bool HasPool(string id) => pools.ContainsKey(id);

  public int Max(string id) => pools[id].Capacity;

  public bool TrySpend(string id, int amount) {
    if (amount < 0 || !pools.TryGetValue(id, out var pool) || pool.Value < amount) return false;
    if (amount > 0) {
      pool.Value -= amount;
      pool.Delay = pool.Spec.Delay;
    }
    return true;
  }

  internal void Configure(RpgMember? member) {
    if (member is null) return;
    foreach (var (id, pool) in pools)
      SetCapacity(id, (int)(member.Resolve($"pool/{id}", pool.Spec.Max, 1, 1000000)));
  }

  public bool Contains(string id) => abilities.ContainsKey(id);

  public void Checkpoint() => Recharge(p => p.OnCheckpoint, a => a.ChargeOnCheckpoint);

  internal void Refill() => Recharge(_ => true, _ => true);

  public void Death() => Recharge(p => p.OnDeath, a => a.ChargeOnDeath);

  public void Grant(string pool, int amount) {
    if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
    var target = pools[pool];
    target.Value += Math.Min(target.Capacity - target.Value, amount);
  }

  public bool Owned(string id) => owned.Contains(id);

  public int Value(string pool) => pools[pool].Value;

  internal void SetCapacity(string id, int capacity) {
    var pool = pools[id];
    pool.Capacity = capacity;
    pool.Value = Math.Min(pool.Value, capacity);
  }

  public void SetOwned(string id, bool grant) {
    if (!Contains(id)) throw new ArgumentException($"Unknown ability '{id}'.", nameof(id));
    if (grant) owned.Add(id);
    else owned.Remove(id);
  }

  private void Recharge(Func<PoolSpec, bool> refill, Func<AbilitySpec, bool> charge) {
    foreach (var pool in pools.Values.Where(p => refill(p.Spec))) {
      pool.Value = pool.Capacity;
      pool.Delay = 0;
    }
    foreach (var ability in abilities.Values.Where(a => charge(a.Spec))) {
      ability.Charges = ability.Spec.Charges;
      ability.UntilCharge = 0;
    }
  }

  public void Tick(bool supported) {
    foreach (var pool in pools.Values) {
      if (pool.Delay > 0) pool.Delay--;
      else pool.Value = Math.Min(pool.Capacity, pool.Value + pool.Spec.Regen);
    }
    foreach (var ability in abilities.Values) {
      if (ability.Cooldown > 0) ability.Cooldown--;
      if (ability.UntilCharge == 0 || --ability.UntilCharge != 0) continue;
      if (++ability.Charges < ability.Spec.Charges) ability.UntilCharge = ability.Spec.Recharge;
    }
    if (supported) Recharge(p => p.OnSupport, a => a.ChargeOnSupport);
  }

  public bool TryUse(string id, AbilityAction action, bool continuing = false, bool probe = false, bool temporary = false) {
    if (!abilities.TryGetValue(id, out var ability) || ability.Spec.Action != action || !Owned(id) && !temporary)
      return Reject(id, "unavailable or locked");
    if (!continuing && (ability.Cooldown > 0 || ability.Spec.Charges > 0 && ability.Charges == 0))
      return Reject(id, "cooldown or charges");
    var charges = (continuing ? [] : ability.Spec.Cost ?? []).Concat(ability.Spec.Drain ?? [])
      .GroupBy(pair => pair.Key, StringComparer.Ordinal).Select(g => (Id: g.Key, Pool: pools[g.Key], Amount: g.Sum(p => p.Value))).ToArray();
    if (charges.Any(c => c.Amount > c.Pool.Value)) return Reject(id, "insufficient resources");
    if (probe) return true;
    foreach (var (_, pool, amount) in charges) {
      if (amount == 0) continue;
      pool.Value -= amount;
      pool.Delay = pool.Spec.Delay;
    }
    if (!continuing) {
      ability.Cooldown = ability.Spec.Cooldown + 1;
      if (ability.Spec.Charges > 0) {
        ability.Charges--;
        if (ability.UntilCharge == 0) ability.UntilCharge = ability.Spec.Recharge;
      }
    }
    Denied = null;
    LastPurchase = $"{id}: {string.Join(", ", charges.Select(c => $"{c.Id} {c.Amount}"))}";
    return true;
  }

  private bool Reject(string id, string reason) {
    Denied = $"{id}: {reason}";
    return false;
  }

  public static bool ValidTicks(int ticks) => ticks is >= 0 and <= 216000;
}
