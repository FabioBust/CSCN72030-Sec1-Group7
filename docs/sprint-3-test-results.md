# Sprint 3 test results

December 2, 2026 · Windows · .NET SDK 10.0.401

## Automated results

The Debug and Release runs at `cc63fb7` each passed 279 tests, with zero failures and zero skips. The Release run on merged `master` at `be86cf4` passed all 279 tests. On December 3, the Release run at `4a7b798` (merged PR #38) passed all 280 tests, with zero failures and zero skips. The local evidence files are `sprint-3-regression.trx`, `sprint-3-master.trx`, and `sprint-3-pr38-merged.trx` under `tests/AquaGuard.Tests/TestResults/`. Existing compiler and test analyzer warnings were reported.

| Card | Evidence from the run | Remaining evidence |
| --- | --- | --- |
| AG-49 HMI Integration Testing | `StaffDashboardIntegrationTests` exercised the WPF controls and dispatcher for habitat selection, sensor refresh and units, pump-speed feedback, and habitat isolation. See the [monitoring acceptance record](sprint-3-monitoring-acceptance.md). | Visible desktop checks for the other controls. |
| AG-54 Execute Integration Tests | The full suite exercised file inputs through the Hub and DataTransitBus, alarm transitions, equipment commands, and SQLite logging and history. See the [integration cases](sprint-2-test-plans.md#ag-43-integration-test-plan). | Compare desktop behavior and persisted records for the manual handoff cases. |
| AG-55 Execute System Tests | The suite provides component and integration evidence for the [system cases](sprint-2-test-plans.md#ag-44-system-test-plan-and-traceability-matrix). | Run the full Staff and Visitor scenarios on the desktop. |
| AG-56 Execute Usability Testing | The [in-class worksheet](sprint-3-usability-session.md) gives the facilitator prompts, timing limits, and an attempt log for the existing usability plan. | Participant sessions, timing, and completion rates. |
| AG-60 Regression Testing | Release regression suite passed on merged `master` at `4a7b798`. | Repeat after subsequent product changes. |
| AG-73 SRS Nonfunctional and Usability Acceptance | Automated evidence covers the dashboard refresh limit, independent sensor recovery, SQLite history persistence, and service-level restrictions on staff commands. Relevant suites include `StaffDashboardIntegrationTests`, `HabitatFileIntegrationTests`, `SQLiteLoggingVerificationTests`, and `HubTests`. | Record the applicable manual cases and mandatory in-class usability results before closing acceptance. |

This report is a working record for AG-61. Add the results of outstanding manual cases, participant counts and timings, and any defects before submitting it as the completed report.

### Visitor desktop smoke test

Ran the Release app at `be86cf4` on Windows with synthetic `reef` and `kelp` habitats and an isolated SQLite path. Visitor Mode opened without a code (S01). Both habitats were listed, and switching between them updated the selected name. Feeding stayed unavailable and the donation button stayed disabled for both habitats with their default disabled dispensers (S06, disabled-feeder case). Staff controls were absent (S07, screen check). Eligible feeding and cooldown cases were outside this smoke run.

`VisitorDashboardIntegrationTests.FeedingShowsEligibilityAndCooldownForTheSelectedHabitat` extends I04 and S06 coverage (REQ-FUN-020–023, REQ-INT-008). The WPF integration test verified availability for the Staff-enabled habitat, the one-portion success message, the matching SQLite record, and the button's disabled state until the two-hour boundary. It uses a controlled clock and exercises the window without displaying it. The Release suite with this test passed 280 tests with zero failures or skips.

### Visitor camera acceptance blocker

The live Visitor screen showed no camera display for either habitat. Source review of `VisitorWindow.xaml` and `VisitorWindow.xaml.cs` confirmed there is no camera display or feed-switching handler. Record S06 camera switching (REQ-FUN-018, REQ-USR-004) and the UXR04 timed participant task as blocked on the camera workflow. The feeding scenarios can be run independently.

On December 7, the camera workflow was present on `master` at `aec06a5` after PR #35. A new WPF integration test verified that switching between reef and kelp loads the selected habitat's PNG snapshot, and that switching to a habitat without a snapshot clears the previous image and displays an unavailable message. All 294 Release tests passed with the new test. The earlier blocker is resolved for the simulated snapshot workflow when both habitats have a `camera.png` fixture. The UXR04 participant timing run is still pending.

### Staff desktop smoke test

Ran the Release app at `4a7b798` with synthetic habitats and an isolated SQLite database. The fixture Staff code opened the dashboard (S01). Kelp displayed 17.5 °C. Switching to reef replaced those readings with reef temperature and oxygen at 7.2 mg/L (S02). Applying reef pump speed 40% produced the named confirmation. Submitting 101% identified the rejected input and showed the allowed range of 0–100 (S03, pump speed and feedback).

Reef temperature displayed 23.5 °C as Normal, 28 °C as Warning, and 29 °C as Critical. The active alarm identified the reef temperature sensor and severity. The reef history window displayed UTC sensor records and alarm entries for Raised/Warning, Updated/Critical, and Resolved/Normal (S04 and the sensor/alarm portion of S05).

In reef, the pump, filter, and aerator power controls switched to their off actions after enabling them. Staff applied 60% aerator output and a 22.5 °C heater target and observed both confirmations. Staff enabled the reef feeder and returned to mode selection (S03). In Visitor Mode, feeding was unavailable for kelp and available for reef. The simulated donation dispensed one portion and immediately disabled the button (I04 and S06 feeding cases).

### SQLite persistence across restart

Closed the desktop test process after the simulated feeding and restarted the same Release build with the same fixture and SQLite path. Staff sign-in succeeded in the new process. A separate read-only SQLite connection verified these reef records from the earlier process (I05, S05, REQ-FUN-016, REQ-NFR-005):

| Record | Value | Time (UTC) |
| --- | --- | --- |
| Sensor reading | Temperature 29 °C | 05:36:22 |
| Alarm | Temperature updated to Critical | 05:36:22 |
| Equipment setting | Heater target 22.5 °C | 05:36:12 |
| Feeding | Food dispenser event | 05:36:43 |

The restart check verified records in SQLite. The timed participant usability checks remain outstanding.

## Reproduce the Release run

```powershell
dotnet test .\tests\AquaGuard.Tests\AquaGuard.Tests.csproj --configuration Release --logger 'trx;LogFileName=sprint-3-master.trx'
```
