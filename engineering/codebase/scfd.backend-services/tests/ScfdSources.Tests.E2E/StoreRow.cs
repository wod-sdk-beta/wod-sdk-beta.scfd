using System.Text.Json;

namespace ScfdSources.Tests.E2E;

/// <summary>Holds one stored row as its PostgreSQL row version and its columns as JSON.</summary>
/// <param name="Version">The row's <c>xmin</c>, which any write to the row changes.</param>
/// <param name="Columns">The row as one JSON object.</param>
internal sealed record StoreRow(string Version, JsonElement Columns)
{
    /// <summary>Gets the row's version and every column as one text, so equal rows give equal texts.</summary>
    internal string Signature => Version + "|" + Columns.GetRawText();

    /// <summary>Reads a column that holds text, a number or an identifier, as text.</summary>
    /// <param name="column">The column's name.</param>
    internal string Text(string column) => Columns.GetProperty(column).ToString();

    /// <summary>Reads a boolean column.</summary>
    /// <param name="column">The column's name.</param>
    internal bool Flag(string column) => Columns.GetProperty(column).GetBoolean();

    /// <summary>Lists the columns whose value differs from the same row at an earlier moment.</summary>
    /// <param name="earlier">The row as it was.</param>
    internal IReadOnlyList<string> ChangedColumns(StoreRow earlier) =>
        [.. Columns.EnumerateObject().Where(column => earlier.Columns.GetProperty(column.Name).GetRawText() != column.Value.GetRawText())
            .Select(column => column.Name)];
}
