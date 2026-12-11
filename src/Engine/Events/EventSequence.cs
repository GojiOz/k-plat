namespace KPlat.Engine;

public sealed record EventSequence(IReadOnlyList<EventStep> Steps, bool Cancel = false);
