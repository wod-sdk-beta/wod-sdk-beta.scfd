using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Hands the source provisioners the fake registry's publisher and source declarations, as the module hands them its own:
/// each post source declaration passes the same gates the module runs (<see cref="RegistrationRules.ValidateDeclaredPostSource"/>,
/// and the publisher its specification's key names) before the fake registry takes it.</summary>
internal sealed class FakePostSourceDeclarations(FakeRegistrationBroker registry) : IPostSourceDeclarations
{
    /// <summary>Gets the source declarations the gates let through, in order.</summary>
    internal List<PostSourceRegistration> Declared { get; } = [];

    /// <summary>Gets what rewrites each declaration before the gates see it, so a test can stand in for a registry whose code
    /// declares a bad source; none by default.</summary>
    internal Func<PostSourceRegistration, PostSourceRegistration>? Rewrite { get; init; }

    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default) =>
        registry.DeclarePostPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        declaration = Rewrite?.Invoke(declaration) ?? declaration;

        var error = RegistrationRules.ValidateDeclaredPostSource(declaration);

        if (error is null && await registry.ListPostPublishersAsync(cancellationToken) is Result<IReadOnlyList<PostPublisherModel>>.Success { Value: var publishers }
            && !publishers.Any(publisher => publisher.Key == declaration.Spec.PostPublisherKey))
            error = RegistrationRules.PublisherNotDeclared(declaration.Spec.Key, declaration.Spec.PostPublisherKey);

        if (error is not null)
            return Result<PostSourceModel>.Fail(error);

        Declared.Add(declaration);

        return await registry.DeclarePostSourceAsync(declaration, cancellationToken);
    }
}
