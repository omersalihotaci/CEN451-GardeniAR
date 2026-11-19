using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Builds the GardeniAR user interface (flower picker, select/delete/replace buttons, plane toggle)
/// and the flower thumbnails. Called from GardeniARSetup.SetupScene.
/// </summary>
public static class GardeniARUiBuilder
{
    const string IconsFolder = "Assets/Icons";
    const string PickerButtonPath = "Assets/Prefabs/PickerButton.prefab";
    const string RingPath = "Assets/Prefabs/SelectionRing.prefab";
    const string RingMaterialPath = "Assets/Materials/SelectionRing.mat";

    static readonly Color NormalColor = new Color(0.08f, 0.1f, 0.09f, 0.85f);

    static Font UiFont => Resources.GetBuiltinResource<Font>("Arial.ttf");

    // ------------------------------------------------------------------ thumbnails

    public static Sprite[] EnsureIcons(GameObject[] prefabs)
    {
        EnsureFolder(IconsFolder);

        bool anyNew = false;
        for (int i = 0; i < prefabs.Length; i++)
        {
            string path = IconPath(i);
            if (!File.Exists(path) && RenderIcon(prefabs[i], path)) anyNew = true;
        }
        if (anyNew) AssetDatabase.Refresh();

        var sprites = new Sprite[prefabs.Length];
        for (int i = 0; i < prefabs.Length; i++)
        {
            string path = IconPath(i);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return sprites;
    }

    static string IconPath(int index) => $"{IconsFolder}/flower_{index:00}.png";

    static bool RenderIcon(GameObject prefab, string path)
    {
        var pru = new PreviewRenderUtility();
        try
        {
            GameObject instance = Object.Instantiate(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            pru.AddSingleGO(instance);

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            float radius = Mathf.Max(bounds.extents.magnitude, 0.05f);
            float distance = radius / Mathf.Sin(15f * Mathf.Deg2Rad);

            Camera cam = pru.camera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.17f, 0.24f, 0.19f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = distance * 0.05f;
            cam.farClipPlane = distance * 4f;
            cam.transform.position = bounds.center + new Vector3(0f, 0.3f, -1f).normalized * distance;
            cam.transform.LookAt(bounds.center);

            pru.lights[0].intensity = 1.2f;
            pru.lights[0].transform.rotation = Quaternion.Euler(35f, 35f, 0f);
            pru.lights[1].intensity = 0.7f;
            pru.ambientColor = new Color(0.45f, 0.45f, 0.45f, 1f);

            pru.BeginStaticPreview(new Rect(0, 0, 256, 256));
            cam.Render();
            Texture2D tex = pru.EndStaticPreview();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[GardeniAR] Ikon uretilemedi ({prefab.name}): {e.Message}");
            return false;
        }
        finally
        {
            pru.Cleanup();
        }
    }

    // ------------------------------------------------------------------ UI

    public static void Build(PlantPlacementManager manager)
    {
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        Transform canvas = canvasGo.transform;

        if (Object.FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        // Status text (top).
        Text status = AddText(canvas, "Status Text", "Düzlem aranıyor...", 44, TextAnchor.MiddleCenter, Color.white);
        status.raycastTarget = false; // never block touches
        status.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        var statusRt = status.rectTransform;
        statusRt.anchorMin = new Vector2(0f, 1f);
        statusRt.anchorMax = new Vector2(1f, 1f);
        statusRt.pivot = new Vector2(0.5f, 1f);
        statusRt.anchoredPosition = new Vector2(0f, -50f);
        statusRt.sizeDelta = new Vector2(-80f, 170f);
        manager.statusText = status;

        // Plane outline toggle (top right, below the status text).
        Button toggle = AddButton(canvas, "Plane Toggle", "Düzlemleri gizle", NormalColor, 34, out Text toggleLabel);
        var toggleRt = (RectTransform)toggle.transform;
        toggleRt.anchorMin = toggleRt.anchorMax = new Vector2(1f, 1f);
        toggleRt.pivot = new Vector2(1f, 1f);
        toggleRt.anchoredPosition = new Vector2(-30f, -240f);
        toggleRt.sizeDelta = new Vector2(420f, 90f);
        manager.planeToggleButton = toggle;
        manager.planeToggleLabel = toggleLabel;

        // Flower picker bar (bottom): horizontally scrolling list of thumbnails.
        RectTransform bar = NewRect("Picker Bar", canvas);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(0f, 250f);
        bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        RectTransform scroll = NewRect("Picker Scroll", bar);
        Stretch(scroll, 0, 0, 0, 0);
        RectTransform viewport = NewRect("Viewport", scroll);
        Stretch(viewport, 0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = NewRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var layout = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 15, 15);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        scrollRect.viewport = viewport;
        scrollRect.content = content;
        scrollRect.horizontal = true;
        scrollRect.vertical = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        manager.pickerContent = content;
        manager.pickerButtonPrefab = CreatePickerButtonPrefab();

        // Select / delete / replace panel (above the picker bar, only shown when a flower is selected).
        RectTransform actions = NewRect("Action Panel", canvas);
        actions.anchorMin = new Vector2(0f, 0f);
        actions.anchorMax = new Vector2(1f, 0f);
        actions.pivot = new Vector2(0.5f, 0f);
        actions.anchoredPosition = new Vector2(0f, 270f);
        actions.sizeDelta = new Vector2(0f, 140f);
        var actionLayout = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        actionLayout.padding = new RectOffset(40, 40, 10, 10);
        actionLayout.spacing = 30f;
        actionLayout.childControlWidth = true;
        actionLayout.childControlHeight = true;
        actionLayout.childForceExpandWidth = true;
        actionLayout.childForceExpandHeight = true;

        manager.deleteButton = AddButton(actions, "Delete Button", "Sil", new Color(0.85f, 0.2f, 0.2f, 0.95f), 42, out _);
        manager.replaceButton = AddButton(actions, "Replace Button", "Seçili çiçekle değiştir", new Color(0.15f, 0.65f, 0.3f, 0.95f), 36, out _);
        manager.actionPanel = actions.gameObject;
        actions.gameObject.SetActive(false);

        manager.selectionRingPrefab = CreateSelectionRingPrefab();
    }

    static Button CreatePickerButtonPrefab()
    {
        var root = new GameObject("PickerButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        var image = root.GetComponent<Image>();
        image.color = NormalColor;
        var button = root.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None; // we tint the image ourselves to show the choice
        var le = root.GetComponent<LayoutElement>();
        le.preferredWidth = 200f;
        le.preferredHeight = 200f;

        var iconRt = NewRect("Icon", root.transform);
        Stretch(iconRt, 10, 10, 10, 10);
        var icon = iconRt.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        Text label = AddText(root.transform, "Label", "", 34, TextAnchor.MiddleCenter, Color.white);
        label.raycastTarget = false;
        Stretch(label.rectTransform, 6, 6, 6, 6);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PickerButtonPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<Button>();
    }

    static LineRenderer CreateSelectionRingPrefab()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(material, RingMaterialPath);
        }

        var go = new GameObject("SelectionRing", typeof(LineRenderer));
        var line = go.GetComponent<LineRenderer>();
        line.loop = true;
        line.useWorldSpace = true;
        line.widthMultiplier = 0.012f;
        line.positionCount = 0;
        line.sharedMaterial = material;
        line.startColor = line.endColor = new Color(0.1f, 0.85f, 1f, 1f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, RingPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<LineRenderer>();
    }

    // ------------------------------------------------------------------ small helpers

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    static Text AddText(Transform parent, string name, string value, int size, TextAnchor alignment, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        var text = rt.gameObject.AddComponent<Text>();
        text.font = UiFont;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.text = value;
        return text;
    }

    static Button AddButton(Transform parent, string name, string label, Color background, int fontSize, out Text labelText)
    {
        RectTransform rt = NewRect(name, parent);
        var image = rt.gameObject.AddComponent<Image>();
        image.color = background;
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        labelText = AddText(rt, "Label", label, fontSize, TextAnchor.MiddleCenter, Color.white);
        labelText.raycastTarget = false;
        Stretch(labelText.rectTransform, 8, 8, 8, 8);
        return button;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
