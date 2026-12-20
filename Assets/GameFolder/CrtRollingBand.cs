using UnityEngine;

// CRT 화면 위를 천천히 위에서 아래로 지나가는 옅은 밝은 띠. 화면이 원근으로 기울어 있어도 화면 네 꼭짓점을 따라간다.
// screen: 화면 네 꼭짓점(왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래)을 이 MenuShape의 RectTransform 안 0~1 좌표로.
[RequireComponent(typeof(MenuShape))]
public class CrtRollingBand : MonoBehaviour
{
    public Vector2[] screen = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
    [Range(.02f, .5f)] public float height = .14f;
    [Tooltip("한 번 지나가는 데 걸리는 시간(초)")]
    public float period = 9f;

    private MenuShape shape;
    private readonly Vector2[] corners = new Vector2[4];

    private void Awake() => shape = GetComponent<MenuShape>();

    private void Update()
    {
        if (screen == null || screen.Length != 4) return;
        float v0 = Mathf.Repeat(Time.unscaledTime / period, 1f) * (1f + height) - height;
        float v1 = Mathf.Clamp01(v0 + height); v0 = Mathf.Clamp01(v0);
        corners[0] = Vector2.Lerp(screen[0], screen[3], v0);
        corners[1] = Vector2.Lerp(screen[1], screen[2], v0);
        corners[2] = Vector2.Lerp(screen[1], screen[2], v1);
        corners[3] = Vector2.Lerp(screen[0], screen[3], v1);
        shape.corners = corners;
        if (shape.texture != null)
        {
            float top = (corners[0].y + corners[1].y) * .5f;
            float bottom = (corners[2].y + corners[3].y) * .5f;
            float scale = 1f / Mathf.Max(.001f, top - bottom);
            shape.uvRect = new Rect(0, -bottom * scale, 1, scale);
        }
        shape.SetVerticesDirty();
    }
}
