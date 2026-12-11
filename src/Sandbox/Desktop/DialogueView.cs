using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class DialogueView : IDisposable {
  private const int LinesPerPage = 5;
  private const int ChoiceRows = 4;
  private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);
  private string? wrappedText;
  private string[] wrappedLines = [];

  public void Dispose() {
    foreach (var texture in textures.Values) UnloadTexture(texture);
  }

  public void Draw(SandboxSession session) {
    if (session.Dialogue is not { } dialogue) {
      if (session.DialogueFeedback is { } feedback)
        DrawText(feedback, 720, 950, 25, Color.Gold);
      if (session.Debug && session.Narrative is not null)
        DrawText(session.DialogueDebug, 38, 1042, 18, Color.White);
      return;
    }

    int top = dialogue.Line.Choices is null ? 672 : 398;
    DrawRectangle(0, 0, 1920, 1080, new Color(10, 16, 28, 85));
    DrawRectangle(88, top, 1744, 1004 - top, new Color(16, 27, 43, 250));
    DrawRectangleLinesEx(new(88, top, 1744, 1004 - top), 3, new Color(99, 189, 202, 255));
    var (name, portrait, right) = session.DialogueSpeaker();
    int textX = portrait is not null && !right ? 388 : 126;
    if (portrait is not null) {
      var art = Texture(portrait);
      if (art.Id != 0) {
        float scale = Math.Min(222f / art.Width, 222f / art.Height);
        DrawTextureEx(art, new(right ? 1566 : 126, top + 32), 0, scale, Color.White);
      }
    }
    DrawText(Fit(name, 1160, 32), textX, top + 32, 32, Color.SkyBlue);
    string text = dialogue.Line.Text;
    if (wrappedText != text) {
      wrappedText = text;
      wrappedLines = Wrap(text).ToArray();
    }
    int y = top + 82;
    foreach (var line in wrappedLines.Skip(session.DialoguePage * LinesPerPage).Take(LinesPerPage)) {
      DrawText(line, textX, y, 30, Color.RayWhite);
      y += 36;
    }

    int pages = (wrappedLines.Length + LinesPerPage - 1) / LinesPerPage;
    var options = session.DialogueOptions;
    bool finalPage = session.DialoguePage + 1 == pages;
    if (finalPage) {
      int first = Math.Clamp(session.DialogueSelection - ChoiceRows + 1, 0, Math.Max(0, options.Count - ChoiceRows));
      for (int i = first; i < Math.Min(first + ChoiceRows, options.Count); i++) {
        var (choice, enabled) = options[i];
        bool selected = i == session.DialogueSelection;
        int rowY = 671 + (i - first) * 60;
        DrawRectangle(126, rowY, 1668, 54, selected ? new Color(43, 86, 113, 255) : new Color(26, 43, 60, 255));
        DrawText(Fit($"{(selected ? ">  " : "   ")}{choice.Label}", 1590, 24), 146, rowY + 4, 24,
          enabled ? Color.White : Color.LightGray);
        if (!enabled) DrawText(Fit(choice.Locked!, 1540, 19), 184, rowY + 29, 19, Color.Gold);
      }
    }
    string footer = !finalPage ? $"Confirm for page {session.DialoguePage + 2} of {pages}" :
      options.Count == 0 ? (dialogue.Line.Next is null ? "Confirm to finish" : "Confirm to continue") :
      options.All(o => !o.Enabled) ? "Confirm to finish (no choices available)" :
      $"Up / Down   {session.DialogueSelection + 1} of {options.Count}     Confirm to choose";
    if (session.CanCancelDialogue) footer += "     Back to leave";
    DrawText(Fit(session.DialogueStatus ?? footer, 1650, 23), 126, 956, 23,
      session.DialogueStatus is null ? Color.LightGray : Color.Gold);
    if (session.Debug) DrawText(session.DialogueDebug, 92, 1028, 20, Color.White);
  }

  public void DrawWorld(SandboxSession session) {
    foreach (var placement in session.VisibleDialogue.Where(session.EventNpcVisible).Select(session.EventNpc)) {
      if (placement.Feet is { } feet && session.DialogueIdentity(placement) is { } npc) {
        var sprite = Texture(session.DialoguePath(npc.Sprite));
        if (sprite.Id != 0) {
          float width = (float)sprite.Width / sprite.Height * npc.Height;
          DrawTexturePro(sprite, new(0, 0, (placement.Facing ?? npc.Facing) < 0 ? -sprite.Width : sprite.Width, sprite.Height),
            new(feet.X - width / 2, feet.Y - npc.Height, width, npc.Height), Vector2.Zero, 0, Color.White);
        }
      } else if (placement.Activation == "interact") {
        int x = (int)(placement.Area.X + placement.Area.Width / 2);
        int y = (int)placement.Area.Bottom;
        DrawRectangle(x - 8, y - 66, 16, 66, new Color(27, 44, 63, 255));
        DrawRectangle(x - 25, y - 83, 50, 36, Color.DarkBlue);
        DrawRectangleLines(x - 25, y - 83, 50, 36, Color.SkyBlue);
      }
      if (session.Debug) {
        var a = placement.Area;
        DrawRectangleLinesEx(new(a.X, a.Y, a.Width, a.Height), 2, Color.SkyBlue);
        DrawText(placement.Id, (int)a.X, (int)a.Y - 20, 18, Color.SkyBlue);
      }
    }
    if (session.Dialogue is null && session.DialoguePrompt is { } prompt &&
        session.DialogueCandidate is { } candidate) {
      string label = Fit($"Interact  {prompt}", 720, 22);
      int width = MeasureText(label, 22) + 20;
      int x = (int)(candidate.Area.X + candidate.Area.Width / 2) - width / 2;
      int y = (int)Math.Min(candidate.Area.Y - 36,
        candidate.Feet is { } feet && session.DialogueIdentity(candidate) is { } npc ? feet.Y - npc.Height - 36 : candidate.Area.Y - 36);
      DrawRectangle(x, y, width, 30, new Color(16, 27, 43, 240));
      DrawText(label, x + 10, y + 4, 22, Color.White);
    }
  }

  private static string Fit(string text, int width, int size) {
    if (MeasureText(text, size) <= width) return text;
    int length = text.Length;
    while (length > 0 && MeasureText(text[..length] + "...", size) > width) length--;
    return text[..length] + "...";
  }

  public static int PageCount(string text) => (Wrap(text).Count() + LinesPerPage - 1) / LinesPerPage;

  private Texture2D Texture(string path) {
    if (textures.TryGetValue(path, out var cached)) return cached;
    var texture = WorkbenchImages.Load(path);
    if (texture.Id != 0) SetTextureFilter(texture, TextureFilter.Point);
    return textures[path] = texture;
  }

  private static IEnumerable<string> Wrap(string text) {
    const int columns = 43;
    foreach (string paragraph in text.Split('\n')) {
      string remaining = paragraph;
      while (remaining.Length > columns) {
        int split = remaining.LastIndexOf(' ', columns);
        if (split <= 0) split = columns;
        yield return remaining[..split];
        remaining = remaining[split..].TrimStart();
      }
      yield return remaining;
    }
  }
}
