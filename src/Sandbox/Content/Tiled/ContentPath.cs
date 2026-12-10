namespace KPlat.Sandbox;

internal static class ContentPath {
  public static string Resolve(string root, string owner, string path) {
    string portable = path.Replace('\\', '/');
    if (string.IsNullOrWhiteSpace(portable) || portable.StartsWith('/') || portable.Contains(':') || portable.Contains('\0'))
      throw new InvalidDataException($"{owner}: expected relative content path: '{path}'.");
    string resolved = Path.GetFullPath(portable, Path.GetDirectoryName(owner)!);
    string relative = Path.GetRelativePath(root, resolved);
    if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
      throw new InvalidDataException($"{owner}: path leaves content root: '{path}'.");
    // Check links on every component, including the file. Keep authored paths portable.
    string current = root;
    foreach (string part in relative.Split(Path.DirectorySeparatorChar)) {
      current = Path.Combine(current, part);
      if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
        throw new InvalidDataException($"{owner}: symbolic link in content path '{path}'.");
    }
    return resolved;
  }
}
