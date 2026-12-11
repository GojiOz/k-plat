namespace KPlat.Engine;

public sealed record FormPolicy(string Id, string? Activation = null, string[]? From = null,
  Dictionary<AbilityAction, string>? Actions = null, int Duration = 0, int Cooldown = 0,
  bool ManualReturn = true, bool KeepVelocity = false, string Damage = "normal", int Iframes = 0,
  int Effect = 0, int Startup = 0, bool RevertOnDepletion = false, string? Downgrade = null);
