using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Conformance.Subjects;

/// <summary>Writes a seeded subject into a PostgreSQL store through the subject layer's own writers, as resolution leaves
/// it: the subject, its occurrences, its relations and the creation events of its change feed.</summary>
internal static class SubjectSeedWriter
{
    internal static async Task WriteAsync(string connectionString, SubjectSeed seed)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var subject = new SubjectEntity
        {
            Id = seed.Id, SubjectType = SubjectJson.Wire(seed.SubjectType), Name = seed.Name, NameKey = SubjectNames.Key(seed.Name),
            PrimaryDomain = seed.PrimaryDomain, Status = seed.Status, Cadence = SubjectJson.Wire(seed.CadenceType), CadenceConfidence = seed.CadenceType == CadenceType.Unknown ? 0 : 0.8m,
            FirstSeenAt = seed.SeenAtUtc, LastSeenAt = seed.SeenAtUtc,
        };
        foreach (var alias in seed.Aliases)
            SubjectEntityRules.AddAlias(subject, alias);
        var rows = seed.Occurrences.Select(occurrence => new OccurrenceEntity
        {
            Id = occurrence.Id, SubjectId = seed.Id, Label = occurrence.Label, Starts = occurrence.Starts, Ends = occurrence.Ends,
            Precision = SubjectJson.Wire(occurrence.PrecisionLevel), Certainty = SubjectJson.Wire(occurrence.CertaintyType), IsPredicted = occurrence.IsPredicted, Status = occurrence.Status,
            Place = occurrence.Place is { } place
                ? new JsonObject { ["venue"] = place.Venue, ["city"] = place.City, ["country"] = place.Country } : null,
        }).ToList();
        var changes = new OccurrenceChanges();
        foreach (var row in rows)
            changes.Add(row);
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, seed.SeenAtUtc, CancellationToken.None);
        await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, rows, changes, seed.SeenAtUtc, CancellationToken.None);
        foreach (var relation in seed.Relations)
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,updates,confidence,created_at,
                    updated_at)
                VALUES(@post,@subject,@hash,@useCase,@occurrence,@role,@updates,1,@at,@at)
                """, connection, transaction);
            command.Parameters.AddWithValue("post", relation.PostId);
            command.Parameters.AddWithValue("subject", seed.Id);
            command.Parameters.AddWithValue("hash", RandomNumberGenerator.GetBytes(32));
            command.Parameters.AddWithValue("useCase", seed.SubjectType == SubjectType.Event ? "extract-event" : "extract-listing");
            command.Parameters.AddWithValue("occurrence", relation.OccurrenceId is { } id ? id : DBNull.Value);
            command.Parameters.AddWithValue("role", SubjectJson.Wire(relation.RoleType));
            command.Parameters.AddWithValue("updates", relation.Updates.Select(SubjectJson.Wire).ToArray());
            command.Parameters.AddWithValue("at", relation.BoundAtUtc);
            await command.ExecuteNonQueryAsync();
        }
        await SubjectEventLog.AppendAsync(connection, transaction, SubjectEventLog.Diff(null, subject, rows, null, seed.SeenAtUtc), CancellationToken.None);
        await transaction.CommitAsync();
    }
}
