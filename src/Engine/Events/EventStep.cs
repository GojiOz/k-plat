namespace KPlat.Engine;

using System.Text.Json.Serialization;

public sealed record EventStep(string Id, [property: JsonRequired] EventAction Action, int? Ticks = null,
  string? Text = null, string? Target = null, EnvironmentPoint? Point = null, ProgressionCondition? Condition = null,
  ProgressionGrant? Grant = null, AdventureAction? Quest = null, int? Facing = null, string? Next = null,
  string? Failure = null, bool? Visible = null);
