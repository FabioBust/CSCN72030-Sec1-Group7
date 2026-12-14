
using AquaGuard.Models;
using AquaGuard.Data;
using AquaGuard.Devices.Equipment;
using Microsoft.Data.Sqlite;

namespace AquaGuard.Core
{
    public sealed class Hub
    {
        private readonly AuthenticationService authentication;
        private readonly EquipmentControlService controls;
        private readonly DataTransitBus bus;
        private readonly Dictionary<string, Habitat> habitats;
        private readonly Func<Habitat, bool>? handleFeeding;
        private readonly DataLogger? logger;

        private readonly Dictionary<
            (string, string),
            SensorThresholds?>
            sensorInputs = new();

        private readonly Dictionary<string, string>
            thresholdDirectories = new();

        private readonly AlertManager alertManager = new();

        private readonly List<AlarmTransition>
            pendingAlarmHistory = new();

        public DataTransitBus Bus => bus;

        public IReadOnlyCollection<Habitat> Habitats =>
            habitats.Values;

        internal bool SensorLoggingFailed { get; private set; }

        internal bool AlarmLoggingFailed { get; private set; }

        internal bool ThresholdConfigurationFailed { get; set; }

        internal IReadOnlyList<Alert> ActiveAlerts =>
            alertManager.ActiveAlerts;

        // CONSTRUCTORS

        public Hub(
            AuthenticationService authentication,
            DataTransitBus bus,
            IEnumerable<Habitat> habitats,
            Func<Habitat, bool>? handleFeeding = null)
            : this(
                authentication,
                bus,
                habitats,
                handleFeeding,
                null)
        {
        }

        internal Hub(
            AuthenticationService authentication,
            DataTransitBus bus,
            IEnumerable<Habitat> habitats,
            Func<Habitat, bool>? handleFeeding,
            DataLogger? logger)
        {
            this.authentication = authentication;
            this.bus = bus;

            this.habitats = habitats.ToDictionary(
                habitat => habitat.HabitatId);

            this.handleFeeding = handleFeeding;
            this.logger = logger;

            controls = new EquipmentControlService(
                authentication,
                logger);

            foreach (var habitat in this.habitats.Values)
            {
                RegisterEquipmentEndpoints(habitat);
            }
        }

        // HISTORY AND EVENTS

        internal IReadOnlyList<HabitatHistoryEntry> ReadHabitatHistory(
            string habitatId,
            DateTimeOffset through,
            int offset,
            int limit,
            bool includeSensorReadings = true,
            string? eventKind = null)
        {
            authentication.RequireStaff();

            Habitat habitat = GetHabitat(habitatId);

            return logger?.ReadHabitatHistory(
                habitat.HabitatId,
                through,
                offset,
                limit,
                includeSensorReadings,
                eventKind) ?? [];
        }

        // HABITAT REGISTRATION

        public void RegisterHabitat(Habitat habitat)
        {
            ArgumentNullException.ThrowIfNull(habitat);

            habitats.Add(
                habitat.HabitatId,
                habitat);

            RegisterEquipmentEndpoints(habitat);
        }

        private Habitat GetHabitat(string habitatId)
        {
            return habitats.TryGetValue(
                habitatId,
                out var habitat)
                ? habitat
                : throw new KeyNotFoundException(
                    $"Unknown habitat '{habitatId}'.");
        }

        // EQUIPMENT ENDPOINT REGISTRATION

        private void RegisterEquipmentEndpoints(
            Habitat habitat)
        {
            foreach (var equipment in habitat.Equipment)
            {
                bus.RegisterEndpoint(
                    new EquipmentEndpoint(
                        habitat,
                        equipment,
                        controls));
            }
        }

        private DeviceAddress GetEquipmentAddress(
            string habitatId,
            string deviceId)
        {
            var habitat = GetHabitat(habitatId);

            var equipment = habitat.GetEquipment(deviceId)
                ?? throw new InvalidOperationException(
                    $"Unknown equipment '{deviceId}'.");

            var address = new DeviceAddress(
                habitatId,
                deviceId);

            if (!bus.HasEndpoint(address))
            {
                bus.RegisterEndpoint(
                    new EquipmentEndpoint(
                        habitat,
                        equipment,
                        controls));
            }

            return address;
        }

        // SENSOR ENDPOINT REGISTRATION

        public void RegisterSensorInput(
            string habitatId,
            string deviceId,
            Func<double?> read) =>
            RegisterSensorInput(
                habitatId,
                deviceId,
                read,
                null);

        internal void RegisterSensorInput(
            string habitatId,
            string deviceId,
            Func<double?> read,
            string? unit,
            SensorThresholds? thresholds = null)
        {
            ArgumentNullException.ThrowIfNull(read);

            if (GetHabitat(habitatId).GetSensor(deviceId) is null)
            {
                throw new KeyNotFoundException(
                    $"Unknown sensor '{deviceId}'.");
            }

            var key = (habitatId, deviceId);

            if (sensorInputs.ContainsKey(key))
            {
                throw new InvalidOperationException(
                    "Sensor input is already registered.");
            }

            var address = new DeviceAddress(
                habitatId,
                deviceId);

            var endpoint = new SensorEndpoint(
                address,
                read,
                unit);

            bus.RegisterEndpoint(endpoint);

            sensorInputs.Add(
                key,
                thresholds);
        }

