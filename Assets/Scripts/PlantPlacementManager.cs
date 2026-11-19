using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// GardeniAR main logic (attach to AR Session Origin).
/// - Pick which flower to plant from the bottom bar (or "Rastgele" for a random one).
/// - Tap a detected plane to plant; any number of flowers can be planted.
/// - Tap a planted flower to select it, then delete it or replace it with another flower.
/// </summary>
public class PlantPlacementManager : MonoBehaviour
{
    [Header("AR")]
    public GameObject[] flowers;
    public Sprite[] flowerIcons;
    public ARSessionOrigin sessionOrigin;
    public ARRaycastManager raycastManager;
    public ARPlaneManager planeManager;
    public ARAnchorManager anchorManager;

    [Header("UI")]
    public Text statusText;
    public RectTransform pickerContent;
    public Button pickerButtonPrefab;
    public GameObject actionPanel;
    public Button deleteButton;
    public Button replaceButton;
    public Button planeToggleButton;
    public Text planeToggleLabel;
    public LineRenderer selectionRingPrefab;

    private const int RandomChoice = -1;
    private static readonly Color NormalColor = new Color(0.08f, 0.1f, 0.09f, 0.85f);
    private static readonly Color SelectedColor = new Color(0.1f, 0.75f, 0.95f, 1f);

    private readonly List<ARRaycastHit> raycastHits = new List<ARRaycastHit>();
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private readonly List<Button> pickerButtons = new List<Button>();
    private readonly List<PlantInstance> plants = new List<PlantInstance>();

    private int chosenIndex = RandomChoice;
    private PlantInstance selected;
    private LineRenderer ring;
    private bool planesVisible = true;

    void OnEnable()
    {
        if (planeManager != null) planeManager.planesChanged += OnPlanesChanged;
    }

    void OnDisable()
    {
        if (planeManager != null) planeManager.planesChanged -= OnPlanesChanged;
    }

    void Start()
    {
        if (flowers == null || flowers.Length == 0)
            Debug.LogError("[GardeniAR] 'flowers' dizisi boş! Inspector'dan bitki prefab'larını ekleyin.");

        BuildPicker();
        SetChosen(RandomChoice, false);
        StartCoroutine(ResetPickerScroll());

        if (deleteButton != null) deleteButton.onClick.AddListener(DeleteSelected);
        if (replaceButton != null) replaceButton.onClick.AddListener(ReplaceSelected);
        if (planeToggleButton != null) planeToggleButton.onClick.AddListener(TogglePlanes);
        if (actionPanel != null) actionPanel.SetActive(false);
        if (selectionRingPrefab != null)
        {
            ring = Instantiate(selectionRingPrefab);
            ring.gameObject.SetActive(false);
        }
        UpdatePlaneToggleLabel();

        SetStatus("Düzlem aranıyor... Telefonu yavaşça zemine doğru gezdirin.");
    }

    void Update()
    {
        if (planeManager != null && planeManager.trackables.count > 0 && statusText != null
            && statusText.text.StartsWith("Düzlem aranıyor"))
        {
            SetStatus("Düzlem bulundu! Alttan çiçek seçip düzleme dokunun.");
        }

        if (Input.touchCount == 0) return;
        Touch touch = Input.GetTouch(0);
        if (touch.phase != TouchPhase.Began) return;

        // Touches on buttons / the picker must never place or select anything.
        if (IsOverUi(touch.position)) return;

        // 1) Did the user tap an existing flower?
        PlantInstance tapped = FindTappedPlant(touch.position);
        if (tapped != null)
        {
            Select(tapped);
            return;
        }

        // 2) Otherwise try to plant on a detected plane.
        if (raycastManager.Raycast(touch.position, raycastHits, TrackableType.PlaneWithinPolygon))
        {
            Deselect();
            PlaceFlower(raycastHits[0]);
        }
        else
        {
            Deselect();
            Debug.Log("[GardeniAR] Dokunulan noktada düzlem yok, bitki dikilmedi.");
        }
    }

