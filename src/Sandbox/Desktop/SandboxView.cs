using System.Globalization;
using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class SandboxView : IDisposable {
  private static readonly Color Sky = new(20, 33, 43, 255);
  private static readonly Color Grid = new(34, 53, 62, 255);
  private static readonly Color Ink = new(213, 229, 211, 255);
  private static readonly Color Mint = new(151, 218, 183, 255);
  private static readonly Color Amber = new(248, 181, 109, 255);
  private readonly RenderTexture2D target;
  private readonly Texture2D actorArt;
  private readonly Texture2D tile;
  private readonly Texture2D ledge;
  private readonly Texture2D ramp;
  private readonly SpriteSpec sprite;
  private readonly string[] help;
  private readonly string formHelp;
  private readonly string weaponHelp;
  private readonly string memberHelp;
  private readonly string orderHelp;
  private readonly string worldHelp;
  private readonly string rpgHelp;
  private readonly RpgView rpgView = new();
  private readonly WorldView worldView = new();
  private readonly MapView mapView = new();
  private readonly EnvironmentView environmentView;
  private readonly CombatView? combatView;
  private readonly TraversalView? traversalView;

  public SandboxView(string art, DesktopInput input, Dictionary<string, CombatSprite>? combatSprites, string[] environmentArt, bool traversal, bool exotic) {
    sprite = ContentJson.Read<SpriteSpec>(Path.Combine(art, "sprite.json"));
    if (sprite.Width is < 1 or > 1024 || sprite.Height is < 1 or > 1024 ||
        sprite.FootX < 0 || sprite.FootX > sprite.Width || sprite.FootY < 0 || sprite.FootY > sprite.Height ||
        sprite.Scale is < 0.1f or > 8)
      throw new InvalidDataException($"{art}/sprite.json: invalid frame, anchor or scale.");
    help = [
      input.Help(Actions.Left, Actions.Right, Actions.Down),
      input.Help(Actions.Jump, Actions.Run, Actions.Pause),
      input.Help(Actions.Debug, Actions.Reset, Actions.Scene, Actions.Profile, Actions.Fullscreen)
    ];
    formHelp = input.Help(Actions.NextForm, Actions.Transform)
      .Replace("NextForm", "Next form", StringComparison.Ordinal);
    weaponHelp = input.Help(Actions.PreviousWeapon, Actions.NextWeapon)
      .Replace("PreviousWeapon", "Previous weapon", StringComparison.Ordinal)
      .Replace("NextWeapon", "Next weapon", StringComparison.Ordinal);
    memberHelp = input.Help(Actions.PreviousMember, Actions.NextMember);
    orderHelp = input.Help(Actions.PartyOrder);
    rpgHelp = input.Help(Actions.RpgMenu);
    worldHelp = input.Help(Actions.Debug, Actions.Reset, Actions.WorldRetry, Actions.Fullscreen);
    try {
      if (traversal) traversalView = new(art, input, exotic);
      actorArt = LoadArt(art, "actor.png", sprite.Width * 7, sprite.Height);
      tile = LoadArt(art, "solid.png", 64, 64);
      ledge = LoadArt(art, "one-way.png", 64, 16);
      ramp = LoadArt(art, "slope.png", 64, 64);
      target = LoadRenderTexture(TrackingCamera.Width, TrackingCamera.Height);
      if (!IsRenderTextureValid(target)) throw new InvalidOperationException("Could not create the gameplay canvas.");
      SetTextureFilter(target.Texture, TextureFilter.Point);
      environmentView = new(art, environmentArt, input);
      if (combatSprites is not null) combatView = new(art, combatSprites, input);
    } catch {
      Dispose();
      throw;
    }
  }

  private readonly DialogueView dialogueView = new();

  public void Dispose() {
    dialogueView.Dispose();
    worldView.Dispose();
    rpgView.Dispose();
    mapView.Dispose();
    combatView?.Dispose();
    traversalView?.Dispose();
    environmentView?.Dispose();
    if (target.Id != 0) UnloadRenderTexture(target);
    if (actorArt.Id != 0) UnloadTexture(actorArt);
    if (tile.Id != 0) UnloadTexture(tile);
    if (ledge.Id != 0) UnloadTexture(ledge);
    if (ramp.Id != 0) UnloadTexture(ramp);
  }

  public void Draw(SandboxSession session, Action? worldOverlay = null, Action? canvasOverlay = null) {
    var settings = session.CameraSettings;
    Vector2 center = session.RenderCamera.Center;
    Vector2 half = new(TrackingCamera.Width / (2 * settings.Zoom), TrackingCamera.Height / (2 * settings.Zoom));
    Camera2D camera = new() {
      Offset = new(TrackingCamera.Width / 2, TrackingCamera.Height / 2),
      Target = center,
      Zoom = settings.Zoom
    };

    BeginTextureMode(target);
    ClearBackground(Sky);
    BeginMode2D(camera);
    if (session.Map is { } map) mapView.Draw(map, session, false);
    else {
      DrawGrid(center - half, center + half);
      foreach (Shape shape in session.Scene.Definition.Geometry) DrawShape(shape);
    }
    dialogueView.DrawWorld(session);
    var combat = session.Scene.Combat;
    traversalView?.DrawWorld(session);
    if (session.Character is { } run) {
      foreach (var marker in session.Scene.Definition.Markers?.Unlocks ?? [])
        if (!run.IsClaimed(session.Scene.Definition.Id, marker.Id))
          DrawRectangleLinesEx(Rect(marker.Area), 3, Amber);
      if (run.Loadout is { } loadout)
        foreach (var marker in (session.Scene.Definition.Markers?.LoadoutPickups ?? []).Concat(loadout.Drops(session.Scene.Definition.Id)))
          if (loadout.AvailableAt(session.Scene.Definition.Id, marker.Id, marker.Origin)) {
            DrawRectangleRec(Rect(marker.Area), new Color(33, 121, 128, 210));
            DrawRectangleLinesEx(Rect(marker.Area), 3, Mint);
            DrawText(marker.Pickup[(marker.Pickup.LastIndexOf(':') + 1)..], (int)marker.Area.X, (int)marker.Area.Y - 20, 18, Mint);
          }
      if (run.Effect > 0) DrawCircleLines((int)session.Actor.Center.X, (int)session.Actor.Center.Y,
        session.Actor.Size.Y * 0.7f + run.Effect, Mint);
    }
    if (session.Scene.Definition.Id == "exotic")
      foreach (var sign in ExoticLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Ink);
    if (session.Scene.Definition.Id == "traversal")
      foreach (var sign in TraversalLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Ink);
    if (session.Map is null && combat is null && session.Scene.Environment is null)
      foreach (var sign in Course.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Ink);
    if (combat is null || (session.Scene.Vehicles?.Occupied is null && combat.Player.Alive && !session.Debug &&
        combat.Player.Attack is null && combat.Player.Charge == 0))
      DrawActor(session);
    if (session.Scene.Environment is { } environment) {
      if (session.Scene.Definition.Id == "environment")
        foreach (var sign in EnvironmentLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Ink);
      environmentView.DrawWorld(environment, session.RenderViewport, session.Actor, session.Debug);
    }
    if (session.Scene.Physical is { } physical) {
      if (session.Scene.Definition.Id == "physical")
        foreach (var sign in PhysicalLayout.Signs) DrawText(sign.Text, sign.X, sign.Y, 23, Ink);
      environmentView.DrawPhysicalWorld(physical, session.RenderViewport, session.Debug);
    }
    if (combat is not null) combatView!.DrawWorld(session, combat, traversalView);
    if (session.Map is { } foreground) mapView.Draw(foreground, session, true);
    if (session.Debug) {
      if (session.Map is not null) MapView.DrawWorldDebug(session.Scene.Definition, session.RenderViewport);
      DrawWorldDebug(session);
    }
    worldView.Markers(session);
    if (session.ShowEventFeedback)
      foreach (var panel in session.EventPanels) {
        int x = (int)(panel.Area.X + panel.Area.Width / 2);
        int y = (int)panel.Area.Bottom;
        DrawRectangle(x - 6, y - 56, 12, 56, new Color(27, 44, 63, 255));
        DrawRectangle(x - 20, y - 76, 40, 26, Color.DarkBlue);
        DrawRectangleLines(x - 20, y - 76, 40, 26, Color.Gold);
      }
    foreach (var point in session.SavePoints.Where(p => p.Trigger is "interact" or "overlap")) {
      float x = point.Area.X + point.Area.Width / 2;
      float y = point.Area.Bottom;
      DrawRectangle((int)x - 12, (int)y - 96, 24, 96, new Color(33, 91, 107, 255));
      DrawCircle((int)x, (int)y - 97, 20, Color.SkyBlue);
      DrawText(point.Title, (int)x - MeasureText(point.Title, 21) / 2, (int)y - 145, 21, Color.RayWhite);
    }
    worldOverlay?.Invoke();
    EndMode2D();
    if (session.Event is null && session.ManualPoint is { } pointPrompt && !session.Paused)
      DrawText($"Interact to save at {pointPrompt.Title}", 36, 938, 25, Color.SkyBlue);
    if (session.LastSaveLocation is { } lastSave)
      DrawText($"Last save {lastSave}", 36, 1002, 21, Color.LightGray);
    if (session.SaveStatus is { } saveStatus)
      DrawText(saveStatus, 36, 973, 22, Color.RayWhite);
    if (session.Rules.ShowHud) {
      if (combat is null) DrawHud(session);
      else combatView!.DrawHud(session, combat);
    }
    if (session.Debug) {
      DrawDiagnostics(session);
      if (combat is not null) CombatView.DrawDebug(combat);
      if (session.Map is { } debugMap) MapView.DrawDebug(debugMap, session);
    }
    if (combat is not null) CombatView.DrawStatus(combat);
    if (session.Scene.Environment is { } active) environmentView.DrawOverlay(active, session.Actor, session.Rules.ShowHud, session.Debug, session.Scene.Physical is not null);
    if (session.Scene.Physical is { } activePhysical)
      environmentView.DrawPhysicalOverlay(activePhysical, session.Rules.ShowHud, session.Debug,
        session.Actor.Locomotion is not null && session.Debug ? 275 : 135);
    traversalView?.DrawOverlay(session);
    if (session.Debug && (session.Scene.TravelEnabled || session.Scene.Definition.Markers?.Zones?.Count > 0))
      DrawTravelDiagnostics(session);
    if (!session.Paused && session.Rules.ShowHud && session.ExitPrompt is { } door)
      DrawText(session.ExitError ?? (door.Activation == "interact" ? $"Interact   {door.Id}" : door.Id),
        700, 900, 23, Mint);
    if (session.Debug && session.Scene.Vehicles is { } vehicles) {
      var machine = vehicles.Occupied ?? vehicles.Candidate;
      DrawText($"Controller {session.Scene.Combat?.Controller.Spawn.Id} | {vehicles.Denied ?? "ready"}", 35, 894, 18, Mint);
      if (machine is not null)
        DrawText($"{machine.Origin}/{machine.Definition.Body.Id} lifetime {machine.Lifetime} | " +
          $"seat {machine.Seat} | {machine.Policy.Damage ?? "vehicle"} | " +
          $"{machine.Policy.Renewal ?? "never"} | transfer {machine.Policy.Transferable == true} | " +
          $"support {machine.Motor.Support?.Id ?? "-"}", 35, 918, 18, Mint);
    }
    DrawCharacter(session);
    DrawParty(session);
    rpgView.Draw(session, rpgHelp);
    if (session.Paused) {
      DrawRectangle(774, 466, 372, 112, Sky);
      DrawText("PAUSED", 873, 491, 42, Amber);
      DrawText("Use Pause to resume", 847, 545, 20, Ink);
    }
    worldView.Draw(session);
    if (session.EventFade > 0)
      DrawRectangle(0, 0, 1920, 1080, new Color(0, 0, 0, (int)(255 * session.EventFade)));
    if (session.EventCaption is { } caption) {
      DrawRectangle(80, 906, 1760, 85, new Color(16, 27, 43, 247));
      int size = Math.Min(30, 30 * 1690 / Math.Max(1, MeasureText(caption, 30)));
      DrawText(caption, 110, 929, size, Color.RayWhite);
    }
    if (session.ShowEventFeedback && (session.EventPrompt ?? session.EventStatus) is { } feedback)
      DrawText(feedback, 710, 998, 23, Color.Gold);
    if (session.Debug && session.EventHistory is not null) {
      DrawText(session.EventDebug, 38, 1018, 18, Color.SkyBlue);
      DrawText(session.EventClaims, 38, 1061, 16, Color.SkyBlue);
    }
    dialogueView.Draw(session);
    AdventureView.Draw(session);
    canvasOverlay?.Invoke();
    EndTextureMode();

    Box fit = TrackingCamera.Letterbox(GetScreenWidth(), GetScreenHeight());
    BeginDrawing();
    ClearBackground(Color.Black);
    DrawTexturePro(target.Texture, new(0, 0, TrackingCamera.Width, -TrackingCamera.Height),
      Rect(fit), Vector2.Zero, 0, Color.White);
    EndDrawing();
  }

  private void DrawActor(SandboxSession session) {
    Motor actor = session.Actor;
    if (session.FormArt is { } art) {
      bool flash = session.Scene.Combat?.Player.Flash % 4 >= 2;
      combatView!.DrawForm(art, actor, flash ? Amber : Color.White, facing: actor.Facing);
      return;
    }
    if (traversalView?.DrawPose(actor, session.Scene.Combat?.Player.Flash > 0) == true) return;
    bool moving = Math.Abs(actor.Velocity.X) > 20;
    int cycle = (int)(session.ActiveSeconds * 9) % 2;
    int frame = !actor.Grounded ? (actor.Velocity.Y < 0 ? 5 : 6) :
      moving ? (Math.Abs(actor.Velocity.X) > session.Rules.Movement.WalkSpeed + 8 ? 3 : 1) + cycle : 0;
    float anchor = actor.Facing < 0 ? sprite.Width - sprite.FootX : sprite.FootX;
    DrawTexturePro(actorArt, new(frame * sprite.Width, 0, sprite.Width * actor.Facing, sprite.Height),
      new(actor.Feet.X - anchor * sprite.Scale, actor.Feet.Y - sprite.FootY * sprite.Scale,
        sprite.Width * sprite.Scale, sprite.Height * sprite.Scale), Vector2.Zero, 0, session.Scene.Combat?.Player.Flash > 0 ? Amber : Color.White);
  }

  private void DrawCharacter(SandboxSession session) {
    if (session.Character is not { } run) return;
    if (session.SelectingCharacter) {
      DrawRectangle(0, 0, TrackingCamera.Width, TrackingCamera.Height, new Color(13, 24, 32, 248));
      DrawText("Choose a character", 680, 275, 48, Mint);
      for (int i = 0; i < session.Roster.Count; i++)
        DrawText(session.RosterName(i), 685, 367 + i * 42, 30, i == session.RosterIndex ? Amber : Ink);
      DrawText(formHelp, 685, 410 + session.Roster.Count * 42, 22, Ink);
      return;
    }
    if (!session.Rules.ShowHud && !session.Debug) return;
    var lines = new List<string>();
    bool hud = session.Rules.ShowHud;
    if (session.Debug || hud && session.CharacterFlag(r => r.ShowIdentity))
      lines.Add($"{session.Identity!.Name} / {session.Profile.Name}");
    if (hud && session.CharacterFlag(r => r.ShowSelector) && run.Available) {
      lines.Add($"Selected: {session.SelectedFormName} {(run.IsUnlocked(run.Selected) ? "" : "(locked)")}");
      lines.Add(formHelp);
    }
    bool showResources = session.Debug || hud && session.CharacterFlag(r => r.ShowResources);
    if (showResources) lines.AddRange(run.Resources.PoolStatus.Concat(run.AbilityStatus(session.Debug)));
    if (session.Debug) {
      lines.Add($"Forms {(run.Available ? "enabled" : "disabled")} / abilities {(run.AbilitiesEnabled ? "enabled" : "disabled")}");
      lines.AddRange(run.FormStatus);
      lines.Add(run.TransitionStatus);
      lines.Add($"Last cost {run.Resources.LastPurchase ?? "-"}");
    }
    if ((session.Debug || hud && session.CharacterFlag(r => r.ShowSelector)) &&
        (run.Denied ?? run.Resources.Denied) is { } denied) lines.Add(denied);
    if (!session.Debug && hud && session.CharacterFlag(r => r.ShowSelector) && (run.PendingReturn || run.Remaining > 0))
      lines.Add(run.PendingReturn ? "Returning when clear" : $"Time left {Math.Ceiling(run.Remaining * FixedStep.Seconds):0}s");
    if (run.Loadout is { } loadout && (session.Debug || hud && loadout.Enabled && loadout.ShowHud)) {
      if ((session.Debug || loadout.ShowWeapon) && session.Scene.Combat is { } combat && loadout.Equipped(run.Form) is { } weapon)
        lines.Add($"{weapon}   {loadout.ReserveStatus(run.Form) ?? combat.Player.Ammo?.ToString()}");
      if (session.Debug || loadout.ShowEffects) lines.AddRange(loadout.ActiveEffects);
      if (loadout.Enabled && loadout.ShowEquipment) lines.AddRange(loadout.EquipmentStatus(run.Form));
      if (loadout.Enabled && loadout.ShowSelector && session.Scene.Combat is not null &&
          loadout.Switching(run.Form) && loadout.Compatible(run.Form).Skip(1).Any()) lines.Add(weaponHelp);
      if (session.Debug) {
        lines.Add($"Compatible: {string.Join(", ", loadout.Compatible(run.Form))}");
        lines.Add($"Move: {session.Scene.Combat?.Player.Attack?.Id ?? "-"}");
        var modifier = loadout.Modifiers(run.Form);
        lines.Add($"Modifiers ×{modifier.Speed:0.##} speed  ×{modifier.Acceleration:0.##} accel  ×{modifier.Jump:0.##} jump");
        lines.Add($"×{modifier.Damage:0.##} damage  ×{modifier.Resistance:0.##} incoming damage");
        lines.AddRange(loadout.Diagnostics.Take(12));
        if (loadout.Denied is { } reason) lines.Add(reason);
      }
    }
    if (lines.Count == 0) return;
    var meters = showResources ? run.Resources.MeterValues.ToArray() : [];
    int y = Math.Max(120, 850 - lines.Count * 22 - meters.Length * 11);
    DrawRectangle(1215, y, 685, 18 + lines.Count * 22 + meters.Length * 11, new Color(13, 24, 32, 240));
    if (hud && session.CharacterFlag(r => r.ShowIdentity) && session.Identity?.Portrait is { } portrait)
      combatView!.DrawSprite(portrait, new(1890, y + 56), Color.White);
    if (hud && session.Scene.Combat is not null && run.Loadout is { ShowHud: true, ShowWeapon: true } items &&
        items.Icon(run.Form) is { } icon)
      combatView?.DrawSprite(icon, new(1875, y + 95), Color.White);
    foreach (var line in lines) {
      DrawText(line, 1227, y + 10, 16, Ink);
      y += 22;
    }
    foreach (var meter in meters) {
      DrawRectangle(1227, y + 7, 144, 5, Grid);
      DrawRectangle(1227, y + 7, 144 * meter.Value / meter.Max, 5, Mint);
      y += 11;
    }
  }

  private void DrawParty(SandboxSession session) {
    if (session.Party is not { } party || !session.PartyHud && !session.Debug) return;
    const int x = 1024, top = 884, columnWidth = 430, rowHeight = 38;
    int rows = (party.Members.Count + 1) / 2;
    DrawRectangle(x - 8, top - 8, 876, 48 + rows * rowHeight, new Color(15, 23, 37, 242));
    for (int index = 0; index < party.Members.Count; index++) {
      var member = party.Members[index];
      var identity = session.PartyIdentity(member);
      int left = x + index / rows * columnWidth;
      int y = top + index % rows * rowHeight;
      if (identity.Portrait is { } portrait) combatView?.DrawPortrait(portrait, new(left, y));
      string status = member == party.Active ? (member.Downed ? "downed" : "leader") : $"{member.Status} / {member.Order}";
      DrawText($"{identity.Name}  {member.Character.Form}  HP {member.Hp?.ToString("0.#") ?? "-"}  {status}",
        left + 32, y, 18, Ink);
      if (session.Debug) {
        string detail = $"{member.Id} #{member.Lifetime}  t{member.Ticks}  cd{member.Cooldown}  {member.Navigation}";
        DrawText(detail, left + 32, y + 18, 15, Mint);
      }
    }
    string help = session.PartySwitch ? memberHelp : "";
    if (session.Scene.Combat?.Allies.Any() == true) help += $"    {orderHelp}";
    DrawText(party.Denied ?? help, x, top + rows * rowHeight, 16, Ink);
    var active = party.Active.Character;
    string? equipment = active.Loadout?.Equipped(active.Form);
    string? reserve = active.Loadout?.ReserveStatus(active.Form) ?? party.Active.Ammo?.ToString();
    var summary = (equipment is null ? Enumerable.Empty<string>() : new[] { $"{equipment} {reserve}" })
      .Concat(active.Resources.PoolStatus.Select(pool => pool.Split(" (", 2)[0]));
    DrawText(session.Debug
        ? $"{session.Scene.Combat?.Controller.Spawn.Id ?? party.Active.Id}  /  {party.DefeatPolicy}  /  {session.PartyRuleSource}   {string.Join("   ", summary)}"
        : string.Join("   ", summary),
      x, top + rows * rowHeight + 19, 15, Mint);
  }

  private static void DrawDiagnostics(SandboxSession session) {
    Motor a = session.Actor;
    Tuning t = session.Rules.Movement;
    var c = session.CameraSettings;
    var sources = session.Rules.Sources;
    (string Name, float Value)[] tuning = [
      ("acceleration", t.Acceleration), ("deceleration", t.Deceleration), ("walkSpeed", t.WalkSpeed),
      ("runSpeed", t.RunSpeed), ("gravity", t.Gravity), ("jumpSpeed", t.JumpSpeed), ("airControl", t.AirControl),
      ("holdGravity", t.HoldGravity), ("holdTime", t.HoldTime), ("releaseSpeed", t.ReleaseSpeed),
      ("fallSpeed", t.FallSpeed), ("coyote", t.Coyote), ("buffer", t.Buffer), ("zoom", c.Zoom),
      ("deadX", c.DeadX), ("deadY", c.DeadY), ("lookAhead", c.LookAhead)
    ];
    string[][] ignored = a.IgnoredPlatformIds.Order(StringComparer.Ordinal).Chunk(3).ToArray();
    DrawRectangle(18, 18, 480, 574 + (ignored.Length == 0 ? 0 : 18 * (1 + ignored.Length)), new Color(13, 24, 32, 240));
    DrawText($"{session.Scene.Definition.Id} / {session.Profile.Name}", 34, 32, 24, Mint);
    DrawText($"Velocity {a.Velocity.X:F1}, {a.Velocity.Y:F1}", 34, 65, 19, Ink);
    DrawText($"Grounded {a.Grounded}   Support {a.Support?.Id ?? "-"}", 34, 91, 19, Ink);
    DrawText($"Coyote {a.CoyoteRemaining:F3}s   Buffer {a.BufferRemaining:F3}s", 34, 117, 19, Ink);
    DrawText($"HUD {session.Rules.ShowHud} [{sources["showHud"]}]", 34, 143, 19, Ink);
    for (int i = 0; i < tuning.Length; i++) {
      var (name, value) = tuning[i];
      string source = session.CameraSource(name);
      string line = $"{name}  {value.ToString("0.###", CultureInfo.InvariantCulture)}  [{source}]";
      DrawText(line, 34, 173 + i * 21, 18, session.Selected == name ? Amber : Ink);
    }
    DrawText("PgUp/PgDn select   -/= edit   Backspace restore", 34, 535, 17, Mint);
    DrawText("F3 scene   F4 profile   F2 reset   F1 close", 34, 559, 17, Mint);
    if (ignored.Length == 0) return;
    DrawText("Drop-through surfaces", 34, 584, 16, Mint);
    for (int i = 0; i < ignored.Length; i++)
      DrawText(string.Join("  ", ignored[i]), 34, 602 + i * 18, 15, Ink);
  }

  private static void DrawGrid(Vector2 low, Vector2 high) {
    for (float x = MathF.Floor(low.X / 64) * 64; x <= high.X; x += 64)
      DrawLineV(new(x, low.Y), new(x, high.Y), Grid);
    for (float y = MathF.Floor(low.Y / 64) * 64; y <= high.Y; y += 64)
      DrawLineV(new(low.X, y), new(high.X, y), Grid);
  }

  private void DrawHud(SandboxSession session) {
    DrawRectangle(18, 952, 1884, 109, new Color(13, 24, 32, 235));
    DrawText($"PLATFORMING SANDBOX   /   {session.Profile.Name}", 35, 965, 21, Mint);
    for (int i = 0; i < (session.IsWorkbench ? 2 : help.Length); i++) DrawText(session.WorldControls && i == 2 ? worldHelp : help[i], 35, 992 + i * 20, 17, Ink);
  }

  private void DrawShape(Shape shape) {
    Box bounds = shape.Bounds;
    if (shape.IsSlope) {
      int facing = shape.Surface == Surface.RiseRight ? 1 : -1;
      DrawTexturePro(ramp, new(0, 0, 64 * facing, 64), Rect(bounds), Vector2.Zero, 0, Color.White);
      return;
    }
    var texture = shape.Surface == Surface.OneWay ? ledge : tile;
    for (float y = bounds.Y; y < bounds.Bottom; y += texture.Height)
      for (float x = bounds.X; x < bounds.Right; x += texture.Width) {
        float width = Math.Min(texture.Width, bounds.Right - x);
        float height = Math.Min(texture.Height, bounds.Bottom - y);
        DrawTexturePro(texture, new(0, 0, width, height), new(x, y, width, height), Vector2.Zero, 0, Color.White);
      }
  }

  private static void DrawTravelDiagnostics(SandboxSession session) {
    const int X = 515;
    const int Y = 752;
    DrawRectangle(X, Y, 1370, 128, new Color(13, 24, 32, 245));
    DrawText(session.TravelDebug, X + 15, Y + 11, 18, Mint);
    DrawText(session.TravelStateDebug, X + 15, Y + 36, 17, Ink);
    DrawText(session.CameraDebug, X + 15, Y + 60, 17, Ink);
    var viewport = session.RenderViewport;
    DrawText($"Viewport {viewport.X:F1}, {viewport.Y:F1}  {viewport.Width:F1} × {viewport.Height:F1}",
      X + 15, Y + 84, 17, Ink);
  }

  private static void DrawWorldDebug(SandboxSession session) {
    Motor actor = session.Actor;
    DrawRectangleLinesEx(Rect(actor.Collider), 2, Amber);
    DrawCircleV(actor.Feet, 4, Mint);
    if (actor.SupportNormal != Vector2.Zero) {
      Vector2 contact = actor.LocalPoint(Vector2.Zero);
      DrawLineEx(contact, contact + 52 * actor.SupportNormal, 3, Mint);
    }
    if (actor.Support is Shape support) {
      float leftY = actor.GravitySign < 0 ? support.Bounds.Bottom : support.Floor(support.Bounds.X);
      float rightY = actor.GravitySign < 0 ? support.Bounds.Bottom : support.Floor(support.Bounds.Right);
      DrawLineEx(new(support.Bounds.X, leftY), new(support.Bounds.Right, rightY), 2, Mint);
    }
    var body = actor.Collider;
    if (actor.WallNormal != Vector2.Zero) {
      Vector2 contact = new(actor.WallNormal.X > 0 ? body.X : body.Right, body.Y + body.Height / 2);
      DrawLineEx(contact, contact + actor.WallNormal * 48, 3, Amber);
    }
    if (actor.CeilingNormal != Vector2.Zero)
      DrawLineEx(new(actor.Feet.X, actor.GravitySign < 0 ? body.Bottom : body.Y),
        new(actor.Feet.X, actor.GravitySign < 0 ? body.Bottom - 48 : body.Y + 48), 3, Amber);
    DrawRectangleLinesEx(Rect(session.Scene.Definition.Bounds), 3, Amber);
    var c = session.CameraSettings;
    Vector2 center = session.RenderCamera.Center;
    DrawRectangleLinesEx(new(center.X - c.DeadX / c.Zoom, center.Y - c.DeadY / c.Zoom,
      2 * c.DeadX / c.Zoom, 2 * c.DeadY / c.Zoom), 2, Mint);
  }

  internal static Texture2D LoadArt(string root, string name, int width, int height) {
    string path = Path.Combine(root, name);
    Texture2D texture = WorkbenchImages.Load(path);
    if (texture.Id == 0 || texture.Width != width || texture.Height != height) {
      if (texture.Id != 0) UnloadTexture(texture);
      throw new InvalidDataException($"{path}: expected a readable {width}x{height} image.");
    }
    SetTextureFilter(texture, TextureFilter.Point);
    return texture;
  }

  private static Rectangle Rect(Box box) => new(box.X, box.Y, box.Width, box.Height);
}
