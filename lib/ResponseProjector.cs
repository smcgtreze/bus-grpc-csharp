using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;
using Transports;

namespace BusGrpc.Client.Shared;

public static class ResponseProjector
{
    private const int nResults = 3;

    public static object Project(IMessage response)
    {
        if (response is not RoutesResponse routesResponse)
        {
            using var document = JsonDocument.Parse(JsonFormatter.Default.Format(response));
            return document.RootElement.Clone();
        }

        return ProjectRoutes(routesResponse);
    }

    public static string Serialize(IMessage response) =>
    JsonSerializer.Serialize(
        Project(response),
        new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

    public static ProjectedRoutesResponse ProjectRoutes(RoutesResponse response) =>
        new()
        {
            Routes = response.Routes
                .OrderBy(route => route.Duration)
                .Take(nResults)
                .Select((route, index) => new ProjectedRoute
                {
                    Position = index + 1,
                    Duration = route.Duration,
                    Transfers = route.Transfers,
                    Sections = route.Sections.Select(section => new ProjectedSection
                    {
                        Type = section.Type,
                        TravelSummary = section.TravelSummary is null
                            ? null
                            : new ProjectedTravelSummary
                            {
                                Duration = section.TravelSummary.Duration,
                                Length = section.TravelSummary.Length
                            },
                        Departure = ProjectDeparture(section.Departure),
                        Arrival = ProjectArrival(section.Arrival),
                        Transport = ProjectTransport(section.Transport),
                        IntermediateStops = section.IntermediateStops.Select(stop => new ProjectedIntermediateStop
                        {
                            Departure = ProjectDeparture(stop.Departure)
                        }).ToArray()
                    }).ToArray(),
                    WalkingDistance = route.WalkingDistance,
                    WalkingDuration = route.WalkingDuration,
                    WalkingCalories = route.WalkingCalories,
                    Co2EmissionKg = route.Co2EmissionKg,
                    Co2SavedComparedToCarKg = route.Co2SavedComparedToCarKg,
                    RegionName = route.RegionName
                })
                .ToArray()
        };

    private static ProjectedTransport? ProjectTransport(Transport? transport) =>
        transport is null
            ? null
            : new ProjectedTransport
            {
                Mode = transport.Mode,
                ShortName = transport.ShortName,
                LongName = transport.LongName,
                WheelchairAccessible = transport.WheelchairAccessible,
                Name = transport.Name
            };

    private static ProjectedDeparture? ProjectDeparture(Departure? departure) =>
        departure is null
            ? null
            : new ProjectedDeparture
            {
                Time = departure.Time,
                Place = ProjectPlace(departure.Place)
            };

    private static ProjectedArrival? ProjectArrival(Arrival? arrival) =>
        arrival is null
            ? null
            : new ProjectedArrival
            {
                Time = arrival.Time,
                RtArrival = arrival.RtArrival,
                Place = ProjectPlace(arrival.Place)
            };

    private static ProjectedPlace? ProjectPlace(Place? place) =>
        place is null
            ? null
            : new ProjectedPlace
            {
                Name = place.Name,
                Type = place.Type,
                Location = place.Location is null
                    ? null
                    : new ProjectedLocation { Lat = place.Location.Lat, Lng = place.Location.Lng },
                WheelchairBoarding = place.WheelchairBoarding
            };
}

public sealed class ProjectedRoutesResponse
{
    public IReadOnlyList<ProjectedRoute> Routes { get; init; } = Array.Empty<ProjectedRoute>();
}

public sealed class ProjectedRoute
{
    [JsonIgnore]
    public int Position { get; init; }

    public int Duration { get; init; }
    public int Transfers { get; init; }
    public IReadOnlyList<ProjectedSection> Sections { get; init; } = Array.Empty<ProjectedSection>();
    public int WalkingDistance { get; init; }
    public int WalkingDuration { get; init; }
    public double WalkingCalories { get; init; }
    public double Co2EmissionKg { get; init; }
    public double Co2SavedComparedToCarKg { get; init; }
    public string RegionName { get; init; } = string.Empty;
}

public sealed class ProjectedSection
{
    public string Type { get; init; } = string.Empty;
    public ProjectedTravelSummary? TravelSummary { get; init; }
    public ProjectedDeparture? Departure { get; init; }
    public ProjectedArrival? Arrival { get; init; }
    public ProjectedTransport? Transport { get; init; }
    public IReadOnlyList<ProjectedIntermediateStop> IntermediateStops { get; init; } =
        Array.Empty<ProjectedIntermediateStop>();
}

public sealed class ProjectedTravelSummary
{
    public int Duration { get; init; }
    public int Length { get; init; }
}

public sealed class ProjectedDeparture
{
    public string Time { get; init; } = string.Empty;
    public ProjectedPlace? Place { get; init; }
}

public sealed class ProjectedArrival
{
    public string Time { get; init; } = string.Empty;
    public string RtArrival { get; init; } = string.Empty;
    public ProjectedPlace? Place { get; init; }
}

public sealed class ProjectedIntermediateStop
{
    public ProjectedDeparture? Departure { get; init; }
}

public sealed class ProjectedPlace
{
    public string Name { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public ProjectedLocation? Location { get; init; }
    public int WheelchairBoarding { get; init; }
}

public sealed class ProjectedLocation
{
    public double Lat { get; init; }
    public double Lng { get; init; }
}

public sealed class ProjectedTransport
{
    public string Mode { get; init; } = string.Empty;
    public string ShortName { get; init; } = string.Empty;
    public string LongName { get; init; } = string.Empty;
    public int WheelchairAccessible { get; init; }
    public string Name { get; init; } = string.Empty;
}
