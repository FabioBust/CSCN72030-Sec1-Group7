
using AquaGuard.Models;

namespace AquaGuard.Core;

internal interface IDeviceEndpoint
{
    DeviceAddress Address { get; }

    IDeviceResponse HandleCommand(IDeviceCommand command);

    IDeviceResponse HandleQuery(IDeviceQuery query);
}
