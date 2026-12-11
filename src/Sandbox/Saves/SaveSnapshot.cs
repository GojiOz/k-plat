namespace KPlat.Sandbox;

internal sealed record SaveSnapshot(int Schema, string Game, string Revision, DateTimeOffset SavedUtc,
  string Title, MovementSave? Movement, AdventureSave? Adventure = null);
