namespace KPlat.Sandbox;

internal sealed record Manifest(string Id, string Rules, string Input, string Art,
  string Entry, Dictionary<string, string> Scenes, string[] Profiles, string? Combat = null, string? Environment = null,
  string? Physical = null, string? Characters = null, string? Loadout = null, string? Vehicles = null, string? Party = null, string? World = null, string? Rpg = null, string? Dialogue = null, string? Quests = null, string? Shops = null, string? Events = null);
