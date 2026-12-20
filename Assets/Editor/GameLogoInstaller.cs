using UnityEditor;
using UnityEngine;

// 게임 로고(Project Error)를 메인 화면에 넣는다. 다른 배치는 건드리지 않는다.
//  - MainMenuUI.prefab: 기존 '로고' 원(LogoArea)을 끄고, 오른쪽 벽에 원근감 있게 붙은 로고 + 그림자
//  - 시작 화면(SampleScene)의 GameLogo는 직접 배치한 것이라 이 메뉴가 건드리지 않는다.
public static class GameLogoInstaller
{
    [MenuItem("Tools/Main Menu/Install Game Logo")]
    public static void Install()
    {
        // 시작 화면(SampleScene) 로고는 직접 배치한 것을 그대로 두고, 텍스처 가져오기 설정도 건드리지 않는다.
        // 메인 화면 벽 로고만 다시 만든다.
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MainMenuLayoutBuilder.LogoPath);
        if (texture == null) throw new System.InvalidOperationException("Missing " + MainMenuLayoutBuilder.LogoPath);
        InstallMainMenu();
        Debug.Log("GAME_LOGO_INSTALLED");
    }

    private static void InstallMainMenu()
    {
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            var design = root.transform.Find("SketchLayout");
            if (design == null) throw new System.InvalidOperationException("SketchLayout not found in MainMenuUI.prefab");
            var oldLogo = design.Find("LogoArea");
            if (oldLogo != null) oldLogo.gameObject.SetActive(false); // 지우지 않고 꺼 둔다(필요하면 다시 켤 수 있게)
            MainMenuLayoutBuilder.AddWallLogo(design);
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
