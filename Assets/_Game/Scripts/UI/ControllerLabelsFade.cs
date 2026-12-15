using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public sealed class ControllerLabelsFade : MonoBehaviour
{
    [SerializeField, Min(0f)] private float visibleSeconds = 12f;
    [SerializeField, Min(0f)] private float fadeSeconds = 1.5f;

    private CanvasGroup labels;
    private LineRenderer[] connectors;
    private (Color start, Color end)[] connectorColors;
    private float elapsed;

    private void Awake()
    {
        labels = GetComponent<CanvasGroup>();
        connectors = GetComponentsInChildren<LineRenderer>(true);
        connectorColors = new (Color, Color)[connectors.Length];
        for (int i = 0; i < connectors.Length; i++)
            connectorColors[i] = (connectors[i].startColor, connectors[i].endColor);
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        if (elapsed < visibleSeconds) return;

        float progress = fadeSeconds > 0f ? (elapsed - visibleSeconds) / fadeSeconds : 1f;
        if (progress >= 1f)
        {
            gameObject.SetActive(false);
            return;
        }

        float opacity = Mathf.SmoothStep(1f, 0f, progress);
        labels.alpha = opacity;
        for (int i = 0; i < connectors.Length; i++)
        {
            (Color start, Color end) = connectorColors[i];
            start.a *= opacity;
            end.a *= opacity;
            connectors[i].startColor = start;
            connectors[i].endColor = end;
        }
    }
}
