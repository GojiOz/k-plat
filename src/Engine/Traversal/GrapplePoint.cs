using System.Numerics;
using System.Text.Json.Serialization;

namespace KPlat.Engine;

public sealed record GrapplePoint([property: JsonRequired] string Id, [property: JsonRequired] float X,
  [property: JsonRequired] float Y, string? Platform = null,
  string? Mode = null, bool Enabled = true, string? Tag = null) {
  public Vector2 Position => new(X, Y);
}
