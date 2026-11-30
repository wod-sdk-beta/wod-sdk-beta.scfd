using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Immo;

/// <summary>Decodes the Nuxt state a page assigns to <c>window.__NUXT__</c> into JSON without running any script.</summary>
/// <remarks>Nuxt serializes the state as <c>window.__NUXT__=(function(a,b,…){a[0]={…};…;return {…}}(1,"x",…))</c>: a
/// function whose parameters stand for repeated values, a run of assignments into those parameters and one returned
/// object literal. This decoder accepts only that literal grammar (strings, numbers, booleans, <c>null</c>,
/// <c>void 0</c>, <c>Array(n)</c>, <c>new Set([…])</c>, <c>new Date(…)</c>, objects, arrays, parameter names and member
/// assignments), substitutes each parameter by its argument and refuses anything else, so no expression is ever
/// evaluated.</remarks>
internal static class ImmoNuxtState
{
    private const string Prefix = "window.__NUXT__=";
    private const int MaxDepth = 128;
    private const int MaxArrayLength = 100_000;

    /// <summary>Decodes the state script, or returns an undefined element when the script is not in the known shape.</summary>
    public static JsonElement Decode(string? script)
    {
        if (string.IsNullOrWhiteSpace(script))
            return default;

        try
        {
            object? state = new Parser(script.Trim()).Program();
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer))
                Write(writer, state, []);

