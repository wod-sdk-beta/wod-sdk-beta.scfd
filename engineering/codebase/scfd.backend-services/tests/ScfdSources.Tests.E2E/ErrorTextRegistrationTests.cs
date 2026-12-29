using System.Reflection;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace ScfdSources.Tests.E2E;

/// <summary>A text its host does not register would answer the generic sentence of its error's type.</summary>
public sealed class ErrorTextRegistrationTests
{
    [Fact]
    public void InternalHost_ShouldRegisterEveryDeclaredText_InEveryLanguage()
    {
        var services = InternalHost();

        var registered = services.Select(service => service.IsKeyedService ? null : service.ImplementationInstance).OfType<ErrorTextSpec>()
            .SelectMany(spec => spec.Messages.Keys, (spec, key) => (spec.Culture, key)).ToHashSet();
        var declaring = ReferencedBy(typeof(Program).Assembly)
            .Select(assembly => (Name: assembly.GetName().Name!, Texts: assembly.DeclaredErrorTexts())).Where(assembly => assembly.Texts.Count > 0).ToList();

        declaring.Select(assembly => assembly.Name).Should().Contain(
        [
            typeof(ScfdErrorText).Assembly.GetName().Name!, typeof(ScfdModuleAssembly).Assembly.GetName().Name!, typeof(PageTexts).Assembly.GetName().Name!,
        ], "a scan that misses an assembly it is shown would miss the next one");
        declaring.Where(assembly => assembly.Texts.Any(text => ScfdLanguageConstants.Translated.Any(language => !registered.Contains((language, text.Key)))))
            .Select(assembly => $"{assembly.Name} declares texts its host does not register: AddErrorTexts, beside its services").Should().BeEmpty();
    }

    /// <summary>Loads every assembly of ours the host can call, loaded yet or not.</summary>
    private static HashSet<Assembly> ReferencedBy(Assembly host)
    {
        HashSet<Assembly> found = [host];
        Queue<Assembly> open = new(found);

        while (open.TryDequeue(out var assembly))
            foreach (var name in assembly.GetReferencedAssemblies())
                if ((name.Name!.StartsWith("WoD.Sdk.Beta.Be", StringComparison.Ordinal) || name.Name.StartsWith("Scfd.", StringComparison.Ordinal))
                    && Assembly.Load(name) is var referenced && found.Add(referenced))
                    open.Enqueue(referenced);

        return found;
    }

    [Fact]
    public void InternalHost_ShouldMatchTheCallersLanguageByName_SoNoCultureIsMadeFromItsTag()
    {
        InternalHost().Last(service => service.ServiceType == typeof(IErrorTranslationService)).ImplementationType.Should().NotBe<ErrorTranslationService>();
    }

    private static IServiceCollection InternalHost() => TestHostBuilder
        .Compose(new() { ["DatabaseSettings:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused", ["Scfd:Sources:Audience"] = "internal" }).Services;
}
