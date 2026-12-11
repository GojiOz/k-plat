using System.Text.Json;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed partial class WorkbenchDesktop {
  private void Detail(IEnumerable<string> lines, int x, int y, int width, int height) {
    var rows = lines.SelectMany(line => Wrap(line, width)).ToArray();
    int count = height / 27;
    if (mouse.X >= x && mouse.X < x + width && mouse.Y >= y && mouse.Y < y + height)
      detailScroll -= Math.Sign(GetMouseWheelMove()) * 3;
    detailScroll = Math.Clamp(detailScroll, 0, Math.Max(0, rows.Length - count));
    for (int i = detailScroll; i < Math.Min(rows.Length, detailScroll + count); i++)
      Write(rows[i], x, y + (i - detailScroll) * 27, 19, Ink, width);
  }

  private void DrawContent() {
    SearchLine("Loaded definitions", records.Length);
    ListRows(records, r => $"{r.Category}  •  {r.Id}", r => { record = r; detailScroll = 0; },
      26, 202, 716, 745, r => r == record);
    if (record is not { } item) return;
    Write($"{item.Category} / {item.Id}", 780, 146, 28, Accent, 1000);
    Write(item.Source, 780, 192, 20, Muted, 1100);
    Button("Copy path", 1710, 132, 174, () => SetClipboardText(item.Source));
    Detail(item.Detail.Split('\n'), 780, 226, 1108, 740);
  }

  private void DrawStart() {
    SearchLine($"{game?.Title ?? "Installed games"}", library.Games.Count);
    string[] sections = ["Games", "Scenes", "Entries", "Controller", "Forms"];
    for (int i = 0; i < sections.Length; i++) {
      string next = sections[i];
      Button(next, 26 + i * 148, 194, 140, () => SelectSection(next), selector == next,
        i == 0 || selection is not null && (next != "Forms" || game?.Content.Characters is not null));
    }
    if (selector == "Games") {
      ListRows(library.Games, g => $"{g.Descriptor.Title}  •  {g.Descriptor.Id}", g => SelectGame(g.Descriptor.Id, library),
        26, 250, 730, 690, g => g.Descriptor.Id == game?.Id);
    }
    Button("Exit to normal launcher", 806, 913, 337, () => OpenNormalLauncher = true);
    if (game is not { } current || selection is not { } start) return;
    var content = current.Content;
    if (selector == "Scenes") {
      ListRows(content.Definitions.Keys, id => id, id => {
        selection = start with { Scene = id, Entry = content.Definitions[id].Markers?.DefaultEntry ?? "default" };
        SelectSection("Entries");
      }, 26, 250, 730, 690, id => start.Scene == id);
    }
    if (selector == "Entries") {
      var markers = content.Definitions.GetValueOrDefault(start.Scene)?.Markers;
      ListRows(markers?.Entries.Keys ?? ["default"], id => id, id => selection = start with { Entry = id },
        26, 250, 730, 690, id => start.Entry == id);
    }
    if (selector == "Controller") {
      if (content.PartyEnabled) {
        ListRows(content.Party!.Members, m => $"{m.Id}  •  {content.Characters!.Characters[m.Character].Name}" +
          (!m.Controllable ? "  •  AI only" : m.Candidate ? "  •  scratch recruitment" : ""),
          m => selection = start with { Member = m.Id, Character = null, Form = null },
          26, 250, 730, 690, m => m.Id == (start.Member ?? content.Party.Leader));
      } else if (content.Characters is { } characters) {
        ListRows(characters.Characters, p => $"{p.Value.Name}  •  {p.Key}", p => selection = start with { Character = p.Key, Form = null },
          26, 250, 730, 690, p => p.Key == (start.Character ?? characters.Protagonist));
      } else {
        ListRows(content.Profiles, p => $"{p.Name}  •  {p.Id}" +
          (!content.Eligible(start.Scene, p) ? "  •  incompatible" : ""),
          p => selection = start with { Profile = p.Id }, 26, 250, 730, 690, p => p.Id == start.Profile);
      }
    }
    string? characterId = content.PartyEnabled ?
      content.Party!.Members.Single(m => m.Id == (start.Member ?? content.Party.Leader)).Character :
      start.Character ?? content.Characters?.Protagonist;
    if (selector == "Forms" && characterId is { } id && content.Characters is { } catalog) {
      ListRows(catalog.Characters[id].Forms, f => $"{catalog.Forms[f].Name}  •  {f}" +
          (content.CharacterTarget(start.Scene, f) is null ? "  •  incompatible" : ""),
        f => selection = start with { Form = f }, 26, 250, 730, 690, f => f == start.Form);
    }
    var scene = content.Definitions[start.Scene];
    string? owner = content.World?.Stages.FirstOrDefault(s => s.Value.Rooms.Contains(start.Scene)).Key;
    string? denial = null;
    if (content.PartyEnabled && content.Party!.Members.First(m => m.Id == (start.Member ?? content.Party.Leader)) is { } member) {
      if (!member.Controllable) denial = $"'{member.Id}' is AI-only.";
      else if (content.PartyPolicy(start.Scene).BlockedMembers?.Contains(member.Id) == true)
        denial = $"'{member.Id}' is restricted in this room.";
    }
    if (start.Profile is { } profile && !content.Eligible(start.Scene, content.Profiles.Single(p => p.Id == profile)))
      denial = $"'{profile}' cannot enter this room.";
    string? form = null;
    if (characterId is { } character && content.Characters is { } definitions) {
      var spec = definitions.Characters[character];
      form = start.Form ?? spec.StartingForm ?? spec.BaseForm;
      if (content.CharacterTarget(start.Scene, form) is null || content.CharacterTarget(start.Scene, spec.BaseForm) is null ||
          form != spec.BaseForm && !content.CharacterFlag(start.Scene, r => r.Enabled) ||
          content.CharacterRestrictions(start.Scene, r => r.BlockedForms).Contains(form))
        denial = $"'{form}' is restricted or incompatible in this room.";
    }
    Write($"{start.Scene} / {start.Entry}", 806, 252, 34, Accent, 1080);
    Write($"Controller  {characterId ?? start.Profile ?? "First compatible profile"}   {form}", 806, 304, 25, Ink, 1080);
    Write($"Stage  {owner ?? "No owning stage"}", 806, 346, 23, Muted, 1080);
    Write($"Scene source  {content.Manifest.Scenes[start.Scene]}", 806, 390, 23, Muted, 1080);
    if (scene.Markers is { } info)
      Write($"{info.Entries.Count} entries  ·  {info.Exits.Count} exits  ·  {scene.Geometry.Count} collision shapes",
        806, 430, 23, Muted, 1080);
    Write("Fresh start bypasses arrival, node and selected form/member acquisition gates.", 806, 496, 22, Ink, 1080);
    Write("Normal rules, travel checks and narrative conditions apply after starting.", 806, 534, 22, Ink, 1080);
    Write(denial ?? "Start checks entry clearance and follower formation.", 806, 586, 23, denial is null ? Muted : Color.Orange, 1080);
    Button("Start fresh test", 806, 641, 300, () => Start(start), enabled: denial is null);
  }

  private void DrawTuning() {
    if (run is not { } session) {
      Write("Start a test to inspect the live controller.", 26, 150, 26, Ink, 1868);
      return;
    }
    var authored = session.AuthoredRules;
    var live = session.Rules;
    var effective = session.WorkbenchMovement;
    bool mounted = session.Scene.Vehicles?.Occupied is not null;
    Write($"{session.SceneId}  /  {session.Character?.Form ?? session.Profile.Id}", 26, 135, 31, Accent, 1100);
    Write("Field                           Authored          Effective         Override / source                  Legal range / units", 26, 185, 21, Muted, 1160);
    var fields = new (string Name, float Original, float Value, float? Override, string Range)[] {
      ("acceleration", authored.Movement.Acceleration, effective.Acceleration, session.WorkbenchPatch?.Acceleration, "0–24000 u/s²"),
      ("deceleration", authored.Movement.Deceleration, effective.Deceleration, session.WorkbenchPatch?.Deceleration, "0–24000 u/s²"),
      ("walkSpeed", authored.Movement.WalkSpeed, effective.WalkSpeed, session.WorkbenchPatch?.WalkSpeed, "0–runSpeed u/s"),
      ("runSpeed", authored.Movement.RunSpeed, effective.RunSpeed, session.WorkbenchPatch?.RunSpeed, "walkSpeed–2400 u/s"),
      ("gravity", authored.Movement.Gravity, effective.Gravity, session.WorkbenchPatch?.Gravity, "100–16000 u/s²"),
      ("jumpSpeed", authored.Movement.JumpSpeed, effective.JumpSpeed, session.WorkbenchPatch?.JumpSpeed, "0–2400 u/s"),
      ("airControl", authored.Movement.AirControl, effective.AirControl, session.WorkbenchPatch?.AirControl, "0–1 ratio"),
      ("zoom", session.AuthoredZoom, session.CameraSettings.Zoom, session.WorkbenchZoom, "0.25–4×")
    };
    for (int i = 0; i < fields.Length; i++) {
      var f = fields[i];
      int y = 224 + i * 59;
      DrawRectangle(26, y, 1125, 48, Surface);
      Write(f.Name, 40, y + 13, 21, Ink, 210);
      string originalSource = f.Name == "zoom"
        ? session.AuthoredZoomSource
        : authored.Sources[f.Name];
      Write($"{f.Original:0.##} / {originalSource}", 240, y + 13, 19, Ink, 145);
      Write($"{f.Value:0.##}", 392, y + 13, 21, Ink, 112);
      string source = f.Name == "zoom" ? session.ZoomSource : live.Sources.GetValueOrDefault(f.Name, "engine");
      if (f.Name != "zoom" && mounted) source = "vehicle";
      else if (f.Name != "zoom" && f.Override is null && f.Value != f.Original && session.Character is not null)
        source += " + runtime";
      Write($"{(f.Override is float value ? value.ToString("0.##") : "—")} / {source}", 532, y + 13, 21, Accent, 225);
      Write(f.Range, 762, y + 13, 21, Muted, 220);
      Button("−", 994, y + 3, 68, () => session.AdjustWorkbench(f.Name, -1), enabled: !mounted || f.Name == "zoom");
      Button("+", 1070, y + 3, 68, () => session.AdjustWorkbench(f.Name, 1), enabled: !mounted || f.Name == "zoom");
    }
    Button("Reset tuning", 26, 719, 235, () => session.AdjustWorkbench("zoom", 0, reset: true));
    Button("Copy movement patch", 270, 719, 295, () => SetClipboardText(JsonSerializer.Serialize(session.WorkbenchPatch ?? new(),
      new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull })));
    Write(mounted ? "Dismount to tune rider movement. Effective movement is the mounted vehicle's profile." :
      "Movement patch uses world units. Zoom stays session-only.", 26, 784, 22, Muted, 1100);
    Write("Live policies and modifiers", 1190, 145, 28, Accent, 700);
    Detail(PolicyLines(session), 1190, 194, 700, 755);
  }

  private void DrawValidation() {
    SearchLine("Content validation", library.Games.Count + library.Errors.Count + legacyValidation.Length);
    Button("Decode all game PNGs", 26, 176, 305, ValidateGameImages);
    Write("Reload re-runs the JSON, Tiled, bindings, references and PNG metadata checks.", 352, 187, 20, Muted, 1510);
    var rows = library.Errors.Select(e => $"Invalid  •  {e}").Concat(library.Games.Select(g =>
      $"Valid definitions  •  {g.Descriptor.Id}  •  {g.Descriptor.Title}  |  " +
      imageValidation.GetValueOrDefault(g.Descriptor.Id, "PNG headers valid")))
      .Concat(legacyValidation);
    Detail(rows.Where(r => r.Contains(query, StringComparison.OrdinalIgnoreCase)), 26, 247, 1860, 725);
  }

  private static IEnumerable<string> PolicyLines(SandboxSession s) {
    foreach (var (name, source) in s.Rules.Sources.OrderBy(pair => pair.Key))
      yield return $"{name}  [{(name is "zoom" or "deadX" or "deadY" or "lookAhead" ? s.CameraSource(name) : source)}]";
    yield return $"Movement {s.WorkbenchMovement}";
    yield return $"Camera {s.CameraSettings}";
    yield return s.CameraDebug;
    yield return s.TravelDebug;
    if (s.WorkbenchWorldContext.Length > 0) yield return s.WorkbenchWorldContext;
    if (s.Scene.Combat is { } combat) {
      yield return $"Combat {combat.Rules}";
      yield return $"Controller {combat.Controller.Policy}";
      foreach (var (key, value) in combat.Controller.Policy.Sources) yield return $"{key}: {value}";
    }
    if (s.Controller.Locomotion is { } locomotion) yield return $"Traversal {locomotion.Settings}";
    if (s.Scene.Physical is { } physical) yield return $"Physical {physical.PlayerSettings.Values}";
    if (s.Scene.Vehicles is { } vehicles) yield return $"Vehicle {(vehicles.Occupied ?? vehicles.Candidate)?.Policy}  {vehicles.Denied}";
    if (s.Party is { } party) yield return $"Party {party.Active.Id}  {s.PartyRuleSource}  {party.Denied}";
    if (s.Character is { } character) {
      if (character.Loadout is { } loadout) {
        yield return $"Weapon {loadout.Equipped(character.Form) ?? "-"}  {loadout.ReserveStatus(character.Form)}";
        yield return $"Equipment {string.Join(", ", loadout.OwnedEquipment)}";
        yield return $"Effects {string.Join(", ", loadout.ActiveEffects)}";
      }
      if (character.Rpg is { } rpg) yield return $"RPG level {rpg.Level}  XP {rpg.Experience}";
      foreach (string ability in character.AbilityStatus(true)) yield return ability;
      foreach (string form in character.FormStatus) yield return form;
      yield return character.Denied ?? character.TransitionStatus;
    }
    if (s.Quests is { } quests && s.Narrative is { } narrative)
      foreach (string id in s.JournalIds)
        yield return $"Quest {id}: {quests.Status(id, narrative, s.World, s.Scene, s.Actor, s.Party)}";
    yield return $"Dialogue {s.DialogueCandidate?.Id ?? "-"}  {s.DialogueStatus}";
    yield return s.EventDebug;
    yield return s.EventClaims;
  }

  private void ReadLegacyValidation() {
    List<string> rows = [];
    foreach (var (flag, file) in LegacyGames.Files) {
      string path = Path.Combine(root, file);
      if (!File.Exists(path)) continue;
      try {
        var content = new SandboxContent(path);
        _ = new DesktopInput(content.InputPath, content.JournalEnabled);
        rows.Add($"Valid legacy  •  {flag}  •  {file}");
      } catch (Exception error) when (Recoverable(error)) {
        rows.Add($"Invalid legacy  •  {flag}  •  {error.Message}");
      }
    }
    legacyValidation = rows.ToArray();
  }

  private void SearchLine(string title, int count) {
    Write(title, 26, 132, 31, Ink, 1080);
    Write($"Filter  {query}  |  {count} total", 1110, 139, 23, Muted, 750);
    Button("Clear", 1755, 126, 130, () => { query = ""; scroll = detailScroll = 0; });
  }

  private void SelectSection(string next) {
    selector = next;
    query = "";
    scroll = 0;
    rowCursor = -1;
  }

  private void ValidateGameImages() {
    int invalid = 0;
    foreach (var entry in library.Games) {
      string id = entry.Descriptor.Id;
      try {
        new WorkbenchGame(library, id).Images.Decode();
        imageValidation[id] = "PNG decode passed";
      } catch (Exception error) when (Recoverable(error)) {
        imageValidation[id] = $"PNG decode failed  •  {error.Message}";
        invalid++;
      }
    }
    status = $"Decoded referenced PNGs for {library.Games.Count - invalid} games. {invalid} failures.";
    failed = invalid != 0;
  }

  private static IEnumerable<string> Wrap(string line, int width) {
    while (MeasureText(line, 19) > width) {
      int limit = Math.Min(line.Length - 1, Math.Max(1, width / 12));
      int split = line.LastIndexOf(' ', limit);
      if (split < limit / 2) split = limit;
      yield return line[..split];
      line = line[split..].TrimStart();
    }
    yield return line;
  }
}
