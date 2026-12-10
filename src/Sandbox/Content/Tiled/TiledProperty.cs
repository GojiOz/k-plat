namespace KPlat.Sandbox;

internal sealed record TiledProperty(string Type, TiledJson Value, string Context) {
  public TiledJson As(string name, params string[] types) {
    if (!types.Contains(Type) || Value.Missing)
      throw new InvalidDataException($"{Context}: property '{name}' requires {string.Join(" or ", types)} and a value.");
    return new(Value.Value, $"{Context} property '{name}'");
  }
}
