using Google.Protobuf;
using Grpc.Net.Client;
using Transports;

namespace BusGrpc.Client.Shared;

public static class RpcServiceInvoker
{
    public static IReadOnlyList<string> Commands { get; } = Array.AsReadOnly(new[]
    {
        "alerts",
        "gtfs-feeds",
        "line",
        "next-departures",
        "pedestrian-matrix",
        "pedestrian-route",
        "vehicle-positions",
        "routes",
        "translated-routes",
        "stops-in-radius",
        "trip"
    });

    public static IMessage CreateRequest(string command) =>
        command switch
        {
            "alerts" => new AlertsRequest(),
            "gtfs-feeds" => new GtfsFeedsCatalogRequest(),
            "line" => new LineRequest(),
            "next-departures" => new NextDeparturesRequest(),
            "pedestrian-matrix" => new PedestrianMatrixRequest(),
            "pedestrian-route" => new PedestrianRouteRequest(),
            "vehicle-positions" => new VehiclePositionsRequest(),
            "routes" or "translated-routes" => new RoutesRequest(),
            "stops-in-radius" => new StopsInRadiusRequest(),
            "trip" => new TripRequest(),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown RPC.")
        };

    public static Task<IMessage> InvokeAsync(GrpcChannel channel, string command, IMessage request) =>
        command switch
        {
            "alerts" => SendAsync<AlertsRequest, AlertsResponse>(request,
                value => new AlertsService.AlertsServiceClient(channel).GetAlertsAsync(value).ResponseAsync),
            "gtfs-feeds" => SendAsync<GtfsFeedsCatalogRequest, GtfsFeedsCatalogResponse>(request,
                value => new GtfsFeedsCatalogService.GtfsFeedsCatalogServiceClient(channel)
                    .GetGtfsFeedsCatalogAsync(value).ResponseAsync),
            "line" => SendAsync<LineRequest, LineResponse>(request,
                value => new LineService.LineServiceClient(channel).GetLineAsync(value).ResponseAsync),
            "next-departures" => SendAsync<NextDeparturesRequest, NextDeparturesResponse>(request,
                value => new NextDeparturesService.NextDeparturesServiceClient(channel)
                    .GetNextDeparturesAsync(value).ResponseAsync),
            "pedestrian-matrix" => SendAsync<PedestrianMatrixRequest, PedestrianMatrixResponse>(request,
                value => new PedestrianMatrixService.PedestrianMatrixServiceClient(channel)
                    .GetPedestrianMatrixAsync(value).ResponseAsync),
            "pedestrian-route" => SendAsync<PedestrianRouteRequest, PedestrianRouteResponse>(request,
                value => new PedestrianRouteService.PedestrianRouteServiceClient(channel)
                    .GetPedestrianRouteAsync(value).ResponseAsync),
            "vehicle-positions" => SendAsync<VehiclePositionsRequest, VehiclePositionsResponse>(request,
                value => new VehiclePositionsService.VehiclePositionsServiceClient(channel)
                    .GetVehiclePositionsAsync(value).ResponseAsync),
            "routes" or "translated-routes" => SendAsync<RoutesRequest, RoutesResponse>(request,
                value => new RouteService.RouteServiceClient(channel).GetRoutesAsync(value).ResponseAsync,
                value =>
                {
                    if (string.IsNullOrWhiteSpace(value.Key?.ApiKey))
                        value.Key = RoutesKeyReader.ReadFromApplicationDirectory();
                }),
            "stops-in-radius" => SendAsync<StopsInRadiusRequest, StopsInRadiusResponse>(request,
                value => new StopsInRadiusService.StopsInRadiusServiceClient(channel)
                    .GetStopsInRadiusAsync(value).ResponseAsync),
            "trip" => SendAsync<TripRequest, TripResponse>(request,
                value => new TripService.TripServiceClient(channel).GetTripAsync(value).ResponseAsync),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown RPC.")
        };

    private static async Task<IMessage> SendAsync<TRequest, TResponse>(
        IMessage request,
        Func<TRequest, Task<TResponse>> send,
        Action<TRequest>? configureRequest = null)
        where TRequest : IMessage
        where TResponse : IMessage
    {
        if (request is not TRequest typedRequest)
            throw new ArgumentException($"Command request must be a {typeof(TRequest).Name}.", nameof(request));

        configureRequest?.Invoke(typedRequest);
        return await send(typedRequest);
    }
}