    void LateUpdate()
    {
        // Keep the selection ring under the (growing) selected flower.
        if (ring == null || selected == null) return;

        Vector3 center = selected.transform.position + Vector3.up * 0.01f;
        float radius = selected.GroundRadius() + 0.03f;
        const int points = 48;
        ring.positionCount = points;
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    // ------------------------------------------------------------ picker

    private void BuildPicker()
    {
        if (pickerContent == null || pickerButtonPrefab == null) return;

        pickerButtons.Clear();
        AddPickerButton(RandomChoice, null, "Rastgele");
        for (int i = 0; i < flowers.Length; i++)
        {
            Sprite icon = (flowerIcons != null && i < flowerIcons.Length) ? flowerIcons[i] : null;
            AddPickerButton(i, icon, icon == null ? flowers[i].name : "");
        }
    }

    // The list is built at runtime, so wait for the layout and start scrolled to the first button.
    private System.Collections.IEnumerator ResetPickerScroll()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (pickerContent == null) yield break;
        LayoutRebuilder.ForceRebuildLayoutImmediate(pickerContent);
        pickerContent.anchoredPosition = Vector2.zero;
        ScrollRect scroll = pickerContent.GetComponentInParent<ScrollRect>();
        if (scroll != null) scroll.horizontalNormalizedPosition = 0f;
    }

    private void AddPickerButton(int index, Sprite icon, string label)
    {
        Button button = Instantiate(pickerButtonPrefab, pickerContent, false);
        button.name = index == RandomChoice ? "Picker Random" : "Picker " + flowers[index].name;

        Image iconImage = button.transform.Find("Icon").GetComponent<Image>();
        Text labelText = button.transform.Find("Label").GetComponent<Text>();
        iconImage.enabled = icon != null;
        if (icon != null) iconImage.sprite = icon;
        labelText.text = label;

        int captured = index;
        button.onClick.AddListener(() => SetChosen(captured, true));
        pickerButtons.Add(button);
    }

    private void SetChosen(int index, bool announce)
    {
        chosenIndex = index;
        for (int k = 0; k < pickerButtons.Count; k++)
            pickerButtons[k].image.color = (k == index + 1) ? SelectedColor : NormalColor;

        if (announce)
        {
            string name = index == RandomChoice ? "Rastgele çiçek" : flowers[index].name;
            SetStatus($"Seçilen: {name}. Dikmek için düzleme dokunun.");
        }
    }

    // ------------------------------------------------------------ planting

    private void PlaceFlower(ARRaycastHit hit)
    {
        if (flowers == null || flowers.Length == 0) return;

        int index = chosenIndex == RandomChoice ? Random.Range(0, flowers.Length) : chosenIndex;
        ARAnchor anchor = CreateAnchor(hit);
        PlantInstance plant = SpawnPlant(index, hit.pose.position, anchor);

        float dist = sessionOrigin != null && sessionOrigin.camera != null
            ? Vector3.Distance(sessionOrigin.camera.transform.position, hit.pose.position) : -1f;
        Debug.Log($"[GardeniAR] Bitki dikildi: {plant.displayName} (index {index}) @ {hit.pose.position}, kameraya uzaklik {dist:F2} m, anchor: {anchor != null}, toplam: {plants.Count}");
        SetStatus($"Dikildi: {plant.displayName} (toplam {plants.Count}). Silmek/değiştirmek için çiçeğe dokunun.");

        // First plant: hide the plane outlines (they stay detectable, so more flowers can be planted).
        if (plants.Count == 1) SetPlanesVisible(false);
    }

    private PlantInstance SpawnPlant(int index, Vector3 position, ARAnchor anchor)
    {
        GameObject go = Instantiate(flowers[index], position, Quaternion.identity);
        if (anchor != null) go.transform.SetParent(anchor.transform, true);

        if (go.GetComponent<PlantGrowth>() == null) go.AddComponent<PlantGrowth>();

        PlantInstance plant = go.GetComponent<PlantInstance>();
        if (plant == null) plant = go.AddComponent<PlantInstance>();
        plant.Setup(index, flowers[index].name, anchor);

        plants.Add(plant);
        return plant;
    }

    private ARAnchor CreateAnchor(ARRaycastHit hit)
    {
        if (anchorManager == null) return null;

        ARAnchor anchor = null;
        ARPlane plane = planeManager.GetPlane(hit.trackableId);
        if (plane != null) anchor = anchorManager.AttachAnchor(plane, hit.pose);

        if (anchor == null)
        {
            var go = new GameObject("Plant Anchor");
            go.transform.SetPositionAndRotation(hit.pose.position, hit.pose.rotation);
            anchor = go.AddComponent<ARAnchor>();
        }
        return anchor;
    }

