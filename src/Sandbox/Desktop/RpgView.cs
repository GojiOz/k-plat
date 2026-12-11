using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class RpgView : IDisposable {
  private readonly Dictionary<string, Texture2D> icons = new(StringComparer.Ordinal);

  public void Dispose() {
    foreach (var texture in icons.Values) UnloadTexture(texture);
  }

  public void Draw(SandboxSession session, string binding) {
    if (session.Character?.Rpg is not { } active) return;
    var catalog = active.Catalog;
    if (active.Enabled && catalog.ShowHud && session.Rules.ShowHud && !session.RpgOpen)
      DrawText(Summary(active) + "   " + binding, 720, 38, 22, Color.RayWhite);
    if (session.Debug && !session.RpgOpen) {
      DrawText($"RPG {(active.Enabled ? "enabled" : "suppressed")}   {active.Run.Status}", 470, 812, 20, Color.SkyBlue);
      DrawText(session.RpgDerived, 470, 836, 19, Color.SkyBlue);
      DrawText(session.RpgDebug, 470, 860, 17, Color.SkyBlue);
    }
    if (!session.RpgOpen || session.RpgCharacter is not { Rpg: { } member } run) return;
    DrawRectangle(190, 120, 1540, 840, new Color(19, 31, 47, 250));
    DrawText($"Character sheet  /  {session.RpgTargetName}  /  {run.Form}", 240, 156, 38, Color.RayWhite);
    DrawText(Summary(member), 240, 220, 26, Color.SkyBlue);
    if (catalog.Attributes || catalog.Learn?.Count > 0) {
      string stats = catalog.Attributes ? $"Attributes {member.AttributePoints}/{member.SpentAttributes}     Skills {member.SkillPoints}/{member.SpentSkills}     " : "";
      DrawText($"Points available / spent     {stats}Abilities {member.AbilityPoints}/{member.SpentAbilities}",
        240, 264, 22, Color.RayWhite);
    }
    if (catalog.Inventory)
      DrawText($"Inventory slots  {member.Inventory.UsedSlots} / {member.Inventory.Slots?.ToString() ?? "unlimited"}",
        240, 303, 22, Color.RayWhite);
    var rows = session.RpgRows;
    int start = Math.Clamp(session.RpgSelection - 5, 0, Math.Max(0, rows.Count - 11));
    if (rows.Count == 0) DrawText("No actions available.", 240, 384, 24, Color.RayWhite);
    for (int i = start; i < Math.Min(start + 11, rows.Count); i++) {
      int y = 350 + 41 * (i - start);
      bool selected = i == session.RpgSelection;
      if (selected) DrawRectangle(230, y - 5, 1440, 38, new Color(38, 73, 94, 255));
      if (rows[i].Icon is { } path) DrawTexture(Icon(path), 245, y - 2, Color.White);
      DrawText(rows[i].Label, rows[i].Icon is null ? 250 : 286, y, 22, selected ? Color.SkyBlue : Color.RayWhite);
    }
    DrawText(session.RpgFeedback ?? "", 240, 830, 23, Color.SkyBlue);
    DrawText(session.RpgDerived, 240, 863, 22, Color.RayWhite);
    DrawText(session.RpgHelp, 240, 900, 22, Color.RayWhite);
  }

  private Texture2D Icon(string path) {
    if (icons.TryGetValue(path, out var icon)) return icon;
    icon = WorkbenchImages.Load(path);
    SetTextureFilter(icon, TextureFilter.Point);
    icons.Add(path, icon);
    return icon;
  }

  private static string Summary(RpgMember member) {
    List<string> summaries = [];
    if (member.Catalog.Experience)
      summaries.Add($"Level {member.Level}   XP {member.Experience} / {member.Next?.ToString() ?? "cap"}");
    if (member.Catalog.Inventory) summaries.Add($"{member.Catalog.CurrencyName} {member.Run.Currency}");
    return string.Join("    ", summaries);
  }
}
