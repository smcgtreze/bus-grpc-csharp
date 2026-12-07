using System.Diagnostics;
using System.Globalization;
using Transports;

namespace BusGrpc.Client.Shared;

public static class TranslatedRoutesPreparer
{
    public static async Task<(TimeSpan OriginElapsed, TimeSpan DestinationElapsed)> PrepareAsync(
        RoutesRequest request,
        HttpClient httpClient)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEOAPIFY_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Set the GEOAPIFY_API_KEY environment variable to use translated-routes.");
        }

        return await PrepareAsync(request, httpClient, apiKey);
    }

    public static async Task<(TimeSpan OriginElapsed, TimeSpan DestinationElapsed)> PrepareAsync(
        RoutesRequest request,
        HttpClient httpClient,
        string apiKey)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        var originTask = GeocodeWithTimingAsync(httpClient, request.Origin, apiKey);
        var destinationTask = GeocodeWithTimingAsync(httpClient, request.Destination, apiKey);
        await Task.WhenAll(originTask, destinationTask);

        var origin = await originTask;
        var destination = await destinationTask;
        request.Origin = FormatLocation(origin.Coordinates);
        request.Destination = FormatLocation(destination.Coordinates);

        return (origin.Elapsed, destination.Elapsed);
    }

    private static async Task<(GeoCoordinates Coordinates, TimeSpan Elapsed)> GeocodeWithTimingAsync(
        HttpClient httpClient,
        string address,
        string apiKey)
    {
        var stopwatch = Stopwatch.StartNew();
        var coordinates = await GeoapifyGeocoder.GeocodeAddressAsync(httpClient, address, apiKey);
        stopwatch.Stop();
        return (coordinates, stopwatch.Elapsed);
    }

    private static string FormatLocation(GeoCoordinates coordinates) =>
        string.Concat(
            coordinates.Latitude.ToString("R", CultureInfo.InvariantCulture),
            ",",
            coordinates.Longitude.ToString("R", CultureInfo.InvariantCulture));
}
