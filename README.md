# SCAD NAV — Indoor Campus Navigation

Unity Android project for navigating the SCAD Building at SIMATS University. The interface uses the supplied SCAD NAV screen structure with a red-and-black supernatural theme.

## Open and build

1. Open this folder in Unity Hub with Unity 6.0.73f1 and Android Build Support installed.
2. Wait for Unity to import the project. If the first-open setup does not run, choose **SCAD NAV → 1. Setup Project**.
3. Choose **SCAD NAV → 2. Build Android APK (Release)**. The Android APK is written to `Builds/Android/`.

The Google Code Scanner Android library is resolved from Google Maven during the Android Gradle build. QR scanning uses Google Play services on compatible devices; the app provides a manual start-point picker as a fallback. Google’s scanner is an unbundled module and can require a network connection the first time it is used.

## Included app flows

- Six floor maps: Ground, First, Second, Third, Fourth and Fifth.
- Search for rooms, labs, staff areas and facilities; destination details; favourites; history; indoor route map; live-camera route view with a direction cue matched to the current step. The camera cue remains visible even if spoken/text guidance is disabled.
- Hopper’s offline campus assistant answers room/lab/facility lookups from the local directory, shows Mike’s current or next weekday class, finds nearby mapped places from the user-selected start point, and opens the issue-report form. Android voice input uses the phone’s speech-recognition service after the user grants microphone permission; language availability depends on that device/service. Responses and route suggestions use campus data bundled with the app; no generative AI service is connected.
- Fast, neutral and slow walking-time estimates, plus a step-free route that uses lifts.
- Ground-floor SCAD and SCLAS entrances, three staircases, three lift entries, restrooms, staff room, the SCLAS principal room beside Lab 005, and measured corridor positions. SCAD PR is omitted from the floor map as requested.
- Mike’s supplied Monday–Friday timetable, repeated weekly. Dustin’s floor board lists each room/lab subject when a floor is selected; there is no separate Dustin personal timetable.
- Eleven and Hopper guide selections with animated screen companions and female or male Android system-voice preference. Spoken directions use the selected language when the phone has a compatible installed TTS voice; the app does not imitate actors’ voices.
- English (default), Tanglish, Tamil, Hindi and Telugu language choices. Common controls, key settings, Hopper help, navigation instructions, timetable labels and feedback forms use an offline phrasebook; official room, course and destination names remain in English. Noto Sans Tamil, Devanagari and Telugu fallback fonts are bundled under their SIL Open Font License files so rendering does not depend on a device's installed font names.
- Student avatar choices: Will, Steve, Robin, Nancy, Max and Jonathan.
- QR scanning for the SCAD and SCLAS entrance start points only; local issue reporting with an option to share a report through the phone’s email app.
- Optional camera-assisted start-point suggestion, seeded from the supplied entrance and staircase videos. The user chooses a floor and confirms any suggested landmark; manual selection and QR checkpoints remain available when the view is unclear.
- Upside Down wrong-turn effect is on by default and can be disabled in Settings. The camera view also raises a cautious, movement-based AR route-deviation alert after sustained backward movement or movement more than 2.8 m from the aligned route. It is an approximate warning based on the selected start point and floor schematic, not guaranteed indoor positioning; the user should confirm it against signs and the floor map.

## Campus data and accuracy

The inventory and measured corridor distances are stored in:

- `Assets/SCAD_NAV/Resources/Data/scad_destinations.json`
- `Assets/SCAD_NAV/Resources/Data/scad_map.json`
- `Assets/SCAD_NAV/Resources/Data/scad_schedule.json`

Room and lab counts currently match the supplied inventory: Ground 4 rooms/5 labs; First 6/7; Second 8/7; Third 8/4; Fourth 8/4; Fifth 8/4. The supplied 2.23 m × 5 m room/lab footprint is used. Door positions along the main corridor use the measurements provided in chat. The corridor map is portrait-oriented to fit a phone screen.

Some facility offsets and full interior geometry were not measured. In particular, the lift offsets are approximate. The map is a corridor-based schematic and should be checked on site before relying on it for safety-critical directions. Edit the data files above to correct positions or room subjects.

