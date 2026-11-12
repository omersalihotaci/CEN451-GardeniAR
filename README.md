# GardeniAR

Term project for **CEN451 – Introduction to Mixed Reality Applications**.

GardeniAR is a handheld augmented reality app. It detects a surface (a table or the floor) with the phone camera, and when you tap on the detected plane it plants a **random flower** at that exact point. The plant is anchored to the real world (ARCore anchor), so it stays in place while you move the camera, and it grows through three stages: **Seedling → Young → Mature**.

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
3. Tap inside the plane. A random plant is planted and grows from seedling to mature.
4. After the first plant, plane visualization is hidden and plane detection stops, so no further plants are placed. Tapping where there is no plane does nothing.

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

- `Assets/Scripts/PlantPlacementManager.cs` – touch input, plane raycast, ARCore anchor, random plant selection.
- `Assets/Scripts/PlantGrowth.cs` – three-stage growth animation (the required extra feature).
- `Assets/Editor/GardeniARSetup.cs` – editor automation for project settings, ARCore loader, scene setup and APK build.

## Credits and licensing

- Course video: *Project-Based Augmented Reality Course with Unity Engine and AR Foundation* (freeCodeCamp / CodedRealityXR).
- The plant models in `Assets/Assets/Models` and `ThirdParty/` come from the asset pack shared by the course author, **Priyanshu-CODERX**, for course participants. They are not part of this repository's own work and remain under their original license.
