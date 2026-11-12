using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Required extra feature: 3 growth stages (Filiz -> Genç -> Olgun).
/// The plant starts small and scales up smoothly at each stage.
/// Added automatically by PlantPlacementManager when a plant is spawned.
/// </summary>
public class PlantGrowth : MonoBehaviour
{
    [Tooltip("Scale multiplier for each stage (relative to prefab scale).")]
    public float[] stageScales = { 0.3f, 0.6f, 1.0f };

    [Tooltip("User-visible stage names (Turkish).")]
    public string[] stageNames = { "Filiz", "Genç", "Olgun" };

    [Tooltip("Seconds to wait in each stage before growing to the next.")]
    public float secondsPerStage = 3f;

    [Tooltip("Seconds for the smooth scale transition between stages.")]
    public float transitionSeconds = 1f;

    public event Action<string> onStageChanged;

    public int CurrentStage { get; private set; }

    private Vector3 baseScale;

    void Awake()
    {
        baseScale = transform.localScale;
        transform.localScale = baseScale * stageScales[0];
    }

    IEnumerator Start()
    {
        // Wait one frame so listeners added right after Instantiate receive the first stage.
        yield return null;
        SetStage(0);

        for (int i = 1; i < stageScales.Length; i++)
        {
            yield return new WaitForSeconds(secondsPerStage);
            yield return ScaleTo(baseScale * stageScales[i]);
            SetStage(i);
        }
    }

    private IEnumerator ScaleTo(Vector3 target)
    {
        Vector3 start = transform.localScale;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, transitionSeconds);
            transform.localScale = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        transform.localScale = target;
    }

    private void SetStage(int stage)
    {
        CurrentStage = stage;
        string stageName = stage < stageNames.Length ? stageNames[stage] : stage.ToString();
        Debug.Log($"[GardeniAR] Büyüme aşaması: {stageName}");
        onStageChanged?.Invoke(stageName);
    }
}
