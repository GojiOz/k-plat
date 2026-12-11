using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public bool SupportsMovementSave() {
    if (Definitions.Count != 1 || Characters is not null || World is not null ||
        Rpg is not null || PartyEnabled) return false;
    var definition = Definitions[Manifest.Entry];
    return CombatRules.Values.All(rules => !rules.Enabled) &&
      definition.Environment?.Enabled != true && definition.Physical?.Enabled != true &&
      definition.Traversal?.Enabled != true && definition.Vehicles is null && definition.Markers is null &&
      new SceneTravel(Rules.Travel).Enabled(definition) == false;
  }
}
