using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public bool RpgOpen { get; private set; }
  public int RpgSelection { get; private set; }
  public string? RpgFeedback { get; private set; }
  private int rpgTarget;

  private PartyMember[] RpgTargets => Party?.Members.Where(m => m.Recruited).ToArray() ?? [];
  private PartyMember? RpgTarget => RpgTargets.ElementAtOrDefault(rpgTarget);
  public CharacterRun? RpgCharacter => RpgTarget?.Character ?? Character;
  public string RpgTargetName => RpgTarget?.Id ?? Character?.Id ?? "";
  public string RpgDerived {
    get {
      if (RpgCharacter is not { } run) return "";
      var tune = run.Tune(content.FormRules(sceneId, run.Form).Movement, run == Character ? patch : null);
      var target = content.CharacterTarget(sceneId, run.Form);
      return $"Walk {tune.WalkSpeed:0}   Run {tune.RunSpeed:0}   Jump {tune.JumpSpeed:0}   Max HP {target?.EffectiveHp(run):0}";
    }
  }
  public string RpgDebug {
    get {
      if (Character is not { Rpg: { } member } run) return "";
      string mappings = string.Join(", ", (member.Catalog.Mappings ?? []).Where(m => member.Rank(m.Rank) >= m.Threshold)
        .Select(m => $"{m.Rank}[{member.Rank(m.Rank)}] {m.Operation} {m.Target}"));
      string denial = member.Denied ?? run.Loadout?.Denied ?? WorldError ?? "";
      return $"{mappings}  {denial}";
    }
  }
  public string RpgHelp => "Left / Right: member    Up / Down: select    Jump: apply    Sheet / Pause: close";
  public IReadOnlyList<(string Label, Func<bool> Apply, string? Icon)> RpgRows {
    get {
      List<(string, Func<bool>, string?)> rows = [];
      if (RpgCharacter is not { Rpg: { } member } run) return rows;
      var catalog = member.Catalog;
      if (catalog.Attributes)
        foreach (var (id, rank) in (catalog.Ranks ?? new Dictionary<string, RpgRank>())
          .OrderBy(p => p.Value.Order).ThenBy(p => p.Key, StringComparer.Ordinal))
          rows.Add(($"{rank.Name} ({rank.Kind})   {member.Rank(id)}/{rank.Max}   Cost {member.Cost(id)}   {Describe(rank.Requires)} {rank.Description}",
            () => member.Allocate(id), null));
      foreach (var (id, move) in (catalog.Learn ?? new Dictionary<string, RpgLearn>()).OrderBy(p => p.Key, StringComparer.Ordinal))
        rows.Add(($"{move.Name}   {(member.Learned(id) ? "Learned" : $"Level {move.Level} / {move.Cost} ability points")}   {Describe(move.Requires)} {move.Prior}",
          () => RpgTarget is not { Downed: true } and not { Parked: true } && member.Learn(run, id), null));
      if (!catalog.Inventory) return rows;
      foreach (var (id, count) in member.Inventory.Counts) {
        var item = catalog.Items![id];
        var body = Party is null ? Scene.Combat?.Player : RpgTarget?.Body;
        bool local = RpgTarget is null || !RpgTarget.Parked && !RpgTarget.Downed;
        if (item.Equipment is { } gear && run.Loadout is { } loadout) {
          var wearer = member.Run.EquipmentOwner(id);
          bool transfer = wearer is not null && wearer != run;
          string action = transfer ? $"Transfer from {wearer!.Id}" : GearStatus(run, loadout, gear);
          rows.Add(($"{item.Name}   {action}   {GearPreview(run, loadout, gear)}",
            () => local && (transfer ? CanTransferFrom(wearer!) && member.Run.TransferEquipment(wearer!, run, id)
              : member.Run.ToggleEquipment(run, id)), content.RpgArt(item.Icon)));
        } else rows.Add(($"{item.Name} x{count}   {item.Description}", () => local && member.Use(run, id, body), content.RpgArt(item.Icon)));
      }
      if (run.Loadout is { } owned)
        foreach (var id in owned.OwnedEquipment)
          rows.Add(($"{id}   {GearStatus(run, owned, id)}", () => LocalEquipment(run, owned, id), null));
      return rows;
    }
  }

  private bool AdvanceRpg(Actions commandsPressed) {
    if (!RpgOpen && (!commandsPressed.HasFlag(Actions.RpgMenu) || Paused ||
        Scene.Combat is { Freeze: > 0 } or { GameOver: true } or { RespawnPending: true } ||
        Character?.Rpg is not { Enabled: true })) return false;
    if (commandsPressed.HasFlag(Actions.RpgMenu) || RpgOpen && commandsPressed.HasFlag(Actions.Pause)) {
      RpgOpen = !RpgOpen;
      RpgFeedback = null;
      RpgSelection = 0;
      rpgTarget = Math.Max(0, Array.IndexOf(RpgTargets, Party?.Active));
      CancelInput();
      gameplay.SuppressHeld();
      commands.SuppressHeld();
      clock.Reset();
      return true;
    }
    var pressed = gameplay.Consume().Pressed;
    int direction = Step(pressed, Actions.Right, Actions.Left);
    int targets = RpgTargets.Length;
    if (targets > 0 && direction != 0) {
      rpgTarget = (rpgTarget + direction + targets) % targets;
      RpgSelection = 0;
      RpgFeedback = null;
      gameplay.SuppressHeld();
      return true;
    }
    var rows = RpgRows;
    RpgSelection = Math.Clamp(RpgSelection + Step(pressed, Actions.Down, Actions.Up), 0, Math.Max(0, rows.Count - 1));
    if (pressed.HasFlag(Actions.Jump) && rows.Count > 0) {
      var run = RpgCharacter!;
      bool eligible = RpgTarget is null || Party?.Eligible(Scene, RpgTarget) == true && !RpgTarget.Parked;
      if (eligible && RpgTarget is { Body: null }) ApplyMemberRules(sceneId, run);
      run.Rpg!.ClearDenial();
      run.Loadout?.ClearDenial();
      bool success = eligible && rows[RpgSelection].Apply();
      if (success) ObserveQuests(Scene, Actor);
      RpgFeedback = success ? "Applied." : run.Rpg?.Denied ?? run.Loadout?.Denied ?? "Action unavailable for this target.";
      Scene.Combat?.RefreshRpg();
      if (Scene.Combat is null)
        travel.ClampDormantHp(content.CharacterTarget(sceneId, Character!.Form)?.EffectiveHp(Character));
    }
    return true;
  }

  private static string Describe(IReadOnlyDictionary<string, int>? requires) => requires is null ? "" :
    "Requires " + string.Join(", ", requires.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key} {p.Value}"));

  private bool CanTransferFrom(CharacterRun wearer) => Party?.Members.Any(m => m.Character == wearer &&
    m.Recruited && !m.Parked && !m.Downed) == true;

  private static string GearPreview(CharacterRun run, LoadoutRun loadout, string gear) {
    var current = loadout.Modifiers(run.Form);
    var next = loadout.Modifiers(run.Form, gear);
    return $"Speed {current.Speed:0.##}x > {next.Speed:0.##}x   Damage {current.Damage:0.##}x > {next.Damage:0.##}x";
  }

  private static string GearStatus(CharacterRun character, LoadoutRun loadout, string gear) =>
    loadout.IsEquipped(gear) ? loadout.CanEquip(character.Form, gear) ? "Equipped (select to remove)" : "Equipped / restricted" :
    loadout.CanEquip(character.Form, gear) ? "Available (select to equip)" : "Restricted";

  private bool LocalEquipment(CharacterRun run, LoadoutRun items, string id) =>
    RpgTarget is not { Parked: true } and not { Downed: true } && items.ToggleEquipment(run.Form, id);

  private string? RpgDenial(ProgressionGrant? grant, SceneInstance scene) =>
    grant?.Rpg is { } reward && Character is { Rpg: { } progression } run
      ? progression.Run.Denial(run, reward, Party, scene) : null;

  private static int Step(Actions pressed, Actions plus, Actions minus) =>
    (pressed.HasFlag(plus) ? 1 : 0) - (pressed.HasFlag(minus) ? 1 : 0);
}
