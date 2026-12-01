using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;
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

internal sealed class RoutesClientConfig
{
    [JsonPropertyName("routesKey")]
    public RoutesKeyConfig? RoutesKey { get; set; }
}

internal sealed class RoutesKeyConfig
{
    [JsonPropertyName("apiKey")]
    public string? ApiKey { get; set; }

    [JsonPropertyName("capiHost")]
    public string? CapiHost { get; set; }

    [JsonPropertyName("port")]
    public int Port { get; set; }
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

    public static Task InvokeAsync(GrpcChannel channel, ClientCommand command) =>
        command switch
        {
            ClientCommand.Alerts => SendAsync<AlertsRequest, AlertsResponse>(
                request => new AlertsService.AlertsServiceClient(channel).GetAlertsAsync(request).ResponseAsync),
            ClientCommand.GtfsFeeds => SendAsync<GtfsFeedsCatalogRequest, GtfsFeedsCatalogResponse>(
                request => new GtfsFeedsCatalogService.GtfsFeedsCatalogServiceClient(channel)
                    .GetGtfsFeedsCatalogAsync(request).ResponseAsync),
            ClientCommand.Line => SendAsync<LineRequest, LineResponse>(
                request => new LineService.LineServiceClient(channel).GetLineAsync(request).ResponseAsync),
            ClientCommand.NextDepartures => SendAsync<NextDeparturesRequest, NextDeparturesResponse>(
                request => new NextDeparturesService.NextDeparturesServiceClient(channel)
                    .GetNextDeparturesAsync(request).ResponseAsync),
            ClientCommand.PedestrianMatrix => SendAsync<PedestrianMatrixRequest, PedestrianMatrixResponse>(
                request => new PedestrianMatrixService.PedestrianMatrixServiceClient(channel)
                    .GetPedestrianMatrixAsync(request).ResponseAsync),
            ClientCommand.PedestrianRoute => SendAsync<PedestrianRouteRequest, PedestrianRouteResponse>(
                request => new PedestrianRouteService.PedestrianRouteServiceClient(channel)
                    .GetPedestrianRouteAsync(request).ResponseAsync),
            ClientCommand.VehiclePositions => SendAsync<VehiclePositionsRequest, VehiclePositionsResponse>(
                request => new VehiclePositionsService.VehiclePositionsServiceClient(channel)
                    .GetVehiclePositionsAsync(request).ResponseAsync),
            ClientCommand.Routes => SendAsync<RoutesRequest, RoutesResponse>(
                request => new RouteService.RouteServiceClient(channel).GetRoutesAsync(request).ResponseAsync,
                configureRequest: request => request.Key = ReadRoutesKey()),
            ClientCommand.TranslatedRoutes => SendAsync<RoutesRequest, RoutesResponse>(
                request => new RouteService.RouteServiceClient(channel).GetRoutesAsync(request).ResponseAsync,
                configureRequest: request => request.Key = ReadRoutesKey(),
                prepareRequestAsync: PrepareTranslatedRoutesAsync),
            ClientCommand.StopsInRadius => SendAsync<StopsInRadiusRequest, StopsInRadiusResponse>(
                request => new StopsInRadiusService.StopsInRadiusServiceClient(channel)
                    .GetStopsInRadiusAsync(request).ResponseAsync),
            ClientCommand.Trip => SendAsync<TripRequest, TripResponse>(
                request => new TripService.TripServiceClient(channel).GetTripAsync(request).ResponseAsync),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown RPC.")
        };

