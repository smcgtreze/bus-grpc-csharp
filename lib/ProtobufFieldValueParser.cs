using System.Globalization;
using Google.Protobuf.Reflection;

namespace BusGrpc.Client.Shared;

public static class ProtobufFieldValueParser
{
    public static object Parse(FieldDescriptor field, string input) =>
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
}
