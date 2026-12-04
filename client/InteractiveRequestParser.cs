using System.Collections;
using BusGrpc.Client.Shared;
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
        ProtobufFieldValueParser.Parse(field, input);

    private static string ReadInput(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine() ?? throw new EndOfStreamException();
    }
}
