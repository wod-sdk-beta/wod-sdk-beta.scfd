using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Hands the provisioners the fake registry's declarations through the module's publisher gate.</summary>
internal sealed class FakeContentSourceDeclarations(FakeRegistrationBroker registry) : IContentSourceDeclarations
{
    /// <summary>Gets the source declarations the gate lets through, in order.</summary>
    internal List<ContentSourceRegistration> Declared { get; } = [];

    /// <summary>Gets what rewrites a declaration before the gate, as a bad registry would; none by default.</summary>
    internal Func<ContentSourceRegistration, ContentSourceRegistration>? Rewrite { get; init; }

    /// <inheritdoc />
    public Task<Result<ContentPublisherModel>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default) =>
        registry.DeclareContentPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        declaration = Rewrite?.Invoke(declaration) ?? declaration;

        if (await registry.ListContentPublishersAsync(cancellationToken) is Result<IReadOnlyList<ContentPublisherModel>>.Success { Value: var publishers }
            && !publishers.Any(publisher => publisher.Key == declaration.Spec.ContentPublisherKey.Value))
            return Result<ContentSourceModel>.Fail(RegistrationRules.PublisherNotDeclared(declaration.Spec.Key.Value, declaration.Spec.ContentPublisherKey.Value));

        Declared.Add(declaration);

        return await registry.DeclareContentSourceAsync(declaration, cancellationToken);
    }
}
