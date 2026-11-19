# GardeniAR

Term project for **CEN451 – Introduction to Mixed Reality Applications**.

GardeniAR is a handheld augmented reality app. It detects a surface (a table or the floor) with the phone camera and lets you plant flowers on it. Planted flowers are anchored to the real world (ARCore anchors), so they stay in place while you move the camera, and each one grows through three stages: **Seedling → Young → Mature**.

## Features

- **Flower picker:** a scrollable bar at the bottom shows a thumbnail of each of the 12 flowers plus a "Rastgele" (random) option. The chosen flower is what gets planted next.
- **Plant anywhere:** tap a detected plane to plant. You can plant as many flowers as you like.
- **Select, delete, replace:** tap a planted flower to select it (a ring appears under it). Then press **Sil** to delete it, or pick another flower in the bar and press **Seçili çiçekle değiştir** to replace it in the same spot.
- **Plane outlines:** after the first flower the outlines are hidden; the button at the top right shows or hides them again.

## Tech stack

| Component | Version / setting |
|---|---|
| Unity | 2021.3.45f2 LTS |
| AR Foundation / ARCore XR Plugin | 4.2.10 |
| XR Plug-in Management | 4.2.1 |
| Platform | Android (min API 24), IL2CPP, ARM64, OpenGLES3 (Vulkan removed) |
| Orientation | Portrait |

A phone with Google Play Services for AR (ARCore) installed is required.

## How to use the app

1. Launch the app and grant the camera permission.
2. Slowly move the phone over a surface until the on-screen text says a plane was found and a light-blue outline appears.
3. Choose a flower in the bottom bar (or leave it on "Rastgele") and tap inside the plane. The flower is planted and grows from seedling to mature.
4. Tap a planted flower to select it, then delete or replace it. Tapping where there is no plane does nothing.

On-screen messages are shown in Turkish.

## Open the project

1. Install **Unity 2021.3.45f2** through Unity Hub, including **Android Build Support** (OpenJDK, SDK and NDK).
2. In Unity Hub, add this folder as a project and open it.
3. Run the menu item **GardeniAR → Hepsini Calistir** ("Run all"). It switches the platform to Android, applies the project settings, imports the plant asset package and builds the `Main` scene.
4. Run **GardeniAR → APK Al** ("Build APK") to produce `Builds/GardeniAR.apk`.

The same steps can be run from the command line:

```bash
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod GardeniARSetup.SetupAll
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod GardeniARSetup.BuildApk
```

## Key files

- `Assets/Scripts/PlantPlacementManager.cs` – flower picker, touch input, plane raycast, ARCore anchors, select/delete/replace.
- `Assets/Scripts/PlantInstance.cs` – per-flower data and tap collider.
- `Assets/Scripts/PlantGrowth.cs` – three-stage growth animation (the required extra feature).
- `Assets/Editor/GardeniARSetup.cs` – editor automation for project settings, ARCore loader, scene setup and APK build.
- `Assets/Editor/GardeniARUiBuilder.cs` – builds the UI and renders the flower thumbnails.
## Project Team

| Name | Student ID | Role |
|---|---|---|
| Ömer Salih Otacı | 2022555051 | Developer |
## Credits and licensing

- Course video: *Project-Based Augmented Reality Course with Unity Engine and AR Foundation* (freeCodeCamp / CodedRealityXR).
- The plant models in `Assets/Assets/Models` and `ThirdParty/` come from the asset pack shared by the course author, **Priyanshu-CODERX**, for course participants. They are not part of this repository's own work and remain under their original license.
