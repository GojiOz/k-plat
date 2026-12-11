using System.Numerics;

namespace KPlat.Engine;

public sealed record PartySpawn(string Id, string Member, Vector2 Feet, CompanionPolicy? Policy = null, string? Entry = null);
