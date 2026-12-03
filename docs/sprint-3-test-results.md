# Sprint 3 test results

December 2, 2026 · Windows · .NET SDK 10.0.401

## Automated results

The Debug and Release runs at `cc63fb7` each passed 279 tests, with zero failures and zero skips. The Release run on merged `master` at `be86cf4` also passed all 279 tests, with zero failures and zero skips. Local logs are `sprint-3-regression.trx` and `sprint-3-master.trx` under `tests/AquaGuard.Tests/TestResults/`. Existing compiler and test analyzer warnings were reported.

| Card | Evidence from the run | Remaining evidence |
| --- | --- | --- |
| AG-49 HMI Integration Testing | `StaffDashboardIntegrationTests` exercised the WPF controls and dispatcher for habitat selection, sensor refresh and units, pump-speed feedback, and habitat isolation. See the [monitoring acceptance record](sprint-3-monitoring-acceptance.md). | Visible desktop checks for the other controls. |
| AG-54 Execute Integration Tests | The full suite exercised file inputs through the Hub and DataTransitBus, alarm transitions, equipment commands, and SQLite logging and history. See the [integration cases](sprint-2-test-plans.md#ag-43-integration-test-plan). | Compare desktop behavior and persisted records for the manual handoff cases. |
| AG-55 Execute System Tests | The suite provides component and integration evidence for the [system cases](sprint-2-test-plans.md#ag-44-system-test-plan-and-traceability-matrix). | Run the full Staff and Visitor scenarios on the desktop. |
| AG-56 Execute Usability Testing | The [usability plan](sprint-2-test-plans.md#ag-45-usability-test-plan) defines the participant prompts and passing thresholds. | Participant sessions, timing, and completion rates. |
| AG-60 Regression Testing | Release regression suite passed on merged `master` at `be86cf4`. | Repeat after subsequent product changes. |
| AG-73 SRS Nonfunctional and Usability Acceptance | Automated evidence covers the dashboard refresh limit, independent sensor recovery, SQLite history persistence, and service-level restrictions on staff commands. Relevant suites include `StaffDashboardIntegrationTests`, `HabitatFileIntegrationTests`, `SQLiteLoggingVerificationTests`, and `HubTests`. | Record the applicable manual cases and mandatory in-class usability results before closing acceptance. |

This report is a working record for AG-61. Add the results of outstanding manual cases, participant counts and timings, and any defects before submitting it as the completed report.

### Visitor camera acceptance blocker

At `be86cf4`, source review of `VisitorWindow.xaml` and `VisitorWindow.xaml.cs` found habitat selection and simulated feeding controls. The Visitor screen has no camera display or feed-switching handler. Record S06 camera switching (REQ-FUN-018, REQ-USR-004) and the UXR04 timed participant task as blocked on the camera workflow. The feeding scenarios can be run independently.

## Reproduce the Release run

```powershell
dotnet test .\tests\AquaGuard.Tests\AquaGuard.Tests.csproj --configuration Release --logger 'trx;LogFileName=sprint-3-master.trx'
```