        // SENSOR THRESHOLD CONFIGURATION

        internal void RegisterThresholdDirectory(
            string habitatId,
            string directory)
        {
            thresholdDirectories[habitatId] = directory;
        }

        internal void SetSensorThresholds(
            string habitatId,
            string deviceId,
            SensorThresholds thresholds)
        {
            authentication.RequireStaff();

            ArgumentNullException.ThrowIfNull(thresholds);

            if (!thresholds.IsValid)
            {
                throw new ArgumentException(
                    "Invalid sensor threshold values.",
                    nameof(thresholds));
            }

            var habitat = GetHabitat(habitatId);

            if (habitat.GetSensor(deviceId) is null)
            {
                throw new KeyNotFoundException(
                    $"Unknown sensor '{deviceId}'.");
            }

            var key = (habitatId, deviceId);

            if (!sensorInputs.ContainsKey(key))
            {
                throw new InvalidOperationException(
                    "Sensor input is not registered.");
            }

            if (thresholdDirectories.TryGetValue(
                habitatId,
                out string? directory))
            {
                var configuration =
                    new Dictionary<string, SensorThresholds>();

                foreach (var entry in sensorInputs)
                {
                    if (entry.Key.Item1 == habitatId &&
                        entry.Value is { } existing)
                    {
                        configuration[entry.Key.Item2] = existing;
                    }
                }

                configuration[deviceId] = thresholds;

                HabitatFileSources.SaveThresholds(
                    directory,
                    configuration);
            }

            sensorInputs[key] = thresholds;
        }

        internal SensorThresholds? GetSensorThresholds(
            string habitatId,
            string deviceId)
        {
            authentication.RequireStaff();

            return sensorInputs.GetValueOrDefault(
                (habitatId, deviceId));
        }

        // SENSOR POLLING THROUGH DATA TRANSIT BUS

        public IReadOnlyList<SensorDisplay> PollHabitatSensors()
        {
            var readings = new List<SensorDisplay>();

            List<LoggedSensorReading>? batch =
                logger is null ? null : new();

            foreach (var habitat in habitats.Values)
            {
                foreach (var sensor in habitat.Sensors)
                {
                    var address = new DeviceAddress(
                        habitat.HabitatId,
                        sensor.DeviceId);

                    sensorInputs.TryGetValue(
                        (habitat.HabitatId, sensor.DeviceId),
                        out var thresholds);

                    SensorReadingResponse response;

                    if (bus.HasEndpoint(address))
                    {
                        response =
                            bus.SendQuery<SensorReadingResponse>(
                                new SensorReadingRequest(address));
                    }
                    else
                    {
                        response = new SensorReadingResponse(
                            address,
                            null,
                            null,
                            DateTimeOffset.UtcNow);
                    }

                    double? value = response.Value;

                    DateTimeOffset timestamp =
                        response.Timestamp;

                    EnvironmentalSeverity? classification =
                        value is double valid &&
                        double.IsFinite(valid)
                            ? thresholds?.Classify(valid)
                            : null;

                    if (classification is { } severity)
                    {
                        var transition = alertManager.Evaluate(
                            habitat.HabitatId,
                            sensor.DeviceId,
                            severity,
                            timestamp);

                        if (logger is not null &&
                            transition is not null)
                        {
                            pendingAlarmHistory.Add(transition);
                        }
                    }

                    var display = new SensorDisplay(
                        habitat.HabitatId,
                        sensor.DeviceId,
                        value)
                    {
                        SensorName = sensor.Name,
                        Unit = response.Unit,
                        Classification = classification
                    };

                    readings.Add(display);

                    // Preserve existing telemetry subscribers
                    // during the message bus migration.

                    bus.Publish(new SystemMessage(
                        TelemetryKind.SensorReading,
                        display.HabitatId,
                        display.DeviceId,
                        value.HasValue
                            ? display.Reading
                            : null,
                        timestamp.UtcDateTime));

                    if (value is double measured &&
                        double.IsFinite(measured))
                    {
                        batch?.Add(new LoggedSensorReading(
                            display.HabitatId,
                            display.DeviceId,
                            measured,
                            display.Unit,
                            timestamp));
                    }
                }
            }

            // Persist sensor readings.

            if (logger is not null &&
                batch is { Count: > 0 })
            {
                try
                {
                    logger.LogSensorReadings(batch);

                    SensorLoggingFailed = false;
                }
                catch (SqliteException)
                {
                    SensorLoggingFailed = true;
                }
            }

            // Persist pending alarm transitions.

            if (logger is not null &&
                pendingAlarmHistory.Count > 0)
            {
                try
                {
                    logger.LogAlarmTransitions(
                        pendingAlarmHistory);

                    pendingAlarmHistory.Clear();

                    AlarmLoggingFailed = false;
                }
                catch (SqliteException)
                {
                    AlarmLoggingFailed = true;
                }
            }

            return readings;
        }

