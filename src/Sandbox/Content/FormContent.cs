using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record FormContent(string Name, string Profile, string? Actor = null,
  float? Width = null, float? Height = null, Box? Hurt = null, TuningPatch? Movement = null,
  TraversalPatch? Traversal = null, PhysicalPolicy? Physical = null, ActorPolicy? Rules = null,
  Dictionary<string, float>? Resistance = null, string? Art = null, string? Melee = null,
  string? Shot = null, string? Charged = null, string? Activation = null, string[]? From = null,
  Dictionary<AbilityAction, string>? Actions = null, int Duration = 0, int Cooldown = 0,
  bool ManualReturn = true, bool KeepVelocity = false, string Damage = "normal", int Iframes = 0,
  int Effect = 0, int Startup = 0, bool RevertOnDepletion = false, bool? MeleeEnabled = null, bool? RangedEnabled = null,
  LoadoutPolicy? Loadout = null, string? Downgrade = null) {
  public FormPolicy Policy(string id) => new(id, Activation, From, Actions, Duration, Cooldown,
    ManualReturn, KeepVelocity, Damage, Iframes, Effect, Startup, RevertOnDepletion, Downgrade);
}
