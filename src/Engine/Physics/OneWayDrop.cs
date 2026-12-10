namespace KPlat.Engine;

internal sealed class OneWayDrop(Shape platform, IReadOnlySet<string>? deck = null, float left = 0, float right = 0) {
  public Shape Platform { get; set; } = platform;
  public IEnumerable<string> Ids => deck ?? (IEnumerable<string>)[Platform.Id];

  public bool Clears(Box body, float top) => body.Y >= top ||
    (deck is null ? !Platform.Bounds.OverlapsX(body.X, body.Right) : body.Right <= left || body.X >= right);

  public bool Contains(string id) => deck?.Contains(id) ?? Platform.Id == id;
}
