using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.PostPublishers;
using WoD.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Hands the provisioners the fake registry's declarations through the module's publisher gate.</summary>
internal sealed class FakePostSourceDeclarations(FakeRegistrationBroker registry) : IPostSourceDeclarations
{
    /// <summary>Gets the source declarations the gate lets through, in order.</summary>
    internal List<PostSourceRegistration> Declared { get; } = [];

    /// <summary>Gets what rewrites a declaration before the gate, as a bad registry would; none by default.</summary>
    internal Func<PostSourceRegistration, PostSourceRegistration>? Rewrite { get; init; }

    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default) =>
        registry.DeclarePostPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        declaration = Rewrite?.Invoke(declaration) ?? declaration;

        if (await registry.ListPostPublishersAsync(cancellationToken) is Result<IReadOnlyList<PostPublisherModel>>.Success { Value: var publishers }
            && !publishers.Any(publisher => publisher.Key == declaration.Spec.ContentPublisherKey.Value))
            return Result<PostSourceModel>.Fail(RegistrationRules.PublisherNotDeclared(declaration.Spec.Key.Value, declaration.Spec.ContentPublisherKey.Value));

        Declared.Add(declaration);

        return await registry.DeclarePostSourceAsync(declaration, cancellationToken);
    }
}
