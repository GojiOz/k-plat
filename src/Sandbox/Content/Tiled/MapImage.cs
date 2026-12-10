using KPlat.Engine;

namespace KPlat.Sandbox;

internal sealed record MapImage(string Path, Box Area, bool RepeatX, bool RepeatY);
