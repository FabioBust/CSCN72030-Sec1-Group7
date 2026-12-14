using AquaGuard.Core;

namespace AquaGuard.Data;

internal interface ISensorHistory
{
    void LogSensorReadings(
        IReadOnlyList<LoggedSensorReading> readings);
}

internal interface IAlarmHistory
{
    void LogAlarmTransitions(
        IReadOnlyList<AlarmTransition> transitions);
}

internal interface IEquipmentHistory
{
    void LogEquipmentSetting(
        string habitatId,
        string deviceId,
        string setting,
        string value);
}

internal interface IFeedingHistory
{
    IReadOnlyList<DateTimeOffset> ReadFeedings(
        string habitatId,
        string deviceId,
        DateTimeOffset since);

    void LogFeeding(
        string habitatId,
        string deviceId,
        DateTimeOffset timestamp);
}

internal interface IHistoryReader
{
    IReadOnlyList<HabitatHistoryEntry> ReadHabitatHistory(
        string habitatId,
        DateTimeOffset through,
        int offset,
        int limit,
        bool includeSensorReadings = true,
        string? eventKind = null);
}

internal interface IAquaGuardStore :
    ISensorHistory,
    IAlarmHistory,
    IEquipmentHistory,
    IFeedingHistory,
    IHistoryReader
{
}
