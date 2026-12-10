namespace KPlat.Engine;

public sealed record ActorPolicy(string? Damage = null, float? Hp = null, int? Iframes = null,
  string? Respawn = null, int? Delay = null, float? Margin = null);
