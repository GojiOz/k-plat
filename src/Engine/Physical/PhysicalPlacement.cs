namespace KPlat.Engine;

public sealed record PhysicalPlacement(string Id, string Prop, float X, float Y, PhysicalPolicy? Rules = null, bool Transferable = false);
