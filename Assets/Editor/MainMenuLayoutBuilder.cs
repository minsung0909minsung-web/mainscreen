using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class MainMenuLayoutBuilder
{
    public const string PrefabPath = "Assets/GameFolder/MainMenuUI.prefab";
    private static readonly Vector2 TL = new Vector2(180, 50), TR = new Vector2(1220, 108), BR = new Vector2(1188, 810), BL = new Vector2(184, 1038);
    private static readonly Color Ink = new Color(.13f, .14f, .15f), Paper = new Color(.58f, .58f, .59f);

    [MenuItem("Tools/Main Menu/Rebuild Sketch Layout")]
    public static void Install()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainGameScene.unity");
        var existing = Object.FindFirstObjectByType<MainMenuScreen>();
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        var root = new GameObject("MainMenuUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.layer = 5;
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        root.GetComponent<Canvas>().sortingOrder = 10;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var screen = root.AddComponent<MainMenuScreen>();
        var background = Image(root.transform, "Background", 0, 0, 1920, 1080, new Color(.045f, .047f, .049f));
        Stretch(background.rectTransform);
        var design = Rect(root.transform, "SketchLayout", 0, 0, 1920, 1080);
        design.anchorMin = design.anchorMax = design.pivot = Vector2.one * .5f;
        design.anchoredPosition = Vector2.zero;
        Poly(design, "RightWall", new[] { new Vector2(1308, 0), new Vector2(1920, 0), new Vector2(1920, 1080), new Vector2(1275, 850) }, new Color(.052f, .054f, .056f));
        Poly(design, "Floor", new[] { new Vector2(1275, 850), new Vector2(1920, 1080), new Vector2(350, 1080) }, new Color(.035f, .037f, .039f));
        Line(design, "WallSeam", new Vector2(1308, 0), new Vector2(1275, 850), 3, new Color(.02f,.02f,.02f));
        Line(design, "LeftFloorSeam", new Vector2(1275, 850), new Vector2(350, 1080), 3, new Color(.02f,.02f,.02f));
        Line(design, "RightFloorSeam", new Vector2(1275, 850), new Vector2(1920, 1080), 3, new Color(.02f,.02f,.02f));

        var board = new[] { TL, TR, BR, BL };
        Vector2 center = (TL + TR + BR + BL) / 4;
        for (int i = 10; i >= 1; i--)
        {
            var points = new Vector2[4];
            for (int j = 0; j < 4; j++) points[j] = board[j] + (board[j] - center).normalized * (i * 3);
            Poly(design, "RedGlow_" + i, points, new Color(.72f, .07f, .08f, .035f));
        }
        Poly(design, "MainBoard", board, Paper);
        var outline = Poly(design, "MainBoardBorder", board, new Color(.02f, .02f, .02f)); outline.outlineWidth = 4;

        var map = Region(design, "MapArea", .075f, .13f, .46f, .87f, new Color(.49f, .50f, .51f));
        AddImageSlot(map, "MapImage", "맵", 64);
        Border(map, "MapBorder", Ink, 3);
        screen.startButton = MenuButton(design, "StartGameButton", "게임 시작", .53f, .13f, .93f, .31f, 48);
        var additional = Region(design, "AdditionalMenuArea", .53f, .37f, .93f, .59f, new Color(.54f,.54f,.55f));
        Border(additional, "AdditionalMenuBorder", Ink, 3);
        screen.additionalMenuText = Label(additional.transform, "AdditionalMenuLabel", "추가 메뉴", 35, Ink);
        screen.loadButton = MenuButton(design, "LoadGameButton", "로드", .54f, .68f, .71f, .89f, 40);
        screen.settingsButton = MenuButton(design, "SettingsButton", "설정", .76f, .68f, .93f, .89f, 40);

        var logoRect = Rect(design, "LogoArea", 1350, 112, 510, 480);
        var logo = logoRect.gameObject.AddComponent<MenuShape>(); logo.ellipse = true; logo.color = new Color(.06f,.063f,.067f); logo.raycastTarget = false;
        AddImageSlot(logo, "LogoImage", "로고", 64);
        var logoBorder = Rect(logoRect, "LogoBorder", 0, 0, 510, 480).gameObject.AddComponent<MenuShape>();
        logoBorder.ellipse = true; logoBorder.outlineWidth = 4; logoBorder.color = new Color(.58f,.57f,.57f); logoBorder.raycastTarget = false;
        var quit = Poly(design, "QuitButton", new[] { new Vector2(1370, 645), new Vector2(1816, 730), new Vector2(1794, 936), new Vector2(1364, 810) }, new Color(.075f,.078f,.083f));
        Border(quit, "QuitBorder", new Color(.57f,.56f,.56f), 3);
        Label(quit.transform, "QuitLabel", "나가기", 54, new Color(.77f,.76f,.76f));
        screen.quitButton = AttachButton(quit);
        MainMenuScreensBuilder.Build(root);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var menu = Object.FindFirstObjectByType<SettingsMenu>();
        if (menu == null) throw new System.InvalidOperationException("MainGameScene must contain SettingsUI.");
        // Replace the old top-right shortcut with the sketch's settings button.
        var oldShortcut = menu.transform.Find("OpenSettingsButton");
        if (oldShortcut != null)
        {
            oldShortcut.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(oldShortcut.gameObject);
        }
        menu.openButton = instance.GetComponent<MainMenuScreen>().settingsButton;
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("MAIN_MENU_LAYOUT_INSTALLED");
    }

    private static Vector2 Project(float u, float v) => Vector2.Lerp(Vector2.Lerp(TL, TR, u), Vector2.Lerp(BL, BR, u), v);
    private static MenuShape Region(Transform parent, string name, float l, float t, float r, float b, Color color) =>
        Poly(parent, name, new[] { Project(l,t), Project(r,t), Project(r,b), Project(l,b) }, color);
    private static Button MenuButton(Transform parent, string name, string title, float l, float t, float r, float b, int fontSize)
    {
        var shape = Region(parent, name, l, t, r, b, new Color(.65f,.65f,.66f));
        Border(shape, name + "Border", Ink, 3);
        Label(shape.transform, "Label", title, fontSize, Ink);
        return AttachButton(shape);
    }
    internal static Button AttachButton(MenuShape shape)
    {
        shape.raycastTarget = true;
        var button = shape.gameObject.AddComponent<Button>(); button.targetGraphic = shape;
        var colors = button.colors; colors.highlightedColor = new Color(1,.84f,.83f); colors.pressedColor = new Color(.78f,.54f,.54f); colors.selectedColor = new Color(1,.9f,.89f); button.colors = colors;
        return button;
    }
    private static void AddImageSlot(MenuShape shape, string name, string title, int size)
    {
        shape.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var imageRect = Rect(shape.transform, name, 0, 0, 0, 0); Stretch(imageRect);
        var image = imageRect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false; image.enabled = false;
        var label = Label(shape.transform, "Placeholder", title, size, shape.ellipse ? new Color(.6f,.59f,.59f) : Ink);
        var slot = shape.gameObject.AddComponent<MenuImageSlot>(); slot.image = image; slot.placeholder = label;
    }
    internal static void Border(MenuShape shape, string name, Color color, float width)
    {
        var rect = Rect(shape.transform, name, 0, 0, 0, 0); Stretch(rect);
        var border = rect.gameObject.AddComponent<MenuShape>(); border.corners = (Vector2[])shape.corners.Clone(); border.color = color; border.outlineWidth = width; border.raycastTarget = false;
    }
    internal static MenuShape Poly(Transform parent, string name, Vector2[] points, Color color)
    {
        Vector2 min = points[0], max = points[0];
        foreach (var point in points) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
        var rect = Rect(parent, name, min.x, min.y, max.x-min.x, max.y-min.y);
        var shape = rect.gameObject.AddComponent<MenuShape>(); shape.color = color; shape.raycastTarget = false;
        shape.corners = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++) shape.corners[i] = new Vector2((points[i].x-min.x)/(max.x-min.x), 1-(points[i].y-min.y)/(max.y-min.y));
        return shape;
    }
    internal static Text Label(Transform parent, string name, string title, int size, Color color)
    {
        var rect = Rect(parent, name, 0, 0, 0, 0); Stretch(rect);
        rect.offsetMin = new Vector2(12, 12); rect.offsetMax = new Vector2(-12, -12);
        var text = rect.gameObject.AddComponent<Text>(); text.text = title; text.fontSize = size; text.color = color;
        text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
        rect.gameObject.AddComponent<MenuLabelFont>();
        return text;
    }
    internal static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w,h); return rect;
    }
    internal static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    internal static Image Image(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
    }
    private static void Line(Transform parent, string name, Vector2 start, Vector2 end, float width, Color color)
    {
        var delta = end-start;
        var rect = Image(parent, name, start.x, start.y, delta.magnitude, width, color).rectTransform;
        rect.localEulerAngles = new Vector3(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
    }
}
