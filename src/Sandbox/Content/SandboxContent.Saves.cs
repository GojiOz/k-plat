using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public void ValidateSavePolicy(string policy) {
    var points = Definitions.Values.SelectMany(s => (s.Markers?.SavePoints ?? []).Select(p => (Scene: s, Point: p))).ToArray();
    CombatValidation.Require(!ManualSave(policy) || points.Any(p => p.Point.Trigger == "interact"),
      "Save-point policy requires an authored Interact marker.");
    CombatValidation.Require(!AutomaticSave(policy) || points.Any(p => p.Point.Trigger != "interact"),
      "Autosave policy requires an authored automatic trigger.");
    foreach (var (scene, point) in points) {
      bool known = point.Trigger switch {
        "entry" => SceneTravel.TryEntry(scene, point.Event!, out _),
        "checkpoint" => CombatRules[scene.Id].Enabled && CombatRules[scene.Id].Checkpoints &&
          scene.Combat?.Checkpoints?.Any(p => p.Id == point.Event) == true,
        "outcome" => ValidSaveOutcome(scene.Id, point.Event!),
        _ => true
      };
      CombatValidation.Require(known && (point.Condition is null || World?.Conditions?.ContainsKey(point.Condition) == true),
        $"{scene.Id}/{point.Id}: unknown save event or condition.");
    }
  }

  public static bool ManualSave(string policy) => policy is "savePoints" or "both";

  public static bool AutomaticSave(string policy) => policy is "autosaves" or "both";

  private bool ValidSaveOutcome(string scene, string id) {
    if (World is not { } world) return false;
    foreach (var (stageId, stage) in world.Stages)
      foreach (var (outcomeId, outcome) in stage.Outcomes)
        if ($"{stageId}/{outcomeId}" == id && outcome.Kind != "failure" && outcome.Destination != "end")
          return outcome.Node is { } node
            ? world.Stages[world.Nodes[node].Stage].Scene == scene
            : stage.Rooms.Contains(scene);
    return false;
  }

  public bool SupportsMovementSave() {
    if (Definitions.Count != 1 || Characters is not null || World is not null ||
        Rpg is not null || Events?.Available == true || Dialogue is not null || Quests?.Available == true || Shops?.Available == true || PartyEnabled) return false;
    var definition = Definitions[Manifest.Entry];
    return CombatRules.Values.All(rules => !rules.Enabled) &&
      definition.Environment?.Enabled != true && definition.Physical?.Enabled != true &&
      definition.Traversal?.Enabled != true && definition.Vehicles is null && definition.Markers?.Zones?.Count is not > 0 &&
      new SceneTravel(Rules.Travel).Enabled(definition) == false;
  }
}
