namespace KPlat.Engine;

public sealed record PoolSpec(int Max, int Initial, int Regen = 0, int Delay = 0,
  bool OnSupport = false, bool OnDeath = false, bool OnCheckpoint = false);
