using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using L = MainMenuLayoutBuilder;

// 캐릭터 관리 창(SUBJECT ARCHIVE)을 MainMenuUI.prefab에 넣고, 메인 화면의 '로드' 버튼을 '캐릭터' 버튼으로 바꾼다.
// 다른 배치는 건드리지 않는다. 다시 실행하면 관리 창만 새로 만든다(roster도 Data/Characters에서 다시 채움).
public static class CharacterArchiveInstaller
{
    private const string ScreenName = "CharacterArchiveScreen", CharacterFolder = "Assets/GameFolder/Data/Characters";

    [MenuItem("Tools/Main Menu/Install Character Archive")]
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(L.PrefabPath);
        try
        {
            var menu = root.GetComponent<MainMenuScreen>();
            ConvertLoadButton(root, menu);
            Build(root, menu);
            PrefabUtility.SaveAsPrefabAsset(root, L.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("CHARACTER_ARCHIVE_INSTALLED");
    }

    // 메인 화면의 LoadGameButton → CharactersButton ("캐릭터")
    private static void ConvertLoadButton(GameObject root, MainMenuScreen menu)
    {
        var design = root.transform.Find("SketchLayout");
        var button = design.Find("TerminalRoom/CharactersButton") ?? design.Find("CharactersButton") ?? design.Find("LoadGameButton");
        if (button == null) throw new System.InvalidOperationException("LoadGameButton not found in SketchLayout");
        button.name = "CharactersButton";
        var border = button.Find("LoadGameButtonBorder"); if (border != null) border.name = "CharactersButtonBorder";
        var label = button.Find("Label")?.GetComponent<Text>(); if (label != null) label.text = "캐릭터";
        menu.charactersButton = button.GetComponent<Button>();
        menu.loadButton = null;
        EditorUtility.SetDirty(menu);
    }

    internal static void Build(GameObject root, MainMenuScreen menu)
    {
        var old = root.transform.Find(ScreenName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var screen = L.Rect(root.transform, ScreenName, 0, 0, 0, 0); L.Stretch(screen);
        var bg = screen.gameObject.AddComponent<Image>(); bg.color = new Color(.05f, .048f, .046f);
        var archive = screen.gameObject.AddComponent<CharacterArchiveScreen>();
        archive.screenTexture = BlueCrtStyle.ScreenTexture;
        archive.scanlineTexture = ItemCodexInstaller.SharedScanlines();
        archive.crtFont = BlueCrtStyle.Font;
        archive.roster = AssetDatabase.FindAssets("t:CharacterData", new[] { CharacterFolder })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<CharacterData>).Where(c => c != null).ToArray();
        // 설정 창(SettingsUI)이 맨 위에 그려지도록 하위 화면들 사이에 둔다.
        var quit = root.transform.Find("QuitConfirmScreen");
        if (quit != null) screen.SetSiblingIndex(quit.GetSiblingIndex());
        screen.gameObject.SetActive(false);
        menu.archive = archive;
        EditorUtility.SetDirty(menu);
    }
}
