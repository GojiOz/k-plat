using System.Numerics;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed partial class SandboxSession {
  public MovementSave CaptureMovement() {
    RequireMovementSave();
    if (movementRespawnPending || patch is not null || zoom is not null)
      throw new InvalidOperationException("Wait for a safe landing and clear debug tuning before saving.");
    return new(sceneId, entryId, Profile.Id, (long)Math.Round(ActiveSeconds / FixedStep.Seconds),
      Actor.CaptureRest(Scene), Camera.Center.X, Camera.Center.Y);
  }

  public void OpenLauncherMenu() {
    if (Event is null) CloseDialogue();
    OpenShop = null;
    JournalOpen = false;
    SuppressModalInput();
  }

  private void RequireMovementSave() {
    if (IsWorkbench) throw new InvalidOperationException("Saving is disabled in test runs.");
    if (!content.SupportsMovementSave())
      throw new InvalidOperationException("This game uses runtime systems beyond the supported movement snapshot.");
  }

  public static SandboxSession RestoreMovement(SandboxContent content, MovementSave state, string policy = "none") {
    var candidate = new SandboxSession(content, policy);
    candidate.RequireMovementSave();
    if (state.Scene != candidate.sceneId || state.Entry != candidate.entryId ||
        state.ActiveTicks is < 0 or > 10_000_000_000L)
      throw new InvalidDataException("Save has an unknown scene, arrival or play time.");
    int profile = Array.FindIndex(content.Profiles, definition => definition.Id == state.Profile);
    if (profile < 0 || !content.Eligible(state.Scene, content.Profiles[profile]))
      throw new InvalidDataException("Save references an unavailable movement profile.");
    candidate.profileIndex = profile;
    candidate.Restart();
    candidate.Actor.RestoreRest(candidate.Scene, state.Motor, candidate.Rules.Movement);
    candidate.Track(true);
    candidate.Camera.RestoreCenter(candidate.Scene.Definition.Bounds, candidate.CameraSettings,
      new Vector2(state.CameraX, state.CameraY));
    candidate.ActiveSeconds = state.ActiveTicks * FixedStep.Seconds;
    return candidate;
  }

  public void SuppressLauncherInput(Actions held) {
    gameplay.Sample(held, Actions.None);
    commands.Sample(held, Actions.None);
    gameplay.SuppressHeld();
    commands.SuppressHeld();
    clock.Reset();
  }
}
