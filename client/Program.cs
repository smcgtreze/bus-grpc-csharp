using System.Text.Json;
using Grpc.Core;
using Grpc.Net.Client;

namespace BusGrpc.Client;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length > 1)
        {
            Console.Error.WriteLine("Usage: BusGrpc.Client [server-address]");
            return 1;
        }

        var address = args.Length == 1 ? args[0] : "http://localhost:5000";
        if (!Uri.TryCreate(address, UriKind.Absolute, out var serverAddress) ||
            (serverAddress.Scheme != Uri.UriSchemeHttp && serverAddress.Scheme != Uri.UriSchemeHttps))
        {
            Console.Error.WriteLine("Server address must be an absolute http:// or https:// URL.");
            return 1;
        }

        using var channel = GrpcChannel.ForAddress(serverAddress);
        Console.WriteLine($"Connected to {serverAddress}");
        Console.WriteLine($"Commands: {string.Join(", ", RpcClient.Commands.Keys)}");
        Console.WriteLine("Enter 'exit' to quit.");

        while (true)
        {
            Console.Write("\nRPC: ");
            var command = Console.ReadLine()?.Trim().ToLowerInvariant();
            if (command is null || command == "exit")
                return 0;

            if (!RpcClient.Commands.TryGetValue(command, out var clientCommand))
            {
                Console.Error.WriteLine("Unknown RPC. Choose one of the listed commands.");
                continue;
            }

            try
            {
                await RpcClient.InvokeAsync(channel, clientCommand);
            }
            catch (Exception exception)
            {
                var exitCode = HandleException(exception);
                if (exitCode.HasValue)
                    return exitCode.Value;
            }
        }
    }

    private static int? HandleException(Exception exception)
    {
        switch (exception)
        {
            case EndOfStreamException:
                return 0;
            case RpcException rpcException:
                Console.Error.WriteLine(
                    $"gRPC error: {rpcException.StatusCode}: {rpcException.Status.Detail}");
                return null;
            case FormatException formatException:
                Console.Error.WriteLine($"Invalid request value: {formatException.Message}");
                return null;
            case OverflowException overflowException:
                Console.Error.WriteLine($"Request value is out of range: {overflowException.Message}");
                return null;
            case IOException ioException:
                Console.Error.WriteLine($"Local client configuration error: {ioException.Message}");
                return null;
            case JsonException jsonException:
                Console.Error.WriteLine($"Local client configuration is not valid JSON: {jsonException.Message}");
                return null;
            case UnauthorizedAccessException accessException:
                Console.Error.WriteLine($"Cannot read local client configuration: {accessException.Message}");
                return null;
            case InvalidDataException dataException:
                Console.Error.WriteLine($"Invalid local client configuration: {dataException.Message}");
                return null;
            case HttpRequestException httpException:
                Console.Error.WriteLine($"Geoapify request failed: {httpException.Message}");
                return null;
            case InvalidOperationException operationException:
                Console.Error.WriteLine($"Request could not be completed: {operationException.Message}");
                return null;
            case ArgumentException argumentException:
                Console.Error.WriteLine($"Invalid request value: {argumentException.Message}");
                return null;
            default:
                Console.Error.WriteLine($"Unexpected error: {exception}");
                return 1;
        }
    }
}