    private static async Task SendAsync<TRequest, TResponse>(
        Func<TRequest, Task<TResponse>> send,
        Action<TRequest>? configureRequest = null,
        Func<TRequest, Task>? prepareRequestAsync = null)
        where TRequest : IMessage<TRequest>, new()
        where TResponse : IMessage<TResponse>, new()
    {
        var request = new TRequest();
        configureRequest?.Invoke(request);
        InteractiveRequestParser.Prompt(request);
        if (prepareRequestAsync is not null)
            await prepareRequestAsync(request);

        var response = await send(request);
        Console.WriteLine(JsonSerializer.Serialize(
            ProjectResponse(response),
            new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            }));
    }

    private static object ProjectResponse<TResponse>(TResponse response)
        where TResponse : IMessage
    {
        if (response is not RoutesResponse routesResponse)
        {
            using var document = JsonDocument.Parse(JsonFormatter.Default.Format(response));
            return document.RootElement.Clone();
        }

        return new
        {
            routes = routesResponse.Routes
                .OrderBy(route => route.Duration)
                .Take(3)
                .Select(route => new
                {
                    route.Duration,
                    route.Transfers,
                    sections = route.Sections.Select(section => new
                    {
                        section.Type,
                        travelSummary = section.TravelSummary is null
                            ? null
                            : new
                            {
                                section.TravelSummary.Duration,
                                section.TravelSummary.Length
                            },
                        departure = ProjectDeparture(section.Departure),
                        arrival = ProjectArrival(section.Arrival),
                        transport = ProjectTransport(section.Transport),
                        intermediateStops = section.IntermediateStops.Select(stop => new
                        {
                            departure = ProjectDeparture(stop.Departure)
                        })
                    }),
                    route.WalkingDistance,
                    route.WalkingDuration,
                    route.WalkingCalories,
                    route.Co2EmissionKg,
                    route.Co2SavedComparedToCarKg,
                    route.RegionName
                })
        };
    }

    private static object? ProjectDeparture(Departure? departure) =>
        departure is null ? null : new
        {
            departure.Time,
            place = ProjectPlace(departure.Place)
        };

    private static object? ProjectArrival(Arrival? arrival) =>
        arrival is null ? null : new
        {
            arrival.Time,
            arrival.RtArrival,
            place = ProjectPlace(arrival.Place)
        };

    private static object? ProjectPlace(Place? place) =>
        place is null ? null : new
        {
            place.Name,
            place.Type,
            location = place.Location is null
                ? null
                : new { place.Location.Lat, place.Location.Lng },
            place.WheelchairBoarding
        };

    private static object? ProjectTransport(Transport? transport) =>
        transport is null ? null : new
        {
            transport.Mode,
            transport.ShortName,
            transport.LongName,
            transport.WheelchairAccessible,
            transport.Name
        };

    private static Key ReadRoutesKey()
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

    private static async Task PrepareTranslatedRoutesAsync(RoutesRequest request)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEOAPIFY_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Set the GEOAPIFY_API_KEY environment variable to use translated-routes.");
        }

        var originTask = GeocodeWithTimingAsync(request.Origin, apiKey);
        var destinationTask = GeocodeWithTimingAsync(request.Destination, apiKey);
        await Task.WhenAll(originTask, destinationTask);

        var origin = await originTask;
        var destination = await destinationTask;
        Console.WriteLine(
            $"Geoapify origin lookup: {FormatElapsed(origin.Elapsed)} ms; " +
            $"destination lookup: {FormatElapsed(destination.Elapsed)} ms.");

        request.Origin = FormatLocation(origin.Coordinates);
        request.Destination = FormatLocation(destination.Coordinates);
    }

    private static async Task<(GeoCoordinates Coordinates, TimeSpan Elapsed)> GeocodeWithTimingAsync(
        string address,
        string apiKey)
    {
        var stopwatch = Stopwatch.StartNew();
        var coordinates = await GeoapifyGeocoder.GeocodeAddressAsync(
            GeocodingHttpClient,
            address,
            apiKey);
        stopwatch.Stop();
        return (coordinates, stopwatch.Elapsed);
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture);

    private static string FormatLocation(GeoCoordinates coordinates) =>
        string.Concat(
            coordinates.Latitude.ToString("R", CultureInfo.InvariantCulture),
            ",",
            coordinates.Longitude.ToString("R", CultureInfo.InvariantCulture));
}
