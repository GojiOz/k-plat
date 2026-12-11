namespace KPlat.Engine;



public sealed partial class EnvironmentScene {
  internal EnvironmentSave CaptureSave() {
    var memory = Remember();
    return new(memory.Keys, [.. memory.SpentKeys.Order()], [.. memory.Unlocked.Order()],
      [.. memory.Rewards.Order()],
      [.. Objects.Where(o => o.Spent && o.Definition.Spec.Kind == "reward").Select(o => o.Definition.Placement.Id)],
      [.. Objects.Where(o => o.RewardPending).Select(o => o.Definition.Placement.Id)],
      [.. Objects.Where(o => o.Engaged && DurableLatch(o))
        .Select(o => o.Definition.Placement.Id)],
      [.. Objects.Where(o => o.Phase == "absent" && DurableBlock(o)).Select(o => o.Definition.Placement.Id)]);
  }

  private static bool DurableBlock(EnvironmentState obj) => obj.Definition.Spec.Kind == "block" &&
    obj.Definition.Spec.Regenerate is null && obj.Definition.Reset == false;

  private static bool DurableLatch(EnvironmentState obj) => !obj.Definition.Reset &&
    (obj.Definition.Spec.Kind == "switch" && obj.Definition.Spec.Mode == "once" ||
      obj.Definition.Spec.Kind == "plate" && obj.Definition.Spec.Mode == "latched");

  internal void RestoreSave(EnvironmentSave save) {
    Dictionary<string, int> balances = new(StringComparer.Ordinal);
    SaveData.Map(balances, save.Keys, (id, count) => count >= 0 &&
      count <= Objects.Count(o => o.Definition.Spec.Kind == "key" && o.Definition.Placement.Key == id) &&
      Objects.Any(o => o.Definition.Spec.Kind == "key" && o.Definition.Placement.Key == id));
    var spent = Validate(save.SpentKeys, o => o.Definition.Spec.Kind == "key");
    foreach (var (id, amount) in balances)
      SaveData.Check(amount <= spent.Count(key => byId[key].Definition.Placement.Key == id));
    var unlocked = Validate(save.Unlocked, o => o.Definition.Spec.Kind == "gate" && o.Definition.Placement.Key is not null);
    var rewards = Validate(save.Rewards, o => o.Definition.Spec.Kind is "block" or "reward");
    var spentRewards = Validate(save.SpentRewardBlocks, o => o.Definition.Spec.Kind == "reward");
    var pending = Validate(save.Pending, o => o.Definition.Placement.Drop.HasValue);
    SaveData.Check(!rewards.Overlaps(pending));
    var latched = Validate(save.Latched, DurableLatch);
    var broken = Validate(save.Broken, DurableBlock);
    Restore(new(balances, spent, unlocked, rewards, pending));
    foreach (string id in pending) byId[id].RewardPending = true;
    foreach (string id in spentRewards) {
      byId[id].Spent = true;
      byId[id].UpdateCollider();
    }
    foreach (string id in latched) byId[id].Engaged = true;
    foreach (string id in broken) {
      byId[id].Phase = "absent";
      byId[id].Hp = 0;
      byId[id].Deadline = int.MaxValue;
      byId[id].UpdateCollider();
    }
    TravelOccupancy([], _ => false);
    foreach (var obj in Objects) {
      bool signal = obj.Definition.Placement.Signal is { } id && signals.Contains(id);
      obj.WasSignal = signal;
      if (obj.Definition.Spec.Kind != "gate") continue;
      obj.Engaged = obj.KeyOpen || signal;
      obj.UpdateCollider();
    }
  }

  private HashSet<string> Validate(string[] ids, Func<EnvironmentState, bool> valid) {
    HashSet<string> result = new(StringComparer.Ordinal);
    SaveData.Set(result, ids, id => byId.TryGetValue(id, out var obj) && valid(obj));
    return result;
  }
}
