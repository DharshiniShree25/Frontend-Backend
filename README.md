# SCAD NAV — Backend (Firebase Auth, Cloud Firestore & Campus Data)

This branch contains the **backend configuration, security rules, cloud sync services, and campus datasets** for SCAD NAV (`edu.simats.scadnav`, Firebase project `scad-nav-working`):

## Structure
- `firebase.json` & `firestore.rules` — Cloud Firestore security rules for per-user backups (`users/{userId}/backups/scadnav`) and verified owner feedback replies (`feedback/{feedbackId}`).
- `services/CloudAccountService.cs` — Firebase Auth (Email/Password + Phone SMS) and Cloud Firestore backup/merge & feedback sync service.
- `services/FeedbackSupport.cs`, `services/UserDataManagers.cs`, `services/JsonStore.cs` — User favorites/history/search persistence and support mailbox integration (`scadnav.feedback@gmail.com`).
- `models/DataModels.cs` — Shared serializable schemas (`MapData`, `DestinationDatabase`, `ScheduleDatabase`, `UserBackupData`).
- `data/` — Campus map graph (`scad_map.json`), destinations (`scad_destinations.json`), timetable (`scad_schedule.json`), and visual start-point landmark hashes (`start_landmark_hashes.json`).
- `tools/gen_scad_data.py` — Campus dataset generation script.
- `firebase-dependencies/` & `firebase-android/` — Firebase Android SDK dependency manifests.

## Deploy Firestore Rules
```bash
firebase deploy --only firestore:rules
```
*(Keep `google-services.json` private and out of Git; place it under `Assets/google-services.json` on the `frontend` branch when building.)*
