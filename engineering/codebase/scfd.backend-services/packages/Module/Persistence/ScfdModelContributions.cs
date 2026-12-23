using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Checks that a host's model contributions name each source and each enum once.</summary>
internal static class ScfdModelContributions
{
    /// <summary>Throws when one source key holds two enums, or one enum sits under two keys.</summary>
    /// <param name="contributions">The contributions a host composes.</param>
    /// <exception cref="InvalidOperationException">Two contributions conflict; the message names them.</exception>
    public static void EnsureConsistent(IEnumerable<IScfdModelContribution> contributions)
    {
        var all = contributions.ToArray();

        foreach (var source in all.GroupBy(contribution => contribution.Key, StringComparer.Ordinal))
        {
            var enums = source.Select(contribution => contribution.ExternalType).Distinct().ToArray();

            if (enums.Length > 1)
                throw new InvalidOperationException($"The content source '{source.Key}' is composed with two enums, {enums[0].FullName} and {enums[1].FullName}; a source key names one enum.");
        }

        foreach (var external in all.GroupBy(contribution => contribution.ExternalType))
        {
            var keys = external.Select(contribution => contribution.Key).Distinct(StringComparer.Ordinal).ToArray();

            if (keys.Length > 1)
                throw new InvalidOperationException($"The enum {external.Key.FullName} is composed under two content sources, '{keys[0]}' and '{keys[1]}'; an enum belongs to one source.");
        }
    }

    /// <summary>Builds a contribution for each category binding the registered packages declare.</summary>
    /// <param name="declarations">The registered content packages.</param>
    /// <returns>One contribution per binding.</returns>
    public static IEnumerable<IScfdModelContribution> FromBindings(IEnumerable<ContentPackageDeclaration> declarations) =>
        // Null lists and entries are skipped: the model is built before the composition rules check the declarations.
        declarations.SelectMany(declaration => (declaration.CategoryBindings ?? []).OfType<ContentSourceCategoryBinding>())
            .Select(binding => (IScfdModelContribution)Activator.CreateInstance(
                typeof(ContentSourceCategoryContribution<>).MakeGenericType(binding.ExternalCategoryType), binding.ContentSourceKey)!);
}
