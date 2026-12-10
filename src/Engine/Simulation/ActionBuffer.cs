namespace KPlat.Engine;

[Flags]
public enum Actions {
  None = 0, Left = 1, Right = 2, Up = 4, Down = 8, Jump = 16, Run = 32,
  Pause = 64, Debug = 128, Reset = 256, Fullscreen = 512, Scene = 1024, Profile = 2048
}

public sealed class ActionBuffer {
  private Actions held;
  private Actions pressed;
  private Actions blocked;

  public (Actions Held, Actions Pressed) Consume() {
    var result = (held & ~blocked, pressed);
    pressed = Actions.None;
    return result;
  }

  public void Sample(Actions down, Actions taps = Actions.None) {
    blocked &= down;
    pressed |= ((down & ~held) | taps) & ~blocked;
    held = down;
  }

  public void SuppressHeld() {
    blocked |= held;
    pressed = Actions.None;
  }
}
