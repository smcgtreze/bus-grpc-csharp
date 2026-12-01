using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BusGrpc.Client;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Grpc.Net.Client;
using Transports;

namespace BusGrpc.Maui;

public partial class MainPage : ContentPage
{
    private readonly Dictionary<string, string> _fieldValues = new(StringComparer.Ordinal);
    private readonly HttpClient _geocodingHttpClient = new();
    private string _selectedCommand = "alerts";

    public MainPage()
    {
        InitializeComponent();
        CommandList.ItemsSource = RpcCommands.Keys.ToList();
        CommandList.SelectedItem = _selectedCommand;
        BuildRequestFields(_selectedCommand);
    }

    private static readonly IReadOnlyDictionary<string, string> RpcCommands =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["alerts"] = nameof(AlertsRequest),
            ["gtfs-feeds"] = nameof(GtfsFeedsCatalogRequest),
            ["line"] = nameof(LineRequest),
            ["next-departures"] = nameof(NextDeparturesRequest),
            ["pedestrian-matrix"] = nameof(PedestrianMatrixRequest),
            ["pedestrian-route"] = nameof(PedestrianRouteRequest),
            ["vehicle-positions"] = nameof(VehiclePositionsRequest),
            ["routes"] = nameof(RoutesRequest),
            ["translated-routes"] = nameof(RoutesRequest),
            ["stops-in-radius"] = nameof(StopsInRadiusRequest),
            ["trip"] = nameof(TripRequest)
        };

    private void OnCommandChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not string command)
            return;

        _selectedCommand = command;
        BuildRequestFields(command);
    }

    private void BuildRequestFields(string command)
    {
        _fieldValues.Clear();
        RequestFields.Clear();
        SelectedCommandLabel.Text = command;

        if (!RpcCommands.TryGetValue(command, out var requestName))
            return;

        var request = CreateRequest(command);
        BuildFields(request, request.Descriptor.Name);
    }

    private void BuildFields(IMessage message, string fieldPath)
    {
        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            if (commandIsRoutesRequest && field.Name == "key")
                continue;

            var prompt = $"{fieldPath}.{field.Name}";
            if (field.FieldType == FieldType.Message)
            {
                var nested = field.MessageType.Parser.ParseFrom(Array.Empty<byte>());
                BuildFields(nested, prompt);
                continue;
            }

            var label = new Label
            {
                Text = field.IsRepeated ? $"{prompt} (comma-separated)" : prompt,
                TextColor = Color.FromArgb("#526777"),
                FontSize = 12,
                FontAttributes = FontAttributes.Bold
            };
            var entry = new Entry
            {
                Placeholder = field.IsRepeated ? "value 1, value 2" : "Optional",
                TextColor = Color.FromArgb("#16324F"),
                PlaceholderColor = Color.FromArgb("#98A8B7"),
                BackgroundColor = Color.FromArgb("#F7F9FC")
            };
            entry.TextChanged += (_, e) => _fieldValues[prompt] = e.NewTextValue ?? string.Empty;

            RequestFields.Add(label);
            RequestFields.Add(entry);
        }
    }

    private bool commandIsRoutesRequest =>
        _selectedCommand is "routes" or "translated-routes";

    private IMessage CreateRequest(string command) => command switch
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
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    private async void OnExecuteClicked(object? sender, EventArgs e)
    {
        ExecuteButton.IsEnabled = false;
        ExecuteButton.Text = "Running...";
        ResponseEditor.Text = "Calling the gRPC service...";

        try
        {
            if (!Uri.TryCreate(ServerEntry.Text?.Trim(), UriKind.Absolute, out var address) ||
                address.Scheme is not ("http" or "https"))
            {
                throw new ArgumentException("Server address must be an absolute http:// or https:// URL.");
            }

            using var channel = GrpcChannel.ForAddress(address);
            var response = await InvokeAsync(channel, _selectedCommand);
            ResponseEditor.Text = FormatResponse(response);
        }
        catch (Exception exception)
        {
            ResponseEditor.Text = exception switch
            {
                RpcException rpc => $"gRPC error: {rpc.StatusCode}: {rpc.Status.Detail}",
                FormatException format => $"Invalid request value: {format.Message}",
                OverflowException overflow => $"Request value is out of range: {overflow.Message}",
                IOException io => $"Local configuration error: {io.Message}",
                JsonException json => $"Configuration is not valid JSON: {json.Message}",
                UnauthorizedAccessException access => $"Cannot read configuration: {access.Message}",
                InvalidDataException data => $"Invalid configuration: {data.Message}",
                HttpRequestException http => $"Geoapify request failed: {http.Message}",
                InvalidOperationException operation => $"Request could not be completed: {operation.Message}",
                ArgumentException argument => $"Invalid request value: {argument.Message}",
                _ => $"Unexpected error: {exception.Message}"
            };
        }
        finally
        {
            ExecuteButton.IsEnabled = true;
            ExecuteButton.Text = "Execute RPC";
        }
    }

    private async Task<IMessage> InvokeAsync(GrpcChannel channel, string command) =>
        command switch
        {
            "alerts" => await InvokeAsync<AlertsRequest, AlertsResponse>(channel,
                request => new AlertsService.AlertsServiceClient(channel).GetAlertsAsync(request).ResponseAsync),
            "gtfs-feeds" => await InvokeAsync<GtfsFeedsCatalogRequest, GtfsFeedsCatalogResponse>(channel,
                request => new GtfsFeedsCatalogService.GtfsFeedsCatalogServiceClient(channel)
                    .GetGtfsFeedsCatalogAsync(request).ResponseAsync),
            "line" => await InvokeAsync<LineRequest, LineResponse>(channel,
                request => new LineService.LineServiceClient(channel).GetLineAsync(request).ResponseAsync),
            "next-departures" => await InvokeAsync<NextDeparturesRequest, NextDeparturesResponse>(channel,
                request => new NextDeparturesService.NextDeparturesServiceClient(channel)
                    .GetNextDeparturesAsync(request).ResponseAsync),
            "pedestrian-matrix" => await InvokeAsync<PedestrianMatrixRequest, PedestrianMatrixResponse>(channel,
                request => new PedestrianMatrixService.PedestrianMatrixServiceClient(channel)
                    .GetPedestrianMatrixAsync(request).ResponseAsync),
            "pedestrian-route" => await InvokeAsync<PedestrianRouteRequest, PedestrianRouteResponse>(channel,
                request => new PedestrianRouteService.PedestrianRouteServiceClient(channel)
                    .GetPedestrianRouteAsync(request).ResponseAsync),
            "vehicle-positions" => await InvokeAsync<VehiclePositionsRequest, VehiclePositionsResponse>(channel,
                request => new VehiclePositionsService.VehiclePositionsServiceClient(channel)
                    .GetVehiclePositionsAsync(request).ResponseAsync),
            "routes" => await InvokeAsync<RoutesRequest, RoutesResponse>(channel,
                request => new RouteService.RouteServiceClient(channel).GetRoutesAsync(request).ResponseAsync,
                configureRequest: request => request.Key = ReadRoutesKey()),
            "translated-routes" => await InvokeAsync<RoutesRequest, RoutesResponse>(channel,
                request => new RouteService.RouteServiceClient(channel).GetRoutesAsync(request).ResponseAsync,
                configureRequest: request => request.Key = ReadRoutesKey(),
                prepareRequestAsync: PrepareTranslatedRoutesAsync),
            "stops-in-radius" => await InvokeAsync<StopsInRadiusRequest, StopsInRadiusResponse>(channel,
                request => new StopsInRadiusService.StopsInRadiusServiceClient(channel)
                    .GetStopsInRadiusAsync(request).ResponseAsync),
            "trip" => await InvokeAsync<TripRequest, TripResponse>(channel,
                request => new TripService.TripServiceClient(channel).GetTripAsync(request).ResponseAsync),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

    private async Task<TResponse> InvokeAsync<TRequest, TResponse>(
        GrpcChannel channel,
        Func<TRequest, Task<TResponse>> send,
        Action<TRequest>? configureRequest = null,
        Func<TRequest, Task>? prepareRequestAsync = null)
        where TRequest : IMessage<TRequest>, new()
        where TResponse : IMessage<TResponse>
    {
        var request = new TRequest();
        configureRequest?.Invoke(request);
        ApplyFieldValues(request);
        if (prepareRequestAsync is not null)
            await prepareRequestAsync(request);
        return await send(request);
    }

    private void ApplyFieldValues(IMessage message, string fieldPath = "")
    {
        if (string.IsNullOrEmpty(fieldPath))
            fieldPath = message.Descriptor.Name;

        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            var prompt = $"{fieldPath}.{field.Name}";
            if (field.FieldType == FieldType.Message)
            {
                if (field.Accessor.HasValue(message))
                    continue;

                var nested = field.MessageType.Parser.ParseFrom(Array.Empty<byte>());
                ApplyFieldValues(nested, prompt);
                field.Accessor.SetValue(message, nested);
            }
            else if (field.IsRepeated)
            {
                if (!_fieldValues.TryGetValue(prompt, out var text) || string.IsNullOrWhiteSpace(text))
                    continue;

                var values = (IList)field.Accessor.GetValue(message);
                foreach (var item in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var value = ParseValue(field, item);
                    values.Add(value);
                }
            }
            else
            {
                if (!_fieldValues.TryGetValue(prompt, out var text) || string.IsNullOrWhiteSpace(text))
                    continue;
                field.Accessor.SetValue(message, ParseValue(field, text));
            }
        }
    }

    private static object ParseValue(FieldDescriptor field, string input) =>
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

        return new Key { ApiKey = key.ApiKey, CapiHost = key.CapiHost, Port = key.Port };
    }

    private async Task PrepareTranslatedRoutesAsync(RoutesRequest request)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEOAPIFY_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Set the GEOAPIFY_API_KEY environment variable to use translated-routes.");

        var originTask = GeocodeWithTimingAsync(request.Origin, apiKey);
        var destinationTask = GeocodeWithTimingAsync(request.Destination, apiKey);
        await Task.WhenAll(originTask, destinationTask);
        var origin = await originTask;
        var destination = await destinationTask;

        request.Origin = FormatLocation(origin.Coordinates);
        request.Destination = FormatLocation(destination.Coordinates);
    }

    private async Task<(GeoCoordinates Coordinates, TimeSpan Elapsed)> GeocodeWithTimingAsync(
        string address,
        string apiKey)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var coordinates = await GeoapifyGeocoder.GeocodeAddressAsync(_geocodingHttpClient, address, apiKey);
        stopwatch.Stop();
        return (coordinates, stopwatch.Elapsed);
    }

    private static string FormatLocation(GeoCoordinates coordinates) =>
        string.Concat(
            coordinates.Latitude.ToString("R", CultureInfo.InvariantCulture),
            ",",
            coordinates.Longitude.ToString("R", CultureInfo.InvariantCulture));

    private static string FormatResponse(IMessage response)
    {
        if (response is not RoutesResponse routesResponse)
        {
            return JsonSerializer.Serialize(
                JsonDocument.Parse(JsonFormatter.Default.Format(response)).RootElement.Clone(),
                new JsonSerializerOptions { WriteIndented = true });
        }

        var projected = new
        {
            routes = routesResponse.Routes
                .OrderBy(route => route.Duration)
                .Take(3)
        };
        return JsonSerializer.Serialize(projected,
            new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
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
