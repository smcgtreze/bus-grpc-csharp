using System.Text.Json;
using System.Text.Json.Serialization;
using Transports;

namespace BusGrpc.Client.Shared;

public static class RoutesKeyReader
{
    public static Key ReadFromApplicationDirectory()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        var config = JsonSerializer.Deserialize<RoutesClientConfig>(File.ReadAllText(path));
        var key = config?.RoutesKey;

        if (string.IsNullOrWhiteSpace(key?.ApiKey) ||
            string.IsNullOrWhiteSpace(key.CapiHost) ||
            key.Port <= 0)
        {
            throw new InvalidDataException(
                $"The routesKey configuration in '{path}' must include apiKey, capiHost, and a positive port.");
        }

        return new Key
        {
            ApiKey = key.ApiKey,
            CapiHost = key.CapiHost,
            Port = key.Port
        };
    }

    private sealed class RoutesClientConfig
    {
        [JsonPropertyName("routesKey")]
        public RoutesKeyConfig? RoutesKey { get; set; }
    }

    private sealed class RoutesKeyConfig
    {
        [JsonPropertyName("apiKey")]
        public string? ApiKey { get; set; }

        [JsonPropertyName("capiHost")]
        public string? CapiHost { get; set; }

        [JsonPropertyName("port")]
        public int Port { get; set; }
    }
}
