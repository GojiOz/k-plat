namespace KPlat.Engine;

public sealed partial class CharacterRun {
  private readonly Dictionary<string, FormPolicy> forms;
  private readonly HashSet<string> unlocked;
  private readonly HashSet<(string Scene, string Placement)> claimed;
  private string? startupForm;
  private int startup;
  private string? returnReason;
  private string? downgrade;
  private bool flightContinuing;
  public string Id { get; }
  public string BaseForm { get; }
  public string Form { get; private set; }
  public string Selected { get; private set; }
  public LoadoutRun? Loadout { get; init; }
  public RpgMember? Rpg { get; init; }
  public AbilityResources Resources { get; }
  public int Remaining { get; private set; }
  public int Cooldown { get; private set; }
  public int Effect { get; private set; }
  public string? Denied { get; private set; }
  public bool PendingReturn => returnReason is not null;
  public bool Available { get; set; } = true;
  public bool AbilitiesEnabled { get; set; } = true;
  public bool RetainOnDeath { get; }
  public int? InitialFiniteAmmo { get; }
  private HashSet<string> restrictedForms = [];
  private HashSet<string> restrictedAbilities = [];
  public IEnumerable<string> FormStatus => forms.Keys.Select(f => $"{f} " + (!unlocked.Contains(f) ? "locked" :
    restrictedForms.Contains(f) || !Available && f != BaseForm ? "owned / restricted" : "owned / available"));
  public IEnumerable<string> AbilityStatus(bool all) {
    var form = forms[Form];
    var ids = all ? Resources.AbilityIds : (form.Actions?.Values.AsEnumerable() ?? [])
      .Concat(form.Activation is { } activation ? [activation] : []).Distinct(StringComparer.Ordinal);
    foreach (var id in ids)
      yield return Resources.Status(id) + (Resources.Owned(id)
        ? AbilitiesEnabled && !restrictedAbilities.Contains(id) ? "   owned / available" : "   owned / restricted"
        : "   locked");
  }
  public string TransitionStatus => PendingReturn ? $"Returning: {returnReason}" :
    startupForm is null ? $"Duration {Remaining} / cooldown {Cooldown}" : $"Starting {startupForm} in {startup} ticks";

  public CharacterRun(string id, string baseForm, string startingForm, IEnumerable<FormPolicy> forms,
    IEnumerable<string> unlocked, AbilityResources resources, bool retainOnDeath = false, int? initialFiniteAmmo = null,
    HashSet<(string Scene, string Placement)>? sharedUnlocks = null) {
    claimed = sharedUnlocks ?? [];
    Id = id;
    BaseForm = baseForm;
    Form = Selected = startingForm;
    RetainOnDeath = retainOnDeath;
    InitialFiniteAmmo = initialFiniteAmmo;
    Resources = resources;
    this.forms = forms.ToDictionary(f => f.Id, f => f with {
      From = f.From?.ToArray(), Actions = f.Actions is null ? null : new(f.Actions)
    }, StringComparer.Ordinal);
    this.unlocked = new(unlocked, StringComparer.Ordinal) { baseForm };
    Remaining = this.forms[startingForm].Duration;
  }

  internal Motor ActivatePickup(SceneInstance scene, Motor motor, string requested, FormTarget? target) {
    if (!Available || requested == Form || PendingReturn || Cooldown > 0 || restrictedForms.Contains(requested) ||
        !forms.TryGetValue(requested, out var destination) || destination.Startup != 0 ||
        destination.From is { } from && !from.Contains(Form)) return motor;
    if (target is null || (scene.Combat is null) != (target.Combat is null) ||
        target.Combat is { } combat && target.Size != new System.Numerics.Vector2(combat.Spec.Width, combat.Spec.Height) ||
        !scene.CanChangeForm(motor, target.Size, false, out _, requested)) return motor;
    if (destination.Activation is { } ability &&
        (!CanGrantAbility(ability) || !Resources.TryUse(ability, AbilityAction.Transform))) return motor;
    unlocked.Add(requested);
    Selected = requested;
    return CommitForm(scene, motor, requested, target, destination);
  }

  public void Advance(bool supported) {
    Rpg?.ApplyResources(this);
    if (AbilitiesEnabled) Resources.Tick(supported);
    Loadout?.Configure(Form);
    Loadout?.Advance(supported);
    if (Effect > 0) Effect--;
    if (Cooldown > 0) Cooldown--;
    if (startup > 0) startup--;
    if (Remaining > 0 && --Remaining == 0) ForceReturn("time expired");
  }

