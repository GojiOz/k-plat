namespace KPlat.Engine;

public sealed record EquipmentSpec(string Name, string Slot, string Category, ModifierSpec? Modifiers = null, Dictionary<string, int>? ReserveMax = null);
