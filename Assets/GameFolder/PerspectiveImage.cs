using UnityEngine;
using UnityEngine.UI;

// 텍스처를 임의의 사각형(네 꼭짓점)에 원근감 있게 붙인다. 메인 화면의 기울어진 벽에 로고를 붙일 때 사용.
// corners 순서와 좌표는 MenuShape와 같다: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래 (RectTransform 안의 0~1, y는 위쪽이 1).
// 단순히 비스듬히 늘이는 것이 아니라 투영 변환(호모그래피)으로 격자를 만들어 먼 쪽이 자연스럽게 작아진다.
[AddComponentMenu("UI/Perspective Image"), RequireComponent(typeof(CanvasRenderer))]
public class PerspectiveImage : MaskableGraphic
{
    [SerializeField] private Texture texture;
    public Vector2[] corners = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
    [Range(1, 64)] public int subdivisions = 24;
    [Tooltip("텍스처에서 쓸 부분(0~1). 그림 둘레의 빈 여백을 잘라낼 때 쓴다.")]
    public Rect uvRect = new Rect(0, 0, 1, 1);

    public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;
    public Texture Texture
    {
        get => texture;
        set { if (texture == value) return; texture = value; SetVerticesDirty(); SetMaterialDirty(); }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (corners == null || corners.Length != 4) return;
        var rect = rectTransform.rect;
        Vector2 P(int i) => rect.min + Vector2.Scale(corners[i], rect.size);
        // 단위 정사각형 (0,0)(1,0)(1,1)(0,1) → 왼쪽 아래, 오른쪽 아래, 오른쪽 위, 왼쪽 위
        Vector2 p0 = P(3), p1 = P(2), p2 = P(1), p3 = P(0);
        float sx = p0.x - p1.x + p2.x - p3.x, sy = p0.y - p1.y + p2.y - p3.y;
        float a, b, c = p0.x, d, e, f = p0.y, g = 0f, h = 0f;
        if (Mathf.Abs(sx) < 1e-4f && Mathf.Abs(sy) < 1e-4f)
        {
            a = p1.x - p0.x; b = p3.x - p0.x; d = p1.y - p0.y; e = p3.y - p0.y;
        }
        else
        {
            float dx1 = p1.x - p2.x, dx2 = p3.x - p2.x, dy1 = p1.y - p2.y, dy2 = p3.y - p2.y;
            float det = dx1 * dy2 - dx2 * dy1;
            if (Mathf.Abs(det) < 1e-6f) return;
            g = (sx * dy2 - dx2 * sy) / det; h = (dx1 * sy - sx * dy1) / det;
            a = p1.x - p0.x + g * p1.x; b = p3.x - p0.x + h * p3.x;
            d = p1.y - p0.y + g * p1.y; e = p3.y - p0.y + h * p3.y;
        }
        int n = Mathf.Max(1, subdivisions);
        var col = (Color32)color;
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, v = j / (float)n, w = g * u + h * v + 1f;
                mesh.AddVert(new Vector3((a * u + b * v + c) / w, (d * u + e * v + f) / w), col, uvRect.position + Vector2.Scale(new Vector2(u, v), uvRect.size));
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * (n + 1) + i;
                mesh.AddTriangle(k, k + 1, k + n + 2);
                mesh.AddTriangle(k, k + n + 2, k + n + 1);
            }
    }
}
