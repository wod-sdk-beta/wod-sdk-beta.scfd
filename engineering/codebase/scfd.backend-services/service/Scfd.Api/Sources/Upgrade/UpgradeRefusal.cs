namespace Scfd.Api.Sources.Upgrade;

/// <summary>Reports only operator-safe refusals. Never wrap provider or service messages here.</summary>
internal sealed class UpgradeRefusal(string message) : Exception(message);
