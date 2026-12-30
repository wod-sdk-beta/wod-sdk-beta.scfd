using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Registration;

/// <summary>Represents the parts of the service's problem response the client reads.</summary>
/// <param name="Detail">The problem's detail text.</param>
/// <param name="Title">The problem's title.</param>
/// <param name="MessageKey">The stable key of the error, when the service sends one.</param>
/// <param name="Params">The arguments of the error's text by name, when it takes any.</param>
/// <param name="Errors">The refused fields, when the request was not valid.</param>
internal sealed record ProblemBody(
    string? Detail,
    string? Title,
    string? MessageKey,
    JsonElement? Params,
    IReadOnlyList<ProblemFieldBody?>? Errors);
