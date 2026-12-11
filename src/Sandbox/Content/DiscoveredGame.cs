namespace KPlat.Sandbox;

internal sealed record DiscoveredGame(GameDescriptor Descriptor, string ManifestPath, string? CoverPath);
