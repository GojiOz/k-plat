namespace KPlat.Engine;

public sealed record ModifierSpec(float Speed = 1, float Acceleration = 1, float Jump = 1,
  float Damage = 1, float Resistance = 1, ModifierValues? Add = null, ModifierValues? Override = null);
