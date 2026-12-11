namespace KPlat.Engine;

public readonly record struct SceneTick(TravelArrival? Arrival = null, bool Active = false, bool Died = false, Motor? Replacement = null, bool UnclaimedInteract = false);
