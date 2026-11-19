using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Attached to every planted flower. Remembers which flower it is and which AR anchor holds it,
/// and gives it a tap collider so the user can select it.
/// </summary>
public class PlantInstance : MonoBehaviour
{
    public int flowerIndex;
    public string displayName;
    public ARAnchor anchor;

    private BoxCollider tapCollider;

    /// <summary>Call after the plant has been parented to its anchor.</summary>
    public void Setup(int index, string flowerName, ARAnchor holdingAnchor)
    {
        flowerIndex = index;
        displayName = flowerName;
        anchor = holdingAnchor;
        BuildCollider();
    }

    // Seedlings are tiny, so the collider is never smaller than ~12 cm to stay easy to tap.
    private void BuildCollider()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        Vector3 scale = transform.lossyScale;
        Vector3 inverse = new Vector3(
            1f / Mathf.Max(scale.x, 0.0001f),
            1f / Mathf.Max(scale.y, 0.0001f),
            1f / Mathf.Max(scale.z, 0.0001f));

        tapCollider = gameObject.AddComponent<BoxCollider>();
        tapCollider.center = transform.InverseTransformPoint(bounds.center);

        Vector3 size = Vector3.Scale(bounds.size, inverse);
        Vector3 minSize = Vector3.Scale(new Vector3(0.12f, 0.12f, 0.12f), inverse);
        tapCollider.size = Vector3.Max(size, minSize);
    }

    /// <summary>Approximate radius on the ground, used to size the selection ring.</summary>
    public float GroundRadius()
    {
        if (tapCollider == null) return 0.12f;
        Vector3 e = tapCollider.bounds.extents;
        return Mathf.Max(0.12f, Mathf.Max(e.x, e.z));
    }
}
