using System.Collections;

namespace BusGrpc.Maui.Utilities;

public partial class EndpointResultsView : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(EndpointResultsView), string.Empty,
            propertyChanged: (bindable, _, value) =>
                ((EndpointResultsView)bindable).TitleLabel.Text = (string?)value ?? string.Empty);

    public static readonly BindableProperty SubtitleProperty =
        BindableProperty.Create(nameof(Subtitle), typeof(string), typeof(EndpointResultsView), string.Empty,
            propertyChanged: (bindable, _, value) =>
                ((EndpointResultsView)bindable).SubtitleLabel.Text = (string?)value ?? string.Empty);

    public static readonly BindableProperty EmptyMessageProperty =
        BindableProperty.Create(nameof(EmptyMessage), typeof(string), typeof(EndpointResultsView), string.Empty,
            propertyChanged: (bindable, _, value) =>
                ((EndpointResultsView)bindable).EmptyMessageLabel.Text = (string?)value ?? string.Empty);

    public static readonly BindableProperty ItemTemplateProperty =
        BindableProperty.Create(nameof(ItemTemplate), typeof(DataTemplate), typeof(EndpointResultsView), null,
            propertyChanged: (bindable, _, value) =>
                ((EndpointResultsView)bindable).ResultsList.ItemTemplate = (DataTemplate?)value);

    public static readonly BindableProperty ItemsSourceProperty =
        BindableProperty.Create(nameof(ItemsSource), typeof(IEnumerable), typeof(EndpointResultsView), null,
            propertyChanged: (bindable, _, value) =>
                ((EndpointResultsView)bindable).ResultsList.ItemsSource = (IEnumerable?)value);

    public EndpointResultsView()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string EmptyMessage
    {
        get => (string)GetValue(EmptyMessageProperty);
        set => SetValue(EmptyMessageProperty, value);
    }

    public DataTemplate? ItemTemplate
    {
        get => (DataTemplate?)GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    private async void OnBackClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("..");
}
