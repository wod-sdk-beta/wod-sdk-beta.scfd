namespace WoD.Sdk.Beta.Be.Scfd.Client.Registration;

/// <summary>Represents the parts of the service's problem response the client reads.</summary>
/// <param name="Detail">The problem's detail text.</param>
/// <param name="Title">The problem's title.</param>
/// <param name="MessageKey">The key that translates the error, when the service sends one.</param>
internal sealed record ProblemBody(string? Detail, string? Title, string? MessageKey);
