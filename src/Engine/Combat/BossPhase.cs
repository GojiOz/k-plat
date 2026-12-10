namespace KPlat.Engine;

public sealed record BossPhase(float Threshold, string Attack, string Behavior = "stationary",
  int Period = 180, int OpenTicks = 85);
