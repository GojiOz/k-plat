using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record CharacterCatalog(string Protagonist, Dictionary<string, CharacterSpec> Characters,
  Dictionary<string, FormContent> Forms, string[]? Roster = null,
  Dictionary<string, AbilitySpec>? Abilities = null);
