# Sprint 3 implementation and acceptance evidence

## AG-50, US-14 and US-15

Visitor Mode maps the selected habitat to camera.png in that habitat's folder
under AQUAGUARD_SENSOR_DATA_DIRECTORY. The image is a simulated camera snapshot,
refreshed once per second. A simulator can replace the file to supply new frames.
Snapshots are loaded into memory and the source file is released after each load.
The previous image is cleared before loading another habitat or reporting failure.
Missing, unreadable and unsupported images display an unavailable-camera message.

HabitatCameraTests checks selection mapping, removal and habitat isolation.
In the running Release app, Visitor Mode opened without a staff code. Selecting
kelp displayed the green kelp test image. Selecting reef replaced it with the
teal reef test image. Moving the reef image out of the camera path cleared the
image and displayed Camera unavailable for the selected habitat.

The 80% first-time visitor success target within 60 seconds requires participant
sessions. No participant result is claimed. Keep US-15 open for that assessment.

## AG-51, US-16 and US-17

Visitor feeding now routes through Hub and DataTransitBus to the selected
FoodDispenser. The dispenser requires enablement, an exact simulated CAD 2
donation, fewer than 20 portions in the preceding 24 hours, and at least two
hours since the previous feeding. The existing transactional workflow logs
before changing portion or cooldown state. Failed writes propagate to the
visitor feedback. The eligibility message remains beside the donation button.

VisitorFeedingIntegrationTests checks disabled dispensing, rejected donations,
one tick before two hours, exactly two hours, and persisted counts of 19 and 20.
EquipmentWorkflowTests additionally covers isolation between habitats, restart
history and recovery after failed writes. The running visitor UI showed the
feeding-unavailable message and disabled donation button for a disabled feeder.
In this Release build, Staff enabled kelp feeding. Visitor Mode then showed feeding available. A simulated donation displayed One simulated portion dispensed and immediately disabled the donation button for cooldown.

## AG-52

The combined Release suite passed 291 tests with zero failures and zero skips.
This includes camera mapping, visitor feeding, direct visitor authorization,
device validation, habitat routing, history and persistence checks. Manual camera
switching and missing-camera feedback were verified as described above.
The new camera simulation uses local PNG snapshots. Video playback and physical
camera integration are outside this implementation.

## AG-57 and US-13

The existing Staff history implementation is retained. HabitatHistoryTests checks
Staff authorization, habitat isolation, empty and older database compatibility,
stable paging and UTC ordering. SQLiteLoggingVerificationTests and DataLoggerTests
verify all event categories, committed data after reopening, rollback and storage
failure recovery. Existing alarm and sensor integration tests remain in the full
passing suite. The independent database/history subset was also executed with
a TRX result file. All 15 database and history subset tests passed.

Pratyasa Roy is the designated QA reviewer. Formal QA sign-off and the first-time
visitor participant check remain pending. Task board statuses were not changed.
