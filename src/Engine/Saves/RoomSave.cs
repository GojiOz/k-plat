namespace KPlat.Engine;

public sealed record RoomSave(string Scene, EnvironmentSave? Environment, string[] Collected, string[] Rewarded,
  string[] Defeated, string? Checkpoint);

public sealed record EnvironmentSave(Dictionary<string, int> Keys, string[] SpentKeys, string[] Unlocked,
  string[] Rewards, string[] SpentRewardBlocks, string[] Pending, string[] Latched, string[] Broken);
