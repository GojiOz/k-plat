using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record PartyMemberSpec(string Id, string Character, bool Controllable = true, bool Companion = true,
  CompanionPolicy? Policy = null, bool Candidate = false, bool ReserveFallback = false);
