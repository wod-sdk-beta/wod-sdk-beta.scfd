namespace Scfd.Api.Configurations;

/// <summary>The exception a host verb raises to refuse a command; its message is the stderr line.</summary>
internal sealed class VerbRefusal(string message) : Exception(message);