  public void CancelInput() {
    startupForm = null;
    startup = 0;
    flightContinuing = false;
  }

  internal bool CanGrantAbility(string id) =>
    AbilitiesEnabled && !restrictedAbilities.Contains(id) && Resources.Contains(id);

  internal bool CanGrantForm(string id) => Available && forms.ContainsKey(id) &&
    !restrictedForms.Contains(id) && !unlocked.Contains(id);

  internal bool CanContinue(AbilityAction action) => !PendingReturn &&
    (forms[Form].Actions?.TryGetValue(action, out var id) != true ||
      AbilitiesEnabled && !restrictedAbilities.Contains(id!) && (Resources.Owned(id!) || Loadout?.Grants(id!) == true));

  internal bool CanUse(AbilityAction action, bool probe = false, bool continuing = false, string? binding = null) {
    if (PendingReturn) return false;
    string? id = binding ?? forms[Form].Actions?.GetValueOrDefault(action);
    if (id is null) return true;
    if (!AbilitiesEnabled || restrictedAbilities.Contains(id!)) return Reject($"Ability '{id}' is restricted here.");
    bool used = Resources.TryUse(id!, action, continuing && flightContinuing, probe, Loadout?.Grants(id!) == true);
    if (action == AbilityAction.Flight && !probe) {
      flightContinuing = used;
      if (!used && continuing && forms[Form].RevertOnDepletion) ForceReturn("flight depleted");
    }
    return used;
  }

  internal void Checkpoint(string scene) {
    if (AbilitiesEnabled) Resources.Checkpoint();
    Loadout?.Checkpoint(scene);
  }

  public void Death() {
    Resources.Death();
    CancelInput();
    if (!RetainOnDeath || PendingReturn) Form = BaseForm;
    Loadout?.Configure(Form);
    Loadout?.Death();
    if (Form == BaseForm) Remaining = 0;
    returnReason = downgrade = null;
    Effect = 0;
  }

  public bool ChangeUnlock(UnlockChange change, string? scene = null, string? placement = null) {
    if (!Available || !Enum.IsDefined(change.Kind) || change.Kind == UnlockKind.Ability && !AbilitiesEnabled) return false;
    if (change.Kind == UnlockKind.Form && (!forms.ContainsKey(change.Id) || change.Id == BaseForm) ||
        change.Kind == UnlockKind.Ability && !Resources.Contains(change.Id)) return false;
    if (scene is not null && placement is not null && !claimed.Add((scene, placement))) return false;
    if (change.Kind == UnlockKind.Ability) Resources.SetOwned(change.Id, change.Grant);
    else if (change.Grant) unlocked.Add(change.Id);
    else {
      unlocked.Remove(change.Id);
      if (change.Id == Form) ForceReturn("form revoked");
    }
    return true;
  }

  internal void CommitWorldUnlock(UnlockChange change) {
    if (change.Kind == UnlockKind.Ability) Resources.SetOwned(change.Id, true);
    else unlocked.Add(change.Id);
  }

  internal bool Damage(bool oneHitOrLethal) {
    CancelInput();
    string policy = forms[Form].Damage;
    if (Form == BaseForm || PendingReturn || policy == "normal") return false;
    ForceReturn("form lost on damage");
    if (forms[Form].Downgrade is { } target && unlocked.Contains(target) && !restrictedForms.Contains(target))
      downgrade = target;
    return policy == "absorb" && !oneHitOrLethal;
  }

  public bool EffectiveAbility(string id) => Available && AbilitiesEnabled && !PendingReturn &&
    !restrictedAbilities.Contains(id) && forms[Form].Actions?.ContainsValue(id) == true &&
    (Resources.Owned(id) || Loadout?.Grants(id) == true);

  private void ForceReturn(string reason) {
    if (Form == BaseForm) return;
    returnReason = reason;
    downgrade = null;
    CancelInput();
  }

  internal bool HasBinding(AbilityAction action) => forms[Form].Actions?.ContainsKey(action) == true;

