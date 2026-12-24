using System.Reflection;
using System.Reflection.Emit;

namespace Scfd.Tests.Architecture;

/// <summary>Reads what compiled methods hold and call.</summary>
internal static class MethodBodies
{
    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    /// <summary>Lists a body's string literals and the methods it calls, takes as a delegate or names in a tree.</summary>
    internal static IEnumerable<object> Operands(MethodBase method)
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

            if (operand is OperandType.InlineString)
                yield return method.Module.ResolveString(BitConverter.ToInt32(body, offset));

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
