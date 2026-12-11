namespace KPlat.Engine;

public sealed record RpgCatalog(IReadOnlyList<int> Thresholds, bool Available = true, bool Experience = true,
  bool Attributes = true, bool Inventory = true, bool Recruitment = true, bool ShowHud = true,
  bool SharedInventory = true, int? Slots = null, string CurrencyName = "Currency", int CurrencyCap = 999999,
  int AttributePoints = 0, int SkillPoints = 0, int AbilityPoints = 0,
  IReadOnlyDictionary<string, RpgRank>? Ranks = null, IReadOnlyDictionary<string, RpgItem>? Items = null,
  IReadOnlyDictionary<string, RpgLearn>? Learn = null, IReadOnlyDictionary<string, RpgStart>? Starts = null,
  IReadOnlyList<RpgMapping>? Mappings = null, IReadOnlyDictionary<string, RpgDefeat>? Defeats = null, int LevelHeal = 0,
  IReadOnlyDictionary<string, int>? LevelRefills = null);
