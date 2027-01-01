using System.Reflection;

namespace ScfdSources.Tests.E2E;

/// <summary>Answers a broker contract from one function, for an outcome the real store cannot be made to give.</summary>
public class BrokerStub : DispatchProxy
{
    private Func<string, object?> _answer = _ => throw new NotSupportedException();

    /// <summary>Builds a stub that answers each call by the called method's name.</summary>
    internal static T Of<T>(Func<string, object?> answer) where T : class
    {
        T stub = Create<T, BrokerStub>();
        ((BrokerStub)(object)stub)._answer = answer;
        return stub;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        return _answer(targetMethod!.Name);
    }
}
