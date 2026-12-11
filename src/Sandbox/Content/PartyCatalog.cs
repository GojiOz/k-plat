using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record PartyCatalog(string Leader, PartyMemberSpec[] Members, int MaxSize = 4, string Defeat = "checkpoint",
  Dictionary<string, CompanionPolicy>? Characters = null);
