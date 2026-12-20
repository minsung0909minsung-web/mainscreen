using UnityEngine;
using UnityEngine.UI;

// Editable vector primitives: no bitmap is required for the menu layout.
[AddComponentMenu("UI/Menu Shape"), RequireComponent(typeof(CanvasRenderer))]
public class MenuShape : MaskableGraphic, ICanvasRaycastFilter
{
    public bool ellipse;
    [Min(0)] public float outlineWidth;
    public Vector2[] corners = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
    [Tooltip("채우기에 입힐 텍스처(비우면 단색). UV는 corners 좌표를 그대로 쓴다.")]
    public Texture texture;
    public Rect uvRect = new Rect(0, 0, 1, 1);
    [Tooltip("테두리(outlineWidth > 0)를 군데군데 벗겨지고 바랜 것처럼 그린다. 0이면 깨끗한 선.")]
    [Range(0, 1)] public float wear;
    public int wearSeed;

    public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        int count = ellipse ? 96 : corners.Length;
        if (count < 3) return;
        var points = new Vector2[count];
        var uvs = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 uv = ellipse ? new Vector2(.5f + .5f * Mathf.Cos(i * Mathf.PI * 2 / count), .5f + .5f * Mathf.Sin(i * Mathf.PI * 2 / count)) : corners[i];
            uvs[i] = uvRect.position + Vector2.Scale(uv, uvRect.size);
            points[i] = rect.min + Vector2.Scale(uv, rect.size);
        }
        if (outlineWidth <= 0)
        {
            for (int i = 0; i < count; i++) mesh.AddVert(points[i], color, uvs[i]);
            for (int i = 1; i < count - 1; i++) mesh.AddTriangle(0, i, i + 1);
        }
        else
        {
            Vector2 shrink = new Vector2(Mathf.Max(0, 1 - 2 * outlineWidth / rect.width), Mathf.Max(0, 1 - 2 * outlineWidth / rect.height));
            if (wear > 0f) { WornOutline(mesh, points, rect.center, shrink); return; }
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

    // 테두리를 짧은 구간으로 나눠 구간마다 밝기를 다르게 한다: 대부분은 조금 바래고, 일부는 거의 벗겨진다.
    private void WornOutline(VertexHelper mesh, Vector2[] points, Vector2 center, Vector2 shrink)
    {
        var rng = new System.Random(wearSeed);
        int count = points.Length;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % count];
            Vector2 ai = center + Vector2.Scale(a - center, shrink), bi = center + Vector2.Scale(b - center, shrink);
            float length = Vector2.Distance(a, b);
            // 구간 길이를 들쭉날쭉하게 해서 점선처럼 보이지 않게 한다
            for (float d = 0; d < length;)
            {
                float step = 10f + (float)rng.NextDouble() * 46f;
                float t0 = d / length, t1 = Mathf.Min(1f, (d + step) / length);
                d += step;
                double r = rng.NextDouble();
                float fade = r < wear * .14 ? .18f : 1f - wear * .5f * (float)rng.NextDouble();
                var c = color; c.a *= fade;
                int start = mesh.currentVertCount;
                mesh.AddVert(Vector2.Lerp(a, b, t0), c, Vector2.zero);
                mesh.AddVert(Vector2.Lerp(a, b, t1), c, Vector2.zero);
                mesh.AddVert(Vector2.Lerp(bi, ai, 1 - t1), c, Vector2.zero);
                mesh.AddVert(Vector2.Lerp(ai, bi, t0), c, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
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
