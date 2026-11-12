using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>
/// Plants one random flower where the user taps on a detected plane.
/// After the first plant, plane visuals are hidden and plane detection stops.
/// Attach to AR Session Origin.
/// </summary>
public class PlantPlacementManager : MonoBehaviour
{
    public GameObject[] flowers;
    public ARSessionOrigin sessionOrigin;
    public ARRaycastManager raycastManager;
    public ARPlaneManager planeManager;
    public ARAnchorManager anchorManager;

    [Tooltip("Optional on-screen status text (Turkish).")]
    public Text statusText;

    private readonly List<ARRaycastHit> raycastHits = new List<ARRaycastHit>();
    private bool hasPlanted;

    void Start()
    {
        if (flowers == null || flowers.Length == 0)
            Debug.LogError("[GardeniAR] 'flowers' dizisi boş! Inspector'dan bitki prefab'larını ekleyin.");

        SetStatus("Düzlem aranıyor... Telefonu yavaşça zemine doğru gezdirin.");
    }

    void Update()
    {
        if (hasPlanted) return;

        if (planeManager != null && planeManager.trackables.count > 0 && statusText != null
            && statusText.text.StartsWith("Düzlem aranıyor"))
        {
            SetStatus("Düzlem bulundu! Bitki dikmek için düzleme dokunun.");
        }

        if (Input.touchCount == 0) return;
        Touch touch = Input.GetTouch(0);
        if (touch.phase != TouchPhase.Began) return;

        bool collision = raycastManager.Raycast(
            touch.position, raycastHits, TrackableType.PlaneWithinPolygon);

        if (!collision)
        {
            Debug.Log("[GardeniAR] Dokunulan noktada düzlem yok, bitki dikilmedi.");
            return;
        }

        PlantFlower(raycastHits[0]);
    }

    private void PlantFlower(ARRaycastHit hit)
    {
        if (flowers == null || flowers.Length == 0) return;

        Pose pose = hit.pose;
        int index = Random.Range(0, flowers.Length);
        GameObject plant = Instantiate(flowers[index], pose.position, Quaternion.identity);

        // Anchor the plant to the real world so it stays put while the camera moves.
        Transform anchorTransform = CreateAnchor(hit);
        if (anchorTransform != null) plant.transform.SetParent(anchorTransform, true);

        float dist = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, pose.position) : -1f;
        Debug.Log($"[GardeniAR] Bitki dikildi: {flowers[index].name} (index {index}) @ {pose.position}, kameraya uzaklik {dist:F2} m, anchor: {(anchorTransform != null)}");

        PlantGrowth growth = plant.GetComponent<PlantGrowth>();
        if (growth == null) growth = plant.AddComponent<PlantGrowth>();
        growth.onStageChanged += stageName => SetStatus($"Bitki büyüyor: {stageName}");

        hasPlanted = true;

        foreach (var plane in planeManager.trackables)
            plane.gameObject.SetActive(false);

        planeManager.enabled = false;
    }

    private Transform CreateAnchor(ARRaycastHit hit)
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
        return anchor != null ? anchor.transform : null;
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
