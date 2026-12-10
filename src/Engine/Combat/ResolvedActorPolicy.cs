namespace KPlat.Engine;

public sealed record ResolvedActorPolicy(string Damage, float Hp, int Iframes, string Respawn, int Delay, float Margin,
  IReadOnlyDictionary<string, string> Sources);
