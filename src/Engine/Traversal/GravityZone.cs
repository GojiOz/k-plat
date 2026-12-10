using System.Text.Json.Serialization;

namespace KPlat.Engine;

public sealed record GravityZone([property: JsonRequired] string Id, [property: JsonRequired] Box Area,
  [property: JsonRequired] bool Up, int Priority = 0, bool ReturnOnExit = true);
