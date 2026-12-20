using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class MainMenuLayoutBuilder
{
    public const string PrefabPath = "Assets/GameFolder/MainMenuUI.prefab";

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
        // 디자인(어두운 금속 방 + CRT 모니터 메뉴 + 철문)은 MonitorMenuDesign이 만든다.
        MonitorMenuDesign.Build(design, screen);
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
    // 로고 그림 둘레의 투명한 여백을 잘라낸 부분(UV). 파일을 직접 읽으므로 텍스처의 Read/Write 설정과 상관없다.
    internal static Rect LogoContentUV(string path)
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

    internal static Button AttachButton(MenuShape shape)
    {
        shape.raycastTarget = true;
        var button = shape.gameObject.AddComponent<Button>(); button.targetGraphic = shape;
        var colors = button.colors; colors.highlightedColor = new Color(1,.84f,.83f); colors.pressedColor = new Color(.78f,.54f,.54f); colors.selectedColor = new Color(1,.9f,.89f); button.colors = colors;
        return button;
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
}
