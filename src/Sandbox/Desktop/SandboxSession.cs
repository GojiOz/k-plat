using System.Numerics;
using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class SandboxSession {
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
    sceneIds = Course.Ids.Where(content.Scenes.ContainsKey).ToArray();
    sceneId = content.Manifest.Entry;
    SelectProfile(false);
    Restart();
  }

  public void Advance(double elapsed, Actions held, Actions taps) {
    const Actions gameplayActions = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Jump | Actions.Run |
      Actions.Primary | Actions.Secondary | Actions.Special | Actions.Interact | Actions.Grab | Actions.Context;
    gameplay.Sample(held & gameplayActions, taps & gameplayActions);
    commands.Sample(held & ~gameplayActions, taps & ~gameplayActions);
    Actions pressed = commands.Consume().Pressed;
    bool hasFocus = IsWindowFocused();
    if (hasFocus != focused) {
      focused = hasFocus;
      gameplay.SuppressHeld();
      Scene.Combat?.CancelInput();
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
      Scene.Combat?.CancelInput();
      clock.Reset();
      gameplay.SuppressHeld();
      return;
    }

    if (pressed.HasFlag(Actions.Scene)) {
      Scene.Combat?.CancelInput();
      if (Scene.Physical is not null) profileCache[sceneId] = profileIndex;
      sceneId = sceneIds[(Array.IndexOf(sceneIds, sceneId) + 1) % sceneIds.Length];
      if (profileCache.TryGetValue(sceneId, out int savedProfile)) profileIndex = savedProfile;
      SelectProfile(false);
      patch = null;
      zoom = null;
    }
    if (pressed.HasFlag(Actions.Profile)) {
      Scene.Combat?.CancelInput();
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
      Scene.TickMovement(Actor, Rules.Movement, snapshot.Held, snapshot.Pressed);
      ActiveSeconds += FixedStep.Seconds;
      respawn = Actor.Feet.Y > Scene.Definition.Bounds.Bottom;
      Track(false);
    });
    if (respawn && Scene.Combat is null && Scene.Environment is null && Scene.Physical is null) Restart();
    else if (respawn && Scene.Combat is null) {
      Scene.Environment?.RequestReset();
      Scene.Physical?.RequestReset();
      movementActor = Scene.Spawn(Actor.Size);
      movementCache[sceneId] = movementActor;
      gameplay.SuppressHeld();
      clock.Reset();
      Track(true);
    }
    else if (respawn) clock.Reset();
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
    }
    if (content.CombatRules[sceneId].Enabled) {
      var player = content.Player(sceneId, Profile);
      if (!sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = new(content.Definitions[sceneId]);
        Scene.EnableCombat(content.Catalog!, content.CombatRules[sceneId], content.Enemies[sceneId], player);
        sceneCache.Add(sceneId, Scene);
      } else {
        Scene = cached;
        var combat = Scene.Combat!;
        if (combat.Player.Spec != player.Spec && !combat.SwitchPlayer(player)) {
          profileIndex = Array.FindIndex(content.Profiles, p => p.Actor is not null &&
            content.Catalog!.Actors[p.Actor] == combat.Player.Spec);
          Rules = content.Effective(sceneId, Profile, patch);
        }
      }
    } else {
      bool cachedEnvironment = content.Definitions[sceneId].Environment?.Enabled == true ||
        content.Definitions[sceneId].Physical?.Enabled == true;
      Vector2 size = profileIndex % 2 == 0 ? new(44, 104) : new(52, 110);
      if (cachedEnvironment && sceneCache.TryGetValue(sceneId, out SceneInstance? cached)) {
        Scene = cached;
        if (movementCache.TryGetValue(sceneId, out Motor? previous) && previous.Size != size) Scene.Physical?.Drop(previous);
        movementActor = movementCache.TryGetValue(sceneId, out Motor? motor) &&
          motor.Size == size ? motor : Scene.Spawn(size);
      } else {
        Scene = new(content.Definitions[sceneId]);
        movementActor = Scene.Spawn(size);
        if (cachedEnvironment) sceneCache.Add(sceneId, Scene);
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
    while (content.CombatRules[sceneId].Enabled ? Profile.Actor is null : Profile.CombatOnly)
      profileIndex = (profileIndex + 1) % content.Profiles.Length;
  }

  private void Track(bool snap) {
    Camera.Update(Scene.Definition.Bounds, Actor.Feet - new Vector2(0, 64),
      snap ? 0 : Actor.Velocity.X, CameraSettings, snap);
  }
}
