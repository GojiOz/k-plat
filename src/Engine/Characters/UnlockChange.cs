namespace KPlat.Engine;

public enum UnlockKind { Form, Ability }

public readonly record struct UnlockChange(UnlockKind Kind, string Id, bool Grant = true);
