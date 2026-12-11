using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record MovementSave(string Scene, string Entry, string Profile, long ActiveTicks,
  RestingMotorState Motor, float CameraX, float CameraY);
