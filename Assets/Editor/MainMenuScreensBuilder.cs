using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using L = MainMenuLayoutBuilder;

// MainMenuUI.prefab에 하위 화면(게임 시작/불러오기/나가기 확인)만 추가하거나 다시 만든다.
// SketchLayout(메인 화면)은 건드리지 않으므로 직접 수정한 메인 화면이 유지된다.
public static class MainMenuScreensBuilder
{
    private static readonly string[] ScreenNames = { "StartGameScreen", "LoadGameScreen", "QuitConfirmScreen" };
    private static readonly Color Ink = new Color(.13f, .14f, .15f), Paper = new Color(.58f, .58f, .59f);
    private static readonly Color ButtonFill = new Color(.65f, .65f, .66f), AreaFill = new Color(.54f, .54f, .55f);

    [MenuItem("Tools/Main Menu/Add or Rebuild Sub Screens")]
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(L.PrefabPath);
        try
        {
            Build(root);
            PrefabUtility.SaveAsPrefabAsset(root, L.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("MAIN_MENU_SCREENS_INSTALLED");
    }

    internal static void Build(GameObject root)
    {
        var menu = root.GetComponent<MainMenuScreen>();
        foreach (var name in ScreenNames)
        {
            var old = root.transform.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        menu.mainScreen = root.transform.Find("SketchLayout").gameObject;

        // 게임 시작
        var board = new[] { new Vector2(460, 150), new Vector2(1460, 120), new Vector2(1440, 930), new Vector2(480, 960) };
        var start = Board(root, "StartGameScreen", board, false);
        menu.startScreen = start.parent.gameObject;
        Title(start, board, "Title", "게임 시작", .08f, .05f, .92f, .22f, 72);
        menu.startStatusText = Area(start, board, "StatusArea", "새 게임을 시작합니다.", .08f, .27f, .92f, .50f, 36);
        menu.newGameButton = MenuButton(start, board, "NewGameButton", "새 게임", .08f, .57f, .92f, .76f, 52);
        menu.startBackButton = MenuButton(start, board, "BackButton", "뒤로 (Esc)", .08f, .82f, .42f, .95f, 34);

        // 불러오기
        var load = Board(root, "LoadGameScreen", board, false);
        menu.loadScreen = load.parent.gameObject;
        Title(load, board, "Title", "불러오기", .08f, .03f, .92f, .17f, 64);
        menu.loadSlotButtons = new Button[3];
        for (int i = 0; i < 3; i++)
        {
            float top = .20f + i * .185f;
            menu.loadSlotButtons[i] = MenuButton(load, board, "SaveSlot" + (i + 1), $"슬롯 {i + 1}   ·   비어 있음", .08f, top, .92f, top + .155f, 40);
        }
        menu.loadStatusText = Title(load, board, "Status", "불러올 슬롯을 선택하세요.", .08f, .76f, .92f, .86f, 30);
        menu.loadBackButton = MenuButton(load, board, "BackButton", "뒤로 (Esc)", .08f, .87f, .42f, .97f, 32);

        // 나가기 확인 (메인 화면 위에 겹쳐서 표시)
        var dialog = new[] { new Vector2(620, 330), new Vector2(1300, 305), new Vector2(1290, 760), new Vector2(632, 785) };
        var quit = Board(root, "QuitConfirmScreen", dialog, true);
        menu.quitScreen = quit.parent.gameObject;
        Title(quit, dialog, "Title", "게임을 종료할까요?", .06f, .10f, .94f, .45f, 54);
        menu.quitConfirmButton = MenuButton(quit, dialog, "ConfirmButton", "종료", .08f, .58f, .46f, .86f, 44);
        menu.quitCancelButton = MenuButton(quit, dialog, "CancelButton", "취소", .54f, .58f, .92f, .86f, 44);

        EditorUtility.SetDirty(menu);
    }

    // 1920x1080 기준 좌표계를 가진 전체 화면 오브젝트와 스케치 스타일 판을 만든다.
    private static RectTransform Board(GameObject root, string name, Vector2[] corners, bool dim)
    {
        var screen = L.Rect(root.transform, name, 0, 0, 0, 0); L.Stretch(screen);
        // 반투명 막: 나가기 확인 중 뒤쪽 메인 버튼이 눌리지 않게 한다.
        var blocker = screen.gameObject.AddComponent<Image>();
        blocker.color = dim ? new Color(0, 0, 0, .6f) : Color.clear;
        var layout = L.Rect(screen, "Layout", 0, 0, 1920, 1080);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        Vector2 center = (corners[0] + corners[1] + corners[2] + corners[3]) / 4;
        for (int i = 10; i >= 1; i--)
        {
            var points = new Vector2[4];
            for (int j = 0; j < 4; j++) points[j] = corners[j] + (corners[j] - center).normalized * (i * 3);
            L.Poly(layout, "RedGlow_" + i, points, new Color(.72f, .07f, .08f, .035f));
        }
        L.Poly(layout, "Board", corners, Paper);
        L.Poly(layout, "BoardBorder", corners, new Color(.02f, .02f, .02f)).outlineWidth = 4;
        screen.gameObject.SetActive(false);
        return layout;
    }

    private static Vector2 Project(Vector2[] b, float u, float v) => Vector2.Lerp(Vector2.Lerp(b[0], b[1], u), Vector2.Lerp(b[3], b[2], u), v);
    private static MenuShape Region(Transform parent, Vector2[] b, string name, float l, float t, float r, float bottom, Color color) =>
        L.Poly(parent, name, new[] { Project(b, l, t), Project(b, r, t), Project(b, r, bottom), Project(b, l, bottom) }, color);

    private static Text Title(Transform parent, Vector2[] b, string name, string text, float l, float t, float r, float bottom, int size) =>
        L.Label(Region(parent, b, name, l, t, r, bottom, Color.clear).transform, "Label", text, size, Ink);

    private static Text Area(Transform parent, Vector2[] b, string name, string text, float l, float t, float r, float bottom, int size)
    {
        var area = Region(parent, b, name, l, t, r, bottom, AreaFill);
        L.Border(area, name + "Border", Ink, 3);
        return L.Label(area.transform, "Label", text, size, Ink);
    }

    private static Button MenuButton(Transform parent, Vector2[] b, string name, string text, float l, float t, float r, float bottom, int size)
    {
        var shape = Region(parent, b, name, l, t, r, bottom, ButtonFill);
        L.Border(shape, name + "Border", Ink, 3);
        L.Label(shape.transform, "Label", text, size, Ink);
        return L.AttachButton(shape);
    }
}
