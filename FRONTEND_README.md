# SCAD NAV — Frontend (Unity 6 Android & AR App)

This branch contains the **frontend client** for SCAD NAV (`edu.simats.scadnav`):

- **21-Screen UI (`Assets/SCAD_NAV/Scripts/Screens/`, `UI/`)**: Home, Search, Hopper Offline Assistant, Floor Map, Timetable & Floor Board, Settings, Account UI, Issue Report, Onboarding, and QR Scanner (`QRScannerScreen`, `QRScannerBridge.cs`, `ScadNavQR.java`).
- **ARCore & Camera2 Fallback (`Assets/SCAD_NAV/Scripts/Camera/`)**: `ARWorldGuide.cs`, `CameraManager.cs`, `CameraBackends.cs`, `ARGuide.shader`, `ARGuideTextured.shader`, `YUVCamera.shader`.
- **3D Guide Models (`Assets/SCAD_NAV/Art/Models/Guides/`, `Resources/Models/Guides/`)**: Eleven & Chief Jim Hopper FBX models, textures, materials, and prefabs.
- **Offline Indoor Map & Routing (`Assets/SCAD_NAV/Scripts/Navigation/`, `Maps/`, `Resources/Data/`)**: A* pathfinder, floor schematic renderer, and SCAD Building data.

For Firebase Authentication, Cloud Firestore rules, and backend sync services, see the `backend` branch.
