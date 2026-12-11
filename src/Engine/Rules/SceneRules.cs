namespace KPlat.Engine;

public sealed record SceneRules(bool? ShowHud = null, CameraPatch? Camera = null, TuningPatch? Movement = null, CombatRulesPatch? Combat = null, EnvironmentRulesPatch? Environment = null, PhysicalRulesPatch? Physical = null,
  TraversalRules? Traversal = null, TravelRules? Travel = null, CharacterRules? Characters = null, LoadoutRules? Loadout = null, VehicleRules? Vehicles = null, PartyRules? Party = null, WorldRules? World = null, bool? Rpg = null, DialogueRules? Dialogue = null, EventRules? Events = null);
