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
        // 예전 '추가 메뉴' 자리 = 캐릭터 관리 창, 예전 '캐릭터'(그 전엔 '로드') 자리 = 도감
        screen.charactersButton = MenuButton(design, "CharactersButton", "캐릭터", .53f, .37f, .93f, .59f, 48);
        screen.additionalMenuText = null;
        screen.loadButton = null;
        screen.codexButton = MenuButton(design, "CodexButton", "도감", .54f, .68f, .71f, .89f, 40);
        screen.settingsButton = MenuButton(design, "SettingsButton", "설정", .76f, .68f, .93f, .89f, 40);

        AddWallLogo(design);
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

    public const string LogoPath = "Assets/GameFolder/Textures/pixel-art4x.png";
    // 오른쪽 벽의 원근(소실점 약 (-490, 336))에 맞춘 로고 네 꼭짓점: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래 (1920x1080, 위가 0)
    // 로고 그림 비율(약 1.41:1)에 맞춰, 예전 자리(1350~1860)의 위·아래 선을 따라 양옆을 10%씩 줄였다.
    private static readonly Vector2[] WallLogoCorners = { new Vector2(1401, 196.2f), new Vector2(1809, 165.8f), new Vector2(1809, 528.7f), new Vector2(1401, 494.3f) };

    // 벽에 붙은 게임 로고 + 벽에 드리운 그림자. 이미 있으면 다시 만든다.
    internal static void AddWallLogo(Transform design)
    {
        foreach (var old in new[] { "WallLogoShadow", "WallLogo" }) { var t = design.Find(old); if (t != null) Object.DestroyImmediate(t.gameObject); }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(LogoPath);
        var uv = LogoContentUV(LogoPath);
        var shadow = WallQuad(design, "WallLogoShadow", texture, new Color(0f, 0f, 0f, .6f));
        ((RectTransform)shadow.transform).anchoredPosition += new Vector2(7f, -9f);
        shadow.uvRect = uv;
        WallQuad(design, "WallLogo", texture, new Color(.93f, .92f, .97f)).uvRect = uv;
        // 그림자가 메뉴 버튼보다 뒤, 로고는 그 위에 오도록 벽(RightWall) 바로 다음 순서에 둔다.
        var wall = design.Find("RightWall");
        int index = wall != null ? wall.GetSiblingIndex() + 1 : 0;
        foreach (var seam in new[] { "WallSeam", "LeftFloorSeam", "RightFloorSeam", "Floor" }) { var t = design.Find(seam); if (t != null) index = Mathf.Max(index, t.GetSiblingIndex() + 1); }
        shadow.transform.SetSiblingIndex(index);
        design.Find("WallLogo").SetSiblingIndex(index + 1);
    }
    // 로고 그림 둘레의 투명한 여백을 잘라낸 부분(UV). 파일을 직접 읽으므로 텍스처의 Read/Write 설정과 상관없다.
    private static Rect LogoContentUV(string path)
    {
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) return new Rect(0, 0, 1, 1);
        int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
        var px = tex.GetPixels32();
        for (int y = 0; y < tex.height; y++)
            for (int x = 0; x < tex.width; x++)
                if (px[y * tex.width + x].a > 8) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        float w = tex.width, h = tex.height;
        Object.DestroyImmediate(tex);
        if (maxX < 0) return new Rect(0, 0, 1, 1);
        const int pad = 2;
        minX = Mathf.Max(0, minX - pad); minY = Mathf.Max(0, minY - pad);
        maxX = Mathf.Min((int)w - 1, maxX + pad); maxY = Mathf.Min((int)h - 1, maxY + pad);
        return new Rect(minX / w, minY / h, (maxX + 1 - minX) / w, (maxY + 1 - minY) / h);
    }

    private static PerspectiveImage WallQuad(Transform parent, string name, Texture texture, Color color)
    {
        Vector2 min = WallLogoCorners[0], max = WallLogoCorners[0];
        foreach (var p in WallLogoCorners) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        var rect = Rect(parent, name, min.x, min.y, max.x - min.x, max.y - min.y);
        var image = rect.gameObject.AddComponent<PerspectiveImage>();
        image.Texture = texture; image.color = color; image.raycastTarget = false;
        image.corners = new Vector2[4];
        for (int i = 0; i < 4; i++)
            image.corners[i] = new Vector2((WallLogoCorners[i].x - min.x) / (max.x - min.x), 1 - (WallLogoCorners[i].y - min.y) / (max.y - min.y));
        return image;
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
        // 비스듬한 판(MenuShape) 위의 글자는 판의 원근에 맞춰 휘게 한다
        var surface = parent.GetComponent<MenuShape>();
        if (surface != null && !surface.ellipse && surface.corners != null && surface.corners.Length == 4 && IsInDesign(parent))
            rect.gameObject.AddComponent<WallTextWarp>();
        return text;
    }
    private static bool IsInDesign(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name == "SketchLayout") return true;
        return false;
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
