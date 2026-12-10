using System.Collections;
using System.Reflection;
using System.Text.Json;
using BusGrpc.Client.Shared;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Grpc.Core;
using Grpc.Net.Client;
using Transports;

namespace BusGrpc.Maui;

public partial class MainPage : ContentPage
{
    private const int CompactLayoutBreakpoint = 700;
    private readonly Dictionary<string, string> _fieldValues = new(StringComparer.Ordinal);
    private readonly HttpClient _geocodingHttpClient = new();
    private string _selectedCommand = "alerts";
    private bool? _isCompactLayout;

    public MainPage()
    {
        InitializeComponent();
        CommandList.ItemsSource = RpcServiceInvoker.Commands;
        CompactCommandPicker.ItemsSource = RpcServiceInvoker.Commands.ToList();
        CommandList.SelectedItem = _selectedCommand;
        CompactCommandPicker.SelectedItem = _selectedCommand;
        BuildRequestFields(_selectedCommand);
    }

    private void OnCommandChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not string command)
            return;

        SelectCommand(command);
    }

    private void OnCompactCommandChanged(object? sender, EventArgs e)
    {
        if (CompactCommandPicker.SelectedItem is string command)
            SelectCommand(command);
    }

    private void SelectCommand(string command)
    {
        _selectedCommand = command;
        if (!Equals(CommandList.SelectedItem, command))
            CommandList.SelectedItem = command;
        if (!Equals(CompactCommandPicker.SelectedItem, command))
            CompactCommandPicker.SelectedItem = command;
        BuildRequestFields(command);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);

        if (width <= 0 || height <= 0)
            return;

        var isCompactLayout = width < CompactLayoutBreakpoint;
        if (_isCompactLayout == isCompactLayout)
        {
            if (!isCompactLayout && Math.Abs(MainLayout.HeightRequest - height) > 1)
                MainLayout.HeightRequest = height;
            return;
        }

        _isCompactLayout = isCompactLayout;

        if (isCompactLayout)
            ConfigureCompactLayout();
        else
            ConfigureWideLayout(height);
    }

    private void ConfigureCompactLayout()
    {
        // Compact means the available width is below 700 device-independent pixels:
        // stack the panels vertically and replace the command column with a picker.
        MainLayout.HeightRequest = -1;
        SetRows(MainLayout, GridLength.Auto, GridLength.Auto, GridLength.Auto);
        SetColumns(MainLayout, GridLength.Star);
        MainLayout.Padding = 12;
        MainLayout.RowSpacing = 10;
        MainLayout.ColumnSpacing = 0;

        SetGridPosition(HeaderPanel, 0, 0);
        Grid.SetColumnSpan(HeaderPanel, 1);
        SetGridPosition(CompactPickerBorder, 1, 0);
        SetGridPosition(ContentPanel, 2, 0);
        CommandPanel.IsVisible = false;
        CompactPickerBorder.IsVisible = true;

        SetRows(HeaderContent, GridLength.Auto, GridLength.Auto);
        SetColumns(HeaderContent, GridLength.Star);
        SetGridPosition(ServerControls, 1, 0);
        ServerEntryBorder.ClearValue(WidthRequestProperty);
        HeaderPanel.Padding = new Thickness(14, 12);

        SetRows(ContentPanel, GridLength.Auto, GridLength.Auto);
        ResponsePanel.HeightRequest = 320;
    }

    private void ConfigureWideLayout(double height)
    {
        MainLayout.HeightRequest = height;
        SetRows(MainLayout, new GridLength(72), GridLength.Star);
        SetColumns(MainLayout, new GridLength(280), GridLength.Star);
        MainLayout.Padding = 18;
        MainLayout.RowSpacing = 14;
        MainLayout.ColumnSpacing = 14;

        SetGridPosition(HeaderPanel, 0, 0);
        Grid.SetColumnSpan(HeaderPanel, 2);
        SetGridPosition(CommandPanel, 1, 0);
        SetGridPosition(ContentPanel, 1, 1);
        CommandPanel.IsVisible = true;
        CompactPickerBorder.IsVisible = false;

        SetRows(HeaderContent, GridLength.Auto);
        SetColumns(HeaderContent, GridLength.Star, GridLength.Auto);
        SetGridPosition(ServerControls, 0, 1);
        ServerEntryBorder.WidthRequest = 260;
        HeaderPanel.Padding = new Thickness(22, 12);

        SetRows(ContentPanel, GridLength.Auto, GridLength.Star);
        ResponsePanel.ClearValue(HeightRequestProperty);
    }

    private static void SetRows(Grid grid, params GridLength[] heights)
    {
        grid.RowDefinitions.Clear();
        heights.ToList().ForEach(height => grid.RowDefinitions.Add(new RowDefinition(height)));
    }

    private static void SetColumns(Grid grid, params GridLength[] widths)
    {
        grid.ColumnDefinitions.Clear();
        widths.ToList().ForEach(width => grid.ColumnDefinitions.Add(new ColumnDefinition(width)));
    }

    private static void SetGridPosition(VisualElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
    }

    private void BuildRequestFields(string command)
    {
        _fieldValues.Clear();
        RequestFields.Clear();
        SelectedCommandLabel.Text = command;

        if (!RpcServiceInvoker.Commands.Contains(command, StringComparer.OrdinalIgnoreCase))
            return;

        var request = RpcServiceInvoker.CreateRequest(command);
        BuildFields(request, request.Descriptor.Name);
    }

    private void BuildFields(IMessage message, string fieldPath)
    {
        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            if (field.Name == "key")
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
                Placeholder = !field.HasPresence ? "Required" : "Optional",
                TextColor = Color.FromArgb("#16324F"),
                PlaceholderColor = Color.FromArgb("#98A8B7"),
                BackgroundColor = Color.FromArgb("#F7F9FC")
            };
            entry.TextChanged += (_, e) => _fieldValues[prompt] = e.NewTextValue ?? string.Empty;

            RequestFields.Add(label);
            RequestFields.Add(entry);
        }
    }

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
            if (_selectedCommand is "routes" or "translated-routes")
            {
                if (response is not RoutesResponse routesResponse)
                    throw new InvalidDataException($"The {_selectedCommand} RPC returned an unexpected response type.");

                await Shell.Current.GoToAsync(
                    _selectedCommand == "routes"
                        ? nameof(RoutesPage)
                        : nameof(TranslatedRoutesPage),
                    new Dictionary<string, object>
                    {
                        ["routes"] = ResponseProjector.ProjectRoutes(routesResponse)
                    });
            }
            else
            {
                ResponseEditor.Text = ResponseProjector.Serialize(response);
            }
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

    private async Task<IMessage> InvokeAsync(GrpcChannel channel, string command)
    {
        var request = RpcServiceInvoker.CreateRequest(command);
        ApplyFieldValues(request);
        RpcServiceInvoker.SetKey(request, new Key
        {
            ApiKey = GetBuildApiKey("BusMapsApiKey"),
            CapiHost = "busmaps.com",
            Port = 8443
        });

        if (request is RoutesRequest routesRequest)
        {
            if (command == "translated-routes")
            {
                var geoapifyApiKey = GetBuildApiKey("GeoapifyApiKey");
                await TranslatedRoutesPreparer.PrepareAsync(
                    routesRequest, _geocodingHttpClient, geoapifyApiKey);
            }
        }

        return await RpcServiceInvoker.InvokeAsync(channel, command, request);
    }

    private static string GetBuildApiKey(string metadataKey)
    {
        var apiKey = typeof(MainPage)
            .Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == metadataKey)
            ?.Value;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                $"Build the app with -p:{metadataKey}=<your-api-key> before using this command.");
        }

        return apiKey;
    }

    private void ApplyFieldValues(IMessage message, string fieldPath = "")
    {
        if (string.IsNullOrEmpty(fieldPath))
            fieldPath = message.Descriptor.Name;

        foreach (var field in message.Descriptor.Fields.InFieldNumberOrder())
        {
            if (field.Name == "key")
                continue;

            var prompt = $"{fieldPath}.{field.Name}";
            if (field.FieldType == FieldType.Message)
            {
                if (field.Accessor.HasValue(message))
                    continue;

                var nested = field.MessageType.Parser.ParseFrom(Array.Empty<byte>());
                ApplyFieldValues(nested, prompt);
                field.Accessor.SetValue(message, nested);
                continue;
            }

            if (!_fieldValues.TryGetValue(prompt, out var text) || string.IsNullOrWhiteSpace(text))
                continue;

            if (field.IsRepeated)
            {
                var values = (IList)field.Accessor.GetValue(message);
                foreach (var item in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    values.Add(ProtobufFieldValueParser.Parse(field, item));
                continue;
            }

            field.Accessor.SetValue(message, ProtobufFieldValueParser.Parse(field, text));
        }
    }

}
