namespace KPlat.Sandbox;

internal sealed record GameDescriptor(string Id, string Title, string Description, string Manifest,
  string? Author = null, string? Version = null, string? Cover = null, string SavePolicy = "none");
