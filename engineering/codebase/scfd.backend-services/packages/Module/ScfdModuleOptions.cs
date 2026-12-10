namespace WoW.Two.Sdk.Beta.Be.Scfd.Module;

/// <summary>Holds the settings of the in-process SCFD module.</summary>
public sealed class ScfdModuleOptions
{
    /// <summary>Gets or sets the SCFD database connection string; it needs UTF-8 and <c>pg_trgm</c>.</summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Gets or sets the operator API key; empty turns operator access off.</summary>
    public string? OperatorApiKey { get; set; }
}
