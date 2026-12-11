namespace KPlat.Engine;

public sealed record ProgressionCondition(string Kind, string? Id = null, string? Outcome = null,
  IReadOnlyList<ProgressionCondition>? Terms = null, string? Scope = null, int? Minimum = null, string? Status = null, string? Objective = null);