            using JsonDocument json = JsonDocument.Parse(buffer.ToArray());
            return json.RootElement.Clone();
        }
        catch (Exception error) when (error is FormatException or ArgumentException or InvalidOperationException
            or IndexOutOfRangeException or JsonException or OverflowException)
        {
            return default;
        }
    }

    private static void Write(Utf8JsonWriter writer, object? value, HashSet<object> path)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                return;
            case string text:
                writer.WriteStringValue(text);
                return;
            case bool flag:
                writer.WriteBooleanValue(flag);
                return;
            case decimal number:
                writer.WriteNumberValue(number);
                return;
            case double number:
                if (double.IsFinite(number)) writer.WriteNumberValue(number);
                else writer.WriteNullValue();
                return;
        }

        // A container that contains itself is written as null rather than followed forever.
        if (path.Count >= MaxDepth || !path.Add(value))
        {
            writer.WriteNullValue();
            return;
        }

        if (value is Dictionary<string, object?> map)
        {
            writer.WriteStartObject();
            foreach (var (key, item) in map)
            {
                writer.WritePropertyName(key);
                Write(writer, item, path);
            }

            writer.WriteEndObject();
        }
        else
        {
            writer.WriteStartArray();
            foreach (object? item in (List<object?>)value)
                Write(writer, item, path);
            writer.WriteEndArray();
        }

        path.Remove(value);
    }

    private sealed class Parser(string text)
    {
        private static readonly Dictionary<string, object?> NoScope = new(StringComparer.Ordinal);
        private int position;
        private int depth;

        public object? Program()
        {
            Expect(Prefix);
            if (Peek() != '(')
                return Value(NoScope);

            Expect("(");
            Expect("function");
            Expect("(");
            var parameters = new List<string>();
            while (Peek() != ')')
            {
                parameters.Add(Identifier());
                if (Peek() == ',') position++;
            }

            Expect(")");
            Expect("{");
            int body = position;
            position = BodyEnd(body) + 1;
            Expect("(");
            var arguments = new List<object?>();
            while (Peek() != ')')
            {
                arguments.Add(Value(NoScope));
                if (Peek() == ',') position++;
            }

            Expect(")");
            Expect(")");
            if (Peek() == ';') position++;
            if (Peek() != '\0')
                throw new FormatException("Unexpected text after the state.");

            var scope = new Dictionary<string, object?>(StringComparer.Ordinal);
            for (int index = 0; index < parameters.Count; index++)
                scope[parameters[index]] = index < arguments.Count ? arguments[index] : null;

            position = body;
            while (true)
            {
                string name = Identifier();
                if (name == "return")
                {
                    object? result = Value(scope);
                    if (Peek() == ';') position++;
                    Expect("}");
                    return result;
                }

                Assign(scope, name);
                if (Peek() is ';' or ',') position++;
            }
        }

        private void Assign(Dictionary<string, object?> scope, string name)
        {
            if (!scope.TryGetValue(name, out object? target))
                throw new FormatException($"Unknown name '{name}'.");

            object? key = Accessor(scope);
            while (Peek() is '[' or '.')
            {
                target = Member(target, key);
                key = Accessor(scope);
            }

            Expect("=");
            object? value = Value(scope);
            switch (target)
            {
                case Dictionary<string, object?> map:
                    map[Key(key)] = value;
                    break;
                case List<object?> list when Index(key) is { } index and < MaxArrayLength:
                    while (list.Count <= index) list.Add(null);
                    list[index] = value;
                    break;
                default:
                    throw new FormatException("The assignment target is not a container.");
            }
        }

        private object? Accessor(Dictionary<string, object?> scope)
        {
            switch (Peek())
            {
                case '.':
                    position++;
                    return Identifier();
                case '[':
                    position++;
                    object? key = Value(scope);
                    Expect("]");
                    return key;
                default:
                    throw new FormatException("Expected a member access.");
            }
        }

        private static object? Member(object? target, object? key)
        {
            return target switch
            {
                Dictionary<string, object?> map => map.GetValueOrDefault(Key(key)),
                List<object?> list when Index(key) is { } index && index < list.Count => list[index],
                _ => throw new FormatException("The member does not exist."),
            };
        }

        private static string Key(object? key)
        {
            return key switch
            {
                string text => text,
                decimal number => number.ToString(CultureInfo.InvariantCulture),
                _ => throw new FormatException("Unsupported member key."),
            };
        }

        private static int? Index(object? key)
        {
            return key is decimal number && number >= 0 && number == decimal.Truncate(number) && number < int.MaxValue
                ? (int)number : null;
        }

        private object? Value(Dictionary<string, object?> scope)
        {
            if (++depth > MaxDepth)
                throw new FormatException("The state nests too deeply.");

            try
            {
                char next = Peek();
                if (next is '"' or '\'')
                    return String();
                if (next == '{')
                    return Object(scope);
                if (next == '[')
                    return Array(scope);
                if (next == '-' || next == '.' || char.IsAsciiDigit(next))
                    return Number();
                if (next == '!')
                {
                    position++;
                    return Number() is decimal number && number == 0m;
                }

                string name = Identifier();
                switch (name)
                {
                    case "true": return true;
                    case "false": return false;
                    case "null" or "undefined": return null;
                    case "void":
                        Value(scope);
                        return null;
                    case "Array":
                        Expect("(");
                        int length = Index(Value(scope)) is { } count and <= MaxArrayLength
                            ? count : throw new FormatException("Unsupported array length.");
                        Expect(")");
                        return Enumerable.Repeat<object?>(null, length).ToList();
                    case "new":
                        // Nuxt writes its "once" keys as new Set([...]); a Set becomes its array and a Date its argument.
                        string constructor = Identifier();
                        if (constructor is not ("Set" or "Date"))
                            throw new FormatException($"Unsupported constructor '{constructor}'.");

                        Expect("(");
                        object? argument = Peek() == ')' ? null : Value(scope);
                        Expect(")");
                        return constructor == "Set" ? argument as List<object?> ?? [] : argument;
                }

                return scope.TryGetValue(name, out object? value) ? value : throw new FormatException($"Unknown name '{name}'.");
            }
            finally
            {
                depth--;
            }
        }

        private Dictionary<string, object?> Object(Dictionary<string, object?> scope)
        {
            Expect("{");
            var map = new Dictionary<string, object?>(StringComparer.Ordinal);
            while (Peek() != '}')
            {
                char next = Peek();
                string key = next is '"' or '\'' ? String()
                    : char.IsAsciiDigit(next) ? Key(Number()) : Identifier();
                Expect(":");
                map[key] = Value(scope);
                if (Peek() == ',') position++;
                else if (Peek() != '}') throw new FormatException("Expected ',' or '}'.");
            }

            position++;
            return map;
        }

        private List<object?> Array(Dictionary<string, object?> scope)
        {
            Expect("[");
            var list = new List<object?>();
            while (Peek() != ']')
            {
                list.Add(Value(scope));
                if (Peek() == ',') position++;
                else if (Peek() != ']') throw new FormatException("Expected ',' or ']'.");
            }

            position++;
            return list;
        }

        private object Number()
        {
            Peek();
            int start = position;
            if (position < text.Length && text[position] is '-' or '+') position++;
            while (position < text.Length && (char.IsAsciiDigit(text[position]) || text[position] is '.' or 'e' or 'E'
                || text[position] is '+' or '-' && text[position - 1] is 'e' or 'E'))
                position++;

            string literal = text[start..position];
            if (decimal.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number))
                return number;
            if (double.TryParse(literal, NumberStyles.Float, CultureInfo.InvariantCulture, out double wide))
                return wide;
            throw new FormatException($"Unreadable number '{literal}'.");
        }

        private string String()
        {
            char quote = text[position++];
            var builder = new StringBuilder();
            while (true)
            {
                char current = text[position++];
                if (current == quote)
                    return builder.ToString();
                if (current != '\\')
                {
                    builder.Append(current);
                    continue;
                }

                char escape = text[position++];
                switch (escape)
                {
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'v': builder.Append('\v'); break;
                    case '0': builder.Append('\0'); break;
                    case 'u':
                        builder.Append((char)int.Parse(text.AsSpan(position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        position += 4;
                        break;
                    case 'x':
                        builder.Append((char)int.Parse(text.AsSpan(position, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        position += 2;
                        break;
                    case '\r' or '\n':
                        break;
                    default:
                        builder.Append(escape);
                        break;
                }
            }
        }

        private string Identifier()
        {
            Peek();
            int start = position;
            while (position < text.Length && (char.IsAsciiLetterOrDigit(text[position]) || text[position] is '_' or '$'))
                position++;

            if (position == start || char.IsAsciiDigit(text[start]))
                throw new FormatException("Expected a name.");

            return text[start..position];
        }

        // Finds the brace that closes the function body, skipping string literals, so the arguments can be read first.
        private int BodyEnd(int start)
        {
            int level = 1;
            for (int index = start; index < text.Length; index++)
            {
                char current = text[index];
                if (current is '"' or '\'')
                {
                    for (index++; index < text.Length && text[index] != current; index++)
                    {
                        if (text[index] == '\\') index++;
                    }
                }
                else if (current == '{')
                {
                    level++;
                }
                else if (current == '}' && --level == 0)
                {
                    return index;
                }
            }

            throw new FormatException("The function body is not closed.");
        }

        private void Expect(string token)
        {
            Peek();
            if (string.CompareOrdinal(text, position, token, 0, token.Length) != 0)
                throw new FormatException($"Expected '{token}'.");

            position += token.Length;
        }

        private char Peek()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
                position++;

            return position < text.Length ? text[position] : '\0';
        }
    }
}
