namespace KPlat.Engine;

public sealed record ProjectileSpec(float Speed = 800, int Lifetime = 90, float Radius = 6,
  string Aim = "horizontal", bool Terrain = true, bool Pierce = false, string Art = "bolt");
