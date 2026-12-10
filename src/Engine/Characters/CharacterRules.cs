namespace KPlat.Engine;

public sealed record CharacterRules(bool? Available = null, bool? Enabled = null, bool? Abilities = null,
  bool? ShowIdentity = null, bool? ShowResources = null, bool? ShowSelector = null, string[]? BlockedForms = null, string[]? BlockedAbilities = null);
