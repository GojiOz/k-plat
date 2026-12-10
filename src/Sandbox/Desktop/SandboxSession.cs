using KPlat.Engine;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace KPlat.Sandbox;

internal sealed class SandboxSession {
  public bool Paused { get; private set; }
  public bool Debug { get; private set; }
  public SceneInstance Scene { get; private set; } = null!;
  public Motor Actor { get; private set; } = null!;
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
    sceneId = content.Manifest.Entry;
    Restart();
  }

  public void Advance(double elapsed, Actions held, Actions taps) {
    const Actions gameplayActions = Actions.Left | Actions.Right | Actions.Up | Actions.Down | Actions.Jump | Actions.Run;
    gameplay.Sample(held & gameplayActions, taps & gameplayActions);
    commands.Sample(held & ~gameplayActions, taps & ~gameplayActions);
    Actions pressed = commands.Consume().Pressed;
    bool hasFocus = IsWindowFocused();
    if (hasFocus != focused) {
      focused = hasFocus;
      gameplay.SuppressHeld();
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
      clock.Reset();
      gameplay.SuppressHeld();
      return;
    }

    if (pressed.HasFlag(Actions.Scene)) {
      sceneId = Course.Ids[(Array.IndexOf(Course.Ids.ToArray(), sceneId) + 1) % Course.Ids.Count];
      patch = null;
      zoom = null;
    }
    if (pressed.HasFlag(Actions.Profile)) {
      profileIndex = (profileIndex + 1) % content.Profiles.Length;
      patch = null;
    }
    if ((pressed & (Actions.Scene | Actions.Profile | Actions.Reset)) != 0) {
      Restart();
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
      var snapshot = gameplay.Consume();
      Actor.Tick(Scene, Rules.Movement, snapshot.Held, snapshot.Pressed);
      ActiveSeconds += FixedStep.Seconds;
      respawn = Actor.Feet.Y > Scene.Definition.Bounds.Bottom;
      Camera.Update(Scene.Definition.Bounds, Actor.Feet - new System.Numerics.Vector2(0, 64),
        Actor.Velocity.X, CameraSettings);
    });
    if (respawn) Restart();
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
    Camera.Update(Scene.Definition.Bounds, Actor.Feet - new System.Numerics.Vector2(0, 64),
      Actor.Velocity.X, CameraSettings);
  }

  private void Restart() {
    Rules = content.Effective(sceneId, Profile, patch);
    Scene = new(Course.Build(sceneId));
    Actor = Scene.Spawn(profileIndex % 2 == 0 ? new(44, 104) : new(52, 110));
    ActiveSeconds = 0;
    gameplay.SuppressHeld();
    clock.Reset();
    Camera.Update(Scene.Definition.Bounds, Actor.Feet - new System.Numerics.Vector2(0, 64), 0, CameraSettings, true);
  }
}
