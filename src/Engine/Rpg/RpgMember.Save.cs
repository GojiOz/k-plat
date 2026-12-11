namespace KPlat.Engine;

public sealed record RpgMemberSave(int Experience, int AttributePoints, int SkillPoints, int AbilityPoints,
  int SpentAttributes, int SpentSkills, int SpentAbilities, int PendingHeal,
  Dictionary<string, int> PendingRefills, Dictionary<string, int> Ranks, string[] Learned, Dictionary<string, int> Items);

public sealed partial class RpgMember {
  public RpgMemberSave CaptureSave() => new(Experience, AttributePoints, SkillPoints, AbilityPoints,
    SpentAttributes, SpentSkills, SpentAbilities, pendingHeal, new(pendingRefills), new(ranks), [.. learned.Order()],
    Catalog.SharedInventory ? [] : Inventory.Counts.ToDictionary());

  public void RestoreSave(RpgMemberSave save, AbilityResources resources) {
    SaveData.Check(save.Experience >= 0 && save.Experience <= Catalog.Thresholds[^1] &&
      save.Ranks?.Count == ranks.Count && save.PendingHeal is >= 0 and <= 100000 &&
      new[] {save.AttributePoints, save.SkillPoints, save.AbilityPoints, save.SpentAttributes, save.SpentSkills,
        save.SpentAbilities}.All(x => x is >= 0 and <= 100000000));
    Experience = save.Experience;
    Level = Catalog.Thresholds.Count(t => t <= Experience);
    int levels = Level - startingLevel;
    SaveData.Check(levels >= 0 && (long)save.AttributePoints + save.SpentAttributes ==
      (Catalog.Attributes ? (long)levels * Catalog.AttributePoints : 0) &&
      (long)save.SkillPoints + save.SpentSkills == (Catalog.Attributes ? (long)levels * Catalog.SkillPoints : 0) &&
      (long)save.AbilityPoints + save.SpentAbilities == (long)levels * Catalog.AbilityPoints &&
      save.PendingHeal <= (long)levels * Catalog.LevelHeal);
    AttributePoints = save.AttributePoints;
    SkillPoints = save.SkillPoints;
    AbilityPoints = save.AbilityPoints;
    SpentAttributes = save.SpentAttributes;
    SpentSkills = save.SpentSkills;
    SpentAbilities = save.SpentAbilities;
    pendingHeal = save.PendingHeal;
    SaveData.Map(pendingRefills, save.PendingRefills, (id, amount) => resources.HasPool(id) && amount is >= 0 and <= 1000000 &&
      Catalog.LevelRefills?.TryGetValue(id, out int grant) == true && amount <= (long)grant * levels);
    SaveData.Map(ranks, save.Ranks, (id, rank) => Catalog.Ranks?.TryGetValue(id, out var spec) == true &&
      rank >= spec.Min && rank <= spec.Max);
    SaveData.Set(learned, save.Learned, id => Catalog.Learn?.ContainsKey(id) == true);
    if (Catalog.SharedInventory) SaveData.Check(save.Items?.Count == 0);
    else Inventory.RestoreSave(save.Items);
  }
}