  public Tuning Tune(Tuning tuning, TuningPatch? session = null) {
    if (Rpg is not { Enabled: true } rpg)
      return Loadout?.Tune(Form, tuning, session) ?? tuning;
    var adjusted = Loadout?.Tune(Form, tuning) ?? tuning;
    float run = session?.RunSpeed ?? rpg.Resolve("run", adjusted.RunSpeed, 0, 2400);
    float walk = session?.WalkSpeed ?? rpg.Resolve("walk", adjusted.WalkSpeed, 0, 2400);
    return adjusted with { RunSpeed = run, WalkSpeed = Math.Min(walk, run),
      Acceleration = session?.Acceleration ?? adjusted.Acceleration,
      JumpSpeed = session?.JumpSpeed ?? rpg.Resolve("jump", adjusted.JumpSpeed, 0, 2400) };
  }

  public bool IsUnlocked(string form) => unlocked.Contains(form);

  public bool IsClaimed(string scene, string marker) => claimed.Contains((scene, marker));

  public void Restrict(IEnumerable<string> forms, IEnumerable<string> abilities) {
    restrictedForms = new(forms, StringComparer.Ordinal);
    restrictedAbilities = new(abilities, StringComparer.Ordinal);
    if (restrictedForms.Contains(Form)) ForceReturn("form restricted");
  }

  public void SelectNext() {
    string[] order = forms.Keys.ToArray();
    Selected = order[(Array.IndexOf(order, Selected) + 1) % order.Length];
  }

  public Motor TickForm(SceneInstance scene, Motor motor, Actions pressed, Func<string, FormTarget?> resolve) {
    if (!Available && Form != BaseForm) ForceReturn("forms disabled");
    if (downgrade is { } lower && (!unlocked.Contains(lower) || restrictedForms.Contains(lower))) downgrade = null;
    if (!Available && !PendingReturn) return motor;
    if (pressed.HasFlag(Actions.NextForm)) SelectNext();
    bool forced = PendingReturn;
    string? requested = forced ? downgrade ?? BaseForm : startupForm;
    if (!forced && pressed.HasFlag(Actions.Transform)) {
      if (startupForm is not null) {
        CancelInput();
        return motor;
      }
      requested = Selected == Form ? BaseForm : Selected;
    }
    if (requested is null || requested == Form || startup > 0) return motor;
    FormPolicy destination = forms[requested];
    if (!forced && (Cooldown > 0 || !unlocked.Contains(requested) || restrictedForms.Contains(requested) ||
        destination.From is { } from && !from.Contains(Form) ||
        requested == BaseForm && !forms[Form].ManualReturn)) {
      CancelInput();
      Reject("Locked form, disallowed transition or cooldown.");
      return motor;
    }
    var target = resolve(requested);
    string reason = "Destination form is unavailable.";
    if (target is null || (scene.Combat is null) != (target.Combat is null) ||
        target.Combat is { } combat && target.Size != new System.Numerics.Vector2(combat.Spec.Width, combat.Spec.Height) ||
        !scene.CanChangeForm(motor, target.Size, forced, out reason, requested)) {
      CancelInput();
      Reject(reason);
      return motor;
    }
    if (!forced && destination.Activation is { } ability &&
        (!AbilitiesEnabled || restrictedAbilities.Contains(ability) || !Resources.TryUse(ability, AbilityAction.Transform, probe: true))) {
      CancelInput();
      Reject(!AbilitiesEnabled || restrictedAbilities.Contains(ability) ? $"Ability '{ability}' is restricted here." : Resources.Denied!);
      return motor;
    }
    if (!forced && startupForm is null && destination.Startup > 0) {
      startupForm = requested;
      startup = destination.Startup;
      return motor;
    }
    if (!forced && destination.Activation is { } purchase) Resources.TryUse(purchase, AbilityAction.Transform);
    return CommitForm(scene, motor, requested, target, destination);
  }

  private Motor CommitForm(SceneInstance scene, Motor motor, string requested, FormTarget target, FormPolicy destination) {
    var replacement = scene.ChangeForm(motor, target, destination);
    Form = requested;
    Loadout?.Configure(Form);
    CancelInput();
    returnReason = downgrade = null;
    Denied = null;
    Cooldown = Math.Max(Cooldown, destination.Cooldown + 1);
    Remaining = destination.Duration;
    Effect = destination.Effect;
    return replacement;
  }

  private bool Reject(string reason) {
    Denied = reason;
    return false;
  }
}
