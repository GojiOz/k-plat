using KPlat.Engine;
using Raylib_cs;

namespace KPlat.Sandbox;

internal sealed class DesktopInput {
  private readonly Dictionary<Actions, KeyboardKey[]> keys;
  private readonly Dictionary<Actions, GamepadButton[]> buttons;
  private readonly Dictionary<Actions, (GamepadAxis Axis, int Direction)[]> axes;
  private readonly InputDefinition definition;
  // Reserved vocabulary for later milestones. No runtime bindings or effects.
  public const string Reserved = "WeaponSwitch";

  public DesktopInput(string path) {
    definition = ContentJson.Read<InputDefinition>(path);
    if (definition.StickThreshold is < 0.05f or > 0.95f || definition.TriggerThreshold is < 0.05f or > 0.95f)
      throw new InvalidDataException($"{path}: thresholds must be in [0.05, 0.95].");
    keys = Map(definition.Keyboard, Parse<KeyboardKey>, path);
    buttons = Map(definition.Buttons, Parse<GamepadButton>, path);
    axes = Map(definition.Axes, value => {
      if (value.Length < 2 || value[^1] is not ('+' or '-'))
        throw new InvalidDataException($"{path}: expected a signed axis, e.g. LeftX+.");
      return (Parse<GamepadAxis>(value[..^1]), value[^1] == '+' ? 1 : -1);
    }, path);
  }

  public string Help(params Actions[] actions) => string.Join("    ", actions.Select(action => {
    var names = keys.GetValueOrDefault(action, []).Select(key => key.ToString())
      .Concat(buttons.GetValueOrDefault(action, []).Select(button => button switch {
        GamepadButton.RightFaceLeft => "Left face",
        GamepadButton.RightFaceUp => "Top face",
        GamepadButton.RightFaceDown => "Bottom face",
        GamepadButton.RightFaceRight => "Right face",
        GamepadButton.LeftThumb => "Left stick click",
        GamepadButton.RightThumb => "Right stick click",
        GamepadButton.MiddleRight => "Start",
        GamepadButton.LeftTrigger1 => "Left bumper",
        GamepadButton.RightTrigger1 => "Right bumper",
        GamepadButton.LeftFaceDown => "D-pad down",
        GamepadButton.LeftFaceLeft => "D-pad left",
        GamepadButton.LeftFaceRight => "D-pad right",
        GamepadButton.LeftFaceUp => "D-pad up",
        _ => button.ToString()
      })).Concat(axes.GetValueOrDefault(action, []).Select(axis =>
        axis.Axis is GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger ? axis.Axis.ToString() :
        axis.Axis.ToString() + (axis.Direction < 0 ? "-" : "+")));
    string binding = string.Join("/", names);
    return $"{action} [{(binding.Length > 0 ? binding : "unbound")}]";
  }));

  private static Dictionary<Actions, T[]> Map<T>(Dictionary<string, string[]> source,
    Func<string, T> convert, string path) {
    if (source is null) throw new InvalidDataException($"{path}: keyboard, buttons and axes are required.");
    try {
      return source.ToDictionary(pair => Parse<Actions>(pair.Key), pair => pair.Value.Select(convert).ToArray());
    } catch (InvalidDataException error) {
      throw new InvalidDataException($"{path}: {error.Message}", error);
    }
  }

  private static T Parse<T>(string name) where T : struct, Enum {
    if (!Enum.GetNames<T>().Contains(name, StringComparer.Ordinal) || !Enum.TryParse(name, out T value) ||
        Convert.ToInt32(value) == 0 && typeof(T) != typeof(GamepadAxis))
      throw new InvalidDataException($"Unknown {typeof(T).Name} binding '{name}'.");
    return value;
  }

  public (Actions Held, Actions Taps) Poll() {
    Actions held = Actions.None;
    Actions taps = Actions.None;
    HashSet<KeyboardKey> queued = [];
    for (int key = Raylib.GetKeyPressed(); key != 0; key = Raylib.GetKeyPressed())
      queued.Add((KeyboardKey)key);
    foreach (var (action, bindings) in keys) {
      if (bindings.Any(key => Raylib.IsKeyDown(key))) held |= action;
      if (bindings.Any(queued.Contains)) taps |= action;
    }
    if (!Raylib.IsGamepadAvailable(0)) return (held, taps);
    foreach (var (action, bindings) in buttons) {
      if (bindings.Any(button => Raylib.IsGamepadButtonDown(0, button))) held |= action;
      if (bindings.Any(button => Raylib.IsGamepadButtonPressed(0, button))) taps |= action;
    }
    foreach (var (action, bindings) in axes) {
      foreach (var (axis, direction) in bindings) {
        float value = Raylib.GetGamepadAxisMovement(0, axis) * direction;
        bool trigger = axis is GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger;
        if (trigger ? (value + 1) / 2 >= definition.TriggerThreshold : value >= definition.StickThreshold)
          held |= action;
      }
    }
    return (held, taps);
  }
}
