namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Models;

/// <summary>Represents which page of a section's discoveries a caller asks for.</summary>
/// <param name="Status">The detail status to keep, or null for every one.</param>
/// <param name="Cursor">The previous page's cursor, or null for the first page.</param>
/// <param name="Limit">The page size.</param>
internal sealed record PipelineDiscoveryPage(
    string? Status,
    string? Cursor,
    int Limit);
