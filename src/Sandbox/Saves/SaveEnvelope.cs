using System.Text.Json;

namespace KPlat.Sandbox;

internal sealed record SaveEnvelope(string Sha256, JsonElement Payload);
