namespace KPlat.Engine;

public sealed record SavePoint(string Id, Box Area, string Entry, string Trigger = "interact",
  string? Event = null, string? Condition = null, string? Label = null) {
  public string Title => Label ?? Id;
}
