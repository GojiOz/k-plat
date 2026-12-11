namespace KPlat.Engine;

[Flags]
public enum Actions : long {
  None = 0, Left = 1, Right = 2, Up = 4, Down = 8, Jump = 16, Run = 32,
  Pause = 64, Debug = 128, Reset = 256, Fullscreen = 512, Scene = 1024, Profile = 2048, Primary = 4096, Secondary = 8192, Special = 16384, Interact = 32768,
  Grab = 65536, Context = 131072, Dash = 262144, Traversal = 524288, Grapple = 1048576, GravityFlip = 2097152, Transform = 4194304, NextForm = 8388608, PreviousWeapon = 16777216, NextWeapon = 33554432, Board = 67108864, NextMember = 134217728, PreviousMember = 268435456, PartyOrder = 536870912, WorldRetry = 1073741824, RpgMenu = 1L << 31, Journal = 1L << 32
}

public sealed class ActionBuffer {
  private Actions held;
  private Actions pressed;
  private Actions released;
  private Actions blocked;

  public (Actions Held, Actions Pressed) Consume() {
    var result = ConsumeEdges();
    return (result.Held, result.Pressed);
  }

  public (Actions Held, Actions Pressed, Actions Released) ConsumeEdges() {
    var result = (held & ~blocked, pressed, released);
    pressed = released = Actions.None;
    return result;
  }

  public void Sample(Actions down, Actions taps = Actions.None) {
    released |= held & ~down & ~blocked;
    blocked &= down;
    pressed |= ((down & ~held) | taps) & ~blocked;
    held = down;
  }

  public void SuppressHeld() {
    blocked |= held;
    pressed = released = Actions.None;
  }
}
