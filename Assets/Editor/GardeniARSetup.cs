using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

/// <summary>
/// One-click automation for the CEN451 GardeniAR project (AR Foundation 4.2.x).
/// Menu: GardeniAR/...
/// Also usable from the command line:
///   Unity.exe -batchmode -quit -projectPath . -executeMethod GardeniARSetup.SetupAll
///   Unity.exe -batchmode -quit -projectPath . -executeMethod GardeniARSetup.BuildApk
/// </summary>
public static class GardeniARSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    // Path inside "ThirdParty/Garden Plants Assets.unitypackage" (12 plant prefabs).
    const string PlantsFolder = "Assets/Assets/Models/Plants/Prefabs";
    const string PlantsPackage = "ThirdParty/Garden Plants Assets.unitypackage";
    const string MaterialPath = "Assets/Materials/Plane Transparent Mat.mat";
    const string PlanePrefabPath = "Assets/Prefabs/AR Default Plane.prefab";
    const string XrSettingsPath = "Assets/XR/XRGeneralSettings.asset";
    const string ApkPath = "Builds/GardeniAR.apk";

    // ---------------------------------------------------------------- 1) Settings

    [MenuItem("GardeniAR/1 - Proje Ayarlarini Uygula (§1)")]
    public static void ApplyProjectSettings()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

        PlayerSettings.companyName = "CEN451";
        PlayerSettings.productName = "GardeniAR";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.cen451.gardeniar");

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;

        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetMobileMTRendering(BuildTargetGroup.Android, false);

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        EnableARCoreLoader();
        AssetDatabase.SaveAssets();
        Debug.Log("[GardeniAR] Proje ayarlari uygulandi: Android, IL2CPP, ARM64, API 24, OpenGLES3 (Vulkan yok), MT Rendering kapali, Portrait, ARCore acik.");
    }

    static void EnableARCoreLoader()
    {
        try
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                EnsureFolder("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, XrSettingsPath);
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);

            XRGeneralSettings settings = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            settings.InitManagerOnStart = true;

            // CreateDefaultSettingsForBuildTarget does not create the loader manager in batchmode.
            if (settings.Manager == null)
            {
                var manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = "Android Providers";
                AssetDatabase.AddObjectToAsset(manager, perTarget);
                settings.Manager = manager;
            }
            bool ok = XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android);
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(perTarget);
            Debug.Log(ok
                ? "[GardeniAR] XR Plug-in Management -> Android -> ARCore isaretlendi."
                : "[GardeniAR] ARCore loader zaten atanmis olabilir; Project Settings > XR Plug-in Management > Android'den kontrol edin.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GardeniAR] ARCore otomatik isaretlenemedi, elle yapin: Project Settings > XR Plug-in Management > Android > ARCore. Hata: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- 2) Scene

    [MenuItem("GardeniAR/2 - Main Sahnesini Kur")]
    public static void SetupScene()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder("Assets/Materials");
        EnsureFolder("Assets/Prefabs");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Delete the default Main Camera (two cameras => black screen).
        var mainCam = GameObject.Find("Main Camera");
        if (mainCam != null) UnityEngine.Object.DestroyImmediate(mainCam);

        // AR Session + AR Session Origin from AR Foundation's own menu items.
        GameObject session = CreateFromMenu("GameObject/XR/AR Session", "AR Session");
        GameObject origin = CreateFromMenu("GameObject/XR/AR Session Origin", "AR Session Origin");
        if (session == null || origin == null)
        {
            Debug.LogError("[GardeniAR] AR Foundation menu ogeleri bulunamadi. Packages'ta AR Foundation 4.2.x kurulu mu?");
            return;
        }
        origin.transform.position = Vector3.zero;
        origin.transform.rotation = Quaternion.identity;

        var raycastManager = GetOrAdd<ARRaycastManager>(origin);
        var planeManager = GetOrAdd<ARPlaneManager>(origin);
        var anchorManager = GetOrAdd<ARAnchorManager>(origin);
        planeManager.planePrefab = CreatePlanePrefab();

        // UI: status text (Turkish) + EventSystem.
        Text status = CreateStatusUI();

        var manager = GetOrAdd<PlantPlacementManager>(origin);
        manager.sessionOrigin = origin.GetComponent<ARSessionOrigin>();
        manager.raycastManager = raycastManager;
        manager.planeManager = planeManager;
        manager.anchorManager = anchorManager;
        manager.statusText = status;
        manager.flowers = LoadPlantPrefabs();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log($"[GardeniAR] Sahne kuruldu: {ScenePath} (build listesine eklendi). Bitki sayisi: {manager.flowers.Length}");
    }

    [MenuItem("GardeniAR/0 - Bitki Paketini Ice Aktar (Android'e gectikten sonra)")]
    public static void ImportPlantsPackage()
    {
        if (!File.Exists(PlantsPackage)) { Debug.LogError($"[GardeniAR] Paket bulunamadi: {PlantsPackage}"); return; }
        AssetDatabase.ImportPackage(PlantsPackage, false);
        Debug.Log($"[GardeniAR] Bitki paketi ice aktarildi -> {PlantsFolder}");
    }

    [MenuItem("GardeniAR/3 - Bitki Prefab'larini Yeniden Ata")]
    public static void AssignPlants()
    {
        var manager = UnityEngine.Object.FindObjectOfType<PlantPlacementManager>();
        if (manager == null) { Debug.LogError("[GardeniAR] Sahnede PlantPlacementManager yok. Once 2. adimi calistirin."); return; }
        manager.flowers = LoadPlantPrefabs();
        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[GardeniAR] {manager.flowers.Length} bitki prefab'i atandi.");
    }

    [MenuItem("GardeniAR/Hepsini Calistir (1 -> 0 -> 2)")]
    public static void SetupAll()
    {
        ApplyProjectSettings();   // switch to Android first (§6: before importing assets)
        if (AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Assets/Models/Plants" }).Length == 0)
        {
            ImportPlantsPackage();
            AssetDatabase.Refresh();
        }
        SetupScene();
    }

    // ---------------------------------------------------------------- 3) Build

    [MenuItem("GardeniAR/4 - APK Al (Builds/GardeniAR.apk)")]
    public static void BuildApk()
    {
        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[GardeniAR] Build sonucu: {report.summary.result}, boyut: {report.summary.totalSize / (1024 * 1024)} MB, yol: {ApkPath}");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    // ---------------------------------------------------------------- helpers

    static GameObject CreateFromMenu(string menuPath, string expectedName)
    {
        Selection.activeGameObject = null;
        if (!EditorApplication.ExecuteMenuItem(menuPath)) return GameObject.Find(expectedName);
        return Selection.activeGameObject != null ? Selection.activeGameObject : GameObject.Find(expectedName);
    }

    static GameObject CreatePlanePrefab()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            MakeTransparent(mat);
            mat.color = new Color(1f, 1f, 1f, 0f); // §2: Albedo alpha = 0
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        GameObject plane = CreateFromMenu("GameObject/XR/AR Default Plane", "AR Default Plane");
        if (plane == null)
        {
            Debug.LogError("[GardeniAR] AR Default Plane olusturulamadi.");
            return null;
        }

        var renderer = plane.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = mat;

        // Plane surface is invisible (alpha 0); a thin cyan border keeps the detected plane visible.
        var line = plane.GetComponent<LineRenderer>();
        if (line != null)
        {
            line.startWidth = line.endWidth = 0.005f;
            line.startColor = line.endColor = new Color(0f, 0.8f, 1f, 1f);
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(plane, PlanePrefabPath);
        UnityEngine.Object.DestroyImmediate(plane);
        return prefab;
    }

    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Mode", 3f);
        m.SetInt("_SrcBlend", (int)BlendMode.One);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHABLEND_ON");
        m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    static Text CreateStatusUI()
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;

        var textGo = new GameObject("Status Text", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(canvasGo.transform, false);
        var rt = textGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -80f);
        rt.sizeDelta = new Vector2(-80f, 200f);

        var text = textGo.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = 48;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false; // never block touches
        text.text = "Düzlem aranıyor...";
        textGo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        return text;
    }

    static GameObject[] LoadPlantPrefabs()
    {
        var plants = AssetDatabase.FindAssets("t:Prefab", new[] { PlantsFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            .Where(g => g != null)
            .ToArray();
        if (plants.Length == 0)
            Debug.LogWarning($"[GardeniAR] {PlantsFolder} klasorunde prefab yok. Once 'GardeniAR/0' ile bitki paketini ice aktarin, sonra 'GardeniAR/3' menusunu calistirin.");
        return plants;
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
