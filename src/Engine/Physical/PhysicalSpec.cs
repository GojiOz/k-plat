namespace KPlat.Engine;

public sealed record PhysicalSpec(string Art, float Width = 48, float Height = 48,
  float Gravity = 2200, float Friction = 600, float Traction = 1, float? Hp = null,
  bool Rooted = false, bool Rolling = false, string Team = "prop", PhysicalPolicy? Rules = null,
  string Surface = "solid", float FallDamage = 0, float FallThreshold = 650);
