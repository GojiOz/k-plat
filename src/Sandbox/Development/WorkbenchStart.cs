namespace KPlat.Sandbox;

internal sealed record WorkbenchStart(string Scene, string Entry, string? Profile = null,
  string? Character = null, string? Form = null, string? Member = null);
