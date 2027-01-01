using System.Reflection;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Architecture.Relationships;

/// <summary>Operators alone switch extraction on: nothing reads a subscription's selector to decide on it.</summary>
/// <remarks>Described in <c>engineering/architecture/decisions/decisions.md</c>.</remarks>
public sealed class ExtractionDemandTests
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly string?[] PassNamespaces =
        [typeof(IPostExtractionDemand).Namespace, typeof(IPostTagsBroker).Namespace, typeof(IPostReprocessingBroker).Namespace];

    private static readonly string?[] SelectorNamespaces = [typeof(SubscriptionSelector).Namespace, typeof(PostgresSelectorRepository).Namespace];

    [Fact]
    public void AiPasses_ShouldReadNoSelector()
    {
        // A scan that misses a read it is shown would pass everything.
        Assert.NotEmpty(SelectorReadsOf(typeof(SelectorDemand)));

        AssertNone(ProductionTypes().Where(type => PassNamespaces.Contains(type.Namespace) || IsDemand(type)).SelectMany(SelectorReadsOf));
    }

    [Fact]
    public void Delivery_ShouldQueueNoPass()
    {
        Assert.NotEmpty(QueueingsOf(typeof(SelectorDemand)));

        AssertNone(ProductionTypes().Where(type => type.Namespace == typeof(PostgresSelectorRepository).Namespace).SelectMany(QueueingsOf));
    }

    private static IEnumerable<Type> ProductionTypes()
    {
        return SolutionAssemblies.Read().SelectMany(assembly => assembly.GetTypes());
    }

    /// <summary>Whether a type says what is wanted extracted, or is a compiled part of one that does.</summary>
    private static bool IsDemand(Type type)
    {
        return typeof(IPostExtractionDemand).IsAssignableFrom(type)
            || type.DeclaringType is { } owner && IsDemand(owner);
    }

    private static IEnumerable<string> SelectorReadsOf(Type type)
    {
        return from method in type.GetMethods(Declared)
               where MethodBodies.Operands(method).OfType<MethodBase>().Any(called => called.DeclaringType is { } owner
                   && owner.Name.Contains("Selector", StringComparison.Ordinal) && SelectorNamespaces.Contains(owner.Namespace))
               select $"{type.FullName}.{method.Name} reads a subscription's selector";
    }

    private static IEnumerable<string> QueueingsOf(Type type)
    {
        return from method in type.GetMethods(Declared)
               where MethodBodies.Operands(method).Any(operand => operand switch
               {
                   MethodBase called => called.DeclaringType == typeof(PostgresPostWorkRepository) || called.DeclaringType == typeof(IPostExtractionBroker),
                   string text => text.Contains("INTO scfd.post_work", StringComparison.Ordinal),
                   _ => false,
               })
               select $"{type.FullName}.{method.Name} queues an AI pass";
    }

    private static void AssertNone(IEnumerable<string> found)
    {
        var offenders = found.Order(StringComparer.Ordinal).ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    /// <summary>What both rules refuse: a demand made of a selector, and a selector that queues.</summary>
    private sealed class SelectorDemand(SubscriptionSelector selector) : IPostExtractionDemand
    {
        public ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IReadOnlyList<PostExtractionWant>>([.. selector.Domains.Select(domain => new PostExtractionWant { SubjectType = "event", Domain = domain.Key })]);
        }

        internal static string Queue()
        {
            return "INSERT INTO scfd.post_work(post_id,kind)";
        }
    }
}
