
using AquaGuard.Models;

namespace AquaGuard.Core;

public sealed class DataTransitBus
{
    private readonly Dictionary<DeviceAddress, IDeviceEndpoint>
        endpoints = new();

    public event Action<SystemMessage>? TelemetryReceived;

    public event Action<IDeviceResponse>? ResponseReceived;

    // ENDPOINT REGISTRATION

    internal int RegisteredEndpointCount => endpoints.Count;

    internal void RegisterEndpoint(IDeviceEndpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        ValidateAddress(endpoint.Address);

        if (!endpoints.TryAdd(endpoint.Address, endpoint))
        {
            throw new InvalidOperationException(
                $"An endpoint is already registered for " +
                $"'{endpoint.Address.HabitatId}/" +
                $"{endpoint.Address.DeviceId}'.");
        }
    }

    internal bool UnregisterEndpoint(DeviceAddress address)
    {
        ValidateAddress(address);

        return endpoints.Remove(address);
    }

    internal bool HasEndpoint(DeviceAddress address)
    {
        ValidateAddress(address);

        return endpoints.ContainsKey(address);
    }

    // COMMAND ROUTING

    internal IDeviceResponse SendCommand(IDeviceCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var endpoint = GetEndpoint(command.Address);

        var response = endpoint.HandleCommand(command);

        ValidateResponse(command.Address, response);

        PublishResponse(response);

        return response;
    }

    // QUERY ROUTING

    internal TResponse SendQuery<TResponse>(IDeviceQuery query)
        where TResponse : IDeviceResponse
    {
        ArgumentNullException.ThrowIfNull(query);

        var endpoint = GetEndpoint(query.Address);

        var response = endpoint.HandleQuery(query);

        ValidateResponse(query.Address, response);

        if (response is not TResponse typedResponse)
        {
            throw new InvalidOperationException(
                $"Expected response type " +
                $"'{typeof(TResponse).Name}', but received " +
                $"'{response.GetType().Name}'.");
        }

        PublishResponse(typedResponse);

        return typedResponse;
    }

    // MESSAGE PUBLICATION

    internal void PublishResponse(IDeviceResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        ValidateAddress(response.Address);

        ResponseReceived?.Invoke(response);
    }

    internal void Publish(SystemMessage message)
    {
        TelemetryReceived?.Invoke(message);
    }

    // ROUTING VALIDATION

    private IDeviceEndpoint GetEndpoint(DeviceAddress address)
    {
        ValidateAddress(address);

        if (!endpoints.TryGetValue(address, out var endpoint))
        {
            throw new KeyNotFoundException(
                $"No endpoint is registered for " +
                $"'{address.HabitatId}/{address.DeviceId}'.");
        }

        return endpoint;
    }

    private static void ValidateAddress(DeviceAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (string.IsNullOrWhiteSpace(address.HabitatId))
        {
            throw new ArgumentException(
                "Habitat ID cannot be empty.",
                nameof(address));
        }

        if (string.IsNullOrWhiteSpace(address.DeviceId))
        {
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(address));
        }
    }

    private static void ValidateResponse(
        DeviceAddress expectedAddress,
        IDeviceResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.Address != expectedAddress)
        {
            throw new InvalidOperationException(
                "The response address does not match " +
                "the requested device.");
        }
    }

    // LEGACY COMMUNICATION METHODS
    // Preserved temporarily during migration.

    internal void SendEquipmentCommand(
        EquipmentControlService controls,
        Habitat habitat,
        string deviceId,
        bool isOn)
    {
        controls.SetPower(habitat, deviceId, isOn);

        Publish(new SystemMessage(
            TelemetryKind.EquipmentState,
            habitat.HabitatId,
            deviceId,
            isOn ? "On" : "Off",
            DateTime.UtcNow));
    }

    internal bool SendVisitorFeedingRequest(
        Habitat habitat,
        decimal donation)
    {
        var dispenser = habitat.Equipment
            .OfType<Devices.Equipment.FoodDispenser>()
            .SingleOrDefault();

        return dispenser?.TryDispense(donation) == true;
    }

    internal bool SendFeedingRequest(
        Habitat habitat,
        Func<Habitat, bool> handleFeeding)
    {
        return handleFeeding(habitat);
    }
}
