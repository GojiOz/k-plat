namespace KPlat.Engine;

public sealed record LoadoutMarker(string Id, Box Area, string Pickup, string Activation = "overlap", string Origin = "marker", bool RequiresRpg = false);
