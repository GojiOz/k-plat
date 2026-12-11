namespace KPlat.Engine;

public sealed record PartyRules(bool? Available = null, bool? Enabled = null, string? Travel = null,
  bool? ShowHud = null, bool? AllowSwitch = null, string[]? BlockedMembers = null, CompanionPolicy? Companion = null);
