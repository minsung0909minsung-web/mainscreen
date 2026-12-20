using UnityEngine;
using UnityEngine.UI;

// 사각형(과 빛 번짐 타원) 목록을 그대로 메시로 그리는 그림. 텍스처가 아니라 도형이라 아무리 확대해도 흐려지지 않는다.
// 층 배치도(SVG)의 rect/ellipse를 FloorMapInstaller가 읽어 FloorLayout에 넣고, FloorMapScreen이 층마다 이 그림에 넘긴다.
//  - shapes: 도형마다 5개 값(x, y, 너비, 높이, 종류). 좌표는 그림 픽셀(위가 0). 종류 0 = 사각형, 1 = 타원(x, y = 가운데, 너비·높이 = 반지름).
//  - colors: 도형마다 색. 타원은 가운데 색에서 가장자리로 갈수록 투명해진다(SVG의 radialGradient).
[RequireComponent(typeof(CanvasRenderer))]
public class PixelArtGraphic : MaskableGraphic
{
    [SerializeField] private Vector2 artSize = new Vector2(1460, 670);
    [SerializeField] private int[] shapes = new int[0];
    [SerializeField] private Color32[] colors = new Color32[0];
    private const int EllipseSegments = 40;

    public Vector2 ArtSize => artSize;
    public int ShapeCount => colors.Length;

    public void SetArt(Vector2 size, int[] shapeData, Color32[] shapeColors)
    {
        artSize = size;
        shapes = shapeData ?? new int[0];
        colors = shapeColors ?? new Color32[0];
        rectTransform.sizeDelta = size;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        if (artSize.x <= 0 || artSize.y <= 0) return;
        float sx = r.width / artSize.x, sy = r.height / artSize.y;
        Vector2 P(float x, float y) => new Vector2(r.xMin + x * sx, r.yMax - y * sy);
        int count = Mathf.Min(colors.Length, shapes.Length / 5);
        for (int i = 0; i < count; i++)
        {
            int x = shapes[i * 5], y = shapes[i * 5 + 1], w = shapes[i * 5 + 2], h = shapes[i * 5 + 3], kind = shapes[i * 5 + 4];
            Color32 c = (Color)colors[i] * color;
            int v = vh.currentVertCount;
            if (kind == 1)
            {
                var clear = c; clear.a = 0;
                vh.AddVert(P(x, y), c, Vector4.zero);
                for (int s = 0; s <= EllipseSegments; s++)
                {
                    float a = s * Mathf.PI * 2 / EllipseSegments;
                    vh.AddVert(P(x + Mathf.Cos(a) * w, y + Mathf.Sin(a) * h), clear, Vector4.zero);
                }
                for (int s = 0; s < EllipseSegments; s++) vh.AddTriangle(v, v + 1 + s, v + 2 + s);
                continue;
            }
            vh.AddVert(P(x, y + h), c, Vector4.zero);
            vh.AddVert(P(x, y), c, Vector4.zero);
            vh.AddVert(P(x + w, y), c, Vector4.zero);
            vh.AddVert(P(x + w, y + h), c, Vector4.zero);
            vh.AddTriangle(v, v + 1, v + 2);
            vh.AddTriangle(v + 2, v + 3, v);
        }
    }
}