        // LEGACY SENSOR COMMUNICATION
        // Preserved temporarily for compatibility.

        public void PublishSensorReading(DeviceTelemetry reading)
        {
            ArgumentNullException.ThrowIfNull(reading);

            bus.Publish(new SystemMessage(
                TelemetryKind.SensorReading,
                reading.HabitatId,
                reading.DeviceId,
                reading.Value,
                reading.Timestamp));
        }

        public IReadOnlyList<SensorDisplay> PollSensors(
            SensorMonitor monitor)
        {
            var readings = monitor.Poll();

            foreach (var reading in readings)
            {
                bus.Publish(new SystemMessage(
                    TelemetryKind.SensorReading,
                    reading.HabitatId,
                    reading.DeviceId,
                    reading.Value.HasValue
                        ? reading.Reading
                        : null,
                    DateTime.UtcNow));
            }

            return readings;
        }

        // EQUIPMENT STATUS TELEMETRY

        internal EquipmentStatusResponse GetEquipmentStatus(
            string habitatId,
            string deviceId)
        {
            authentication.RequireStaff();

            var address = GetEquipmentAddress(
                habitatId,
                deviceId);

            return bus.SendQuery<EquipmentStatusResponse>(
                new EquipmentStatusRequest(address));
        }

        internal IReadOnlyList<EquipmentStatusResponse>
            PollEquipmentStatuses(string habitatId)
        {
            authentication.RequireStaff();

            var habitat = GetHabitat(habitatId);

            var statuses = new List<EquipmentStatusResponse>();

            foreach (var equipment in habitat.Equipment)
            {
                statuses.Add(
                    GetEquipmentStatus(
                        habitatId,
                        equipment.DeviceId));
            }

            return statuses;
        }

        // EQUIPMENT POWER CONTROL

        public void SetEquipmentPower(
            string habitatId,
            string deviceId,
            bool isOn)
        {
            authentication.RequireStaff();

            var address = GetEquipmentAddress(
                habitatId,
                deviceId);

            SendEquipmentCommand(
                new EquipmentPowerCommand(
                    address,
                    isOn));
        }

        // EQUIPMENT PERCENTAGE CONTROL

        public void SetEquipmentPercentage(
            string habitatId,
            string deviceId,
            int percentage)
        {
            authentication.RequireStaff();

            var address = GetEquipmentAddress(
                habitatId,
                deviceId);

            SendEquipmentCommand(
                new EquipmentPercentageCommand(
                    address,
                    percentage));
        }

        // HEATER / CHILLER CONTROL

        internal void SetHeaterTarget(
            string habitatId,
            string deviceId,
            decimal target)
        {
            authentication.RequireStaff();

            var address = GetEquipmentAddress(
                habitatId,
                deviceId);

            SendEquipmentCommand(
                new HeaterTargetCommand(
                    address,
                    target));
        }

        // EQUIPMENT COMMAND ROUTING

        private void SendEquipmentCommand(
            IDeviceCommand command)
        {
            var response = bus.SendCommand(command);

            if (response is not EquipmentStatusResponse status)
            {
                throw new InvalidOperationException(
                    "Invalid equipment command response.");
            }

            // Preserve legacy telemetry during migration.

            if (status.CommandValue is not null)
            {
                bus.Publish(new SystemMessage(
                    TelemetryKind.EquipmentState,
                    status.Address.HabitatId,
                    status.Address.DeviceId,
                    status.CommandValue,
                    status.Timestamp.UtcDateTime));
            }
        }

        // STAFF FEEDING REQUEST

        public bool RequestFeeding(string habitatId)
        {
            authentication.RequireStaff();

            Habitat habitat = GetHabitat(habitatId);

            return handleFeeding is not null &&
                bus.SendFeedingRequest(
                    habitat,
                    handleFeeding);
        }

        // VISITOR FEEDING DEVICE ADDRESS

        private DeviceAddress? GetFeedingAddress(
            string habitatId)
        {
            var habitat = GetHabitat(habitatId);

            var dispenser = habitat.Equipment
                .OfType<FoodDispenser>()
                .SingleOrDefault();

            return dispenser is null
                ? null
                : GetEquipmentAddress(
                    habitatId,
                    dispenser.DeviceId);
        }

        // VISITOR FEEDING ELIGIBILITY

        public bool CanFeed(string habitatId)
        {
            var address = GetFeedingAddress(habitatId);

            if (address is null)
                return false;

            var response =
                bus.SendQuery<FeedingEligibilityResponse>(
                    new FeedingEligibilityRequest(address));

            return response.CanFeed;
        }

        // VISITOR FEEDING REQUEST

        public bool RequestVisitorFeeding(
            string habitatId,
            decimal simulatedDonationCad)
        {
            var address = GetFeedingAddress(habitatId);

            if (address is null)
                return false;

            var response = bus.SendCommand(
                new FeedingCommand(
                    address,
                    simulatedDonationCad));

            if (response is not FeedingResult result)
            {
                throw new InvalidOperationException(
                    "Invalid feeding command response.");
            }

            return result.Accepted;
        }
    }
}