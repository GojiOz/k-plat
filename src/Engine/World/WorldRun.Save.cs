namespace KPlat.Engine;

public sealed record WorldSave(string Node, long Ticks, long TotalTicks, long StartTick, long ScoreBaseline,
  int DeathBaseline, bool InAttempt, string[] Discovered, string[] Unlocked, string[] ClearedNodes, string[] ClearedStages,
  string[] Flags, string[] Claims, OutcomeSave[] Earned, Dictionary<string, int> Counters, Dictionary<string, int> Attempts,
  Dictionary<string, long> FirstClears, VisitSave[] Visits, Dictionary<string, StageRecord> Records, ResultSave? Result);
public sealed record OutcomeSave(string Stage, string Outcome);
public sealed record VisitSave(string Node, string Room, string Entry, int Count);
public sealed record ResultSave(string Stage, string Outcome, long Ticks, long Score, int Deaths);

public sealed partial class WorldRun {
  public WorldSave CaptureSave() => new(Node, Ticks, TotalTicks, StartTick, ScoreBaseline, DeathBaseline, InAttempt,
    [.. discovered.Order()], [.. unlocked.Order()], [.. clearedNodes.Order()], [.. clearedStages.Order()],
    [.. flags.Order()], [.. claims.Order()], earned.Select(e => new OutcomeSave(e.Stage, e.Outcome)).ToArray(),
    new(counters), new(attempts), new(firstClears),
    visits.Select(v => new VisitSave(v.Key.Node, v.Key.Room, v.Key.Entry, v.Value)).ToArray(), new(records),
    Result is { } result ? new(result.Stage, result.Id, result.Ticks, result.Score, result.Deaths) : null);

  public void RestoreSave(WorldSave save, Func<string, string, bool> entryExists, Func<string, bool> validClaim) {
    SaveData.Check(save.Node is not null && Catalog.Nodes.ContainsKey(save.Node) &&
      save.TotalTicks is >= 0 and <= 10000000000L && save.StartTick >= 0 && save.StartTick <= save.TotalTicks &&
      save.Ticks == save.TotalTicks - save.StartTick && save.ScoreBaseline >= 0 && save.DeathBaseline >= 0);
    SaveData.Set(discovered, save.Discovered, Catalog.Nodes.ContainsKey);
    SaveData.Set(unlocked, save.Unlocked, discovered.Contains);
    SaveData.Set(clearedNodes, save.ClearedNodes, Catalog.Nodes.ContainsKey);
    SaveData.Set(clearedStages, save.ClearedStages, Catalog.Stages.ContainsKey);
    SaveData.Set(flags, save.Flags, id => Catalog.Flags?.Contains(id) == true);
    SaveData.Set(claims, save.Claims, validClaim);
    SaveData.Map(counters, save.Counters, (id, count) => Catalog.Counters?.Contains(id) == true && count >= 0);
    SaveData.Map(attempts, save.Attempts, (id, count) => Catalog.Nodes.ContainsKey(id) && count > 0);
    SaveData.Check(attempts.ContainsKey(save.Node));
    SaveData.Map(firstClears, save.FirstClears, (id, tick) => clearedStages.Contains(id) && tick >= 0 && tick <= save.TotalTicks);
    SaveData.Map(records, save.Records, (id, record) => record is not null && firstClears.TryGetValue(id, out long first) &&
      record.FirstClearTick == first && record.BestTicks >= 0 && record.BestTicks <= save.TotalTicks &&
      record.BestScore >= 0 && record.FewestDeaths >= 0);
    SaveData.Check(save.Earned is not null && save.Earned.Length <= SaveData.Limit &&
      save.Visits is not null && save.Visits.Length <= SaveData.Limit);
    earned.Clear();
    foreach (var item in save.Earned)
      SaveData.Check(item is not null && HasOutcome(item.Stage, item.Outcome) && earned.Add((item.Stage, item.Outcome)));
    visits.Clear();
    foreach (var visit in save.Visits)
      SaveData.Check(visit is not null && visit.Node is not null && Catalog.Nodes.ContainsKey(visit.Node) &&
        visit.Room is not null && visit.Entry is not null && entryExists(visit.Room, visit.Entry) && visit.Count > 0 &&
        visits.TryAdd((visit.Node, visit.Room, visit.Entry), visit.Count));
    Node = save.Node;
    Ticks = save.Ticks;
    TotalTicks = save.TotalTicks;
    StartTick = save.StartTick;
    ScoreBaseline = save.ScoreBaseline;
    DeathBaseline = save.DeathBaseline;
    InAttempt = save.InAttempt;
    Result = null;
    if (save.Result is { } result) {
      SaveData.Check(HasOutcome(result.Stage, result.Outcome) && result.Ticks >= 0 &&
        result.Ticks <= TotalTicks && result.Score >= 0 && result.Deaths >= 0);
      Result = (result.Stage, result.Outcome, Catalog.Stages[result.Stage].Outcomes[result.Outcome],
        result.Ticks, result.Score, result.Deaths);
    }
  }

  private bool HasOutcome(string stage, string outcome) => stage is not null && outcome is not null &&
    Catalog.Stages.TryGetValue(stage, out var definition) && definition.Outcomes.ContainsKey(outcome);
}
