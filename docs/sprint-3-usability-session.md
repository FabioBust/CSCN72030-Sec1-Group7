# Sprint 3 in-class usability session

Use this sheet to collect participant evidence for AG-56, AG-61, and AG-73. The [usability plan](sprint-2-test-plans.md#ag-45-usability-test-plan) defines the SRS requirements and acceptance criteria.

Session date: ______ · Build commit: ______ · Fixture revision: ______ · Facilitator: ______

Use first-time participants, a disposable Staff code, and synthetic reef and kelp habitats. Use participant IDs such as P01 and P02. Reset the screen and device state between attempts. Read the prompt without demonstrating the controls. Start timing when the prompt is given and stop when the participant reaches the expected result. Count assisted, incorrect, and timed-out attempts as unsuccessful.

| Case | Starting state | Participant prompt | Expected result | Limit |
| --- | --- | --- | --- | --- |
| UXR01 · REQ-USR-001 | Staff dashboard showing kelp; reef temperature set to 23.5 °C | Find reef and tell me its current temperature. | Selects reef and reports 23.5 °C. | 60 seconds |
| UXR02 · REQ-USR-002 | Reef selected; pump speed starts below 40% | Set the reef circulation pump speed to 40% and tell me how you know it was applied. | Applies 40% and identifies the confirmation. | 90 seconds |
| UXR03 · REQ-USR-003 | Kelp selected; kelp temperature held at 29 °C with a warning upper limit of 28 °C | Tell me which habitat has an active alarm and how severe it is. | Identifies kelp and Critical. | 60 seconds |
| UXR04 · REQ-USR-004 | Visitor Mode with two working camera feeds | Find reef’s camera feed, then switch to kelp’s feed. | Displays the correct feed for both habitats. | 60 seconds |
| UXR05 · REQ-USR-005 | Reef selected in Staff Mode | Set the heater target to 22.5 °C. Tell me what the confirmation says changed. | Identifies the heater/chiller and 22.5 °C. | Observe feedback |
| UXR06 · REQ-USR-006 | Reef selected in Staff Mode | Try a heater target of 22.25 °C. Tell me what happened, then apply a supported target. | Identifies the rejected value and recovers using the feedback. | Observe feedback |
| UXR07 · REQ-USR-007 | Mode selection with the disposable code supplied | Open the Staff dashboard using the supplied code. | Reaches the Staff dashboard. | 60 seconds |

For UXR04, place distinct `camera.png` snapshots in the `reef` and `kelp` subdirectories of `AQUAGUARD_SENSOR_DATA_DIRECTORY`. Before timing participants, confirm that Visitor Mode displays the matching snapshot for each habitat. PR #43 verified snapshot switching in WPF. Participant timing remains pending.

## Attempt log

Copy a blank row for each attempt. Use Pass, Fail, Blocked, or Unrun for the result.

| Participant ID | Case | Elapsed seconds | Assisted? | Result | Observation or defect ID |
| --- | --- | ---: | --- | --- | --- |
| | | | | | |

## Results to copy into AG-61

For each timed case, divide successful unassisted attempts within the limit by all attempts for that case. The threshold is 80% for each case. Leave unrun cases unscored and report blocked cases separately.

| Case | Attempts | Unassisted successes | Completion rate | Result or blocker |
| --- | ---: | ---: | ---: | --- |
| UXR01 | | | | Unrun |
| UXR02 | | | | Unrun |
| UXR03 | | | | Unrun |
| UXR04 | | | | Unrun |
| UXR05 | | | | Unrun |
| UXR06 | | | | Unrun |
| UXR07 | | | | Unrun |
