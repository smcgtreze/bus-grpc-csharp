using BusGrpc.Client.Shared;
using BusGrpc.Maui.Utilities;

namespace BusGrpc.Maui;

public partial class RoutesPage : ContentPage, IQueryAttributable
{
    public RoutesPage()
    {
        InitializeComponent();
        ResultsView.ItemTemplate = RouteResultsViewFactory.CreateItemTemplate();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("routes", out var value) ||
            value is not ProjectedRoutesResponse response)
        {
            throw new InvalidDataException("Route results were not provided.");
        }

        ResultsView.ItemsSource = response.Routes;
    }
}
