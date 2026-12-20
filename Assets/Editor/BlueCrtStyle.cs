using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// 파란 CRT 화면 스타일(설정창): 갈무리 픽셀 폰트 + 가운데가 밝은 파란 화면 + 흰 글자.
// 픽셀 글자가 깨끗하게 보이도록 글자 크기는 11의 배수(22, 33, 44...)를 쓴다.
public static class BlueCrtStyle
{
    public const string FontPath = "Assets/GameFolder/Fonts/Galmuri11.ttf";
    public const string TmpFontPath = "Assets/GameFolder/Fonts/Galmuri11 Pixel.asset";
    public const string ScreenTexturePath = "Assets/GameFolder/Textures/CrtBlueScreen.asset"; // 지우면 다음 빌드 때 다시 만든다

    public static readonly Color Text = new Color(.97f, .98f, 1f);
    public static readonly Color Dim = new Color(.68f, .76f, 1f);
    public static readonly Color Line = new Color(1f, 1f, 1f, .24f);
    public static readonly Color Bezel = new Color(.015f, .017f, .03f);
    public static readonly Color Ink = new Color(.04f, .1f, .62f); // 흰 바탕 위 글자(반전 표시)

    public static int Snap(float size) => Mathf.Max(11, Mathf.RoundToInt(size / 11f) * 11);

    public static Font Font
    {
        get
        {
            var importer = AssetImporter.GetAtPath(FontPath) as TrueTypeFontImporter;
            if (importer != null && importer.fontRenderingMode != FontRenderingMode.Smooth)
            {
                importer.fontRenderingMode = FontRenderingMode.Smooth; // 11의 배수 크기에서는 픽셀 경계에 딱 맞아 선명하다
                importer.fontTextureCase = FontTextureCase.Dynamic;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        }
    }

    // TextMeshPro용 픽셀 폰트(비트맵, 필요한 글자만 그때그때 추가되는 동적 아틀라스)
    public static TMP_FontAsset TmpFont
    {
        get
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);
            if (existing != null) return existing;
            var asset = TMP_FontAsset.CreateFontAsset(Font, 11, 1, GlyphRenderMode.RASTER_HINTED, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = "Galmuri11 Pixel";
            AssetDatabase.CreateAsset(asset, TmpFontPath);
            var atlas = asset.atlasTextures[0];
            atlas.name = "Galmuri11 Atlas"; atlas.filterMode = FilterMode.Point;
            AssetDatabase.AddObjectToAsset(atlas, asset);
            asset.material.name = "Galmuri11 Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }

    // 가운데가 밝고 가장자리로 갈수록 어두워지는 파란 화면 텍스처(참고 이미지의 브라운관 느낌)
    public static Texture2D ScreenTexture
    {
        get
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(ScreenTexturePath);
            if (existing != null) return existing;
            const int W = 512, H = 288;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "CrtBlueScreen", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            Color edge = new Color(.008f, .02f, .32f), mid = new Color(.03f, .09f, .72f), hot = new Color(.2f, .38f, 1f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f), v = y / (H - 1f);
                    float dx = (u - .55f) * 1.15f, dy = (v - .52f) * 1.05f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float glow = Mathf.Exp(-r * r * 9f);               // 넓고 부드러운 가운데 빛
                    float spot = Mathf.Exp(-((u - .56f) * (u - .56f) * 60f + (v - .55f) * (v - .55f) * 90f)); // 밝은 반사점
                    float ex = Mathf.Abs(u - .5f) * 2f, ey = Mathf.Abs(v - .5f) * 2f;
                    float corner = Mathf.Clamp01(Mathf.Pow(Mathf.Pow(ex, 6) + Mathf.Pow(ey, 6), 1f / 6f) - .82f) / .18f; // 둥근 모서리 쪽 어둠
                    var c = Color.Lerp(edge, mid, Mathf.Clamp01(.35f + glow));
                    c = Color.Lerp(c, hot, glow * .55f + spot * .35f);
                    c = Color.Lerp(c, edge, corner * corner * .6f); // 모서리는 조금만 어둡게(검게 막지 않음)
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            AssetDatabase.CreateAsset(tex, ScreenTexturePath);
            return tex;
        }
    }

    public static string Version => "v" + (string.IsNullOrEmpty(PlayerSettings.bundleVersion) ? "0.1" : PlayerSettings.bundleVersion);
}
