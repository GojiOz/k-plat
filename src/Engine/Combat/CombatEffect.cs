using System.Numerics;

namespace KPlat.Engine;

public sealed record CombatEffect(Vector2 Position, bool Death, int Expires);
