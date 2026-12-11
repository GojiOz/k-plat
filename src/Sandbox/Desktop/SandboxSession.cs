using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public MapVisuals? Map => content.MapVisuals.GetValueOrDefault(sceneId);
  public bool Paused { get; private set; }
  public bool Debug { get; private set; }
  public SceneInstance Scene { get; private set; } = null!;
  public Motor Actor => Scene.Combat?.Player.Motor ?? movementActor!;
  public Motor Controller => Scene.Combat?.Controller.Motor ?? Actor;
  public Box Viewport => zoneCamera.Viewport;
  public CharacterRun? Character => Party?.Active.Character ?? solo;
  public PartyRun? Party { get; private set; }
  public string PartyRuleSource => content.Scenes[sceneId].Rules?.Party is not null ? "scene party policy" : "game party policy";
  public bool PartyHud => Party is not null && content.PartyPolicy(sceneId).ShowHud != false;
  public bool PartySwitch => Party?.Members.Count(m => m.Controllable) > 1 &&
    content.PartyPolicy(sceneId) is not ({ Enabled: false } or { AllowSwitch: false });
  public CharacterSpec PartyIdentity(PartyMember member) => content.Characters!.Characters[member.Character.Id];
  private CharacterRun? solo;
  private LoadoutClaims? partyClaims;
  public Profile Profile => Character is { } run ? content.FormProfile(run.Form) : content.Profiles[profileIndex];
  public bool SelectingCharacter { get; private set; }
  public CharacterSpec? Identity => Character is { } run ? content.Characters!.Characters[run.Id] : null;
  public string? FormArt => Character is { } run ? content.CharacterArt(run.Form) : null;
  public string? SelectedFormName => Character is { } run ? content.Characters!.Forms[run.Selected].Name : null;
  public bool CharacterFlag(Func<CharacterRules, bool?> field) => content.CharacterFlag(sceneId, field);
  public IReadOnlyList<string> Roster => content.Characters?.Roster ?? [];
  public int RosterIndex { get; private set; }
  public string RosterName(int index) => content.Characters!.Characters[Roster[index]].Name;
  public ResolvedRules Rules { get; private set; } = null!;
  public TrackingCamera Camera => zoneCamera.Camera;
  public CameraSettings CameraSettings => zoneCamera.Settings;
  public string ZoomSource => zoom.HasValue ? "session" : zoneCamera.Zone?.Settings?.Zoom is not null
    ? $"zone:{zoneCamera.Zone.Id}" : Rules.Sources["zoom"];
  public string CameraSource(string setting) => setting switch {
    "zoom" => ZoomSource,
    "deadX" when zoneCamera.Zone?.Settings?.DeadX is not null => $"zone:{zoneCamera.Zone.Id}",
    "deadY" when zoneCamera.Zone?.Settings?.DeadY is not null => $"zone:{zoneCamera.Zone.Id}",
    "lookAhead" when zoneCamera.Zone?.Settings?.LookAhead is not null => $"zone:{zoneCamera.Zone.Id}",
    _ => Rules.Sources[setting]
  };
  public SceneExit? ExitPrompt => !Scene.TravelEnabled ? null : Scene.Definition.Markers?.Exits
    .Where(e => e.Area.Overlaps(Controller.Collider) && (e.Facing == 0 || e.Facing == Controller.Facing))
    .OrderByDescending(e => e.Priority).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
  public string TravelDebug => $"{entryId}  visits {travel.Visits(sceneId)}  {travel.Lifecycle(Scene.Definition)} [{travel.LifecycleSource(Scene.Definition)}]  " +
    $"exit {travel.Candidate ?? ExitPrompt?.Id ?? "-"} {travel.Blocked}";
  public string? ExitError => ExitPrompt?.Id == travel.Candidate ? travel.Blocked : null;
  public string TravelStateDebug {
    get {
      var held = Scene.Physical?.Carried;
      var combat = Scene.Combat;
      var pool = travel.State;
      string hp = (combat?.Player.Hp ?? pool?.Hp)?.ToString("0.#") ?? "-";
      string ammo = (combat is null ? pool?.Ammo : combat.Player.Ammo)?.ToString() ?? "-";
      return $"Respawn {combat?.Checkpoint?.Id ?? entryId}  " +
        $"Held {(held is null ? "-" : $"{held.Origin}/{held.Id}#{held.Lifetime}")}  " +
        $"HP {hp}  ammo {ammo}  lives {combat?.Lives ?? pool?.Lives ?? 0}  " +
        $"score {combat?.Score ?? pool?.Score ?? 0}  deaths {combat?.Deaths ?? travel.DormantDeaths}";
    }
  }
  public string CameraDebug => zoneCamera.Zone is { } z
    ? $"Zone {z.Id} {z.Mode} priority {z.Priority}  bounds {CameraBoundsDebug}  scroll {zoneCamera.Progress:F1}"
    : $"Scene camera bounds {CameraBoundsDebug}";
  private string CameraBoundsDebug => $"{zoneCamera.Bounds.X:F0},{zoneCamera.Bounds.Y:F0} " +
    $"{zoneCamera.Bounds.Width:F0}×{zoneCamera.Bounds.Height:F0}";
  private readonly SceneTravel travel;
  private readonly ZoneCamera zoneCamera = new();
  private string entryId = "default";
  private bool movementRespawnPending;
  public double ActiveSeconds { get; private set; }
  public string Selected => TuningFields[selection];
  private static readonly string[] TuningFields =
    ["acceleration", "deceleration", "walkSpeed", "runSpeed", "gravity", "jumpSpeed", "airControl", "zoom"];
  private readonly SandboxContent content;
  private readonly Dictionary<string, SceneInstance> sceneCache = new();
  private readonly string[] sceneIds;
  private readonly Dictionary<string, Motor> movementCache = new();
  private readonly Dictionary<string, int> profileCache = new();
  private readonly Dictionary<string, int> liveProfiles = new();
  private Motor? movementActor;
  private readonly FixedStep clock = new();
  private readonly ActionBuffer gameplay = new();
  private readonly ActionBuffer commands = new();
  private string sceneId;
  private int profileIndex;
  private bool focused = true;
  private TuningPatch? patch;
  private float? zoom;
  private int selection;

  public SandboxSession(SandboxContent content, string savePolicy = "none") : this(content, savePolicy, false) { }

  private SandboxSession(SandboxContent content, string savePolicy, bool restoring) {
    this.content = content;
    SavePolicy = savePolicy;
    travel = new(content.Rules.Travel);
    sceneIds = content.Scenes.Keys.ToArray();
    sceneId = content.Manifest.Entry;
    ResetDialogue();
    if (restoring) return;
    if (content.Characters is { } catalog) {
      SelectingCharacter = catalog.Roster is not null && !content.PartyEnabled;
      StartCharacter(catalog.Protagonist);
    } else {
      SelectProfile(false);
      Restart();
    }
    ResetWorld();
  }

  public void Advance(double elapsed, Actions held, Actions taps) {
    bool windowFocused = IsWindowFocused();
    if (focused && windowFocused && WorldMode == "map" && IsMouseButtonPressed(MouseButton.Left)) {
      var fit = TrackingCamera.Letterbox(GetScreenWidth(), GetScreenHeight());
      var mouse = GetMousePosition();
      if (fit.Width > 0 && fit.Height > 0) {
        float x = (mouse.X - fit.X) * TrackingCamera.Width / fit.Width;
        float y = (mouse.Y - fit.Y) * TrackingCamera.Height / fit.Height;
        SelectWorldPointer(x, y);
        EvaluateSaveTick(null, false);
        if (worldMode == "play") TryEvent(false);
        return;
      }
    }
    Advance(elapsed, held, taps, windowFocused);
  }

  internal void Advance(double elapsed, Actions held, Actions taps, bool hasFocus) {
    const Actions gameplayActions = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Jump | Actions.Run |
      Actions.Primary | Actions.Secondary | Actions.Special | Actions.Interact | Actions.Grab | Actions.Context | Actions.Dash | Actions.Traversal |
      Actions.Grapple | Actions.GravityFlip | Actions.Transform | Actions.NextForm | Actions.PreviousWeapon | Actions.NextWeapon | Actions.Board |
      Actions.NextMember | Actions.PreviousMember | Actions.PartyOrder;
    gameplay.Sample(held & gameplayActions, taps & gameplayActions);
    commands.Sample(held & ~gameplayActions, taps & ~gameplayActions);
    Actions pressed = commands.Consume().Pressed;
    if (pressed.HasFlag(Actions.Reset)) {
      runTicks = 0;
      savedRooms.Clear();
      overlapSaves.Clear();
      SaveStatus = null;
      LastSaveLocation = null;
    }
    if (hasFocus != focused) {
      focused = hasFocus;
      gameplay.SuppressHeld();
      CancelInput();
      commands.SuppressHeld();
      clock.Reset();
      return;
    }
    if (!focused) {
      gameplay.SuppressHeld();
      commands.SuppressHeld();
      return;
    }
    if (pressed.HasFlag(Actions.Debug)) Debug = !Debug;
    if (pressed.HasFlag(Actions.Fullscreen)) ToggleBorderlessWindowed();

    if (pressed.HasFlag(Actions.Reset)) ResetDialogue();
    if (AdvanceDialogue(pressed)) return;
    if (AdvanceEvent(elapsed, pressed)) return;
    if ((JournalOpen || OpenShop is not null) && AdvanceAdventure(pressed)) return;

    if (World is not null && (WorldActive(sceneId) || worldMode != "play" || pressed.HasFlag(Actions.Reset))) {
      if (pressed.HasFlag(Actions.Reset)) {
        sceneId = content.Manifest.Entry;
        if (content.Characters is { } worldCharacters) StartCharacter(worldCharacters.Protagonist);
        else {
          Paused = false;
          patch = null;
          zoom = null;
          SelectProfile(false);
          Restart(true);
          clock.Reset();
        }
        ResetWorld();
        return;
      }
      pressed &= ~(Actions.Scene | Actions.Profile);
      if (AdvanceWorld(pressed)) {
        EvaluateSaveTick(null, false);
        if (worldMode == "play") TryEvent(false);
        return;
      }
    }

    if (content.Characters is { } catalog) {
      if (pressed.HasFlag(Actions.Reset)) {
        SelectingCharacter = catalog.Roster is not null && !content.PartyEnabled;
        RosterIndex = 0;
        StartCharacter(catalog.Protagonist);
        return;
      }
      if (SelectingCharacter) {
        var selection = gameplay.Consume().Pressed;
        if (selection.HasFlag(Actions.NextForm))
          RosterIndex = (RosterIndex + 1) % Roster.Count;
        if (selection.HasFlag(Actions.Transform)) {
          SelectingCharacter = false;
          StartCharacter(Roster[RosterIndex]);
          ResetWorld();
        }
        return;
      }
      pressed &= ~(Actions.Scene | Actions.Profile);
    }

    if (AdvanceRpg(pressed) || AdvanceAdventure(pressed)) return;

    if (pressed.HasFlag(Actions.Pause)) {
      Paused = !Paused;
      CancelInput();
      clock.Reset();
      gameplay.SuppressHeld();
      return;
    }

    if (pressed.HasFlag(Actions.Scene)) {
      CancelInput();
      travel.DebugDepart(Scene);
      entryId = "default";
      if (Scene.Physical is not null || Scene.Definition.Traversal?.Enabled == true) profileCache[sceneId] = profileIndex;
      sceneId = sceneIds[(Array.IndexOf(sceneIds, sceneId) + 1) % sceneIds.Length];
      if (profileCache.TryGetValue(sceneId, out int savedProfile)) profileIndex = savedProfile;
      SelectProfile(false);
      patch = null;
      zoom = null;
    }
    if (pressed.HasFlag(Actions.Profile)) {
      CancelInput();
      SelectProfile(true);
      patch = null;
    }
    if ((pressed & (Actions.Scene | Actions.Profile | Actions.Reset)) != 0) {
      Restart(pressed.HasFlag(Actions.Reset));
      if (pressed.HasFlag(Actions.Scene) && !pressed.HasFlag(Actions.Reset)) travel.DebugResume(Scene);
      return;
    }
    if (Debug && !IsWorkbench) EditTuning();
    if (Paused) {
      gameplay.SuppressHeld();
      return;
    }
    bool respawn = false;
    bool transitioned = false;
    clock.Advance(elapsed, () => {
      if (respawn || transitioned) return;
      LatchEventRoom();
      var snapshot = gameplay.ConsumeEdges();
      var manual = ManualPoint;
      if (manual is not null && (snapshot.Pressed & (Actions.Interact | Actions.Context)) != 0) {
        snapshot = (snapshot.Held, snapshot.Pressed & ~(Actions.Interact | Actions.Context), snapshot.Released);
      } else manual = null;
      if (TryDialogue(manual is null, ref snapshot)) {
        transitioned = true;
        return;
      }
      if (IsWorkbench) WorkbenchTicks++;
      autoEvent = null;
      if (Character is { } run && !movementRespawnPending && !Actor.Beyond(Scene.Definition.Bounds) &&
          Scene.Combat is not ({ Freeze: > 0 } or { GameOver: true } or { RespawnPending: true })) {
        int memberStep = (snapshot.Pressed.HasFlag(Actions.NextMember) ? 1 : 0) -
          (snapshot.Pressed.HasFlag(Actions.PreviousMember) ? 1 : 0);
        if (memberStep != 0 && Party?.Switch(Scene, Actor, memberStep, travel) is { } next) {
          if (Scene.Combat is null) movementCache[sceneId] = movementActor = next;
          Rules = Effective();
          AttachCharacter(content.CharacterTarget(sceneId, Character!.Form));
          Track(true);
          gameplay.SuppressHeld();
          snapshot = default;
          run = Character!;
        }
        if (snapshot.Pressed.HasFlag(Actions.PartyOrder) && content.PartyPolicy(sceneId).Enabled != false) Party?.Order(Scene);
        if (Party is { } party) {
          party.AdvanceLeader();
          partyClaims!.Advance();
        }
        run.Advance(Scene.Combat?.Controller.Motor.Grounded ?? Actor.Grounded);
        Motor old = Actor;
        var replacement = run.TickForm(Scene, old, snapshot.Pressed, id => content.CharacterTarget(sceneId, id));
        if (replacement != old) {
          if (Scene.Combat is null) {
            movementCache[sceneId] = movementActor = replacement;
            travel.ClampDormantHp(content.CharacterTarget(sceneId, run.Form)?.EffectiveHp(run));
          }
          Rules = Effective();
          gameplay.SuppressHeld();
          snapshot = default;
        }
        if (run.PendingReturn) {
          Scene.Combat?.CancelInput();
          Actions allowed = Actions.Jump | Actions.Interact | Actions.Board;
          if (Scene.Physical?.Carrier == Actor) allowed |= Actions.Grab | Actions.Context;
          snapshot = (snapshot.Held & ~Actions.Traversal, snapshot.Pressed & allowed, Actions.None);
        }
      }
      var tuning = Character is { PendingReturn: true } returning
        ? content.FormRules(sceneId, returning.BaseForm).Movement : Rules.Movement;
      var previousScene = Scene;
      long checkpoints = previousScene.Combat?.CheckpointActivations ?? 0;
      var previousSeat = Scene.Vehicles?.Occupied;
      var outcome = travel.Tick(Scene, Actor, tuning, snapshot.Held, snapshot.Pressed,
        snapshot.Released, (snap, tick) => {
          Track(snap, tick);
          return Viewport;
        }, TravelDestination, session: patch, formTarget: id => content.CharacterTarget(sceneId, id));
      if (previousSeat != Scene.Vehicles?.Occupied) gameplay.SuppressHeld();
      if (Scene == previousScene && outcome.Replacement is { } pickupForm) {
        if (Scene.Combat is null) movementCache[sceneId] = movementActor = pickupForm;
        Rules = Effective();
        gameplay.SuppressHeld();
      }
      if (outcome.Active) runTicks++;
      if (outcome.Active && Scene == previousScene) ActiveSeconds += FixedStep.Seconds;
      else if (Scene.Combat?.GameOver != true) gameplay.SuppressHeld();
      if (outcome.Died) {
        Rules = Effective();
        if (Party is not null && Scene.Combat is { GameOver: false })
          AttachCharacter(content.CharacterTarget(sceneId, Character!.Form));
        respawn = true;
        gameplay.SuppressHeld();
      }
      if (Scene != previousScene || worldMode != "play") transitioned = true;
      if (outcome.Active && !outcome.Died) ObserveQuests(Scene, Actor);
      if (outcome.Arrival is { } arrival) {
        ApplyArrival(arrival);
        World?.Visit(sceneId, entryId);
        ObserveQuests(Scene, Actor);
        QueueAuto("entry", entryId);
        transitioned = true;
      }
      if (!outcome.Active || outcome.Died) return;
      if (Scene == previousScene && Scene.Combat is { Checkpoint: { } checkpoint } combat &&
          combat.CheckpointActivations != checkpoints) QueueAuto("checkpoint", checkpoint.Id);
      EvaluateSaveTick(manual, !transitioned);
      if (manual is not null && PendingManualSave is not null) transitioned = true;
      if (manual is null && worldMode == "play" &&
          TryEvent(!transitioned && outcome.UnclaimedInteract, Scene == previousScene &&
            Scene.Combat?.CheckpointActivations != checkpoints ? Scene.Combat?.Checkpoint?.Id : null))
        transitioned = true;
    });
    if (transitioned) { clock.Reset(); return; }
    if (Scene.Combat?.GameOver == true) HandleGameOver();
    if (respawn && Scene.Combat is null && Scene.TravelEnabled && !movementRespawnPending) travel.MovementDeath();
    if (respawn && Scene.Combat is null && Scene.Environment is null && Scene.Physical is null &&
        Scene.Definition.Traversal?.Enabled != true && Scene.Arrival is null) Restart();
    else if (respawn && Scene.Combat is null) {
      if (!movementRespawnPending) {
        Character?.Death();
        Rules = Effective();
        Scene.Environment?.RequestReset();
        Scene.Physical?.RequestReset();
        movementRespawnPending = true;
      }
      var feet = Scene.Arrival ?? Scene.Definition.Entry;
      var target = Character is { } run ? content.CharacterTarget(sceneId, run.Form) : null;
      var size = target?.Size ?? Actor.Size;
      if ((Scene.Arrival.HasValue || Character is not null) && !Scene.SafeArrival(feet, size)) {
        Scene.TickVacant(feet, size);
        gameplay.SuppressHeld();
        clock.Reset();
        return;
      }
      movementRespawnPending = false;
      movementActor = Scene.Spawn(size, feet, target?.Traversal ?? content.Traversal(sceneId, Profile));
      AttachCharacter(target);
      if (Scene.Arrival.HasValue) Scene.ConfigureArrival(movementActor, Scene.ArrivalFacing);
      movementCache[sceneId] = movementActor;
      gameplay.SuppressHeld();
      clock.Reset();
      Track(true);
    }
    else if (respawn) clock.Reset();
  }

  private void CancelInput() {
    Character?.CancelInput();
    Actor.Locomotion?.CancelInput();
    Scene.Combat?.CancelInput();
  }

  private void EditTuning() {
    if (IsKeyPressed(KeyboardKey.PageDown)) selection = (selection + 1) % TuningFields.Length;
    if (IsKeyPressed(KeyboardKey.PageUp)) selection = (selection + TuningFields.Length - 1) % TuningFields.Length;
    int direction = (IsKeyPressed(KeyboardKey.Equal) ? 1 : 0) - (IsKeyPressed(KeyboardKey.Minus) ? 1 : 0);
    AdjustTuning(direction, IsKeyPressed(KeyboardKey.Backspace));
  }

  private void AdjustTuning(int direction, bool reset) {
    if (reset) {
      patch = null;
      zoom = null;
    } else if (direction != 0) {
      Tuning t = Rules.Movement;
      TuningPatch current = patch ?? new();
      patch = Selected switch {
        "acceleration" => current with { Acceleration = Math.Clamp(t.Acceleration + direction * 250, 0, 24000) },
        "deceleration" => current with { Deceleration = Math.Clamp(t.Deceleration + direction * 250, 0, 24000) },
        "walkSpeed" => current with { WalkSpeed = Math.Clamp(t.WalkSpeed + direction * 40, 0, t.RunSpeed) },
        "runSpeed" => current with { RunSpeed = Math.Clamp(t.RunSpeed + direction * 40, t.WalkSpeed, 2400) },
        "gravity" => current with { Gravity = Math.Clamp(t.Gravity + direction * 200, 100, 16000) },
        "jumpSpeed" => current with { JumpSpeed = Math.Clamp(t.JumpSpeed + direction * 40, 0, 2400) },
        "airControl" => current with { AirControl = Math.Clamp(t.AirControl + direction * 0.05f, 0, 1) },
        _ => patch
      };
      if (Selected == "zoom") zoom = Math.Clamp(CameraSettings.Zoom + direction * 0.1f, 0.25f, 4);
    } else {
      return;
    }

    Rules = Effective();
    Track(false);
  }

  private ResolvedRules Effective() => Character is { } run
    ? content.FormRules(sceneId, run.Form, patch) : content.Effective(sceneId, Profile, patch);

  private void AttachCharacter(FormTarget? target) {
    if (Character is not { } run) return;
    BindMember(Scene, Actor, run, target);
    if (Scene.Combat is { } combat)
      combat.CharacterRespawn = () => {
        var spawn = content.CharacterTarget(sceneId, run.Form)!.Combat!;
        return Party is { } party ? PartyRun.Spawn(party.Active, spawn, spawn.Feet) : spawn;
      };
  }

  private void ApplyMemberRules(string sceneId, CharacterRun run) {
    run.Available = content.CharacterFlag(sceneId, r => r.Enabled);
    run.AbilitiesEnabled = content.CharacterFlag(sceneId, r => r.Abilities);
    run.Restrict(content.CharacterRestrictions(sceneId, r => r.BlockedForms),
      content.CharacterRestrictions(sceneId, r => r.BlockedAbilities));
    if (run.Loadout is { } loadout) {
      loadout.Enabled = content.LoadoutEnabled(sceneId);
      loadout.Restrict(content.LoadoutRestrictions(sceneId, r => r.BlockedWeapons),
        content.LoadoutRestrictions(sceneId, r => r.BlockedEquipment),
        content.LoadoutRestrictions(sceneId, r => r.BlockedEffects));
      loadout.ShowHud = content.LoadoutHud(sceneId, r => r.ShowHud);
      loadout.ShowWeapon = content.LoadoutHud(sceneId, r => r.ShowWeapon);
      loadout.ShowEffects = content.LoadoutHud(sceneId, r => r.ShowEffects);
      loadout.ShowEquipment = content.LoadoutHud(sceneId, r => r.ShowEquipment);
      loadout.ShowSelector = content.LoadoutHud(sceneId, r => r.ShowSelector);
    }
    if (run.Rpg is { } progression)
      progression.Enabled = content.RpgEnabled(sceneId, World?.Stage);
  }

  private void BindMember(SceneInstance scene, Motor motor, CharacterRun run, FormTarget? target) {
    ApplyMemberRules(scene.Definition.Id, run);
    scene.BindCharacter(motor, run, target?.Physical, applyRewards: !restoringSave);
    if (run.Rpg is not null && scene.Combat is null) travel.ClampDormantHp(target?.EffectiveHp(run));
  }

  private void CreateIdentities(string id, string? testLeader = null, string? testForm = null) {
    var rpg = content.Rpg is { Available: true } catalog ? new RpgRun(catalog) : null;
    RpgOpen = false;
    solo = content.PartyEnabled ? null : content.CreateCharacter(id, rpg: rpg, testForm: testForm);
    partyClaims = content.PartyEnabled ? new() : null;
    Party = travel.Party = partyClaims is null ? null : content.CreateParty(partyClaims, BindMember, rpg, testLeader, testForm);
  }

  private void StartCharacter(string id) {
    CreateIdentities(id);
    sceneId = content.Manifest.Entry;
    travel.Reset();
    sceneCache.Clear();
    movementCache.Clear();
    liveProfiles.Clear();
    movementRespawnPending = false;
    Paused = false;
    patch = null;
    zoom = null;
    Rules = Effective();
    var target = content.CharacterTarget(sceneId, Character!.Form)!;
    Scene = new(content.Definitions[sceneId]);
    Scene.TravelEnabled = travel.Enabled(Scene.Definition);
    if (target.Combat is { } spawn) {
      if (Party is { } party) spawn = PartyRun.Spawn(party.Active, spawn, spawn.Feet);
      Scene.EnableCombat(content.Catalog!, content.CombatRules[sceneId], content.Enemies[sceneId], spawn);
      Scene.Combat!.SeedCharacterAmmo(Character);
    }
    else movementCache[sceneId] = movementActor = Scene.Spawn(target.Size, Scene.Definition.Entry, target.Traversal);
    sceneCache[sceneId] = Scene;
    entryId = Scene.Definition.Markers?.DefaultEntry ?? "default";
    AttachCharacter(target);
    Party?.Enter(Scene);
    ActiveSeconds = 0;
    gameplay.SuppressHeld();
    clock.Reset();
    Track(true);
  }

  private void Restart(bool fresh = false) {
    movementRespawnPending = false;
    Rules = content.Effective(sceneId, Profile, patch);
    if (fresh) {
      travel.Reset();
      entryId = "default";
      sceneCache.Clear();
      movementCache.Clear();
      profileCache.Clear();
      liveProfiles.Clear();
    }
    if (content.CombatRules[sceneId].Enabled) {
      var player = content.Player(sceneId, Profile);
      if (!sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = new(content.Definitions[sceneId]);
        Scene.TravelEnabled = travel.Enabled(Scene.Definition);
        Scene.EnableCombat(content.Catalog!, content.CombatRules[sceneId], content.Enemies[sceneId], player);
        sceneCache.Add(sceneId, Scene);
        liveProfiles[sceneId] = profileIndex;
      } else {
        Scene = cached;
        var combat = Scene.Combat!;
        if (liveProfiles[sceneId] != profileIndex) {
          if ((combat.Player.Spec != player.Spec || Scene.Definition.Traversal?.Enabled == true) &&
              !combat.SwitchPlayer(player)) {
            profileIndex = liveProfiles[sceneId];
            Rules = content.Effective(sceneId, Profile, patch);
          } else liveProfiles[sceneId] = profileIndex;
        }
      }
    } else {
      bool traversalEnabled = content.Definitions[sceneId].Traversal?.Enabled == true;
      bool cachedEnvironment = content.Definitions[sceneId].Environment?.Enabled == true ||
        content.Definitions[sceneId].Physical?.Enabled == true || traversalEnabled;
      Vector2 size = profileIndex % 2 == 0 ? new(44, 104) : new(52, 110);
      if ((cachedEnvironment || travel.Enabled(content.Definitions[sceneId])) && sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = cached;
        if (traversalEnabled || Scene.TravelEnabled) {
          movementActor = movementCache[sceneId];
          if (liveProfiles[sceneId] != profileIndex) {
            Vector2 feet = movementActor.Feet;
            Box body = new(feet.X - size.X / 2, feet.Y - size.Y, size.X, size.Y);
            if (Scene.Safe(feet, size) && !(Scene.Physical?.Carrier == movementActor &&
                Scene.Physical.Carried!.Motor.Collider.Overlaps(body))) {
              Scene.Physical?.Drop(movementActor, size.X);
              movementActor = Scene.Spawn(size, movementActor.Feet, content.Traversal(sceneId, Profile));
              liveProfiles[sceneId] = profileIndex;
            } else {
              profileIndex = liveProfiles[sceneId];
              Rules = content.Effective(sceneId, Profile, patch);
            }
          }
        } else {
          if (movementCache.TryGetValue(sceneId, out Motor? previous) && previous.Size != size) Scene.Physical?.Drop(previous);
          movementActor = movementCache.TryGetValue(sceneId, out Motor? motor) &&
            motor.Size == size ? motor : Scene.Spawn(size);
        }
      } else {
        Scene = new(content.Definitions[sceneId]);
        Scene.TravelEnabled = travel.Enabled(Scene.Definition);
        movementActor = Scene.Spawn(size, Scene.Definition.Entry, content.Traversal(sceneId, Profile));
        if (cachedEnvironment || Scene.TravelEnabled) sceneCache.Add(sceneId, Scene);
        if (traversalEnabled || Scene.TravelEnabled) liveProfiles[sceneId] = profileIndex;
      }
      if (cachedEnvironment || Scene.TravelEnabled) movementCache[sceneId] = movementActor;
    }
    entryId = Scene.ArrivalId ?? Scene.Definition.Markers?.DefaultEntry ?? "default";
    if (content.Rpg is not null)
      foreach (var member in Party?.Allies(sceneId) ?? [])
        BindMember(Scene, member.Body!.Motor, member.Character, content.CharacterTarget(sceneId, member.Character.Form));
    ActiveSeconds = (Scene.Combat?.TickIndex ?? Scene.Environment?.TickIndex ?? Scene.Physical?.TickIndex ?? 0) * FixedStep.Seconds;
    gameplay.SuppressHeld();
    clock.Reset();
    Track(true);
  }

  private void SelectProfile(bool advance) {
    if (advance) profileIndex = (profileIndex + 1) % content.Profiles.Length;
    while (!content.Eligible(sceneId, Profile))
      profileIndex = (profileIndex + 1) % content.Profiles.Length;
  }

  internal TravelTarget? TravelDestination(string id, bool reentry) =>
    TravelDestination(id, reentry, pendingRebuild.Contains(id));

  private TravelTarget? TravelDestination(string id, bool reentry, bool rebuild) {
    if (!content.Definitions.TryGetValue(id, out var definition)) return null;
    FormTarget? target = null;
    if (Character is { } run) {
      target = content.CharacterTarget(id, run.Form);
      if (target is null || content.CharacterTarget(id, run.BaseForm) is null ||
          run.Form != run.BaseForm && !content.CharacterFlag(id, r => r.Enabled) ||
          content.CharacterRestrictions(id, r => r.BlockedForms).Contains(run.Form)) return null;
    } else if (!content.Eligible(id, Profile)) return null;
    CombatSpawn? player = Character is null
      ? (content.CombatRules[id].Enabled ? content.Player(id, Profile) : null) : target?.Combat;
    if (player is not null && Party is { } party) player = PartyRun.Spawn(party.Active, player, player.Feet);
    if (!sceneCache.TryGetValue(id, out var room) || rebuild || travel.Lifecycle(definition) == "resetOnReentry") {
      room = new(definition) { TravelEnabled = travel.Enabled(definition) };
      if (player is not null)
        room.EnableCombat(content.Catalog!, content.CombatRules[id], content.Enemies[id], player);
      if (savedRooms.TryGetValue(id, out var saved)) room.RestoreSave(saved, content.Enemies.GetValueOrDefault(id) ?? []);
    }
    if (target is not null) return new(room, target.Size, target.Traversal, target.Combat, target.Physical, rebuild);
    Vector2 size = player is null ? (profileIndex % 2 == 0 ? new(44, 104) : new(52, 110)) :
      new(player.Spec.Width, player.Spec.Height);
    return new(room, size, player is null ? content.Traversal(id, Profile) : player.Traversal, player, Rebuilt: rebuild);
  }

  private void Track(bool snap, bool tick = false) =>
    zoneCamera.Update(Scene.Definition, Controller, Rules.Camera, zoom, snap, tick);

  private void ApplyArrival(TravelArrival arrival) {
    if (Character is not null) movementCache.Remove(sceneId);
    overlapScene = null;
    Scene = arrival.Scene;
    sceneId = Scene.Definition.Id;
    pendingRebuild.Remove(sceneId);
    savedRooms.Remove(sceneId);
    entryId = arrival.Entry;
    movementActor = arrival.Actor;
    sceneCache[sceneId] = Scene;
    if (Scene.Combat is null) movementCache[sceneId] = arrival.Actor;
    profileCache[sceneId] = liveProfiles[sceneId] = profileIndex;
    patch = null;
    zoom = null;
    Rules = Effective();
    if (Character is { } run) AttachCharacter(content.CharacterTarget(sceneId, run.Form));
    if (content.Rpg is not null)
      foreach (var member in Party?.Allies(sceneId) ?? [])
        BindMember(Scene, member.Body!.Motor, member.Character, content.CharacterTarget(sceneId, member.Character.Form));
    ActiveSeconds = (Scene.Combat?.TickIndex ?? Scene.Environment?.TickIndex ?? Scene.Physical?.TickIndex ?? 0) * FixedStep.Seconds;
    gameplay.SuppressHeld();
    Track(true);
    EventStatus = null;
    LatchEventRoom(force: true);
    if (!restoringSave) eventArrival = entryId;
  }
}
