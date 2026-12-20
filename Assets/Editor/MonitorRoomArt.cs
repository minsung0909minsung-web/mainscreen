using UnityEditor;
using UnityEngine;

// 메인 화면(모니터가 놓인 어두운 금속 방) 텍스처. 처음 쓸 때 코드로 그려 Assets/GameFolder/Textures/MonitorRoom에 저장한다.
// 지우면 다음 설치 때 다시 만든다.
//  - Metal: 때 묻은 강철 벽(군데군데 녹, 흘러내린 자국, 긁힘)   - Rust: 녹이 많이 슨 붉은 갈색 금속(모니터 외곽, 문틀)
//  - Glow: 둥글게 퍼지는 빛   - Vignette: 가장자리가 어두운 둥근 사각형   - Screen: 가운데가 밝은 흐린 초록 화면
//  - Glare: 유리 반사광   - Rivet: 리벳/나사 머리   - CylinderH / CylinderV: 파이프 음영
public static class MonitorRoomArt
{
    private const string Folder = "Assets/GameFolder/Textures/MonitorRoom";

    public static Texture2D Metal => Load("Metal", () => PaintMetal(512, 11, .18f));
    public static Texture2D Rust => Load("Rust", () => PaintMetal(512, 37, .72f));
    public static Texture2D Glow => Load("Glow", PaintGlow);
    public static Texture2D Vignette => Load("Vignette", PaintVignette);
    public static Texture2D Screen => Load("Screen", PaintScreen);
    public static Texture2D Glare => Load("Glare", PaintGlare);
    public static Texture2D Rivet => Load("Rivet", PaintRivet);
    public static Texture2D CylinderH => Load("CylinderH", () => PaintCylinder(false));
    public static Texture2D CylinderV => Load("CylinderV", () => PaintCylinder(true));

