using System.Numerics;

namespace KPlat.Engine;

public sealed record CameraZone(string Id, Box Area, Box Bounds, int Priority = 0,
  string Mode = "track", CameraPatch? Settings = null, Vector2 Direction = default, float Speed = 0);
