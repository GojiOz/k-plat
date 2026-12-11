namespace KPlat.Sandbox;

internal static class ContentPath {
  [ThreadStatic]
  internal static HashSet<string>? ReferencedImages;

  public static string Resolve(string root, string owner, string path) {
    if (path is null) throw new InvalidDataException($"{owner}: missing relative content path.");
    string portable = path.Replace('\\', '/');
    if (string.IsNullOrWhiteSpace(portable) || portable.StartsWith('/') || portable.Contains(':') || portable.Contains('\0'))
      throw new InvalidDataException($"{owner}: expected relative content path: '{path}'.");
    string resolved = Path.GetFullPath(portable, Path.GetDirectoryName(owner)!);
    string relative = Path.GetRelativePath(root, resolved);
    if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
      throw new InvalidDataException($"{owner}: path leaves content root: '{path}'.");
    // Check links on every component, including the file. Keep authored paths portable.
    if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
      throw new InvalidDataException($"{owner}: symbolic link at the content root.");
    string current = root;
    foreach (string part in relative.Split(Path.DirectorySeparatorChar)) {
      if (part == ".") continue;
      string[] matches = Directory.EnumerateFileSystemEntries(current)
        .Where(entry => string.Equals(Path.GetFileName(entry), part, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
      if (matches.Length > 1 || matches.Length == 1 && !string.Equals(Path.GetFileName(matches[0]), part, StringComparison.Ordinal))
        throw new InvalidDataException($"{owner}: ambiguous or incorrect path casing in '{path}'.");
      current = Path.Combine(current, part);
      if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
        throw new InvalidDataException($"{owner}: symbolic link in content path '{path}'.");
    }
    if (Path.GetExtension(resolved).Equals(".png", StringComparison.OrdinalIgnoreCase))
      ReferencedImages?.Add(resolved);
    return resolved;
  }
}
