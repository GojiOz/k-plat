namespace KPlat.Engine;

public sealed record PickupSpec(string Id, Box Area, float Hp = 0, int Ammo = 0);
