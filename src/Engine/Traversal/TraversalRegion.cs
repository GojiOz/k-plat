using System.Numerics;
using System.Text.Json.Serialization;

namespace KPlat.Engine;

public sealed record TraversalRegion(string Id, string Kind, Box Area, int Priority = 0,
  float CurrentX = 0, float CurrentY = 0, bool Align = false, bool Automatic = false,
  bool TopEntry = true, bool BottomEntry = true) {
  [JsonIgnore]
  public Vector2 Current => new(CurrentX, CurrentY);
}
