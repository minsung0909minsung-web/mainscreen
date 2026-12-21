using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 디스토피아 분위기: 모든 화면의 UI를 낡고 마모된 느낌으로 만든다. 씬이나 프리팹은 건드리지 않고 실행 중에만 덧입힌다.
//  1) 패널(면적이 큰 Image / MenuShape 채우기)마다 얼룩·긁힘·먼지·모서리 때 텍스처를 한 겹 얹는다.
//  2) 테두리(MenuShape outline)는 군데군데 바래고 벗겨지게 그린다(MenuShape.wear).
//  3) 화면 전체에 비네트, 화면 유리의 얼룩, 스캔라인, 지글거리는 노이즈, 가끔 전력이 떨어지는 듯한 깜빡임.
//  4) 가끔 글자 하나가 접촉 불량처럼 깜빡인다.
// 끄려면 WornUI.Enabled = false (씬 로드 전) 또는 이 파일을 지우면 된다.
public static class WornUI
{
    // 지금은 꺼 둔 상태. true로 바꾸면 다시 켜진다.
    public static bool Enabled = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Prewarm()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        GrimeArt.Prewarm();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Enabled || mode != LoadSceneMode.Single) return;
        var go = new GameObject("WornUI");
        SceneManager.MoveGameObjectToScene(go, scene); // 씬과 함께 사라진다
        go.AddComponent<WornUIDriver>();
    }
}

// 화면을 완전히 덮지 않도록 표시된 오브젝트(마모 처리 대상에서 제외)
public class WornMark : MonoBehaviour { }

public class WornUIDriver : MonoBehaviour
{
    [Header("Panels")]
    [Range(0, 1)] public float panelGrime = .36f;
    [Range(0, 1)] public float outlineWear = .55f;
    [Header("Screen")]
    [Range(0, 1)] public float vignette = .8f;
    [Range(0, 1)] public float screenGrime = .14f;
    [Range(0, 1)] public float noise = .03f;
    [Range(0, 1)] public float scanlines = .12f;
    [Header("Flicker")]
    public Vector2 powerDipInterval = new Vector2(4f, 11f);
    public Vector2 textFlickerInterval = new Vector2(1.5f, 5f);

    private Canvas overlay;
    private RawImage noiseImage, dipImage, grimeImage;
    private float nextScan, nextDip, dipUntil, nextText;
    private Graphic flickering; private float flickerUntil;
    private readonly List<Graphic> texts = new List<Graphic>();
    private readonly HashSet<int> treated = new HashSet<int>();
    private System.Random rng = new System.Random();

    private void Start()
    {
        nextDip = Time.unscaledTime + Range(powerDipInterval);
        nextText = Time.unscaledTime + Range(textFlickerInterval);
    }

    private float Range(Vector2 r) => Mathf.Lerp(r.x, r.y, (float)rng.NextDouble());

    private void Update()
    {
        if (!GrimeArt.Ready) return;
        if (overlay == null) BuildOverlay();
        float now = Time.unscaledTime;

        if (now >= nextScan) { nextScan = now + .4f; Scan(); }

        // 지글거리는 노이즈: 매 프레임 무작위 위치
        noiseImage.uvRect = new Rect((float)rng.NextDouble(), (float)rng.NextDouble(), Screen.width / 256f, Screen.height / 256f);

        // 전력 저하: 짧게 어두워졌다가 돌아온다 (가끔 두 번)
        if (now >= nextDip)
        {
            dipUntil = now + .05f + (float)rng.NextDouble() * .12f;
            nextDip = rng.NextDouble() < .3 ? now + .16f : now + Range(powerDipInterval);
        }
        float dip = now < dipUntil ? .1f + (float)rng.NextDouble() * .12f : 0f;
        dipImage.color = new Color(0, 0, 0, dip + Mathf.Sin(now * 9.3f) * .006f + .006f);

        // 접촉 불량 글자
        if (flickering != null)
        {
            if (now >= flickerUntil || !flickering.isActiveAndEnabled) { if (flickering) flickering.canvasRenderer.SetAlpha(1f); flickering = null; }
            else flickering.canvasRenderer.SetAlpha(rng.NextDouble() < .45 ? .25f : 1f);
        }
        else if (now >= nextText)
        {
            nextText = now + Range(textFlickerInterval);
            texts.RemoveAll(t => t == null);
            for (int tries = 0; tries < 6 && texts.Count > 0; tries++)
            {
                var t = texts[rng.Next(texts.Count)];
                if (!t.isActiveAndEnabled) continue;
                flickering = t; flickerUntil = now + .12f + (float)rng.NextDouble() * .35f;
                break;
            }
        }
    }

