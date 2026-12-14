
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

        if (GetEndpoint(command.Address) is not ICommandEndpoint endpoint)
        {
            throw new InvalidOperationException(
                "The device does not support commands.");
        }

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

        if (GetEndpoint(query.Address) is not IQueryEndpoint endpoint)
        {
            throw new InvalidOperationException(
                "The device does not support queries.");
        }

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

        NotifySubscribers(ResponseReceived, response);
    }

    internal void Publish(SystemMessage message)
    {
        NotifySubscribers(TelemetryReceived, message);
    }

    private static void NotifySubscribers<T>(
        Action<T>? subscribers,
        T message)
    {
        if (subscribers is null)
            return;

        foreach (Action<T> subscriber in subscribers.GetInvocationList())
        {
            try
            {
                subscriber(message);
            }
            catch (Exception ex)
            {
                // A failed observer must not invalidate an accepted command
                // or prevent delivery to the remaining observers.
                System.Diagnostics.Trace.TraceError(
                    $"Telemetry subscriber failed: {ex}");
            }
        }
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

    internal bool SendFeedingRequest(
        Habitat habitat,
        Func<Habitat, bool> handleFeeding)
    {
        return handleFeeding(habitat);
    }
}
