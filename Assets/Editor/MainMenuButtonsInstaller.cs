using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 이미 만들어진 메인 화면 프리팹의 버튼 배치를 바꾼다(다른 부분은 그대로):
//  - '추가 메뉴' 판 → 캐릭터 관리 창 버튼("캐릭터")
//  - 예전 '캐릭터' 버튼(왼쪽 아래 작은 판) → "도감" 버튼
public static class MainMenuButtonsInstaller
{
    [MenuItem("Tools/Main Menu/Swap Characters And Codex Buttons")]
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            var menu = root.GetComponent<MainMenuScreen>();
            var design = root.transform.Find("SketchLayout");
            var additional = design.Find("AdditionalMenuArea");
            var oldCharacters = design.Find("CharactersButton");
            if (additional == null) { Debug.Log("MAIN_MENU_BUTTONS: already swapped"); return; }

            // 1) 왼쪽 아래 작은 판 → 도감
            if (oldCharacters != null)
            {
                oldCharacters.name = "CodexButton";
                var border = oldCharacters.Find("CharactersButtonBorder"); if (border != null) border.name = "CodexButtonBorder";
                var label = oldCharacters.GetComponentInChildren<Text>(true); if (label != null) label.text = "도감";
                menu.codexButton = oldCharacters.GetComponent<Button>();
            }

            // 2) 추가 메뉴 판 → 캐릭터 관리 창 버튼
            additional.name = "CharactersButton";
            var addBorder = additional.Find("AdditionalMenuBorder"); if (addBorder != null) addBorder.name = "CharactersButtonBorder";
            var addLabel = additional.Find("AdditionalMenuLabel");
            if (addLabel != null)
            {
                addLabel.name = "Label";
                var text = addLabel.GetComponent<Text>(); text.text = "캐릭터"; text.fontSize = 48;
            }
            var shape = additional.GetComponent<MenuShape>();
            shape.color = new Color(.65f, .65f, .66f); // 다른 버튼과 같은 색
            menu.charactersButton = additional.GetComponent<Button>() ?? MainMenuLayoutBuilder.AttachButton(shape);
            menu.additionalMenuText = null;

            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
            Debug.Log("MAIN_MENU_BUTTONS_SWAPPED");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
