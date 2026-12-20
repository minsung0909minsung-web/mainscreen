using UnityEngine;

// CanvasScaler.Expand keeps the whole menu accessible. Crop only the outer case and wall.
[RequireComponent(typeof(RectTransform))]
public sealed class TerminalFraming : MonoBehaviour
{
    Canvas canvas;
    float lastZoom;
    void OnEnable()
    {
        canvas = GetComponentInParent<Canvas>();
        lastZoom = 0;
        Fit();
    }
    void LateUpdate() => Fit();
    void OnRectTransformDimensionsChange() => Fit();

    void Fit()
    {
        if (!canvas) return;
        var viewport = canvas.pixelRect;
        if (viewport.height <= 0 || viewport.width <= 0) return;
        var frame = (RectTransform)transform;
        float ratio = viewport.width / viewport.height * (9f / 16f);
        float zoom = Mathf.Min(Mathf.Max(ratio, 1f / ratio), 1.21f);
        if (Mathf.Approximately(lastZoom, zoom)) return;
        lastZoom = zoom;
        frame.localScale = new Vector3(zoom, zoom, 1);
        frame.anchoredPosition = new Vector2(-275f * (zoom - 1), 0);
    }
}
