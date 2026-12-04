using BusGrpc.Client.Shared;
using Grpc.Net.Client;
using Transports;

namespace BusGrpc.Client;

internal enum ClientCommand
{
    Alerts,
    GtfsFeeds,
    Line,
    NextDepartures,
    PedestrianMatrix,
    PedestrianRoute,
    VehiclePositions,
    Routes,
    TranslatedRoutes,
    StopsInRadius,
    Trip
}

internal static class RpcClient
{
    private static readonly HttpClient GeocodingHttpClient = new();

    public static IReadOnlyDictionary<string, ClientCommand> Commands { get; } =
        new Dictionary<string, ClientCommand>(StringComparer.OrdinalIgnoreCase)
        {
            ["alerts"] = ClientCommand.Alerts,
            ["gtfs-feeds"] = ClientCommand.GtfsFeeds,
            ["line"] = ClientCommand.Line,
            ["next-departures"] = ClientCommand.NextDepartures,
            ["pedestrian-matrix"] = ClientCommand.PedestrianMatrix,
            ["pedestrian-route"] = ClientCommand.PedestrianRoute,
            ["vehicle-positions"] = ClientCommand.VehiclePositions,
            ["routes"] = ClientCommand.Routes,
            ["translated-routes"] = ClientCommand.TranslatedRoutes,
            ["stops-in-radius"] = ClientCommand.StopsInRadius,
            ["trip"] = ClientCommand.Trip
        };

    public static async Task InvokeAsync(GrpcChannel channel, ClientCommand command)
    {
        var commandName = Commands.First(entry => entry.Value == command).Key;
        var request = RpcServiceInvoker.CreateRequest(commandName);
        InteractiveRequestParser.Prompt(request);
        if (command == ClientCommand.TranslatedRoutes)
        {
            var timings = await TranslatedRoutesPreparer.PrepareAsync(
                (RoutesRequest)request,
                GeocodingHttpClient);
            Console.WriteLine(
                $"Geoapify origin lookup: {FormatElapsed(timings.OriginElapsed)} ms; " +
                $"destination lookup: {FormatElapsed(timings.DestinationElapsed)} ms.");
        }

        var response = await RpcServiceInvoker.InvokeAsync(channel, commandName, request);
        Console.WriteLine(ResponseProjector.Serialize(response));
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMilliseconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
}