    // ------------------------------------------------------------ select / delete / replace

    private PlantInstance FindTappedPlant(Vector2 screenPosition)
    {
        if (sessionOrigin == null || sessionOrigin.camera == null) return null;

        Ray ray = sessionOrigin.camera.ScreenPointToRay(screenPosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 20f);

        PlantInstance best = null;
        float bestDistance = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            PlantInstance p = h.collider.GetComponentInParent<PlantInstance>();
            if (p != null && h.distance < bestDistance)
            {
                best = p;
                bestDistance = h.distance;
            }
        }
        return best;
    }

    private void Select(PlantInstance plant)
    {
        selected = plant;
        if (ring != null) ring.gameObject.SetActive(true);
        if (actionPanel != null) actionPanel.SetActive(true);
        SetStatus($"Seçili: {plant.displayName}. Silebilir veya alttan başka çiçek seçip değiştirebilirsiniz.");
        Debug.Log($"[GardeniAR] Çiçek seçildi: {plant.displayName}");
    }

    private void Deselect()
    {
        selected = null;
        if (ring != null) ring.gameObject.SetActive(false);
        if (actionPanel != null) actionPanel.SetActive(false);
    }

    private void DeleteSelected()
    {
        if (selected == null) return;

        PlantInstance plant = selected;
        string name = plant.displayName;
        Deselect();
        plants.Remove(plant);
        RemovePlant(plant, true);

        Debug.Log($"[GardeniAR] Çiçek silindi: {name}, kalan: {plants.Count}");
        SetStatus($"Silindi: {name}. Kalan çiçek: {plants.Count}.");
    }

    private void ReplaceSelected()
    {
        if (selected == null) return;

        PlantInstance old = selected;
        int newIndex = chosenIndex;
        if (newIndex == RandomChoice)
        {
            newIndex = Random.Range(0, flowers.Length);
            if (flowers.Length > 1)
                while (newIndex == old.flowerIndex) newIndex = Random.Range(0, flowers.Length);
        }

        Vector3 position = old.transform.position;
        ARAnchor anchor = old.anchor;
        Deselect();
        plants.Remove(old);
        RemovePlant(old, false); // keep the anchor: the new flower grows on the same spot

        PlantInstance replacement = SpawnPlant(newIndex, position, anchor);
        Select(replacement);
        Debug.Log($"[GardeniAR] Çiçek değiştirildi: {old.displayName} -> {replacement.displayName}");
        SetStatus($"Değiştirildi: {old.displayName} → {replacement.displayName}.");
    }

    private void RemovePlant(PlantInstance plant, bool removeAnchor)
    {
        ARAnchor anchor = plant.anchor;
        plant.transform.SetParent(null, true);
        Destroy(plant.gameObject);

        if (removeAnchor && anchor != null)
        {
            if (anchorManager != null) anchorManager.RemoveAnchor(anchor);
            if (anchor != null) Destroy(anchor.gameObject);
        }
    }

    // ------------------------------------------------------------ planes

    private void TogglePlanes()
    {
        SetPlanesVisible(!planesVisible);
    }

    private void SetPlanesVisible(bool visible)
    {
        planesVisible = visible;
        foreach (var plane in planeManager.trackables)
            plane.gameObject.SetActive(visible);
        UpdatePlaneToggleLabel();
    }

    private void OnPlanesChanged(ARPlanesChangedEventArgs args)
    {
        if (planesVisible) return;
        foreach (var plane in args.added)
            plane.gameObject.SetActive(false);
    }

    private void UpdatePlaneToggleLabel()
    {
        if (planeToggleLabel != null)
            planeToggleLabel.text = planesVisible ? "Düzlemleri gizle" : "Düzlemleri göster";
    }

    // ------------------------------------------------------------ helpers

    private bool IsOverUi(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;

        var data = new PointerEventData(EventSystem.current) { position = screenPosition };
        uiHits.Clear();
        EventSystem.current.RaycastAll(data, uiHits);
        return uiHits.Count > 0;
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
