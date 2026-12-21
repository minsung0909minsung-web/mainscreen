using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 메인 화면처럼 비스듬한(원근이 있는) 판 위의 글자를 그 판에 붙은 것처럼 휘게 한다.
// 부모의 MenuShape 꼭짓점 4개(왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래)로 만든 투영 변환을
// 글자 정점에 적용한다: 부모 사각형 안의 위치(0~1)를 판의 같은 위치로 옮긴다.
[ExecuteAlways, RequireComponent(typeof(Graphic))]
public class WallTextWarp : BaseMeshEffect
{
    [Tooltip("비워 두면 부모의 MenuShape를 쓴다.")]
    public MenuShape surface;

    private static readonly List<UIVertex> verts = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        var shape = surface != null ? surface : transform.parent != null ? transform.parent.GetComponent<MenuShape>() : null;
        if (shape == null || shape.ellipse || shape.corners == null || shape.corners.Length != 4) return;
        var target = (RectTransform)shape.transform;
        var self = (RectTransform)transform;
        var r = target.rect;
        if (r.width < 1 || r.height < 1) return;
        if (!Solve(shape.corners, out var m)) return;

        verts.Clear();
        vh.GetUIVertexStream(verts);
        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i];
            Vector3 p = target.InverseTransformPoint(self.TransformPoint(v.position));
            float u = (p.x - r.xMin) / r.width, w = (p.y - r.yMin) / r.height;
            Vector2 q = Map(m, u, w);
            Vector3 onShape = new Vector3(r.xMin + q.x * r.width, r.yMin + q.y * r.height, p.z);
            v.position = self.InverseTransformPoint(target.TransformPoint(onShape));
            verts[i] = v;
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }

    // 단위 정사각형 → 사각형 c (0~1 좌표, y 위쪽이 1). m = a b c d e f g h
    private static bool Solve(Vector2[] corners, out float[] m)
    {
        Vector2 p0 = corners[3], p1 = corners[2], p2 = corners[1], p3 = corners[0]; // 왼아래, 오른아래, 오른위, 왼위
        float sx = p0.x - p1.x + p2.x - p3.x, sy = p0.y - p1.y + p2.y - p3.y;
        float a, b, d, e, g = 0, h = 0;
        if (Mathf.Abs(sx) < 1e-5f && Mathf.Abs(sy) < 1e-5f)
        {
            a = p1.x - p0.x; b = p3.x - p0.x; d = p1.y - p0.y; e = p3.y - p0.y;
        }
        else
        {
            float dx1 = p1.x - p2.x, dx2 = p3.x - p2.x, dy1 = p1.y - p2.y, dy2 = p3.y - p2.y;
            float det = dx1 * dy2 - dx2 * dy1;
            if (Mathf.Abs(det) < 1e-7f) { m = null; return false; }
            g = (sx * dy2 - dx2 * sy) / det; h = (dx1 * sy - sx * dy1) / det;
            a = p1.x - p0.x + g * p1.x; b = p3.x - p0.x + h * p3.x;
            d = p1.y - p0.y + g * p1.y; e = p3.y - p0.y + h * p3.y;
        }
        m = new[] { a, b, p0.x, d, e, p0.y, g, h };
        return true;
    }

    private static Vector2 Map(float[] m, float u, float v)
    {
        float w = m[6] * u + m[7] * v + 1f;
        return new Vector2((m[0] * u + m[1] * v + m[2]) / w, (m[3] * u + m[4] * v + m[5]) / w);
    }
}
