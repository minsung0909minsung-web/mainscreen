using UnityEngine;
using UnityEngine.UI;

// Editable vector primitives: no bitmap is required for the menu layout.
[AddComponentMenu("UI/Menu Shape"), RequireComponent(typeof(CanvasRenderer))]
public class MenuShape : MaskableGraphic, ICanvasRaycastFilter
{
    public bool ellipse;
    [Min(0)] public float outlineWidth;
    public Vector2[] corners = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        int count = ellipse ? 96 : corners.Length;
        if (count < 3) return;
        var points = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 uv = ellipse ? new Vector2(.5f + .5f * Mathf.Cos(i * Mathf.PI * 2 / count), .5f + .5f * Mathf.Sin(i * Mathf.PI * 2 / count)) : corners[i];
            points[i] = rect.min + Vector2.Scale(uv, rect.size);
        }
        if (outlineWidth <= 0)
        {
            for (int i = 0; i < count; i++) mesh.AddVert(points[i], color, Vector2.zero);
            for (int i = 1; i < count - 1; i++) mesh.AddTriangle(0, i, i + 1);
        }
        else
        {
            Vector2 shrink = new Vector2(Mathf.Max(0, 1 - 2 * outlineWidth / rect.width), Mathf.Max(0, 1 - 2 * outlineWidth / rect.height));
            for (int i = 0; i < count; i++)
            {
                mesh.AddVert(points[i], color, Vector2.zero);
                mesh.AddVert(rect.center + Vector2.Scale(points[i] - rect.center, shrink), color, Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                mesh.AddTriangle(i * 2, next * 2, next * 2 + 1);
                mesh.AddTriangle(i * 2, next * 2 + 1, i * 2 + 1);
            }
        }
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var point)) return false;
        var rect = rectTransform.rect;
        Vector2 uv = new Vector2((point.x - rect.xMin) / rect.width, (point.y - rect.yMin) / rect.height);
        if (ellipse) return (uv - Vector2.one * .5f).sqrMagnitude <= .25f;
        bool inside = false;
        for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
            if ((corners[i].y > uv.y) != (corners[j].y > uv.y) &&
                uv.x < (corners[j].x - corners[i].x) * (uv.y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
                inside = !inside;
        return inside;
    }
}
