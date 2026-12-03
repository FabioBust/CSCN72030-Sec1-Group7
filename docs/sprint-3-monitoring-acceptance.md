# Sprint 3 monitoring acceptance

Review baseline: `7a2b749` on `master`. This record covers US-5 Sensor Monitoring and AG-47 Implement HMI Monitoring Screens, both due November 30, 2026. US-5 depends on US-4 and references AG-08, AG-19, and AG-47.

| Acceptance check | SRS reference | Implementation and evidence |
| --- | --- | --- |
| Select a configured habitat and see its own readings | REQ-FUN-001, REQ-INT-002 | `MainWindow` binds habitat selection to `Hub.Habitats` and filters the displayed readings by habitat ID. The linked Sprint 2 plan records a successful two-habitat check for US-4. |
| Show sensor values and units | REQ-FUN-002/005 | `HabitatFileSources` supplies the unit metadata, and `MainWindow.xaml` binds the reading and unit columns. `HabitatFileIntegrationTests.FiveSensorsPublishChangingReadingsAndRecoverIndependently` checks all five sensor types, including unitless pH. |
| Deliver sequential readings through the Hub and bus, then loop | REQ-INT-003 | `FileDataProvider.ReadNextRecord` wraps at the end of the source. `Hub.PollHabitatSensors` publishes readings through `DataTransitBus`. The five-sensor integration test checks changing readings, publication, and wraparound. |
| Display a new value within three seconds | REQ-NFR-003 | `MainWindow` refreshes immediately on load and schedules polls every second. The [Sprint 2 test plan](sprint-2-test-plans.md#us-5-sensor-refresh-acceptance) records three successful temperature trials on commit `34242d3`. Repeat on the Sprint 3 baseline to measure the current UI. |

## Repeat on the Sprint 3 build

1. Configure `AQUAGUARD_SENSOR_DATA_DIRECTORY` with two synthetic habitats. Give `reef/temperature.txt` the lines `21.5` and `22.5`, give `reef/oxygen.txt` the value `7.2`, and give `kelp/temperature.txt` the value `17.5`.
2. Launch the app with a configured Staff code. Select **reef** and confirm temperature alternates between 21.5 and 22.5 °C and oxygen shows 7.2 mg/L. Select **kelp** and confirm its temperature is 17.5 °C and the reef rows disappear.
3. Return to **reef**. Replace the temperature file with a new single reading and record the time from the write to the first visible update. Repeat with two more values. Each update must appear within three seconds.
4. Remove the reef oxygen file while the app is open. Confirm oxygen becomes **No Data** while temperature keeps updating. Restore the oxygen file and confirm the value returns without an app restart.

Record the commit, observed values, elapsed times, and any failures. Historical evidence above is from earlier builds. Current-build live timing and display checks are pending.

## HMI controls and integration (AG-48 and AG-49)

`MainWindow.xaml` exposes the existing Staff controls for the pump, filter, aerator, heater/chiller, and feeder. The handlers in `MainWindow.xaml.cs` send changes for the selected habitat through the Hub. The [Sprint 2 controls checks](sprint-2-test-plans.md#ag-48-equipment-controls-and-us-12-feedback) trace the pump, filter, and aerator controls and rejection feedback to the SRS.

`StaffDashboardIntegrationTests.DashboardRefreshesSelectedHabitatAndRoutesPumpCommands` exercises the WPF dashboard on an STA thread. It checks habitat selection, temperature and unit binding, the one-second polling timer against the three-second acceptance limit, accepted pump speed feedback, invalid input feedback, and isolation between habitats. The automated check exercises the window's controls and dispatcher without displaying the window. The visible desktop and participant usability checks remain separate.
