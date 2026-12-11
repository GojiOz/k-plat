namespace KPlat.Sandbox;

internal static class LegacyGames {
  public static IReadOnlyDictionary<string, string> Files { get; } = new Dictionary<string, string>(StringComparer.Ordinal) {
    ["--sandbox"] = "game.json",
    ["--characters"] = "character-game.json",
    ["--loadout"] = "loadout-game.json",
    ["--vehicles"] = "vehicle-game.json",
    ["--party"] = "party-game.json",
    ["--party-reserve"] = "party-reserve-game.json",
    ["--world"] = "world-game.json",
    ["--rpg"] = "rpg-game.json"
  };
}