    private static Texture2D Load(string name, System.Func<Texture2D> paint)
    {
        string path = $"{Folder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/GameFolder/Textures", "MonitorRoom");
        var tex = paint(); tex.name = name;
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // ---------- 노이즈 (타일링되는 값 노이즈) ----------
    private static float Hash(int x, int y, int seed)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; }
    }
    private static float Value(float x, float y, int period, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
        return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
    }
    private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
    {
        float sum = 0, amp = .5f, norm = 0; int p = basePeriod;
        for (int o = 0; o < octaves; o++) { sum += Value(u * p, v * p, p, seed + o * 17) * amp; norm += amp; amp *= .5f; p *= 2; }
        return sum / norm;
    }

    // rustiness 0: 녹이 조금 있는 강철, 1: 거의 다 녹슨 금속
    private static Texture2D PaintMetal(int size, int seed, float rustiness)
    {
        var rng = new System.Random(seed);
        var px = new Color[size * size];
        Color steel = new Color(.40f, .40f, .41f), grime = new Color(.13f, .12f, .12f);
        Color rustDark = new Color(.22f, .08f, .05f), rustMid = new Color(.42f, .17f, .09f), rustLight = new Color(.55f, .28f, .14f);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float body = Fbm(u, v, 4, 5, seed);
                float grain = Fbm(u, v, 96, 2, seed + 5);
                float streak = Fbm(u * .2f, v * 2.5f, 10, 3, seed + 9);           // 세로로 흘러내린 때
                float rustMask = Fbm(u, v, 3, 6, seed + 21);
                float rust = Mathf.Clamp01((rustMask - (.66f - rustiness * .4f)) * 4f);
                float pit = Fbm(u, v, 48, 2, seed + 33);
                var c = Color.Lerp(steel, grime, Mathf.Clamp01(.35f + (body - .5f) * 1.2f));
                c *= .85f + grain * .3f;
                c = Color.Lerp(c, grime, Mathf.Clamp01(streak - .52f) * 1.6f);
                var r = Color.Lerp(rustDark, rustMid, pit);
                r = Color.Lerp(r, rustLight, Mathf.Clamp01((grain - .62f) * 3f));
                c = Color.Lerp(c, r, rust);
                if (Hash(x, y, seed + 77) > .997f) c *= .55f; // 작은 패임
                c.a = 1;
                px[y * size + x] = c;
            }
        // 긁힘: 밝고 가는 선
        for (int k = 0; k < 40; k++)
        {
            float cx = rng.Next(size), cy = rng.Next(size), ang = (float)(rng.NextDouble() * Mathf.PI * 2);
            int len = 10 + rng.Next(60);
            for (int s = 0; s < len; s++)
            {
                cx += Mathf.Cos(ang); cy += Mathf.Sin(ang); ang += (float)(rng.NextDouble() - .5) * .08f;
                int ix = ((int)cx % size + size) % size, iy = ((int)cy % size + size) % size;
                var c = px[iy * size + ix]; px[iy * size + ix] = Color.Lerp(c, new Color(.62f, .6f, .58f), .28f);
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
        tex.SetPixels(px); tex.Apply(true);
        return tex;
    }

    private static Texture2D PaintGlow()
    {
        const int S = 128; var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + .5f) / S * 2 - 1, dy = (y + .5f) / S * 2 - 1;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Pow(1 - d, 2.2f);
                px[y * S + x] = new Color(1, 1, 1, a);
            }
        return Finish(S, S, px, TextureWrapMode.Clamp);
    }

    private static Texture2D PaintVignette()
    {
        const int S = 256; var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float ex = Mathf.Abs((x + .5f) / S * 2 - 1), ey = Mathf.Abs((y + .5f) / S * 2 - 1);
                float r = Mathf.Pow(Mathf.Pow(ex, 5) + Mathf.Pow(ey, 5), 1f / 5f); // 둥근 사각형 거리
                float a = Mathf.Clamp01((r - .55f) / .45f);
                px[y * S + x] = new Color(0, 0, 0, a * a);
            }
        return Finish(S, S, px, TextureWrapMode.Clamp);
    }

    // 흐린 초록 형광 화면. 눈이 아프지 않도록 채도와 밝기를 낮게 잡았다.
    private static Texture2D PaintScreen()
    {
        const int W = 256, H = 192; var px = new Color[W * H];
        Color edge = new Color(.20f, .28f, .24f), mid = new Color(.36f, .47f, .40f), hot = new Color(.47f, .58f, .50f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f), v = y / (H - 1f);
                float dx = (u - .5f) * 1.1f, dy = (v - .52f) * 1.2f;
                float glow = Mathf.Exp(-(dx * dx + dy * dy) * 4.5f);
                var c = Color.Lerp(edge, mid, Mathf.Clamp01(.25f + glow));
                c = Color.Lerp(c, hot, glow * glow * .7f);
                c *= .97f + Hash(x, y, 5) * .06f;
                c.a = 1;
                px[y * W + x] = c;
            }
        return Finish(W, H, px, TextureWrapMode.Clamp);
    }

    private static Texture2D PaintGlare()
    {
        const int S = 256; var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (S - 1f), v = y / (S - 1f);
                float band = Mathf.Exp(-Mathf.Pow((u * .8f + (1 - v) * .6f - .45f) / .16f, 2)); // 왼쪽 위에서 비스듬히
                float top = Mathf.Clamp01((v - .55f) * 2f);
                px[y * S + x] = new Color(1, 1, 1, band * top * .9f);
            }
        return Finish(S, S, px, TextureWrapMode.Clamp);
    }

    private static Texture2D PaintRivet()
    {
        const int S = 32; var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + .5f) / S * 2 - 1, dy = (y + .5f) / S * 2 - 1;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) * 8f);
                float light = Mathf.Clamp01(.55f - dx * .35f + dy * .45f); // 왼쪽 위가 밝게 (텍스처 y는 위가 1)
                float rim = Mathf.Clamp01((d - .7f) * 4f);
                float g = Mathf.Lerp(.25f + light * .55f, .12f, rim);
                px[y * S + x] = new Color(g, g * .96f, g * .92f, a);
            }
        return Finish(S, S, px, TextureWrapMode.Clamp);
    }

    private static Texture2D PaintCylinder(bool vertical)
    {
        const int N = 64; int w = vertical ? N : 4, h = vertical ? 4 : N; var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = (vertical ? x : (N - 1 - y)) / (N - 1f); // 0 = 위(왼쪽) 가장자리
                float shade = Mathf.Sin(t * Mathf.PI);
                float hi = Mathf.Exp(-Mathf.Pow((t - .3f) / .09f, 2));
                float g = .12f + shade * .45f + hi * .35f;
                px[y * w + x] = new Color(g, g, g, 1);
            }
        return Finish(w, h, px, TextureWrapMode.Clamp);
    }

    private static Texture2D Finish(int w, int h, Color[] px, TextureWrapMode wrap)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear };
        tex.SetPixels(px); tex.Apply();
        return tex;
    }
}
