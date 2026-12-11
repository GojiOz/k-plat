using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxContent {
  public CombatSpawn WorkbenchEnemy(string scene, string catalogId, string placement, Vector2 feet) {
    if (Catalog?.Actors.GetValueOrDefault(catalogId) is not { } actor || actor.Team == "player" ||
        actor.Phases is not null)
      throw new InvalidDataException($"'{catalogId}' is not a compatible non-boss enemy.");
    var local = Scenes[scene];
    var definition = Definitions[scene];
    var policy = CombatRuleResolver.Actor(false, Rules.Combat?.Enemies, local.Rules?.Combat?.Enemies, actor.Rules);
    return new(placement, feet, actor, policy,
      RuleResolver.Resolve(Rules, local.Rules ?? new(), actor.Movement ?? new(), new()).Movement,
      definition.Physical?.Actor(false, actor.Physical, null),
      definition.Traversal?.Resolve(false, actor.Traversal, height: actor.Height));
  }

  public bool WorkbenchPlacementExists(string id) => Definitions.Values.Any(definition =>
    definition.Geometry.Any(g => g.Id == id) ||
    definition.Environment?.Objects.Any(p => p.Placement.Id == id) == true ||
    definition.Physical?.Props.Any(p => p.Placement.Id == id) == true ||
    definition.Vehicles?.Any(p => p.Body.Id == id) == true ||
    Enemies.GetValueOrDefault(definition.Id)?.Any(p => p.Id == id) == true);
}
