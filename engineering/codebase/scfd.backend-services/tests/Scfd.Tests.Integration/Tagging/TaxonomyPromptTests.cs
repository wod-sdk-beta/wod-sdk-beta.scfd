using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Integration.Tagging;

/// <summary>The taxonomy the tagging prompt carries: English labels alone, whatever translations the store holds.</summary>
public sealed class TaxonomyPromptTests
{
    /// <summary>Holds the hash of the text the prompt carried before labels had translations.</summary>
    private const string EnglishHash = "2cc9b9ceff9603bad092b12ad54a235ae6c4425f236de4c23b0d4b7305d6bb6d";

    [Fact]
    public async Task Taxonomy_ShouldRenderTheSameBytes_WhenLabelsAreTranslatedChangedOrDropped()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("taxonomy_prompt");
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);
        async Task<string> HashAsync() => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            (await PostgresPostTagsRepository.ReadTaxonomyAsync(dataSource, CancellationToken.None)).Rendered)));

        (await HashAsync()).Should().Be(EnglishHash, "every stored answer names the prompt it was asked with");

        await using var changed = dataSource.CreateCommand("""
            INSERT INTO scfd.taxonomy_node_labels (node_key, language, label) SELECT key, 'kk', label || ' (kk)' FROM scfd.taxonomy_nodes;
            UPDATE scfd.taxonomy_node_labels SET label = 'другое' WHERE language = 'ru';
            DELETE FROM scfd.taxonomy_node_labels WHERE language = 'uz'
            """);
        (await changed.ExecuteNonQueryAsync()).Should().Be(3 * 657);
        (await HashAsync()).Should().Be(EnglishHash);
    }
}
