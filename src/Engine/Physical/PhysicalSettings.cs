namespace KPlat.Engine;

public sealed class PhysicalSettings {
  public PhysicalPolicy Values { get; }
  public IReadOnlyDictionary<string, string> Sources { get; }

  private PhysicalSettings(PhysicalPolicy values, Dictionary<string, string> sources) {
    Values = values;
    Sources = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(sources);
  }

  internal PhysicalSettings WithStrength(float strength) {
    var sources = Sources.ToDictionary();
    sources[nameof(PhysicalPolicy.Strength)] = "RPG";
    return new(Values with { Strength = strength }, sources);
  }

  public static PhysicalSettings Resolve(params PhysicalPolicy?[] layers) {
    var sources = new Dictionary<string, string>(StringComparer.Ordinal);
    PhysicalPolicy values = new(
      Enabled: Read(r => r.Enabled, (bool?)true, nameof(PhysicalPolicy.Enabled)),
      Strength: Read(r => r.Strength, (float?)0f, nameof(PhysicalPolicy.Strength)),
      Range: Read(r => r.Range, (float?)40f, nameof(PhysicalPolicy.Range)),
      Classes: Copy(Read<IReadOnlyList<string>?>(r => r.Classes, null, nameof(PhysicalPolicy.Classes))),
      Ride: Read(r => r.Ride, (bool?)true, nameof(PhysicalPolicy.Ride)),
      Anchor: Read(r => r.Anchor, "overhead", nameof(PhysicalPolicy.Anchor)),
      OffsetX: Read(r => r.OffsetX, (float?)0f, nameof(PhysicalPolicy.OffsetX)),
      OffsetY: Read(r => r.OffsetY, (float?)4f, nameof(PhysicalPolicy.OffsetY)),
      CarrySpeed: Read(r => r.CarrySpeed, (float?)0.8f, nameof(PhysicalPolicy.CarrySpeed)),
      CarryJump: Read(r => r.CarryJump, (float?)0.85f, nameof(PhysicalPolicy.CarryJump)),
      ThrowX: Read(r => r.ThrowX, (float?)780f, nameof(PhysicalPolicy.ThrowX)),
      ThrowY: Read(r => r.ThrowY, (float?)650f, nameof(PhysicalPolicy.ThrowY)),
      Inherit: Read(r => r.Inherit, (float?)0f, nameof(PhysicalPolicy.Inherit)),
      DropOnDamage: Read(r => r.DropOnDamage, (bool?)true, nameof(PhysicalPolicy.DropOnDamage)),
      Push: Read(r => r.Push, (bool?)false, nameof(PhysicalPolicy.Push)),
      Pull: Read(r => r.Pull, (bool?)false, nameof(PhysicalPolicy.Pull)),
      Lift: Read(r => r.Lift, (bool?)false, nameof(PhysicalPolicy.Lift)),
      Rideable: Read(r => r.Rideable, (bool?)false, nameof(PhysicalPolicy.Rideable)),
      Top: Read(r => r.Top, "ride", nameof(PhysicalPolicy.Top)),
      Mass: Read(r => r.Mass, (float?)1f, nameof(PhysicalPolicy.Mass)),
      WeightClass: Read(r => r.WeightClass, "light", nameof(PhysicalPolicy.WeightClass)),
      ThrowDamage: Read(r => r.ThrowDamage, (float?)0f, nameof(PhysicalPolicy.ThrowDamage)),
      SelfDamage: Read(r => r.SelfDamage, (float?)0f, nameof(PhysicalPolicy.SelfDamage)),
      Response: Read(r => r.Response, "stop", nameof(PhysicalPolicy.Response)),
      Reset: Read(r => r.Reset, (bool?)false, nameof(PhysicalPolicy.Reset)),
      Recover: Read(r => r.Recover, (bool?)true, nameof(PhysicalPolicy.Recover)),
      Surfaces: Read(r => r.Surfaces, (bool?)false, nameof(PhysicalPolicy.Surfaces)),
      Plate: Read(r => r.Plate, (bool?)false, nameof(PhysicalPolicy.Plate)),
      BlocksPlatforms: Read(r => r.BlocksPlatforms, (bool?)true, nameof(PhysicalPolicy.BlocksPlatforms)),
      PushSpeed: Read(r => r.PushSpeed, (float?)160f, nameof(PhysicalPolicy.PushSpeed)),
      GripPush: Read(r => r.GripPush, (bool?)false, nameof(PhysicalPolicy.GripPush)),
      Targets: Read(r => r.Targets, "opponents", nameof(PhysicalPolicy.Targets)),
      DamageType: Read(r => r.DamageType, "impact", nameof(PhysicalPolicy.DamageType)),
      Knock: Read(r => r.Knock, (float?)230f, nameof(PhysicalPolicy.Knock)),
      ThrowTicks: Read(r => r.ThrowTicks, (int?)90, nameof(PhysicalPolicy.ThrowTicks)),
      Rearm: Read(r => r.Rearm, (int?)8, nameof(PhysicalPolicy.Rearm)),
      CanPush: Read(r => r.CanPush, (bool?)true, nameof(PhysicalPolicy.CanPush)),
      CanPull: Read(r => r.CanPull, (bool?)true, nameof(PhysicalPolicy.CanPull)),
      CanLift: Read(r => r.CanLift, (bool?)true, nameof(PhysicalPolicy.CanLift)),
      ReleaseStun: Read(r => r.ReleaseStun, (int?)10, nameof(PhysicalPolicy.ReleaseStun)),
      RecoveryTicks: Read(r => r.RecoveryTicks, (int?)90, nameof(PhysicalPolicy.RecoveryTicks)),
      Drop: Read(r => r.Drop, "adjacent", nameof(PhysicalPolicy.Drop)));
    return new(values, sources);

    T Read<T>(Func<PhysicalPolicy, T> get, T fallback, string field) {
      string[] names = layers.Length == 5 ? ["game", "scene", "archetype", "form", "placement"] : ["game", "scene", "archetype", "placement"];
      sources[field] = "engine";
      for (int i = 0; i < layers.Length; i++) {
        if (layers[i] is not { } layer || get(layer) is not { } value) continue;
        Validate(field, value);
        fallback = value;
        sources[field] = names[i];
      }
      return fallback;
    }

  }

  private static IReadOnlyList<string>? Copy(IReadOnlyList<string>? ids) =>
    ids is null ? null : Array.AsReadOnly(ids.ToArray());

  private static void Validate(string name, object value) {
    bool valid = value switch {
      int ticks => ticks is >= 0 and <= 3600,
      float n => float.IsFinite(n) && name switch {
        "CarrySpeed" or "CarryJump" or "Inherit" => n is >= 0 and <= 1,
        "OffsetX" or "OffsetY" => n is >= -512 and <= 512,
        "Range" => n is >= 0 and <= 512,
        "Mass" or "Strength" or "ThrowDamage" or "SelfDamage" => n is >= 0 and <= 10000,
        _ => n is >= 0 and <= 2400
      },
      string s => name switch {
        "Drop" => s is "adjacent" or "inPlace",
        "Anchor" => s is "overhead" or "front",
        "Top" => s is "ride" or "stomp" or "contact",
        "Response" => s is "stop" or "bounce" or "break",
        "Targets" => s is "opponents" or "allies" or "all",
        _ => ValidId(s)
      },
      IReadOnlyList<string> ids => ids.All(ValidId) && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count,
      _ => true
    };
    CombatValidation.Require(valid, $"physical.{name}: invalid value {value}.");
  }

  private static bool ValidId(string id) {
    CombatValidation.Id(id);
    return true;
  }
}
