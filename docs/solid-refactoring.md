# SOLID refactoring

Base: message-bus implementation at 37b807f.

## Responsibilities

- Hub remains the application facade and coordinates authorization,
  device registration, equipment commands, feeding and history retrieval.
- SensorPollingService handles polling, classification, alarm transitions
  and persistence of sensor and alarm history.
- ThresholdConfiguration owns threshold state and delegates JSON storage
  to ThresholdFileStore.
- DataTransitBus routes typed messages. Query-only endpoints no longer
  implement command handlers.

## Extension points

Equipment capability interfaces describe power, percentage, temperature,
enablement and feeding. EquipmentControlService and EquipmentEndpoint
use capabilities rather than concrete device types. The existing device
methods and equipment setting keys are preserved.

IDataProvider permits alternative record sources. Focused persistence
interfaces decouple the consumers from the concrete SQLite DataLogger.
The application continues to use SQLite and file-based sensor simulation.

## Reliability and compatibility

Sensor callback failures produce unavailable readings; observer exceptions
are traced and isolated. Habitat device IDs are unique within a habitat.
Failed equipment endpoint registration rolls back endpoints registered by
that operation.

Legacy telemetry and control APIs remain for compatibility. This change
does not assert that every legacy path has been removed or that all
possible extension behaviors are supported. WPF presentation, authentication,
threshold defaults, database schema and feeding policy remain unchanged.

Equipment continues to be command-driven, not overwritten by a looped
file. This design decision is a potential discrepancy with SYS-010 and
must not be represented as full compliance with that requirement.

## Verification

Run the entire test suite and verify Staff and Visitor workflows manually.
SolidArchitectureTests covers capability-based extension, alternative
providers and persistence, sensor and observer failure isolation, and
registration consistency. Record actual results after execution.
