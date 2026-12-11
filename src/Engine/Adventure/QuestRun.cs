namespace KPlat.Engine;

public sealed class QuestRun(QuestCatalog catalog) {
  private readonly Dictionary<string, string> history = new(StringComparer.Ordinal);
  private readonly HashSet<string> achieved = new(StringComparer.Ordinal);
  public QuestCatalog Catalog { get; } = catalog;

  internal string? Apply(AdventureAction action, NarrativeRun narrative, WorldRun? world,
    SceneInstance scene, Motor actor, PartyRun? party) {
    string id = action.Id;
    if (!Catalog.Available || !Catalog.Quests.TryGetValue(id, out var quest) || !InScene(quest, scene))
      return "This quest is unavailable here.";
    string status = Status(id, narrative, world, scene, actor, party);
    if (action.Kind == "acceptQuest") {
      if (status != "available") return "This quest cannot be accepted.";
      history.Add(id, "active");
      Observe(narrative, world, scene, actor, party);
      return null;
    }
    if (action.Kind != "turnInQuest" || status != "ready") return "Finish the objectives before turning in this quest.";
    string claim = $"quest:{id}";
    if (world?.Claimed(claim) ?? narrative.Claimed(claim)) return "This quest reward has already been claimed.";
    if (narrative.TryGrant(claim, quest.Reward ?? new(), false, world, scene, actor, party) is { } denial)
      return denial;
    history[id] = "completed";
    return null;
  }

  public QuestSave CaptureSave() => new(history.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
    [.. achieved.Order(StringComparer.Ordinal)]);

  public bool Completed(string id) => history.GetValueOrDefault(id) == "completed";

  private static bool InScene(QuestDefinition quest, SceneInstance scene) =>
    quest.Scenes is null || quest.Scenes.Contains(scene.Definition.Id);

  public bool Objective(string id, QuestObjective objective, NarrativeRun narrative, WorldRun? world,
    SceneInstance scene, Motor actor, PartyRun? party) => Completed(id) || history.ContainsKey(id) &&
    (objective.Latch ? achieved.Contains($"{id}/{objective.Id}") :
      InScene(Catalog.Quests[id], scene) && narrative.Evaluate(world, objective.Condition, scene, actor, party));

  public void Observe(NarrativeRun narrative, WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    foreach (string id in history.Keys) {
      if (Completed(id) || !InScene(Catalog.Quests[id], scene)) continue;
      foreach (var objective in Catalog.Quests[id].Objectives)
        if (objective.Latch && !achieved.Contains($"{id}/{objective.Id}") &&
            narrative.Evaluate(world, objective.Condition, scene, actor, party))
          achieved.Add($"{id}/{objective.Id}");
    }
  }

  public void RestoreSave(QuestSave save) {
    SaveData.Map(history, save.History, (id, status) => Catalog.Quests.ContainsKey(id) && status is "active" or "completed");
    SaveData.Set(achieved, save.Achieved, path => {
      var parts = path.Split('/');
      return parts.Length == 2 && history.ContainsKey(parts[0]) &&
        Catalog.Quests[parts[0]].Objectives.Any(o => o.Id == parts[1] && o.Latch);
    });
    SaveData.Check(history.Where(p => p.Value == "completed").All(p =>
      Catalog.Quests[p.Key].Objectives.All(o => !o.Latch || achieved.Contains($"{p.Key}/{o.Id}"))));
  }

  public string Status(string id, NarrativeRun narrative, WorldRun? world, SceneInstance scene, Motor actor, PartyRun? party) {
    var quest = Catalog.Quests[id];
    if (!Catalog.Available) return "locked";
    if (Completed(id)) return "completed";
    if (!history.ContainsKey(id))
      return InScene(quest, scene) && narrative.Evaluate(world, quest.Prerequisite, scene, actor, party) ? "available" : "locked";
    return InScene(quest, scene) && quest.Objectives.All(o => Objective(id, o, narrative, world, scene, actor, party))
      ? "ready" : "active";
  }
}
