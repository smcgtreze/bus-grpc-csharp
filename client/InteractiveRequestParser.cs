using System.Collections;
using System.Globalization;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace BusGrpc.Client;

internal static class InteractiveRequestParser
{
    public static void Prompt(IMessage message)
    {
        Prompt(message, message.Descriptor.Name);
    }

    private static void Prompt(IMessage message, string fieldPath)
    {
        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            var prompt = $"{fieldPath}.{field.Name}";
            if (field.FieldType == FieldType.Message)
            {
                if (field.Accessor.HasValue(message))
                    continue;

                var nestedMessage = field.MessageType.Parser.ParseFrom(Array.Empty<byte>());
                Prompt(nestedMessage, prompt);
                field.Accessor.SetValue(message, nestedMessage);
            }
            else if (field.IsRepeated)
            {
                var values = (IList)field.Accessor.GetValue(message);
                while (true)
                {
                    var input = ReadInput($"{prompt} (press Enter to finish): ");
                    if (string.IsNullOrEmpty(input))
                        break;

                    var value = TryParse(field, input);
                    if (value is not null)
                        values.Add(value);
                }
            }
            else
            {
                while (true)
                {
                    var input = ReadInput($"{prompt}: ");
                    if (string.IsNullOrEmpty(input))
                        break;

                    var value = TryParse(field, input);
                    if (value is not null)
                    {
                        field.Accessor.SetValue(message, value);
                        break;
                    }
                }
            }
        }
    }

    private static object? TryParse(FieldDescriptor field, string input)
    {
        try
        {
            return Parse(field, input);
        }
        catch (FormatException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return null;
        }
    }

    private static object Parse(FieldDescriptor field, string input) =>
        field.FieldType switch
        {
            FieldType.String => input,
            FieldType.Bool when bool.TryParse(input, out var value) => value,
            FieldType.Int32 or FieldType.SInt32 or FieldType.SFixed32
                when int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) => value,
            FieldType.Int64 or FieldType.SInt64 or FieldType.SFixed64
                when long.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) => value,
            FieldType.UInt32 or FieldType.Fixed32
                when uint.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) => value,
            FieldType.UInt64 or FieldType.Fixed64
                when ulong.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) => value,
            FieldType.Float
                when float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) => value,
            FieldType.Double
                when double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) => value,
            _ => throw new FormatException($"'{input}' is not a valid {field.FieldType} for '{field.Name}'.")
        };

    private static string ReadInput(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine() ?? throw new EndOfStreamException();
    }
}
