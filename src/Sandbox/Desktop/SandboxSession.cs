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
  public Box Viewport {
    get {
      Vector2 half = new(TrackingCamera.Width / (2 * CameraSettings.Zoom), TrackingCamera.Height / (2 * CameraSettings.Zoom));
      return new(Camera.Center.X - half.X, Camera.Center.Y - half.Y, 2 * half.X, 2 * half.Y);
    }
  }
  public Profile Profile => content.Profiles[profileIndex];
  public ResolvedRules Rules { get; private set; } = null!;
  public TrackingCamera Camera { get; } = new();
  public CameraSettings CameraSettings => Rules.Camera with { Zoom = zoom ?? Rules.Camera.Zoom };
  public string ZoomSource => zoom.HasValue ? "session" : Rules.Sources["zoom"];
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
    sceneIds = content.Scenes.Keys.ToArray();
    sceneId = content.Manifest.Entry;
    SelectProfile(false);
    Restart();
  }

  public void Advance(double elapsed, Actions held, Actions taps) {
    const Actions gameplayActions = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Jump | Actions.Run |
      Actions.Primary | Actions.Secondary | Actions.Special | Actions.Interact | Actions.Grab | Actions.Context | Actions.Dash | Actions.Traversal |
      Actions.Grapple | Actions.GravityFlip;
    gameplay.Sample(held & gameplayActions, taps & gameplayActions);
    commands.Sample(held & ~gameplayActions, taps & ~gameplayActions);
    Actions pressed = commands.Consume().Pressed;
    bool hasFocus = IsWindowFocused();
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
      return;
    }
    if (Debug) EditTuning();
    if (Paused) {
      gameplay.SuppressHeld();
      return;
    }
    bool respawn = false;
    clock.Advance(elapsed, () => {
      if (respawn) return;
      var snapshot = gameplay.ConsumeEdges();
      if (Scene.Combat is { } combat) {
        int before = combat.Deaths;
        int previousTick = combat.TickIndex;
        combat.Tick(Rules.Movement, snapshot.Held, snapshot.Pressed, () => {
          Track(combat.Deaths != before);
          return Viewport;
        }, snapshot.Released);
        if (combat.TickIndex != previousTick) ActiveSeconds += FixedStep.Seconds;
        else if (combat.Freeze > 0 || !combat.GameOver) gameplay.SuppressHeld();
        if (combat.Deaths != before) {
          respawn = true;
          gameplay.SuppressHeld();
        }
        return;
      }
      Scene.TickMovement(Actor, Rules.Movement, snapshot.Held, snapshot.Pressed, snapshot.Released);
      ActiveSeconds += FixedStep.Seconds;
      respawn = Actor.Beyond(Scene.Definition.Bounds);
      Track(false);
    });
    if (respawn && Scene.Combat is null && Scene.Environment is null && Scene.Physical is null &&
        Scene.Definition.Traversal?.Enabled != true) Restart();
    else if (respawn && Scene.Combat is null) {
      Scene.Environment?.RequestReset();
      Scene.Physical?.RequestReset();
      movementActor = Scene.Spawn(Actor.Size, Scene.Definition.Entry, content.Traversal(sceneId, Profile));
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
    Rules = content.Effective(sceneId, Profile, patch);
    if (fresh) {
      sceneCache.Clear();
      movementCache.Clear();
      profileCache.Clear();
      liveProfiles.Clear();
    }
    if (content.CombatRules[sceneId].Enabled) {
      var player = content.Player(sceneId, Profile);
      if (!sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = new(content.Definitions[sceneId]);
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
      if (cachedEnvironment && sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = cached;
        if (traversalEnabled) {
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
        movementActor = Scene.Spawn(size, Scene.Definition.Entry, content.Traversal(sceneId, Profile));
        if (cachedEnvironment) sceneCache.Add(sceneId, Scene);
        if (traversalEnabled) liveProfiles[sceneId] = profileIndex;
      }
      if (cachedEnvironment) movementCache[sceneId] = movementActor;
    }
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

  private void Track(bool snap) {
    Vector2 target = Actor.Locomotion?.Exotic.BlocksPhysical == true ? Actor.Center : Actor.Feet - new Vector2(0, 64);
    Camera.Update(Scene.Definition.Bounds, target,
      snap ? 0 : Actor.Velocity.X, CameraSettings, snap);
  }
}