    private void OnDisable() { if (flickering) flickering.canvasRenderer.SetAlpha(1f); }

    // ---------- 화면 전체 덮개 ----------
    private void BuildOverlay()
    {
        var go = new GameObject("WornOverlay", typeof(RectTransform)) { layer = 5 };
        go.transform.SetParent(transform, false);
        go.AddComponent<WornMark>();
        overlay = go.AddComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 30000; // 설정창(100), 방폭문(1000)보다 위. GraphicRaycaster가 없어 클릭을 막지 않는다.

        grimeImage = Layer("ScreenGrime", GrimeArt.Grime, new Color(1, 1, 1, screenGrime));
        var lines = Layer("Scanlines", GrimeArt.Scanline, new Color(1, 1, 1, scanlines));
        lines.uvRect = new Rect(0, 0, 1, Screen.height / 3f);
        noiseImage = Layer("Noise", GrimeArt.Noise, new Color(1, 1, 1, noise));
        Layer("Vignette", GrimeArt.Vignette, new Color(1, 1, 1, vignette));
        dipImage = Layer("PowerDip", Texture2D.whiteTexture, Color.clear);
    }

    private RawImage Layer(string name, Texture texture, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        var rect = (RectTransform)go.transform; rect.SetParent(overlay.transform, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = go.AddComponent<RawImage>();
        image.texture = texture; image.color = color; image.raycastTarget = false;
        return image;
    }

    // ---------- 패널 / 테두리 ----------
    private void Scan()
    {
        foreach (var g in FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!treated.Add(g.GetInstanceID())) continue;
            if (g.GetComponentInParent<WornMark>(true) != null) continue;
            if (g is Text || g is TMP_Text) { texts.Add(g); continue; }
            if (g is RawImage) continue; // 그림(로고, 초상화, 문)은 그대로
            if (g is MenuShape shape)
            {
                if (shape.outlineWidth > 0f)
                {
                    if (shape.wear <= 0f && shape.color.a > .3f) { shape.wear = outlineWear; shape.wearSeed = g.GetInstanceID(); shape.SetVerticesDirty(); }
                    continue;
                }
                if (shape.texture == null && Qualifies(g)) AddGrime(g, shape);
                continue;
            }
            if (g is Image && Qualifies(g)) AddGrime(g, null);
        }
    }

    private static bool Qualifies(Graphic g)
    {
        var c = g.color;
        if (c.a < .35f) return false;
        if (c.a < .97f && c.r + c.g + c.b < .2f) return false; // 반투명 검은 막(어둡게 깔기)
        string n = g.name.ToLowerInvariant();
        if (n.Contains("overlay") || n.Contains("dim") || n.Contains("glow") || n.Contains("shadow") || n.Contains("flash") || n.Contains("fade") || n.Contains("line") || n.Contains("handle")) return false;
        var size = g.rectTransform.rect.size;
        return size.x >= 90f && size.y >= 40f;
    }

    private void AddGrime(Graphic target, MenuShape shape)
    {
        var go = new GameObject("Grime", typeof(RectTransform)) { layer = 5 };
        go.AddComponent<WornMark>();
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = (RectTransform)go.transform;
        rect.SetParent(target.transform, false);
        rect.SetAsFirstSibling(); // 패널 바로 위, 글자 등 다른 자식보다 아래
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;

        var size = target.rectTransform.rect.size;
        float big = Mathf.Clamp01(size.x * size.y / (1920f * 1080f));
        float alpha = panelGrime * Mathf.Lerp(1f, .6f, big);
        bool flipX = rng.NextDouble() < .5, flipY = rng.NextDouble() < .5;
        // 텍스처 한 장을 여러 패널이 나눠 쓰되 위치를 달리해 똑같아 보이지 않게
        float scale = Mathf.Lerp(.45f, 1f, Mathf.Sqrt(big));
        float ox = (float)rng.NextDouble() * (1 - scale), oy = (float)rng.NextDouble() * (1 - scale);

        if (shape != null)
        {
            var grime = go.AddComponent<MenuShape>();
            grime.ellipse = shape.ellipse;
            grime.corners = new Vector2[shape.corners.Length];
            for (int i = 0; i < shape.corners.Length; i++) grime.corners[i] = shape.corners[i];
            grime.texture = GrimeArt.Grime; grime.raycastTarget = false;
            grime.color = new Color(1, 1, 1, alpha);
            grime.uvRect = new Rect(flipX ? ox + scale : ox, flipY ? oy + scale : oy, flipX ? -scale : scale, flipY ? -scale : scale);
        }
        else
        {
            var grime = go.AddComponent<RawImage>();
            grime.texture = GrimeArt.Grime; grime.raycastTarget = false;
            grime.color = new Color(1, 1, 1, alpha);
            grime.uvRect = new Rect(flipX ? ox + scale : ox, flipY ? oy + scale : oy, flipX ? -scale : scale, flipY ? -scale : scale);
        }
    }
}

