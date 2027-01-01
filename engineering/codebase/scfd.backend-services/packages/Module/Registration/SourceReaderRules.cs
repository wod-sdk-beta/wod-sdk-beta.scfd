using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

using Finding = (ContentSourceKey Source, FieldError Error);

/// <summary>Checks the reader bindings against the declared sources as one set, with no store access.</summary>
/// <remarks>Described in <c>Engine/engine.md</c>, under Reader binding.</remarks>
internal static class SourceReaderRules
{
    /// <summary>Checks that each bound source is declared and has one reader, which can read it.</summary>
    /// <param name="readers">The host's readers.</param>
    /// <param name="steps">The registered step brokers.</param>
    /// <param name="packages">The loaded packages, which already passed their own composition rules.</param>
    /// <returns>Every broken rule under the first source that breaks one, or <see langword="null"/> when none is.</returns>
    public static ContentPackageSyncError? Validate(
        SourceReaders readers,
        IReadOnlyList<IStepBroker> steps,
        IReadOnlyList<ContentPackageDeclaration> packages)
    {
        var sources = packages.SelectMany(package => package.ContentSources).DistinctBy(source => source.Key).ToArray();
        var declared = sources.Select(source => source.Key).ToHashSet();
        Finding[] findings =
        [
            .. readers.Bindings.Where(binding => binding.ContentSourceKey is { } key && !declared.Contains(key))
                .Select(binding => Broken(binding.ContentSourceKey!.Value, "ForeignReader",
                    $"the reader {binding.Adapter.Key} is bound to it, and no loaded package declares it.")),
            .. sources.SelectMany(source => SourceFindings(source, readers, steps)),
        ];
        // The order of registration decides nothing, so it does not decide the message either.
        findings = [.. findings.OrderBy(finding => finding.Source.Value, StringComparer.Ordinal).ThenBy(finding => finding.Error.Message, StringComparer.Ordinal)];

        return findings.Length == 0 ? null : ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Composition,
            ValidationError.From([.. findings.Select(finding => finding.Error)]), findings[0].Source, null);
    }

    private static IEnumerable<Finding> SourceFindings(
        ContentSourceSpec spec,
        SourceReaders readers,
        IReadOnlyList<IStepBroker> steps)
    {
        var source = ModelOf(spec);
        var bound = readers.BoundTo(source);
        if (bound.Count > 1)
            yield return Broken(spec.Key, "DuplicateReader",
                $"the readers {Listed(bound.Select(reader => reader.Key))} are bound to it. Bind one, which serves every operation.");
        foreach (var reader in bound.Where(reader => !reader.CanServe(source)))
            yield return Broken(spec.Key, "UnreadableSource", $"the reader {reader.Key} is bound to it and cannot read {spec.Url}.");

        foreach (var step in bound.Select(reader => reader.Key).Distinct(StringComparer.Ordinal)
            .SelectMany(key => steps.Where(step => step.AdapterKey == key).GroupBy(step => step.StepKey).Where(group => group.Count() > 1)
                .Select(group => (Reader: key, Step: group.Key, Count: group.Count()))))
            yield return Broken(spec.Key, "DuplicateStep", $"{step.Count} brokers run the step {step.Step} of its reader {step.Reader}. Register one.");
    }

    /// <summary>Builds the source as its first sync stores it, so a reader can judge it before any write.</summary>
    /// <param name="spec">The declared source.</param>
    internal static ContentSourceModel ModelOf(ContentSourceSpec spec)
    {
        return new()
        {
            Id = Guid.Empty,
            Key = spec.Key.Value,
            ContentPublisherId = Guid.Empty,
            Name = spec.Name,
            PlatformInstanceType = spec.PlatformInstanceType,
            Url = spec.Url,
            ReadMethod = spec.ReadMethod,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = RegistrationConstants.StandardRetentionClass,
            CapabilityPolicy = new CapabilityPolicy(),
            Status = ContentSourceStatus.Active,
            StateSinceUtc = default,
            CreatedAtUtc = default,
        };
    }

    private static string Listed(IEnumerable<string> keys)
    {
        return string.Join(" and ", keys.Order(StringComparer.Ordinal));
    }

    private static Finding Broken(
        ContentSourceKey source,
        string code,
        string problem)
    {
        return (source, new FieldError { Property = nameof(SourceReaderBinding), Code = code, Message = $"Content source {source.Value}: {problem}" });
    }
}
