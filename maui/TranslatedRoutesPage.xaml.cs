using System.Globalization;
using BusGrpc.Client.Shared;
using Microsoft.Maui.Controls.Shapes;

namespace BusGrpc.Maui;

public partial class TranslatedRoutesPage : ContentPage, IQueryAttributable
{
    public TranslatedRoutesPage()
    {
        InitializeComponent();
        RoutesList.ItemTemplate = new DataTemplate(() => new ProjectedRouteCardView());
        RoutesList.EmptyView = CreateLabel("No routes were returned.", 16, "#526777");
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("routes", out var value) ||
            value is not ProjectedRoutesResponse response)
        {
            throw new InvalidDataException("Translated route results were not provided.");
        }

        RoutesList.ItemsSource = response.Routes;
    }

    private static View CreateRouteCard(ProjectedRoute route)
    {
        var content = new VerticalStackLayout { Spacing = 12 };
        var heading = new Grid();
        heading.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        heading.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        heading.Add(CreateLabel($"Option {route.Position}", 18, "#16324F", bold: true));
        heading.Add(CreateLabel(FormatDuration(route.Duration), 16, "#176B87", bold: true), 1);
        content.Add(heading);

        content.Add(CreateLabel(FormatTransfers(route.Transfers), 13, "#526777"));

        foreach (var section in route.Sections)
            content.Add(CreateSection(section));

        if (route.WalkingDistance > 0 || route.WalkingDuration > 0)
        {
            content.Add(CreateLabel(
                $"Walking: {route.WalkingDistance.ToString("N0", CultureInfo.CurrentCulture)} m · " +
                FormatDuration(route.WalkingDuration),
                13,
                "#526777"));
        }

        if (route.Co2SavedComparedToCarKg > 0)
        {
            content.Add(CreateLabel(
                $"Estimated CO2 saved vs. car: {route.Co2SavedComparedToCarKg.ToString("N1", CultureInfo.CurrentCulture)} kg",
                13,
                "#287A55"));
        }

        return new Border
        {
            BackgroundColor = Colors.White,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
            Padding = new Thickness(18),
            Content = content
        };
    }

    private static View CreateSection(ProjectedSection section)
    {
        var content = new VerticalStackLayout { Spacing = 7 };
        content.Add(CreateLabel(GetSectionTitle(section), 14, "#16324F", bold: true));

        var departure = FormatStop(section.Departure?.Place, section.Departure?.Time);
        if (departure.Length > 0)
            content.Add(CreateLabel($"From  {departure}", 13, "#526777"));

        var arrival = FormatStop(section.Arrival?.Place, section.Arrival?.Time);
        if (arrival.Length > 0)
            content.Add(CreateLabel($"To      {arrival}", 13, "#526777"));

        if (section.TravelSummary is not null)
        {
            content.Add(CreateLabel(
                $"Leg: {FormatDuration(section.TravelSummary.Duration)} · " +
                $"{section.TravelSummary.Length.ToString("N0", CultureInfo.CurrentCulture)} m",
                12,
                "#718096"));
        }

        var intermediateStops = section.IntermediateStops
            .Select(stop => stop.Departure?.Place?.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
        if (intermediateStops.Length > 0)
            content.Add(CreateLabel($"Via: {string.Join(" → ", intermediateStops)}", 12, "#718096"));

        return new Border
        {
            BackgroundColor = Color.FromArgb("#F7F9FC"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Padding = new Thickness(14),
            Content = content
        };
    }

    private static string GetSectionTitle(ProjectedSection section)
    {
        var transport = section.Transport;
        var mode = transport?.Mode;
        var lineName = FirstNonEmpty(transport?.ShortName, transport?.LongName, transport?.Name);
        var title = string.Join(" · ", new[] { mode, lineName }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(title))
            title = section.Type;

        return string.IsNullOrWhiteSpace(title)
            ? "Journey segment"
            : CultureInfo.CurrentCulture.TextInfo.ToTitleCase(title);
    }

    private static string FormatStop(ProjectedPlace? place, string? time)
    {
        var name = place?.Name;
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(time))
            return string.Empty;

        if (string.IsNullOrWhiteSpace(name))
            return time!;
        if (string.IsNullOrWhiteSpace(time))
            return name;

        return $"{name} · {time}";
    }

    private static string FormatTransfers(int transfers) =>
        transfers switch
        {
            0 => "Direct journey",
            1 => "1 transfer",
            _ => $"{transfers} transfers"
        };

    private static string FormatDuration(int seconds)
    {
        var duration = TimeSpan.FromSeconds(Math.Max(0, seconds));
        if (duration.TotalHours >= 1)
            return $"{(int)duration.TotalHours} hr {duration.Minutes} min";

        return $"{Math.Ceiling(duration.TotalMinutes):0} min";
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static Label CreateLabel(string text, int fontSize, string color, bool bold = false) =>
        new()
        {
            Text = text,
            FontSize = fontSize,
            TextColor = Color.FromArgb(color),
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None
        };

    private async void OnBackClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("..");

    private sealed class ProjectedRouteCardView : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext is ProjectedRoute route
                ? CreateRouteCard(route)
                : null;
            Margin = new Thickness(0, 0, 0, 14);
        }
    }
}
