using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed class TiledObject {
  public int Number { get; }
  public TiledJson Node { get; }
  public string Kind { get; }
  public string Id { get; }
  public Vector2 Position { get; }
  private readonly Dictionary<string, TiledProperty> props;

  public TiledObject(TiledJson raw, Vector2 offset) {
    Number = raw.At("id").Int();
    Node = new(raw.Value, $"{raw.Context} object {Number} '{raw.At("name").OptionalText()}'");
    Node.Require(Number > 0, "expected positive object ID");
    Kind = Node.Class() ?? "";
    Position = offset + new Vector2(Node.At("x").Number(), Node.At("y").Number());
    props = Node.Properties();
    Id = Text("id") ?? $"object:{Number}";
    Node.Require(Node.At("rotation").Number() == 0 &&
      new[] { "gid", "ellipse", "polygon", "template", "text" }.All(field => Node.At(field).Missing),
      "rotated objects, tile objects, ellipses, polygons, templates and text are unsupported in gameplay layers");
  }

  public Box Area() {
    Node.Require(!Node.At("point").Bool() && Node.At("polyline").Missing, "expected a rectangle");
    return new(Position.X, Position.Y, Node.At("width").Number(), Node.At("height").Number());
  }

  public bool Bool(string name, bool fallback) => props.TryGetValue(name, out var value)
    ? value.As(name, "bool").Bool() : fallback;

  public Vector2 Feet() {
    if (Node.At("point").Bool()) return Point();
    var area = Area();
    Node.Require(area.Width > 0 && area.Height > 0, "feet rectangle must have positive dimensions");
    return new(area.X + area.Width / 2, area.Bottom);
  }

  public string? File(string name) => props.TryGetValue(name, out var value) ? value.As(name, "file").Text() : null;

  public bool Has(string name) => props.ContainsKey(name);

  public int Int(string name, int fallback = 0) => props.TryGetValue(name, out var value)
    ? value.As(name, "int").Int() : fallback;

  public float NumberValue(string name, float fallback = 0) {
    if (!props.TryGetValue(name, out var property)) return fallback;
    var value = property.As(name, "int", "float");
    return property.Type == "int" ? value.Int() : value.Number();
  }

  public Vector2 Point() {
    Node.Require(Node.At("point").Bool() && Node.At("polyline").Missing, "expected a point");
    return Position;
  }

  public EnvironmentPoint[] Polyline() {
    Node.Require(!Node.At("point").Bool(), "expected a polyline");
    return Node.At("polyline").Array().Select(p => new EnvironmentPoint(
      Position.X + p.At("x").Number(), Position.Y + p.At("y").Number())).ToArray();
  }

  public (int? Number, string? Id) Reference(string name) {
    if (!props.TryGetValue(name, out var property)) return (null, null);
    var value = property.As(name, "object", "string");
    if (property.Type == "string") return (null, value.Text());
    int number = value.Int();
    return number == 0 ? (null, null) : (number, null);
  }

  public void RequireProperties(params string[] allowed) {
    foreach (string property in props.Keys)
      Node.Require(property == "id" || allowed.Contains(property, StringComparer.Ordinal), $"unsupported property '{property}'");
  }

  public string Required(string name) => Text(name) is { Length: > 0 } value ? value :
    throw new InvalidDataException($"{Node.Context}: missing property '{name}'.");

  public string? Text(string name) => props.TryGetValue(name, out var value) ? value.As(name, "string").Text() : null;
}
