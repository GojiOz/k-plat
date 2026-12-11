namespace KPlat.Engine;

public sealed record ControlledState(float Hp, int? Ammo, int Lives, long Score, int Deaths, int Iframes, int LoadoutCooldown = 0, bool LoadoutLives = false, bool FiniteLives = false);
