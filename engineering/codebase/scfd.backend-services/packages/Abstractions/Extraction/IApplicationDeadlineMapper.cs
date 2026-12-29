using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Reads one site's application deadline from an Event node; an adapter implements it beside its reader.</summary>
/// <remarks>The engine keys mappers by <see cref="Reader"/>; one namespace has one mapper.</remarks>
public interface IApplicationDeadlineMapper
{
    /// <summary>Gets the <c>schemaOrg</c> namespace the reader records its evidence in.</summary>
    string Reader { get; }

    /// <summary>Maps the reader's evidence to the deadline it states.</summary>
    /// <param name="evidence">The object under <c>schemaOrg.{Reader}</c>.</param>
    /// <returns>The deadline as recorded; null when this evidence states none.</returns>
    ApplicationDeadline? Map(JsonElement evidence);
}
