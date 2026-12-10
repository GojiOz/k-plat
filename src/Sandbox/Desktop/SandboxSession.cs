using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class SandboxSession {
  public MapVisuals? Map => content.MapVisuals.GetValueOrDefault(sceneId);
  public bool Paused { get; private set; }
  public bool Debug { get; private set; }
  public SceneInstance Scene { get; private set; } = null!;
  public Motor Actor => Scene.Combat?.Player.Motor ?? movementActor!;
  public Box Viewport => zoneCamera.Viewport;
  public Profile Profile => content.Profiles[profileIndex];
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
    .Where(e => e.Area.Overlaps(Actor.Collider) && (e.Facing == 0 || e.Facing == Actor.Facing))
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

  public SandboxSession(SandboxContent content) {
    this.content = content;
    travel = new(content.Rules.Travel);
    sceneIds = content.Scenes.Keys.ToArray();
    sceneId = content.Manifest.Entry;
    SelectProfile(false);
    Restart();
  }

  public void Advance(double elapsed, Actions held, Actions taps) =>
    Advance(elapsed, held, taps, IsWindowFocused());

  internal void Advance(double elapsed, Actions held, Actions taps, bool hasFocus) {
    const Actions gameplayActions = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Jump | Actions.Run |
      Actions.Primary | Actions.Secondary | Actions.Special | Actions.Interact | Actions.Grab | Actions.Context | Actions.Dash | Actions.Traversal |
      Actions.Grapple | Actions.GravityFlip;
    gameplay.Sample(held & gameplayActions, taps & gameplayActions);
    commands.Sample(held & ~gameplayActions, taps & ~gameplayActions);
    Actions pressed = commands.Consume().Pressed;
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
    if (Debug) EditTuning();
    if (Paused) {
      gameplay.SuppressHeld();
      return;
    }
    bool respawn = false;
    bool transitioned = false;
    clock.Advance(elapsed, () => {
      if (respawn || transitioned) return;
      var snapshot = gameplay.ConsumeEdges();
      var outcome = travel.Tick(Scene, Actor, Rules.Movement, snapshot.Held, snapshot.Pressed,
        snapshot.Released, (snap, tick) => {
          Track(snap, tick);
          return Viewport;
        }, TravelDestination);
      if (outcome.Active) ActiveSeconds += FixedStep.Seconds;
      else if (Scene.Combat?.GameOver != true) gameplay.SuppressHeld();
      if (outcome.Died) {
        respawn = true;
        gameplay.SuppressHeld();
      }
      if (outcome.Arrival is { } arrival) {
        ApplyArrival(arrival);
        transitioned = true;
      }
    });
    if (transitioned) { clock.Reset(); return; }
    if (respawn && Scene.Combat is null && Scene.TravelEnabled && !movementRespawnPending) travel.MovementDeath();
    if (respawn && Scene.Combat is null && Scene.Environment is null && Scene.Physical is null &&
        Scene.Definition.Traversal?.Enabled != true && Scene.Arrival is null) Restart();
    else if (respawn && Scene.Combat is null) {
      if (!movementRespawnPending) {
        Scene.Environment?.RequestReset();
        Scene.Physical?.RequestReset();
        movementRespawnPending = true;
      }
      var feet = Scene.Arrival ?? Scene.Definition.Entry;
      if (Scene.Arrival.HasValue && !Scene.SafeArrival(feet, Actor.Size)) {
        Scene.TickVacant(feet, Actor.Size);
        gameplay.SuppressHeld();
        clock.Reset();
        return;
      }
      movementRespawnPending = false;
      movementActor = Scene.Spawn(Actor.Size, feet, content.Traversal(sceneId, Profile));
      if (Scene.Arrival.HasValue) Scene.ConfigureArrival(movementActor, Scene.ArrivalFacing);
      movementCache[sceneId] = movementActor;
      gameplay.SuppressHeld();
      clock.Reset();
      Track(true);
    }
    else if (respawn) clock.Reset();
  }

  private void CancelInput() {
    Actor.Locomotion?.CancelInput();
    Scene.Combat?.CancelInput();
  }

  private void EditTuning() {
    if (IsKeyPressed(KeyboardKey.PageDown)) selection = (selection + 1) % TuningFields.Length;
    if (IsKeyPressed(KeyboardKey.PageUp)) selection = (selection + TuningFields.Length - 1) % TuningFields.Length;
    int direction = (IsKeyPressed(KeyboardKey.Equal) ? 1 : 0) - (IsKeyPressed(KeyboardKey.Minus) ? 1 : 0);
    if (IsKeyPressed(KeyboardKey.Backspace)) {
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

    Rules = content.Effective(sceneId, Profile, patch);
    Track(false);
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

  internal TravelTarget? TravelDestination(string id, bool reentry) {
    if (!content.Definitions.TryGetValue(id, out var definition) || !content.Eligible(id, Profile)) return null;
    CombatSpawn? player = content.CombatRules[id].Enabled ? content.Player(id, Profile) : null;
    if (!sceneCache.TryGetValue(id, out var room) || travel.Lifecycle(definition) == "resetOnReentry") {
      room = new(definition) { TravelEnabled = travel.Enabled(definition) };
      if (player is not null)
        room.EnableCombat(content.Catalog!, content.CombatRules[id], content.Enemies[id], player);
    }
    Vector2 size = player is null ? (profileIndex % 2 == 0 ? new(44, 104) : new(52, 110)) :
      new(player.Spec.Width, player.Spec.Height);
    return new(room, size, player is null ? content.Traversal(id, Profile) : player.Traversal, player);
  }

  private void Track(bool snap, bool tick = false) =>
    zoneCamera.Update(Scene.Definition, Actor, Rules.Camera, zoom, snap, tick);

  private void ApplyArrival(TravelArrival arrival) {
    Scene = arrival.Scene;
    sceneId = Scene.Definition.Id;
    entryId = arrival.Entry;
    movementActor = arrival.Actor;
    sceneCache[sceneId] = Scene;
    if (Scene.Combat is null) movementCache[sceneId] = arrival.Actor;
    profileCache[sceneId] = liveProfiles[sceneId] = profileIndex;
    patch = null;
    zoom = null;
    Rules = content.Effective(sceneId, Profile);
    ActiveSeconds = (Scene.Combat?.TickIndex ?? Scene.Environment?.TickIndex ?? Scene.Physical?.TickIndex ?? 0) * FixedStep.Seconds;
    gameplay.SuppressHeld();
    Track(true);
  }
}
