using System.Collections.Frozen;
using KPlat.Engine;
using static KPlat.Engine.CombatValidation;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public RpgCatalog? Rpg { get; private set; }
  private string? rpgPath;

  public string? RpgArt(string? art) => art is null || rpgPath is null ? null :
    ContentPath.Resolve(Path.GetDirectoryName(rpgPath)!, rpgPath, art);

  public bool RpgEnabled(string scene, StageDefinition? stage) => Rpg is { Available: true } &&
    (Scenes[scene].Rules?.Rpg ?? stage?.Rpg ?? Rules.Rpg ?? true);

  private void LoadRpg(string manifest) {
    if (Manifest.Rpg is not { } file) {
      Require(Rules.Rpg != true && Scenes.Values.All(scene => scene.Rules?.Rpg != true) &&
        Loadout?.Pickups?.Values.Any(p => p.Rpg is not null) != true, "RPG rules need a catalog.");
      return;
    }
    var path = rpgPath = ContentPath.Resolve(Path.GetDirectoryName(manifest)!, manifest, file);
    var catalog = ContentJson.Read<RpgCatalog>(path);
    Require(Characters is not null && catalog.Thresholds is { Count: >= 1 and <= 1000 } &&
      catalog.Thresholds[0] == 0 && catalog.Thresholds.Zip(catalog.Thresholds.Skip(1)).All(p => p.First < p.Second) &&
      catalog.Slots is null or >= 0 and <= 9999 && catalog.CurrencyCap is >= 0 and <= 1000000000 &&
      !string.IsNullOrWhiteSpace(catalog.CurrencyName) && Points(catalog.AttributePoints) &&
      Points(catalog.SkillPoints) && Points(catalog.AbilityPoints) && catalog.LevelHeal is >= 0 and <= 100000 &&
      catalog.LevelRefills?.All(p => p.Value is >= 0 and <= 1000000 &&
        Characters!.Characters.Values.Any(c => c.Pools?.ContainsKey(p.Key) == true)) != false, "Invalid RPG rules, thresholds or point rewards.");
    Require(catalog.Available || Rules.Rpg != true && Scenes.Values.All(scene => scene.Rules?.Rpg != true),
      "Unavailable RPG cannot be enabled.");
    var ranks = catalog.Ranks ?? new Dictionary<string, RpgRank>();
    var items = catalog.Items ?? new Dictionary<string, RpgItem>();
    var learn = catalog.Learn ?? new Dictionary<string, RpgLearn>();
    var starts = catalog.Starts ?? new Dictionary<string, RpgStart>();
    var defeats = catalog.Defeats ?? new Dictionary<string, RpgDefeat>();
    foreach (var (id, rank) in ranks) {
      Id(id);
      Require(!string.IsNullOrWhiteSpace(rank.Name) && rank.Kind is "attribute" or "skill" &&
        rank.Min is >= 0 && rank.Max >= rank.Min && rank.Max <= 1000 && rank.Initial >= rank.Min &&
        rank.Initial <= rank.Max && Points(rank.Automatic) && Points(rank.Cost) &&
        (rank.Costs is null || rank.Costs.Count == rank.Max - rank.Min && rank.Costs.All(Points)) &&
        Requirements(rank.Requires) && rank.Requires?.ContainsKey(id) != true, $"Invalid RPG rank '{id}'.");
    }
    foreach (var (id, item) in items) {
      Id(id);
      bool payload = item.Heal > 0 || item.Refill > 0 || item.Experience > 0 || item.Effect is not null ||
        item.Form is not null || item.Ability is not null || item.Weapon is not null;
      Require(!string.IsNullOrWhiteSpace(item.Name) && item.Category is "consumable" or "key" or "material" or "equipment" &&
        item.Level >= 1 && item.Level <= catalog.Thresholds.Count && Requirements(item.Requires) &&
        item.Stack is >= 1 and <= 1000000 && item.Heal is >= 0 and <= 100000 &&
        item.Refill is >= 0 and <= 1000000 && item.Experience >= 0 && (item.Category == "consumable") == payload &&
        (item.Refill > 0) == (item.Pool is not null || item.Ammo is not null) &&
        (item.Pool is null || item.Ammo is null && Characters!.Characters.Values.Any(c => c.Pools?.ContainsKey(item.Pool) == true)) &&
        (item.Ammo is null || Loadout?.Reserves?.ContainsKey(item.Ammo) == true) &&
        (item.Form is null || Characters!.Characters.Values.Any(c => c.BaseForm != item.Form && c.Forms.Contains(item.Form))) &&
        (item.Ability is null || Characters!.Abilities?.ContainsKey(item.Ability) == true) &&
        (item.Weapon is null || Loadout?.Weapons?.ContainsKey(item.Weapon) == true) &&
        (item.Effect is null || Loadout?.Effects?.ContainsKey(item.Effect) == true) &&
        (item.Category == "equipment" ? item.Stack == 1 && item.Equipment is not null &&
          Loadout?.Equipment?.ContainsKey(item.Equipment) == true && items.Values.Count(i => i.Equipment == item.Equipment) == 1 &&
          Characters!.Characters.Values.All(c => c.StartingEquipment?.Contains(item.Equipment) != true) &&
          Loadout.Pickups?.Values.All(p => p.Equipment != item.Equipment) != false : item.Equipment is null),
        $"Invalid RPG item '{id}'.");
      if (item.Icon is { } icon) TiledJson.Png(ContentPath.Resolve(Path.GetDirectoryName(path)!, path, icon));
    }
    foreach (var (id, definition) in learn) {
      Id(id);
      Require(!string.IsNullOrWhiteSpace(definition.Name) && definition.Level >= 1 &&
        definition.Level <= catalog.Thresholds.Count && Points(definition.Cost) && Requirements(definition.Requires) &&
        (definition.Prior is null || definition.Prior != id && learn.ContainsKey(definition.Prior)) &&
        (definition.Kind switch {
          "ability" => Characters!.Abilities?.ContainsKey(definition.Target) == true,
          "form" => Characters!.Forms.ContainsKey(definition.Target),
          "weapon" => Loadout?.Weapons?.ContainsKey(definition.Target) == true,
          _ => false
        }), $"Invalid RPG learn definition '{id}'.");
      HashSet<string> chain = [id];
      for (string? prior = definition.Prior; prior is not null; prior = learn.GetValueOrDefault(prior)?.Prior)
        Require(learn.ContainsKey(prior) && chain.Add(prior), $"Invalid RPG learn dependency '{id}/{prior}'.");
    }
    foreach (var (id, start) in starts)
      Require(Characters!.Characters.ContainsKey(id) && start.Level >= 1 && start.Level <= catalog.Thresholds.Count &&
        Requirements(start.Ranks), $"Invalid RPG starting values for '{id}'.");
    foreach (var map in catalog.Mappings ?? []) {
      Require(ranks.TryGetValue(map.Rank, out var rank) && map.Threshold >= 0 && map.Threshold <= rank.Max &&
        float.IsFinite(map.Coefficient) && float.IsFinite(map.Offset) && Math.Abs(map.Coefficient) <= 100000 &&
        Math.Abs(map.Offset) <= 100000 && map.Operation is "add" or "multiply" or "override" &&
        (map.Target is "walk" or "run" or "jump" or "hp" or "damage" or "resistance" or "lift" ||
          map.Target.StartsWith("pool/", StringComparison.Ordinal) &&
          Characters!.Characters.Values.Any(c => c.Pools?.ContainsKey(map.Target[5..]) == true)),
        $"Invalid RPG mapping '{map.Rank}/{map.Target}'.");
    }
    foreach (var (id, defeat) in defeats) {
      var key = id.Split('/');
      Require(key.Length == 2 && Enemies.GetValueOrDefault(key[0])?.Any(a => a.Id == key[1]) == true,
        $"Unknown RPG defeat placement '{id}'.");
      ValidateRpgReward(catalog, new(defeat.Experience, defeat.Items, defeat.Currency, Recipient: defeat.Recipient));
    }
    foreach (var (id, pickup) in Loadout?.Pickups ?? [])
      if (pickup.Rpg is { } reward) {
        Require(reward.Recruit is null, $"Pickup '{id}' cannot recruit. Use a progression marker.");
        ValidateRpgReward(catalog, reward);
      }
    Rpg = catalog with {
      LevelRefills = catalog.LevelRefills?.ToFrozenDictionary(),
      Thresholds = Array.AsReadOnly(catalog.Thresholds.ToArray()), Mappings = Array.AsReadOnly((catalog.Mappings ?? []).ToArray()),
      Ranks = ranks.ToFrozenDictionary(p => p.Key, p => p.Value with {
        Requires = p.Value.Requires?.ToFrozenDictionary(),
        Costs = p.Value.Costs is { } costs ? Array.AsReadOnly(costs.ToArray()) : null
      }),
      Learn = learn.ToFrozenDictionary(p => p.Key, p => p.Value with { Requires = p.Value.Requires?.ToFrozenDictionary() }),
      Starts = starts.ToFrozenDictionary(p => p.Key, p => p.Value with { Ranks = p.Value.Ranks?.ToFrozenDictionary() }),
      Defeats = defeats.ToFrozenDictionary(p => p.Key, p => p.Value with { Items = p.Value.Items?.ToFrozenDictionary() }),
      Items = items.ToFrozenDictionary(p => p.Key, p => p.Value with { Requires = p.Value.Requires?.ToFrozenDictionary() })
    };

    bool Requirements(IReadOnlyDictionary<string, int>? values) => values?.All(p =>
      ranks.TryGetValue(p.Key, out var rank) && p.Value >= rank.Min && p.Value <= rank.Max) != false;
  }

  private static bool Points(int value) => value is >= 0 and <= 1000;

  private void ValidateRpgReward(RpgCatalog? catalog, RpgReward reward) {
    Require(catalog is not null && reward.Experience >= 0 && Math.Abs((long)reward.Currency) <= catalog.CurrencyCap &&
      reward.Recipient is "credited" or "controlled" or "active" or "recruited" &&
      reward.Items?.All(p => catalog.Items?.GetValueOrDefault(p.Key) is { } item && p.Value != 0 &&
        Math.Abs((long)p.Value) <= item.Stack && (item.Equipment is null || p.Value > 0)) != false &&
      (reward.Recruit is null || Party?.Members.Any(m => m.Candidate && m.Id == reward.Recruit) == true),
      "Invalid RPG reward, recipient or reference.");
  }
}
