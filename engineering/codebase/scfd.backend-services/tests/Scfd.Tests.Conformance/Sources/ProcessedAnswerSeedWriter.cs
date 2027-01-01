using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Conformance.Sources;

/// <summary>Writes a post's seeded tags and extraction answers into PostgreSQL as the passes leave them.</summary>
internal static class ProcessedAnswerSeedWriter
{
    /// <summary>The SQL twin of the passes' content hash: SHA-256 of title, unit separator, text.</summary>
    private const string Hash = "sha256(convert_to(COALESCE(p.base->>'title','') || chr(31) || COALESCE(p.base->>'text',''),'UTF8'))";

    internal static async Task WriteAsync(string connectionString, ProcessedAnswerSeed seed)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var tags = new NpgsqlCommand($"""
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_version,model,subject_type,domains,topics,about,
                timeframe_type,confidence,title_en,flags,status,error,created_at)
            SELECT p.id,{Hash},p.revision,@prompt,@model,@type,@domains,@topics,@about,@timeframe,@confidence,@titleEn,
                @flags,@status,@error,@at
            FROM scfd.posts p WHERE p.id=@post
            """, connection, transaction))
        {
            tags.Parameters.AddWithValue("post", seed.PostId);
            tags.Parameters.AddWithValue("prompt", NpgsqlDbType.Integer, (object?)seed.PromptVersion ?? DBNull.Value);
            tags.Parameters.AddWithValue("model", NpgsqlDbType.Text, (object?)seed.Model ?? DBNull.Value);
            tags.Parameters.AddWithValue("type", NpgsqlDbType.Text, (object?)seed.SubjectType?.ToString().ToLowerInvariant() ?? DBNull.Value);
            tags.Parameters.AddWithValue("domains", NpgsqlDbType.Jsonb,
                JsonSerializer.Serialize(seed.Domains.Select((key, index) => new { node = key, primary = index == 0 })));
            tags.Parameters.AddWithValue("topics", seed.Topics.ToArray());
            tags.Parameters.AddWithValue("about", NpgsqlDbType.Text, (object?)seed.About ?? DBNull.Value);
            tags.Parameters.AddWithValue("timeframe", NpgsqlDbType.Text, (object?)seed.TimeframeType?.ToString().ToLowerInvariant() ?? DBNull.Value);
            tags.Parameters.AddWithValue("confidence", NpgsqlDbType.Numeric, (object?)seed.Confidence ?? DBNull.Value);
            tags.Parameters.AddWithValue("titleEn", NpgsqlDbType.Text, (object?)seed.TitleEn ?? DBNull.Value);
            tags.Parameters.AddWithValue("flags", NpgsqlDbType.Jsonb, Flags(seed.Flags));
            tags.Parameters.AddWithValue("status", seed.Status.ToString().ToLowerInvariant());
            tags.Parameters.AddWithValue("error", NpgsqlDbType.Text, (object?)(seed.ErrorType is { } error ? JsonNamingPolicy.CamelCase.ConvertName(error.ToString()) : null) ?? DBNull.Value);
            tags.Parameters.AddWithValue("at", seed.AnsweredAtUtc);

            if (await tags.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("The seeded post is not stored.");
        }

        await WriteWorkAsync(connection, transaction, seed, "post-tags", seed.FailureCount, seed.IsParked);

        if (seed.Extraction is { } extraction)
        {
            await using var extract = new NpgsqlCommand($"""
                INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,prompt_version,model,role,answer,flags,
                    status,created_at,updated_at)
                SELECT p.id,{Hash},@useCase,p.revision,@prompt,@model,@role,@answer,@flags,@status,@at,@at
                FROM scfd.posts p WHERE p.id=@post
                """, connection, transaction);
            extract.Parameters.AddWithValue("post", seed.PostId);
            extract.Parameters.AddWithValue("useCase", JsonNamingPolicy.KebabCaseLower.ConvertName(extraction.UseCaseType.ToString()));
            extract.Parameters.AddWithValue("prompt", NpgsqlDbType.Integer, (object?)extraction.PromptVersion ?? DBNull.Value);
            extract.Parameters.AddWithValue("model", NpgsqlDbType.Text, (object?)extraction.Model ?? DBNull.Value);
            extract.Parameters.AddWithValue("role", NpgsqlDbType.Text, (object?)extraction.RoleType?.ToString().ToLowerInvariant() ?? DBNull.Value);
            extract.Parameters.AddWithValue("answer", NpgsqlDbType.Jsonb, extraction.Status == ExtractionStatus.Done ? Answer(extraction) : DBNull.Value);
            extract.Parameters.AddWithValue("flags", NpgsqlDbType.Jsonb, Flags(extraction.Flags));
            extract.Parameters.AddWithValue("status", extraction.Status.ToString().ToLowerInvariant());
            extract.Parameters.AddWithValue("at", seed.AnsweredAtUtc);
            await extract.ExecuteNonQueryAsync();
            await WriteWorkAsync(connection, transaction, seed, JsonNamingPolicy.KebabCaseLower.ConvertName(extraction.UseCaseType.ToString()),
                extraction.FailureCount, extraction.IsParked);
        }
        await transaction.CommitAsync();
    }

    /// <summary>Writes the queued work a seeded pass left behind, if any; a parked row is never due.</summary>
    private static async Task WriteWorkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ProcessedAnswerSeed seed,
        string kind,
        int failures,
        bool isParked)
    {
        if (failures == 0 && !isParked)
            return;

        await using var work = new NpgsqlCommand($"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,attempts,last_error)
            SELECT p.id,@kind,{Hash},@at,CASE WHEN @parked THEN 'infinity' ELSE @at END,@attempts,'timeout'
            FROM scfd.posts p WHERE p.id=@post
            ON CONFLICT (post_id,kind) DO UPDATE SET not_before=EXCLUDED.not_before,attempts=EXCLUDED.attempts,last_error=EXCLUDED.last_error
            """, connection, transaction);
        work.Parameters.AddWithValue("post", seed.PostId);
        work.Parameters.AddWithValue("kind", kind);
        work.Parameters.AddWithValue("at", seed.AnsweredAtUtc);
        work.Parameters.AddWithValue("parked", isParked);
        work.Parameters.AddWithValue("attempts", failures);
        await work.ExecuteNonQueryAsync();
    }

    private static string Flags(IEnumerable<WoD.Sdk.Beta.Be.Scfd.Sources.ProcessedFlagModel> flags)
    {
        return JsonSerializer.Serialize(flags.Select(flag => new { field = flag.Field, reason = flag.Reason, proposed = flag.Proposed }));
    }

    /// <summary>Writes the summary back in the answer's own shape: its summarized fields and quotes.</summary>
    private static string Answer(ProcessedExtractionSeed extraction)
    {
        var relation = new { roleType = extraction.RoleType?.ToString().ToLowerInvariant(), changes = Array.Empty<string>(), status = (string?)null };

        string Quote(string field)
        {
            return extraction.Evidence.FirstOrDefault(item => item.Field == field)?.Quotes.FirstOrDefault() ?? "";
        }

        object? Dated(string field)
        {
            return extraction.Evidence.FirstOrDefault(item => item.Field == field) is { } item
                ? new { value = item.Value, precisionLevel = "day", evidence = item.Quotes[0] }
                : null;
        }

        if (extraction.Event is { } item)
            return JsonSerializer.Serialize(new
            {
                name = new { en = item.Name, original = item.OriginalName },
                editionLabel = item.EditionLabel,
                occurrences = item.Occurrences.Select((run, index) => new
                {
                    starts = run.Starts, ends = run.Ends, precisionLevel = run.PrecisionLevel, certaintyType = run.CertaintyType,
                    evidence = Quote($"occurrences[{index}]"),
                }),
                place = new { venue = item.Venue, city = item.City, country = item.Country },
                formatType = item.FormatType,
                accessType = item.AccessType,
                prices = item.Prices.Select((price, index) => new
                {
                    amount = price.Amount, currency = price.Currency, label = price.Label, evidence = Quote($"prices[{index}]"),
                }),
                registration = new { opens = Dated("registration.opens"), deadline = Dated("registration.deadline"), link = (string?)null },
                status = item.Status,
                relation,
            });

        var listing = extraction.Listing ?? new();
        var terms = extraction.Evidence.Where(entry => entry.Field.StartsWith("rentalTerms.", StringComparison.Ordinal))
            .ToDictionary(entry => entry.Field["rentalTerms.".Length..], entry => new
            {
                status = entry.CertaintyType ?? "present",
                claims = entry.Quotes.Select(quote => new { evidence = quote, value = Claim(entry.Value) }),
            });
        return JsonSerializer.Serialize(new
        {
            offerType = listing.OfferType,
            price = listing.Price is { } price
                ? new { amount = price.Amount, currencyType = price.Currency, periodType = price.Label, evidence = Quote("price") }
                : null,
            location = new { district = listing.District, city = listing.City, address = (string?)null },
            item = new { rooms = listing.Rooms, areaM2 = listing.AreaM2 },
            relation,
            rentalTerms = terms.Count == 0 ? null : terms,
        });
    }

    /// <summary>Writes a seeded rental claim value, <c>500 USD</c>, as the stored amount and currency.</summary>
    private static object? Claim(string? value)
    {
        if (value?.Split(' ') is not [var amount, var currency])
            return null;

        return new { amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currencyType = currency };
    }
}
