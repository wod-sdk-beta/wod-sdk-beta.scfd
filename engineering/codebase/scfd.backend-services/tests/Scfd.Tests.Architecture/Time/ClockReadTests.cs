using System.Reflection;
using System.Reflection.Emit;
using Scfd.Tests.Architecture.Naming;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Scfd.Tests.Architecture.Time;

/// <summary>No SCFD type reads the instant or elapsed time from .NET; it reads them from <see cref="IUtcClock"/>.</summary>
/// <remarks>Reads every project in <c>packages</c>, <c>sources</c>, <c>delivery</c> and <c>service</c>.</remarks>
public sealed class ClockReadTests
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    [Fact]
    public void ProductionTypes_ShouldReadTheInstantAndElapsedTimeFromTheClock()
    {
        // The clock itself reads .NET, so a scan that finds nothing in it is not reading method bodies.
        Assert.NotEmpty(Reads(typeof(UtcClock)));

        var offenders = SolutionAssemblies.Read()
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(Reads)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert.Empty cuts each line short, and the line names the method to fix.
        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    private static IEnumerable<string> Reads(Type type) =>
        from method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared))
        from called in Calls(method)
        where IsTimeRead(called)
        select $"{type.FullName}.{method.Name} calls {called.DeclaringType!.Name}.{called.Name}";

    private static bool IsTimeRead(MethodBase called) => called.DeclaringType switch
    {
        var owner when owner == typeof(DateTimeOffset) => called.Name is "get_UtcNow" or "get_Now",
        var owner when owner == typeof(DateTime) => called.Name is "get_UtcNow" or "get_Now" or "get_Today",
        var owner => typeof(TimeProvider).IsAssignableFrom(owner)
            && called.Name is "GetUtcNow" or "GetLocalNow" or "GetTimestamp" or "GetElapsedTime",
    };

    /// <summary>Lists the methods a body calls, takes as a delegate or names in an expression tree.</summary>
    private static IEnumerable<MethodBase> Calls(MethodBase method)
    {
        var body = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        var typeArguments = method.DeclaringType!.GetGenericArguments();
        var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : [];

        for (var offset = 0; offset < body.Length;)
        {
            short value = body[offset++];
            if (value == 0xFE)
                value = unchecked((short)(0xFE00 | body[offset++]));
            var operand = Codes[value].OperandType;

            if (operand is OperandType.InlineMethod or OperandType.InlineTok
                && method.Module.ResolveMember(BitConverter.ToInt32(body, offset), typeArguments, methodArguments) is MethodBase called)
                yield return called;

            offset += operand switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(body, offset),
                _ => 4,
            };
        }
    }
}
