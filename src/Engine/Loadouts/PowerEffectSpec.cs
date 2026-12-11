namespace KPlat.Engine;

public sealed record PowerEffectSpec(ModifierSpec? Modifiers = null, int Duration = 0,
  string Lifetime = "run", string Repeat = "refresh", int Cap = 1, int Priority = 0,
  string? Group = null, string[]? Invulnerable = null, string? Ability = null, int Uses = 0);
