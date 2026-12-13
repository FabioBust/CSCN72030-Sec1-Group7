using System.Collections.Generic;
using AquaGuard.Devices;
using System;

namespace AquaGuard.Core
{
    public class Habitat
    {
        public string HabitatId { get; }
        public string Name { get; }
        private readonly Dictionary<string, IDevice> _sensors = new();
        private readonly Dictionary<string, IDevice> _equipment = new();
        public IReadOnlyCollection<IDevice> Sensors => _sensors.Values;
        public IReadOnlyCollection<IDevice> Equipment => _equipment.Values;
        public Habitat(string habitatId, string name)
        {
            if (string.IsNullOrWhiteSpace(habitatId))
            {
                throw new ArgumentException(
                    "Habitat ID cannot be empty.",
                    nameof(habitatId));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "Habitat name cannot be empty.",
                    nameof(name));
            }

            HabitatId = habitatId;
            Name = name;
        }

        public void AddSensor(IDevice sensor)
        {
            if (sensor == null)
                throw new ArgumentNullException(nameof(sensor));

            if (sensor.HabitatId != HabitatId)
                throw new ArgumentException(
                    "Sensor belongs to a different habitat.",
                    nameof(sensor));

            if (_equipment.ContainsKey(sensor.DeviceId))
                throw new ArgumentException(
                    "Device ID is already used by equipment.",
                    nameof(sensor));

            _sensors.Add(sensor.DeviceId, sensor);
        }

        public IDevice? GetSensor(string deviceId)
        {
            return _sensors.TryGetValue(deviceId, out var sensor)
                ? sensor
                : null;
        }

        public void AddEquipment(IDevice equipment)
        {
            if (equipment == null)
                throw new ArgumentNullException(nameof(equipment));

            if (equipment.HabitatId != HabitatId)
                throw new ArgumentException(
                    "Equipment belongs to a different habitat.",
                    nameof(equipment));

            if (_sensors.ContainsKey(equipment.DeviceId))
                throw new ArgumentException(
                    "Device ID is already used by a sensor.",
                    nameof(equipment));

            _equipment.Add(equipment.DeviceId, equipment);
        }

        public IDevice? GetEquipment(string deviceId)
        {
            return _equipment.TryGetValue(
                deviceId, out var equipment)
                ? equipment
                : null;
        }



    }
}
