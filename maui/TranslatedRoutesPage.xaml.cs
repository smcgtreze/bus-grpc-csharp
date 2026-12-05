using BusGrpc.Client.Shared;
using BusGrpc.Maui.Utilities;

namespace BusGrpc.Maui;

public partial class TranslatedRoutesPage : ContentPage, IQueryAttributable
{
    public TranslatedRoutesPage()
    {
        InitializeComponent();
        ResultsView.ItemTemplate = RouteResultsViewFactory.CreateItemTemplate();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("routes", out var value) ||
            value is not ProjectedRoutesResponse response)
        {
            throw new InvalidDataException("Translated route results were not provided.");
        }

        ResultsView.ItemsSource = response.Routes;
    }
}
