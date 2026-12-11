namespace KPlat.Engine;

public sealed record ProgressionGrant(IReadOnlyList<string>? Discover = null, IReadOnlyList<string>? Unlock = null,
  IReadOnlyDictionary<string, bool>? Flags = null, IReadOnlyDictionary<string, int>? Add = null,
  string? Form = null, string? Ability = null, string? Weapon = null, RpgReward? Rpg = null);
