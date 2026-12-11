namespace KPlat.Engine;

public sealed record AbilityLoadout(Dictionary<string, PoolSpec> Pools, Dictionary<string, AbilitySpec> Abilities,
  Dictionary<AbilityAction, string> Actions) {
  internal AbilityResources Create() {
    CombatValidation.Require(Pools is not null && Abilities is not null && Actions is not null,
      "Ability loadout requires pools, abilities and actions.");
    foreach (var (action, id) in Actions!)
      CombatValidation.Require(action != AbilityAction.Transform && Abilities!.GetValueOrDefault(id)?.Action == action,
        $"Invalid binding '{id}' for {action}.");
    return new(Pools!, Abilities!, Abilities!.Keys);
  }
}
