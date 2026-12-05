using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Hands the source provisioners the fake registry's publisher declaration, as the module hands them its own.</summary>
internal sealed class FakePostPublisherDeclarations(FakeRegistrationBroker registry) : IPostPublisherDeclarations
{
    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default) =>
        registry.DeclarePostPublisherAsync(spec, cancellationToken);
}
