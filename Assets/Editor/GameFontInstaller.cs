using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 게임 기본 글꼴(둥근모꼴) 가져오기 설정 + 메인 화면 글자를 벽/판 원근에 맞춰 휘게 하기.
// 설정창(SettingsUI)은 갈무리 글꼴을 그대로 쓴다.
public static class GameFontInstaller
{
    public const string FontPath = "Assets/GameFolder/Resources/Fonts/DungGeunMo.ttf";

    [MenuItem("Tools/Main Menu/Apply Game Font And Wall Text")]
    public static void Install()
    {
        ConfigureFont();
        int warped = 0, fonts = 0;
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                if (text.GetComponent<MenuLabelFont>() == null) text.gameObject.AddComponent<MenuLabelFont>();
                text.font = font; fonts++;
                var parent = text.transform.parent;
                var surface = parent != null ? parent.GetComponent<MenuShape>() : null;
                bool onSlantedBoard = surface != null && !surface.ellipse && surface.corners != null && surface.corners.Length == 4 && InDesign(parent);
                var warp = text.GetComponent<WallTextWarp>();
                if (onSlantedBoard && warp == null) { text.gameObject.AddComponent<WallTextWarp>(); warped++; }
                else if (!onSlantedBoard && warp != null) Object.DestroyImmediate(warp, true);
            }
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log($"GAME_FONT_INSTALLED texts={fonts} warped={warped}");
    }

    private static bool InDesign(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name == "SketchLayout") return true;
        return false;
    }

    private static void ConfigureFont()
    {
        var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(FontPath);
        if (importer == null) throw new System.InvalidOperationException("Missing " + FontPath);
        bool changed = false;
        if (importer.fontRenderingMode != FontRenderingMode.Smooth) { importer.fontRenderingMode = FontRenderingMode.Smooth; changed = true; }
        if (importer.fontTextureCase != FontTextureCase.Dynamic) { importer.fontTextureCase = FontTextureCase.Dynamic; changed = true; }
        if (!importer.includeFontData) { importer.includeFontData = true; changed = true; }
        if (changed) importer.SaveAndReimport();
    }
}