AR navigation uses AR Foundation with the Google ARCore provider on supported Android devices. It initializes the configured XR loader when the user opens AR navigation, detects a horizontal floor plane, then places 3D floor arrows and an animated Eleven/Hopper prototype beside them in the tracked camera view. The guide follows route bends about two metres ahead of the tracked camera. Map coordinates align from the selected start point and the direction the user is facing, so this first AR implementation needs on-site calibration before it can be trusted for navigation. Each AR session guides the route segment on the current floor; use the floor map's Change start option after stairs or a lift to continue on the new floor. Eleven and Hopper are simple procedural 3D prototypes, not final character models. ARCore tracking, camera permission and floor detection still require verification on a supported Android phone.

## QR checkpoint format

The generated QR codes are for the two ground-floor entrances only: `SCADNAV:start_scad_entrance` and `SCADNAV:start_sclas_entrance`. Other QR values are not accepted as start points. Print files are in `Builds/Android/Entrance_QR_Codes/`.

## Privacy and feedback

Favorites, history and settings are stored on the device by default. After account sign-in, favorites, history, recent searches and preferences are also backed up to that account's Firestore document. Feedback is saved locally and, for signed-in users, synced to private Firestore feedback history; the user can also open an email composer to share it. The rear camera is used only on the camera-navigation screen. Google Code Scanner processes scans through Google Play services.

## Account sign-in and recovery backup

Firebase Authentication and Cloud Firestore are included for email/password and phone/SMS sign-in. The account page is under **Settings → Account & backup**. Signing in backs up favorites, navigation history, recent searches and app preferences to the user's private Firestore document. Signing in again after reinstalling restores that data. Use the same email or phone sign-in each time; email and phone are separate sign-in identities unless they are explicitly linked in Firebase.

Before real sign-in works, configure a Firebase project once:

1. In Firebase Console, create a project and register an Android app with package ID `edu.simats.scadnav`.
2. Download `google-services.json` and place it at `Assets/google-services.json` in this Unity project.
3. In **Authentication → Sign-in method**, enable **Email/Password** and **Phone**. For phone sign-in, add the Android signing certificate SHA-1 and SHA-256 fingerprints to the registered Android app. Phone verification can send SMS messages and Firebase's quota or billing rules may apply.
4. Create a **Cloud Firestore** database. Publish the rules in `firestore.rules` (or deploy them with the included `firebase.json`). These rules limit each signed-in user to their own SCAD NAV backup document.
5. Reopen Unity, let External Dependency Manager resolve Android libraries, and build/install a new APK. Existing locally saved data is uploaded the first time a signed-in account has no cloud backup. If that account already has a backup, it is restored to this device.

The Android config file is now present at `Assets/google-services.json`, and Unity generated the Editor config and Android Firebase resources. The Android package ID inside it was checked against `edu.simats.scadnav`. Real sign-in and cloud operations still depend on the matching Firebase project having Email/Password and Phone providers enabled, a Firestore database created, and the included rules published. Deleting a Firebase account is different from uninstalling the app and may make its backup inaccessible; reinstall recovery requires keeping the account.

## Feedback, replies and rating

The suggested support mailbox is `scadnav.feedback@gmail.com`. Create that mailbox for the app, enable it as an Email/Password Firebase Authentication account in the same project, create that account from SCAD NAV, and verify its email. If the address is unavailable, change `FeedbackSupport.Email` and the matching address in `firestore.rules` to the address you create. The feedback form saves a local history entry and opens the device's email app with the support mailbox, reply contact and report prefilled; the user chooses **Send** in that email app. Signed-in reports also sync to the user's private Firestore feedback history. Only the verified support account can open the feedback inbox and save owner replies, which appear in the student's in-app feedback history. The owner can also open an email composer to notify the student at the contact address they provided.

After ending navigation, the app asks for a 1–5 star rating until the student submits one. The rating is saved on the device and opens a prefilled email to the support mailbox; the student chooses whether to send it.

