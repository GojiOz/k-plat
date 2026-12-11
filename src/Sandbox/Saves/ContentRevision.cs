using System.Security.Cryptography;
using System.Text;

namespace KPlat.Sandbox;

internal static class ContentRevision {
  public static string Compute(string root) {
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    Append(root, root, hash);
    return Convert.ToHexString(hash.GetHashAndReset());
  }

  private static void Append(string root, string directory, IncrementalHash hash) {
    foreach (var item in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal)) {
      var attributes = File.GetAttributes(item);
      if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
      if ((attributes & FileAttributes.Directory) != 0) {
        Append(root, item, hash);
        continue;
      }
      string name = Path.GetRelativePath(root, item).Replace(Path.DirectorySeparatorChar, '/');
      hash.AppendData(Encoding.UTF8.GetBytes(name + "\0"));
      using var stream = File.OpenRead(item);
      hash.AppendData(SHA256.HashData(stream));
    }
  }
}
