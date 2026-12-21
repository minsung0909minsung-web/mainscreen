using UnityEditor;
using UnityEngine;

// 폐허가 된 실험실 테마(대원 편성, 캐릭터 관리 창) 텍스처: 금 가고 얼룩진 콘크리트 + 번진 얼룩.
// 처음 쓸 때 코드로 그려 Assets/GameFolder/Textures/RuinedLab에 저장한다. 지우면 다음 빌드 때 다시 만든다.
public static class RuinedLabArt
{
    private const string Folder = "Assets/GameFolder/Textures/RuinedLab";
    public const int StainCount = 5;

    public static Texture2D Concrete => Load("Concrete", () => PaintConcrete(512));
    public static Texture2D[] Stains
    {
        get
        {
            var result = new Texture2D[StainCount];
            for (int i = 0; i < StainCount; i++) { int k = i; result[i] = Load("Stain" + (i + 1), () => PaintStain(k)); }
            return result;
        }
    }

    private static Texture2D Load(string name, System.Func<Texture2D> paint)
    {
        string path = $"{Folder}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/GameFolder/Textures", "RuinedLab");
        var tex = paint(); tex.name = name;
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // ---------- 노이즈 ----------
    private static float Hash(int x, int y, int seed)
    {
        unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; }
    }
    // 주기 period로 이어지는(타일링되는) 값 노이즈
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

    // ---------- 콘크리트 ----------
    private static Texture2D PaintConcrete(int size)
    {
        var rng = new System.Random(808);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float body = Fbm(u, v, 4, 6, 3);                    // 큰 얼룩덜룩함
                float grain = Fbm(u, v, 64, 2, 9);                  // 고운 모래알
                float stain = Mathf.Clamp01((Fbm(u, v, 3, 4, 21) - .55f) * 3f); // 물·기름 자국
                float streak = Fbm(u * .25f, v * 2f, 8, 3, 33);     // 세로로 흘러내린 자국
                float g = .36f + (body - .5f) * .22f + (grain - .5f) * .1f - stain * .12f - Mathf.Clamp01(streak - .58f) * .25f;
                // 기공(작은 구멍)
                if (Hash(x, y, 77) > .9965f) g -= .16f;
                px[y * size + x] = new Color(g * 1.02f, g, g * .96f, 1f);
            }
        // 금: 굵기 1~2px, 아래쪽이 살짝 밝은 갈라진 선
        for (int k = 0; k < 7; k++)
        {
            float cx = rng.Next(size), cy = rng.Next(size), ang = (float)(rng.NextDouble() * Mathf.PI * 2);
            int len = 120 + rng.Next(260);
            for (int s = 0; s < len; s++)
            {
                ang += (float)(rng.NextDouble() - .5) * .5f;
                cx += Mathf.Cos(ang); cy += Mathf.Sin(ang);
                int ix = ((int)cx % size + size) % size, iy = ((int)cy % size + size) % size;
                float depth = .55f + .45f * Mathf.Sin(Mathf.PI * s / len);
                Darken(px, size, ix, iy, .45f * depth);
                if (rng.NextDouble() < .5) Darken(px, size, (ix + 1) % size, iy, .25f * depth);
                Darken(px, size, ix, (iy + 1) % size, -.06f * depth); // 갈라진 가장자리 하이라이트
                if (rng.NextDouble() < .02) { ang += (float)(rng.NextDouble() - .5) * 2f; } // 갈래
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
        tex.SetPixels(px); tex.Apply(true);
        return tex;
    }
    private static void Darken(Color[] px, int size, int x, int y, float amount)
    {
        var c = px[y * size + x]; float k = 1f - amount; px[y * size + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
    }

    // ---------- 얼룩 ----------
    // 물·기름·그을음이 번진 어두운 얼룩. variant마다 모양이 다르다.
    // 0~2: 번진 물자국(가장자리가 진한 테두리), 3: 위에서 흘러내린 물때, 4: 바닥 쪽에서 올라온 그을음
    private static Texture2D PaintStain(int variant)
    {
        const int S = 256;
        var pixels = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = x / (float)S, v = y / (float)S; // v: 0=아래, 1=위 (텍스처 좌표)
                float n = Fbm(u, v, 4, 5, 200 + variant * 13);
                float fine = Fbm(u, v, 24, 2, 260 + variant);
                float a;
                if (variant <= 2)
                {
                    float dx = u - .5f, dy = v - .5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;           // 0 가운데 ~ 1 가장자리
                    float edge = .62f + (n - .5f) * .55f;                     // 울퉁불퉁한 경계
                    float inside = Mathf.Clamp01((edge - d) * 9f);
                    float rim = Mathf.Exp(-Mathf.Pow((d - edge) / .035f, 2));  // 물이 마르며 남긴 진한 테두리
                    a = inside * (.32f + fine * .25f) + rim * .55f;
                }
                else if (variant == 3)
                {
                    float top = Mathf.Clamp01((v - .55f) * 3f) * Mathf.Clamp01(Mathf.Sin(Mathf.PI * u) * 1.6f);
                    float drip = Mathf.Pow(Fbm(u * 1f, v * .05f, 20, 2, 280), 3f) * 3.2f;  // 세로 줄기
                    float len = Fbm(u, .3f, 20, 1, 290);
                    float drips = Mathf.Clamp01(drip - .35f) * Mathf.Clamp01((v - (1f - len * 1.1f)) * 4f) * Mathf.Clamp01(Mathf.Sin(Mathf.PI * u) * 2f);
                    a = (top * (.45f + n * .3f) + drips * .5f) * (.75f + fine * .4f);
                }
                else
                {
                    float rise = Mathf.Clamp01((.75f - v + (n - .5f) * .5f) * 2.2f) * Mathf.Clamp01(Mathf.Sin(Mathf.PI * u) * 1.8f);
                    a = rise * rise * (.55f + fine * .35f);
                }
                a = Mathf.Clamp01(a);
                var col = Color.Lerp(new Color(.09f, .075f, .06f), new Color(.03f, .025f, .02f), n); // 갈색~검정
                pixels[y * S + x] = new Color(col.r, col.g, col.b, a);
            }
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels(pixels); tex.Apply(true);
        return tex;
    }
}
