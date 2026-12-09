using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Hands the source provisioners the fake registry's publisher and source declarations, as the module hands them its own:
/// each source declaration passes the same gates the module runs (<see cref="RegistrationRules.ValidateDeclaredPostSource"/>) before
/// the fake registry takes it.</summary>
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
    public Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        declaration = Rewrite?.Invoke(declaration) ?? declaration;

        var (handle, handleError) = RegistrationRules.NormalizeHandle(PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission), PostSourceSpecLegacy.HandleOf(declaration.Spec));
        var error = handleError ?? RegistrationRules.ValidateDeclaredPostSource(declaration, handle!);

        if (error is not null)
            return Task.FromResult(Result<PostSourceModel>.Fail(error));

        Declared.Add(declaration);

        return registry.DeclarePostSourceAsync(declaration, cancellationToken);
    }
}