// 마모 텍스처를 코드로 만든다(시작할 때 백그라운드에서 한 번).
public static class GrimeArt
{
    private const int Size = 512;
    private static Task<Color32[][]> job;
    private static Texture2D grime, noise, scanline, vignette;

    public static bool Ready
    {
        get
        {
            if (grime != null) return true;
            if (job == null) Prewarm();
            if (!job.IsCompleted) return false;
            var r = job.Result;
            grime = Make(Size, Size, r[0], FilterMode.Bilinear, TextureWrapMode.Clamp);
            noise = Make(256, 256, r[1], FilterMode.Point, TextureWrapMode.Repeat);
            vignette = Make(256, 256, r[2], FilterMode.Bilinear, TextureWrapMode.Clamp);
            scanline = Make(1, 3, new[] { new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 90), new Color32(0, 0, 0, 0) }, FilterMode.Point, TextureWrapMode.Repeat);
            return true;
        }
    }
    public static Texture2D Grime => Ready ? grime : null;
    public static Texture2D Noise => Ready ? noise : null;
    public static Texture2D Scanline => Ready ? scanline : null;
    public static Texture2D Vignette => Ready ? vignette : null;

    public static void Prewarm()
    {
        if (job == null) job = Task.Run(() => new[] { PaintGrime(), PaintNoise(), PaintVignette() });
    }

    private static Texture2D Make(int w, int h, Color32[] px, FilterMode filter, TextureWrapMode wrap)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = wrap, hideFlags = HideFlags.DontSave };
        t.SetPixels32(px); t.Apply(false, true);
        return t;
    }

    // --- 값 노이즈 ---
    private static float Hash(int x, int y, int seed)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; }
    }
    private static float Value(float x, float y, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    private static float Fbm(float x, float y, int seed)
    {
        float sum = 0, amp = .5f, f = 1;
        for (int o = 0; o < 4; o++) { sum += Value(x * f, y * f, seed + o * 31) * amp; amp *= .5f; f *= 2.03f; }
        return sum / .9375f;
    }

    // 미리 곱한(premultiplied) 색으로 "위에 덧칠"하고 마지막에 일반 알파로 바꾼다.
    private struct Px { public float r, g, b, a; }
    private static void Over(Px[] buf, int i, float r, float g, float b, float a)
    {
        if (a <= 0) return;
        var p = buf[i];
        p.r = r * a + p.r * (1 - a); p.g = g * a + p.g * (1 - a); p.b = b * a + p.b * (1 - a); p.a = a + p.a * (1 - a);
        buf[i] = p;
    }

    private static Color32[] PaintGrime()
    {
        var rng = new System.Random(4242);
        var buf = new Px[Size * Size];
        // 1) 얼룩(기름·녹물) + 모서리에 낀 때
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float n = Fbm(x / 70f, y / 70f, 7);
                float stain = Mathf.Clamp01((n - .56f) / .2f);
                float fine = Fbm(x / 14f, y / 14f, 19);
                float edge = Mathf.Clamp01(1f - Mathf.Min(Mathf.Min(x, Size - 1 - x), Mathf.Min(y, Size - 1 - y)) / 46f);
                edge = edge * edge * (.55f + .7f * fine);
                Over(buf, i, .09f, .07f, .045f, stain * .55f * (.6f + .4f * fine));
                Over(buf, i, .05f, .04f, .03f, Mathf.Clamp01(edge) * .75f);
                // 표면 거칠기: 아주 옅은 얼룩덜룩함
                Over(buf, i, fine > .5f ? .8f : .05f, fine > .5f ? .78f : .045f, fine > .5f ? .72f : .035f, Mathf.Abs(fine - .5f) * .09f);
            }
        // 2) 흘러내린 자국
        for (int k = 0; k < 9; k++)
        {
            int x0 = rng.Next(Size), y0 = rng.Next(Size / 2), len = 60 + rng.Next(220), w = 1 + rng.Next(3);
            float a0 = .2f + (float)rng.NextDouble() * .25f;
            for (int y = y0; y < Mathf.Min(Size, y0 + len); y++)
                for (int dx = 0; dx < w; dx++)
                {
                    int x = x0 + dx + (int)(Mathf.Sin(y * .05f + k) * 1.5f);
                    if (x < 0 || x >= Size) continue;
                    Over(buf, y * Size + x, .08f, .06f, .04f, a0 * (1f - (y - y0) / (float)len));
                }
        }
        // 3) 긁힘: 밝은 가는 선 (어두운 패널에서 보임) + 그 옆의 어두운 홈
        for (int k = 0; k < 75; k++)
        {
            float x = rng.Next(Size), y = rng.Next(Size);
            float ang = (float)(rng.NextDouble() < .6 ? (rng.NextDouble() - .5) * .7 : rng.NextDouble() * Mathf.PI);
            int len = 8 + rng.Next(rng.NextDouble() < .15 ? 160 : 50);
            float a0 = .14f + (float)rng.NextDouble() * .28f;
            float dx = Mathf.Cos(ang), dy = Mathf.Sin(ang);
            for (int s = 0; s < len; s++)
            {
                int px = Mathf.RoundToInt(x + dx * s), py = Mathf.RoundToInt(y + dy * s);
                if (px < 0 || py < 0 || px >= Size || py >= Size) break;
                float taper = Mathf.Sin(Mathf.PI * s / len);
                Over(buf, py * Size + px, .86f, .84f, .8f, a0 * taper);
                if (py + 1 < Size) Over(buf, (py + 1) * Size + px, .03f, .03f, .03f, a0 * taper * .5f);
            }
        }
        // 4) 먼지·찍힘
        for (int k = 0; k < 2600; k++)
        {
            int x = rng.Next(Size), y = rng.Next(Size);
            bool light = rng.NextDouble() < .55;
            float a = .15f + (float)rng.NextDouble() * .35f;
            Over(buf, y * Size + x, light ? .8f : .04f, light ? .78f : .035f, light ? .74f : .03f, a);
            if (rng.NextDouble() < .2 && x + 1 < Size) Over(buf, y * Size + x + 1, light ? .8f : .04f, light ? .78f : .035f, light ? .74f : .03f, a * .6f);
        }
        return ToColors(buf);
    }

    private static Color32[] ToColors(Px[] buf)
    {
        var px = new Color32[buf.Length];
        for (int i = 0; i < buf.Length; i++)
        {
            var p = buf[i];
            float a = Mathf.Clamp01(p.a), inv = a > 0 ? 1f / a : 0;
            px[i] = new Color32((byte)(Mathf.Clamp01(p.r * inv) * 255), (byte)(Mathf.Clamp01(p.g * inv) * 255), (byte)(Mathf.Clamp01(p.b * inv) * 255), (byte)(a * 255));
        }
        return px;
    }

    private static Color32[] PaintNoise()
    {
        var rng = new System.Random(99);
        var px = new Color32[256 * 256];
        for (int i = 0; i < px.Length; i++) { byte v = (byte)rng.Next(256); px[i] = new Color32(v, v, v, (byte)rng.Next(80, 256)); }
        return px;
    }

    private static Color32[] PaintVignette()
    {
        var px = new Color32[256 * 256];
        for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float dx = (x - 127.5f) / 127.5f, dy = (y - 127.5f) / 127.5f;
                float r = Mathf.Sqrt(dx * dx * .85f + dy * dy * 1.1f);
                float a = Mathf.Clamp01((r - .55f) / .75f);
                a = a * a * (3 - 2 * a);
                px[y * 256 + x] = new Color32(6, 8, 6, (byte)(a * 230));
            }
        return px;
    }
}
