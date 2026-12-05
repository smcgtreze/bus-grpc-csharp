using System.Collections;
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
    private readonly Dictionary<string, string> _fieldValues = new(StringComparer.Ordinal);
    private readonly HttpClient _geocodingHttpClient = new();
    private string _selectedCommand = "alerts";

    public MainPage()
    {
        InitializeComponent();
        CommandList.ItemsSource = RpcServiceInvoker.Commands;
        CommandList.SelectedItem = _selectedCommand;
        BuildRequestFields(_selectedCommand);
    }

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

        if (!RpcServiceInvoker.Commands.Contains(command, StringComparer.OrdinalIgnoreCase))
            return;

        var request = RpcServiceInvoker.CreateRequest(command);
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
        if (command == "translated-routes")
            await TranslatedRoutesPreparer.PrepareAsync((RoutesRequest)request, _geocodingHttpClient);

        return await RpcServiceInvoker.InvokeAsync(channel, command, request);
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
                    var value = ProtobufFieldValueParser.Parse(field, item);
                    values.Add(value);
                }
            }
            else
            {
                if (!_fieldValues.TryGetValue(prompt, out var text) || string.IsNullOrWhiteSpace(text))
                    continue;
                field.Accessor.SetValue(message, ProtobufFieldValueParser.Parse(field, text));
            }
        }
    }

}
