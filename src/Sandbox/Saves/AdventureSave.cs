using System.Text.Json.Serialization;
using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record AdventureSave(string Scene, string Point, string Entry, string Profile, long ActiveTicks,
  CharacterSave? Character, PartySave? Party, RpgRunSave? Rpg, WorldSave? World, TravelSave Travel,
  ControlledState? Player, ResourceSave? LocalResources, RoomSave[] Rooms, string[] PendingRebuild, string? MapRegion,
  [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeSave? Narrative = null,
  [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] QuestSave? Quests = null,
  [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Dictionary<string, int>? ShopStock = null,
  [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EventSave? Events = null);
