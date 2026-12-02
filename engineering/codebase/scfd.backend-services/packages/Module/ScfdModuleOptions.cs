namespace WoW.Two.Sdk.Beta.Be.Scfd.Module;

/// <summary>Holds the settings of the in-process SCFD module.</summary>
public sealed class ScfdModuleOptions
{
    /// <summary>Gets or sets the PostgreSQL connection string of the database that holds the SCFD tables; the
    /// database must use UTF-8 and offer <c>pg_trgm</c>.</summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Gets or sets the operator API key — an SCFD-shaped secret that holds every scope and belongs to no
    /// tenant; operator access is off when it is empty. It comes from a host file or the vault, never from a settings
    /// file in the repository.</summary>
    public string? OperatorApiKey { get; set; }

    /// <summary>Gets or sets whether the instance indexes post embeddings and answers vector searches; off by default,
    /// as every container was before containers left SCFD.</summary>
    public bool EmbeddingsEnabled { get; set; }
}
