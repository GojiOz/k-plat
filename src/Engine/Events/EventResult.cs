namespace KPlat.Engine;

public readonly record struct EventResult(string? Denial = null, bool Suspend = false, bool Alternate = false);
