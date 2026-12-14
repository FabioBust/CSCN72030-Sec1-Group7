using AquaGuard.Models;

namespace AquaGuard.Core;

internal interface IDeviceEndpoint
{
    DeviceAddress Address { get; }
}

internal interface ICommandEndpoint : IDeviceEndpoint
{
    IDeviceResponse HandleCommand(IDeviceCommand command);
}

internal interface IQueryEndpoint : IDeviceEndpoint
{
    IDeviceResponse HandleQuery(IDeviceQuery query);
}
