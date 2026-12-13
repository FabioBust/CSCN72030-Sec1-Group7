
using System.Globalization;
using System.IO;
using AquaGuard.Core;
using Microsoft.Data.Sqlite;

namespace AquaGuard.Data;

internal sealed class DataLogger : IAquaGuardStore
{
    private readonly string databasePath;

    internal DataLogger(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.databasePath = Path.GetFullPath(databasePath);
    }

    static DataLogger()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    }

    public void LogSensorReadings(IReadOnlyList<LoggedSensorReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        if (readings.Any(reading => !double.IsFinite(reading.Value)))
            throw new ArgumentOutOfRangeException(
                nameof(readings), "Sensor values must be finite.");

        if (readings.Count == 0)
            return;

        using var connection = OpenDatabase(timeoutSeconds: 1);
        using var transaction = connection.BeginTransaction();
        using var schema = connection.CreateCommand();

        schema.Transaction = transaction;

        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS sensor_readings (
                id INTEGER PRIMARY KEY,
                habitat_id TEXT NOT NULL,
                device_id TEXT NOT NULL,
                value REAL NOT NULL,
                unit TEXT,
                timestamp_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS sensor_readings_habitat_time
                ON sensor_readings (habitat_id, timestamp_utc);
            """;

        schema.ExecuteNonQuery();

        using var insert = connection.CreateCommand();

        insert.Transaction = transaction;

        insert.CommandText = """
            INSERT INTO sensor_readings
                (habitat_id, device_id, value, unit, timestamp_utc)
            VALUES ($habitat, $device, $value, $unit, $timestamp)
            """;

        var habitat = insert.Parameters.Add("$habitat", SqliteType.Text);
        var device = insert.Parameters.Add("$device", SqliteType.Text);
        var value = insert.Parameters.Add("$value", SqliteType.Real);
        var unit = insert.Parameters.Add("$unit", SqliteType.Text);
        var timestamp = insert.Parameters.Add("$timestamp", SqliteType.Text);

        foreach (var reading in readings)
        {
            habitat.Value = reading.HabitatId;
            device.Value = reading.DeviceId;
            value.Value = reading.Value;
            unit.Value = (object?)reading.Unit ?? DBNull.Value;
            timestamp.Value = FormatTimestamp(reading.Timestamp);

            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<DateTimeOffset> ReadFeedings(
        string habitatId,
        string deviceId,
        DateTimeOffset since)
    {
        using var connection = OpenFeedingDatabase();
        using var select = connection.CreateCommand();

        select.CommandText = """
            SELECT timestamp_utc FROM feeding_events
            WHERE habitat_id = $habitat
              AND device_id = $device
              AND timestamp_utc > $since
            ORDER BY timestamp_utc, id
            """;

        select.Parameters.AddWithValue("$habitat", habitatId);
        select.Parameters.AddWithValue("$device", deviceId);
        select.Parameters.AddWithValue("$since", FormatTimestamp(since));

        using var rows = select.ExecuteReader();

        var feedings = new List<DateTimeOffset>();

        while (rows.Read())
        {
            feedings.Add(DateTimeOffset.ParseExact(
                rows.GetString(0),
                "O",
                CultureInfo.InvariantCulture));
        }

        return feedings;
    }

    public void LogFeeding(
        string habitatId,
        string deviceId,
        DateTimeOffset timestamp)
    {
        using var connection = OpenFeedingDatabase();
        using var insert = connection.CreateCommand();

        insert.CommandText = """
            INSERT INTO feeding_events
                (habitat_id, device_id, timestamp_utc)
            VALUES ($habitat, $device, $timestamp)
            """;

        insert.Parameters.AddWithValue("$habitat", habitatId);
        insert.Parameters.AddWithValue("$device", deviceId);
        insert.Parameters.AddWithValue("$timestamp", FormatTimestamp(timestamp));

        insert.ExecuteNonQuery();
    }

    private SqliteConnection OpenFeedingDatabase()
    {
        var connection = OpenDatabase();

        try
        {
            using var schema = connection.CreateCommand();

            schema.CommandText = """
                CREATE TABLE IF NOT EXISTS feeding_events (
                    id INTEGER PRIMARY KEY,
                    habitat_id TEXT NOT NULL,
                    device_id TEXT NOT NULL,
                    timestamp_utc TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS feeding_events_device_time
                    ON feeding_events (habitat_id, device_id, timestamp_utc);
                """;

            schema.ExecuteNonQuery();

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static string FormatTimestamp(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime()
            .ToString("O", CultureInfo.InvariantCulture);

    public void LogAlarmTransitions(
        IReadOnlyList<AlarmTransition> transitions)
    {
        using var connection = OpenDatabase(timeoutSeconds: 1);
        using var transaction = connection.BeginTransaction();
        using var schema = connection.CreateCommand();

        schema.Transaction = transaction;

        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS alarm_events (
                id INTEGER PRIMARY KEY,
                habitat_id TEXT NOT NULL,
                device_id TEXT NOT NULL,
                change TEXT NOT NULL,
                severity TEXT NOT NULL,
                timestamp_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS alarm_events_habitat_time
                ON alarm_events (habitat_id, timestamp_utc);
            """;

        schema.ExecuteNonQuery();

        using var insert = connection.CreateCommand();

        insert.Transaction = transaction;

        insert.CommandText = """
            INSERT INTO alarm_events
                (habitat_id, device_id, change, severity, timestamp_utc)
            VALUES ($habitat, $device, $change, $severity, $timestamp)
            """;

        var habitat = insert.Parameters.Add("$habitat", SqliteType.Text);
        var device = insert.Parameters.Add("$device", SqliteType.Text);
        var change = insert.Parameters.Add("$change", SqliteType.Text);
        var severity = insert.Parameters.Add("$severity", SqliteType.Text);
        var timestamp = insert.Parameters.Add("$timestamp", SqliteType.Text);

        foreach (var transition in transitions)
        {
            habitat.Value = transition.HabitatId;
            device.Value = transition.DeviceId;
            change.Value = transition.Change;
            severity.Value = transition.Severity.ToString();
            timestamp.Value = FormatTimestamp(transition.Timestamp);

            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    // HISTORY AND OPERATIONAL EVENTS

    public IReadOnlyList<HabitatHistoryEntry> ReadHabitatHistory(
        string habitatId,
        DateTimeOffset through,
        int offset,
        int limit,
        bool includeSensorReadings = true,
        string? eventKind = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(habitatId);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        if (!File.Exists(databasePath))
            return [];

        using var connection = OpenDatabase(
            timeoutSeconds: 1,
            mode: SqliteOpenMode.ReadOnly);

        using var schema = connection.CreateCommand();

        schema.CommandText = """
            SELECT name FROM sqlite_master
            WHERE type = 'table'
              AND name IN (
                  'sensor_readings',
                  'equipment_setting_changes',
                  'feeding_events',
                  'alarm_events'
              )
            """;

        var queries = new List<string>();

        using (var tables = schema.ExecuteReader())
        {
            while (tables.Read())
            {
                string table = tables.GetString(0);

                if (table == "sensor_readings" &&
                    !includeSensorReadings)
                {
                    continue;
                }

                string kind = table switch
                {
                    "sensor_readings" => "Sensor reading",
                    "equipment_setting_changes" => "Equipment setting",
                    "feeding_events" => "Feeding",
                    "alarm_events" => "Alarm",
                    _ => ""
                };

                if (eventKind is not null &&
                    kind != eventKind)
                {
                    continue;
                }

                queries.Add(table switch
                {
                    "sensor_readings" => """
                        SELECT id, timestamp_utc,
                               'Sensor reading' AS kind,
                               device_id, '' AS setting,
                               value, unit
                        FROM sensor_readings
                        WHERE habitat_id = $habitat
                          AND timestamp_utc <= $through
                        """,

                    "equipment_setting_changes" => """
                        SELECT id, timestamp_utc,
                               'Equipment setting' AS kind,
                               device_id, setting,
                               value, NULL AS unit
                        FROM equipment_setting_changes
                        WHERE habitat_id = $habitat
                          AND timestamp_utc <= $through
                        """,

                    "feeding_events" => """
                        SELECT id, timestamp_utc,
                               'Feeding' AS kind,
                               device_id, 'portion' AS setting,
                               1 AS value, NULL AS unit
                        FROM feeding_events
                        WHERE habitat_id = $habitat
                          AND timestamp_utc <= $through
                        """,

                    "alarm_events" => """
                        SELECT id, timestamp_utc,
                               'Alarm' AS kind,
                               device_id, change AS setting,
                               severity AS value, NULL AS unit
                        FROM alarm_events
                        WHERE habitat_id = $habitat
                          AND timestamp_utc <= $through
                        """,

                    _ => throw new InvalidOperationException(
                        "Unexpected history table.")
                });
            }
        }

        if (queries.Count == 0)
            return [];

        using var select = connection.CreateCommand();

        select.CommandText =
            string.Join(" UNION ALL ", queries)
            + " ORDER BY timestamp_utc DESC, kind, id DESC"
            + " LIMIT $limit OFFSET $offset";

        select.Parameters.AddWithValue("$habitat", habitatId);
        select.Parameters.AddWithValue("$through", FormatTimestamp(through));
        select.Parameters.AddWithValue("$limit", limit);
        select.Parameters.AddWithValue("$offset", offset);

        using var rows = select.ExecuteReader();

        var history = new List<HabitatHistoryEntry>();

        while (rows.Read())
        {
            history.Add(new HabitatHistoryEntry(
                rows.GetString(1),
                rows.GetString(2),
                rows.GetString(3),
                rows.GetString(4),
                rows.GetString(5),
                rows.IsDBNull(6) ? null : rows.GetString(6)));
        }

        return history;
    }

    public void LogEquipmentSetting(
        string habitatId,
        string deviceId,
        string setting,
        string value)
    {
        using var connection = OpenDatabase();
        using var schema = connection.CreateCommand();

        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS equipment_setting_changes (
                id INTEGER PRIMARY KEY,
                habitat_id TEXT NOT NULL,
                device_id TEXT NOT NULL,
                setting TEXT NOT NULL,
                value TEXT NOT NULL,
                timestamp_utc TEXT NOT NULL
            )
            """;

        schema.ExecuteNonQuery();

        using var insert = connection.CreateCommand();

        insert.CommandText = """
            INSERT INTO equipment_setting_changes
                (habitat_id, device_id, setting, value, timestamp_utc)
            VALUES ($habitat, $device, $setting, $value, $timestamp)
            """;

        insert.Parameters.AddWithValue("$habitat", habitatId);
        insert.Parameters.AddWithValue("$device", deviceId);
        insert.Parameters.AddWithValue("$setting", setting);
        insert.Parameters.AddWithValue("$value", value);

        insert.Parameters.AddWithValue(
            "$timestamp",
            FormatTimestamp(DateTimeOffset.UtcNow));

        insert.ExecuteNonQuery();
    }

    private SqliteConnection OpenDatabase(
        int timeoutSeconds = 1,
        SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate)
    {
        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = mode,
                Pooling = false,
                DefaultTimeout = timeoutSeconds
            }.ToString());

        try
        {
            connection.Open();

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}

internal sealed record LoggedSensorReading(
    string HabitatId,
    string DeviceId,
    double Value,
    string? Unit,
    DateTimeOffset Timestamp);

internal sealed record HabitatHistoryEntry(
    string TimestampUtc,
    string Kind,
    string DeviceId,
    string Setting,
    string Value,
    string? Unit);
