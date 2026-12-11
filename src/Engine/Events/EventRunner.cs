namespace KPlat.Engine;

public sealed class EventRunner(string id, EventSequence sequence, string? placement) {
  private int index;
  private bool pending;
  public string Id { get; } = id;
  public string? Placement { get; } = placement;
  public EventStep Step => sequence.Steps[index];
  public int Remaining { get; private set; }
  public bool Suspended { get; private set; }
  public bool Finished { get; private set; }
  public bool Succeeded { get; private set; }
  public string? Denial { get; private set; }
  public bool CanCancel => sequence.Cancel;

  public void Resume(string? denial) {
    if (!Suspended || Finished) return;
    Suspended = false;
    Resolve(denial);
  }

  private void Resolve(string? denial, bool alternate = false) {
    Denial = denial ?? Denial;
    if (denial is null && !alternate && Step.Action is EventAction.End or EventAction.Travel) {
      Finished = Succeeded = true;
      return;
    }
    string? target = denial is null && !alternate ? Step.Next : Step.Failure;
    if (target is null) {
      if (denial is not null || alternate || index + 1 == sequence.Steps.Count) {
        Finished = true;
        Denial ??= "The event has no terminal step.";
      } else index++;
      return;
    }
    for (int i = 0; i < sequence.Steps.Count; i++)
      if (sequence.Steps[i].Id == target) {
        index = i;
        return;
      }
    Finished = true;
    Denial = "The event has an unknown branch target.";
  }

  public void Tick(Func<EventStep, EventResult> execute, Action<EventStep, float> interpolate) {
    if (Finished || Suspended) return;
    for (int budget = 0; budget < 128; budget++) {
      if (pending) {
        Remaining--;
        interpolate(Step, 1 - Remaining / (float)Step.Ticks!.Value);
        if (Remaining > 0) return;
        pending = false;
        Resolve(null);
        // Give the last frame of timed presentation its own tick.
        return;
      }
      var result = execute(Step);
      if (result.Suspend && result.Denial is null) {
        Suspended = true;
        return;
      }
      if (result.Denial is null && Step.Ticks is > 0 and var ticks) {
        Remaining = ticks;
        pending = true;
        return;
      }
      Resolve(result.Denial, result.Alternate);
      if (Finished) return;
    }
    Finished = true;
    Denial = "The event exceeded its transition budget.";
  }
}
