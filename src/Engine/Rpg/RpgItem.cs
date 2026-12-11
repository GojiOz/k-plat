namespace KPlat.Engine;

public sealed record RpgItem(string Name, string Description = "", string Category = "material", int Stack = 99,
  string? Icon = null, int Heal = 0, string? Pool = null, int Refill = 0, int Experience = 0,
  string? Effect = null, string? Equipment = null, string? Ammo = null, int Level = 1, IReadOnlyDictionary<string, int>? Requires = null,
  string? Form = null, string? Ability = null, string? Weapon = null);
