using KPlat.Engine;

namespace KPlat.Sandbox;

internal static class WorldMenuLayout {
  public static IEnumerable<(string Id, Box Area)> Entries(WorldRun world, string region, string? selected) {
    var nodes = world.Visible(region).ToArray();
    string mode = world.Catalog.Regions[region].Presentation;
    int size = mode == "list" ? 8 : mode == "grid" ? 16 : Math.Max(nodes.Length, 1);
    int start = Math.Max(0, Array.IndexOf(nodes, selected) / size * size);
    for (int i = 0; i < size && start + i < nodes.Length; i++) {
      string id = nodes[start + i];
      var node = world.Catalog.Nodes[id];
      Box area = mode switch {
        "list" => new(405, 167 + i * 89, 1110, 75),
        "grid" => new(100 + i % 4 * 440, 167 + i / 4 * 179, 400, 156),
        _ => new(node.X - 42, node.Y - 33, 84, 68)
      };
      yield return (id, area);
    }
  }
}
