using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// The generated prefab contains ordinary editable uGUI objects, not runtime-drawn UI.
// Layout follows the "SYSTEM SETTINGS" terminal reference: header, category list on the left,
// option rows on the right, footer with reset / cancel / apply. Opens with SettingsCrtTransition.
public static class SettingsUIBuilder
{
    public const string PrefabPath = "Assets/GameFolder/SettingsUI.prefab";
    // 프리팹을 이 버전보다 예전 방식으로 만들었으면 에디터가 열릴 때 한 번 자동으로 다시 만든다.
    public const int LayoutVersion = 3;

    private static readonly Color PanelFill = new Color(.082f, .089f, .102f, 1f);
    private static readonly Color HeaderFill = new Color(.105f, .113f, .13f);
    private static readonly Color Red = new Color(.86f, .28f, .27f);
    private static readonly Color RedText = new Color(.93f, .47f, .44f);
    private static readonly Color Line = new Color(.19f, .205f, .23f);
    private static readonly Color BoxFill = new Color(.1f, .108f, .125f);
    private static readonly Color BoxEdge = new Color(.24f, .26f, .29f);
    private static readonly Color TextColor = new Color(.80f, .82f, .85f);
    private static readonly Color Dim = new Color(.52f, .55f, .58f);

    private const float W = 1536, H = 852, HeaderH = 108, FooterY = 750, SideW = 390;
    private const float ContentX = 436, ContentR = 1494, SelectorX = 982, FirstRow = 234, RowStep = 86;

    [MenuItem("Tools/Game Settings/Create or Rebuild Settings Prefab")]
    public static void Build()
    {
        var root = new GameObject("SettingsUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.layer = 5;
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        // Expand keeps the complete window visible at narrow and ultrawide aspect ratios.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var menu = root.AddComponent<SettingsMenu>();
        menu.layoutVersion = LayoutVersion;
        var fx = root.AddComponent<SettingsCrtTransition>();
        menu.transition = fx;

        // Legacy shortcut kept (hidden by the main menu) so scene overrides stay valid.
        menu.openButton = Button(root.transform, "OpenSettingsButton", "SETTINGS", 0, 0, 220, 64, 22, out _);
        var triggerRect = (RectTransform)menu.openButton.transform;
        triggerRect.anchorMin = triggerRect.anchorMax = new Vector2(1, 1);
        triggerRect.pivot = new Vector2(1, 1); triggerRect.anchoredPosition = new Vector2(-32, -32);

        var overlay = Box(root.transform, "SettingsModal", new Color(0, 0, 0, .9f), 0, 0, 0, 0);
        Stretch((RectTransform)overlay.transform); menu.modal = overlay.gameObject; fx.overlay = overlay;

        // CRT power-on line (bright core + soft glow)
        var line = Centered(overlay.transform, "CrtLine", W, 18);
        fx.line = line; fx.lineGroup = line.gameObject.AddComponent<CanvasGroup>(); fx.lineGroup.blocksRaycasts = false;
        var lineGlow = Box(line, "Glow", new Color(1f, .3f, .28f, .28f), 0, 0, 0, 0); Stretch(lineGlow.rectTransform); lineGlow.raycastTarget = false;
        var lineCore = Box(line, "Core", new Color(1f, .62f, .58f), 0, 0, 0, 0); lineCore.raycastTarget = false;
        Stretch(lineCore.rectTransform); lineCore.rectTransform.offsetMin = new Vector2(0, 7); lineCore.rectTransform.offsetMax = new Vector2(0, -7);
        line.gameObject.SetActive(false);

        // Window
        var panel = Centered(overlay.transform, "SettingsPanel", W, H);
        fx.panel = panel; fx.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        for (int i = 3; i >= 1; i--)
        {
            var glow = Box(panel, "Glow" + i, new Color(.9f, .2f, .2f, .07f), 0, 0, 0, 0); glow.raycastTarget = false;
            Inset(glow.rectTransform, -i * 7);
        }
        var border = Box(panel, "Border", Red, 0, 0, 0, 0); Stretch(border.rectTransform);
        var fill = Box(panel, "Fill", PanelFill, 0, 0, 0, 0); Inset(fill.rectTransform, 2);

        // Header
        Box(panel, "Header", HeaderFill, 2, 2, W - 4, HeaderH - 2).raycastTarget = false;
        Box(panel, "HeaderAccent", Red, 2, 2, 8, HeaderH - 2).raycastTarget = false;
        Label(panel, "Title", "SYSTEM SETTINGS", 54, 0, 700, HeaderH, 44, TextColor, true);
        var terminal = Label(panel, "TerminalId", "TERMINAL // 07", 1120, 22, 300, 30, 19, Dim); terminal.characterSpacing = 8;
        var connected = Label(panel, "Connected", "CONNECTED", 1120, 56, 300, 30, 19, RedText); connected.characterSpacing = 8;
        menu.closeButton = Button(panel, "CloseButton", "X", 1460, 28, 52, 52, 26, out _);
        Box(panel, "HeaderLine", Line, 2, HeaderH, W - 4, 2).raycastTarget = false;

        // Sidebar categories
        Box(panel, "SidebarLine", Line, SideW, HeaderH, 2, FooterY - HeaderH).raycastTarget = false;
        menu.tabButtons = new UnityEngine.UI.Button[2];
        menu.tabMarkers = new GameObject[2];
        string[] tabs = { "DISPLAY", "AUDIO" };
        for (int i = 0; i < tabs.Length; i++)
        {
            float y = 130 + i * 106;
            menu.tabButtons[i] = Tab(panel, tabs[i] + "Tab", tabs[i], y, out menu.tabMarkers[i]);
            Box(panel, tabs[i] + "Divider", Line, 16, y + 98, SideW - 34, 2).raycastTarget = false;
        }

        // Pages
        var display = Rect(panel, "DisplayPage", 0, 0, W, H);
        Section(display, "DISPLAY CONFIGURATION");
        Row(display, "WindowMode", "WINDOW MODE", 0);
        menu.fullscreenLabel = Selector(display, "WindowModeSelector", 0, "FULLSCREEN", out menu.previousFullscreen, out menu.fullscreenButton);
        Row(display, "Resolution", "RESOLUTION", 1);
        menu.resolutionLabel = Selector(display, "ResolutionSelector", 1, "1920 x 1080", out menu.previousResolution, out menu.nextResolution);

        var audio = Rect(panel, "AudioPage", 0, 0, W, H);
        Section(audio, "AUDIO CONFIGURATION");
        Row(audio, "Master", "MASTER VOLUME", 0);
        menu.master = Slider(audio, "Master", 0, out menu.masterValue);
        Row(audio, "BGM", "BGM VOLUME", 1);
        menu.bgm = Slider(audio, "BGM", 1, out menu.bgmValue);
        Row(audio, "SFX", "SFX VOLUME", 2);
        menu.sfx = Slider(audio, "SFX", 2, out menu.sfxValue);
        audio.gameObject.SetActive(false);
        menu.tabPages = new[] { display.gameObject, audio.gameObject };

        // Footer
        Box(panel, "FooterLine", Line, 2, FooterY, W - 4, 2).raycastTarget = false;
        menu.resetButton = TextButton(panel, "ResetAudio", "RESET AUDIO", 24, FooterY + 14, 300, 74);
        menu.status = Label(panel, "Status", "", 340, FooterY + 14, 590, 74, 19, Dim);
        menu.status.alignment = TextAlignmentOptions.MidlineRight;
        menu.status.textWrappingMode = TextWrappingModes.Normal;
        menu.cancelButton = Button(panel, "CancelButton", "CANCEL", 954, FooterY + 12, 238, 66, 26, out _);
        menu.applyDisplayButton = Button(panel, "ApplyButton", "APPLY  >", 1212, FooterY + 12, 298, 66, 28, out _,
            new Color(.5f, .15f, .17f), Red, new Color(.66f, .2f, .22f), new Color(.38f, .1f, .12f));

        // CRT texture over the window: fine scanlines + a bright band that sweeps while it opens
        var scan = Rect(panel, "Scanlines", 0, 0, 0, 0); Stretch(scan);
        var scanImage = scan.gameObject.AddComponent<RawImage>(); scanImage.raycastTarget = false;
        scanImage.texture = ScanlineTexture(); scanImage.uvRect = new UnityEngine.Rect(0, 0, 1, H / 4f); scanImage.color = new Color(1, 1, 1, .5f);
        var band = Box(panel, "ScanBand", new Color(1f, .45f, .42f, .09f), 0, 0, W, 70);
        band.raycastTarget = false; band.rectTransform.pivot = new Vector2(0, .5f);
        fx.scanBand = band.rectTransform; band.gameObject.SetActive(false);

        overlay.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        RelinkMainMenu();
        Debug.Log("SETTINGS_PREFAB_BUILT");
    }

    // 4px 주기의 가로 스캔라인. 텍스처는 프리팹 옆에 에셋으로 저장한다.
    private static Texture2D ScanlineTexture()
    {
        const string path = "Assets/GameFolder/SettingsScanlines.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        var tex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { name = "SettingsScanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        tex.SetPixels(new[] { new Color(0, 0, 0, .35f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, .12f) });
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // MainGameScene의 설정 버튼 연결과 예전 단축 버튼 숨김을 다시 맞춘다(프리팹을 다시 만들면 참조가 끊길 수 있음).
    private static void RelinkMainMenu()
    {
        const string scenePath = "Assets/Scenes/MainGameScene.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive); opened = true; }
        SettingsMenu menu = null; MainMenuScreen main = null;
        foreach (var go in scene.GetRootGameObjects())
        {
            if (menu == null) menu = go.GetComponentInChildren<SettingsMenu>(true);
            if (main == null) main = go.GetComponentInChildren<MainMenuScreen>(true);
        }
        var shortcut = menu != null ? menu.transform.Find("OpenSettingsButton") : null;
        bool needsFix = menu != null && main != null && main.settingsButton != null &&
            (menu.openButton != main.settingsButton || (shortcut != null && shortcut.gameObject.activeSelf));
        // 이미 연결돼 있으면 씬을 저장하지 않는다(불필요한 씬 변경 방지).
        if (needsFix)
        {
            if (shortcut != null)
            {
                shortcut.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(shortcut.gameObject);
            }
            menu.openButton = main.settingsButton;
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (opened) EditorSceneManager.CloseScene(scene, true);
    }

    // 에디터가 열리거나 스크립트가 다시 컴파일될 때 예전 프리팹이면 한 번 다시 만든다.
    [InitializeOnLoadMethod]
    private static void AutoUpgrade()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var menu = prefab != null ? prefab.GetComponent<SettingsMenu>() : null;
            if (menu == null || menu.layoutVersion >= LayoutVersion) return;
            Debug.Log("Settings UI layout is out of date; rebuilding " + PrefabPath);
            Build();
        };
    }

    public static void Install()
    {
        Build();
        foreach (string name in new[] { "SampleScene", "MainGameScene" })
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity");
            var existing = Object.FindFirstObjectByType<SettingsMenu>();
            if (name == "SampleScene")
            {
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
            }
            else if (existing == null)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            EditorSceneManager.SaveScene(scene);
        }
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        Debug.Log("SETTINGS_INSTALL_PASS");
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
    private static RectTransform Centered(Transform parent, string name, float w, float h)
    {
        var rect = Rect(parent, name, 0, 0, w, h);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero;
        return rect;
    }
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
    private static void Inset(RectTransform rect, float border)
    {
        Stretch(rect); rect.offsetMin = new Vector2(border, border); rect.offsetMax = new Vector2(-border, -border);
    }
    private static Image Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        var rect = Rect(parent, name, x, y, w, h); var image = rect.gameObject.AddComponent<Image>(); image.color = color; return image;
    }
    private static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color, bool bold = false)
    {
        var rect = Rect(parent, name, x, y, w, h); var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        label.text = text; label.fontSize = size; label.color = color; label.alignment = TextAlignmentOptions.MidlineLeft;
        if (bold) label.fontStyle = FontStyles.Bold;
        label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; return label;
    }
    private static void Tint(UnityEngine.UI.Button button, Color normal, Color hover, Color pressed)
    {
        var colors = button.colors;
        colors.normalColor = normal; colors.highlightedColor = hover; colors.selectedColor = hover;
        colors.pressedColor = pressed; colors.disabledColor = normal * .6f; colors.colorMultiplier = 1; colors.fadeDuration = .06f;
        button.colors = colors;
    }
    // Box button with a 2px edge; the fill child is the tinted graphic.
    private static UnityEngine.UI.Button Button(Transform parent, string name, string text, float x, float y, float w, float h, float size,
        out TMP_Text label, Color? fill = null, Color? edge = null, Color? hover = null, Color? pressed = null)
    {
        var edgeImage = Box(parent, name, edge ?? BoxEdge, x, y, w, h);
        var fillImage = Box(edgeImage.transform, "Fill", Color.white, 0, 0, 0, 0); fillImage.raycastTarget = false;
        Inset(fillImage.rectTransform, 2);
        var button = edgeImage.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = fillImage;
        Tint(button, fill ?? BoxFill, hover ?? new Color(.17f, .18f, .21f), pressed ?? new Color(.32f, .13f, .14f));
        label = Label(edgeImage.transform, "Label", text, 4, 0, w - 8, h, size, TextColor, true);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }
    // Plain text button (no box), e.g. RESET in the footer.
    private static UnityEngine.UI.Button TextButton(Transform parent, string name, string text, float x, float y, float w, float h)
    {
        var hit = Box(parent, name, Color.white, x, y, w, h);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), new Color(1, 1, 1, .05f), new Color(.9f, .3f, .3f, .15f));
        Label(hit.transform, "Label", text, 16, 0, w - 20, h, 26, TextColor, true);
        return button;
    }
    private static UnityEngine.UI.Button Tab(Transform parent, string name, string text, float y, out GameObject marker)
    {
        var hit = Box(parent, name, Color.white, 14, y, SideW - 32, 90);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), new Color(1, 1, 1, .045f), new Color(.9f, .3f, .3f, .2f));
        // 현재 탭은 빨간 Selected 표시로 보여 주므로, 포커스 색은 따로 칠하지 않는다.
        var colors = button.colors; colors.selectedColor = colors.normalColor; button.colors = colors;
        var selected = Box(hit.transform, "Selected", new Color(.36f, .15f, .16f, .85f), 0, 0, 0, 0); Stretch(selected.rectTransform);
        selected.raycastTarget = false;
        Box(selected.transform, "Bar", Red, 0, 0, 6, 90).raycastTarget = false;
        marker = selected.gameObject; marker.SetActive(false);
        Label(hit.transform, "Label", text, 40, 0, SideW - 80, 90, 30, TextColor, true);
        return button;
    }
    private static float RowY(int row) => FirstRow + row * RowStep;
    private static void Section(Transform page, string text)
    {
        var label = Label(page, "SectionTitle", text, ContentX, 132, 600, 40, 21, RedText, true);
        label.characterSpacing = 6;
        Box(page, "SectionLine", Line, ContentX - 6, 174, ContentR - ContentX + 6, 2).raycastTarget = false;
    }
    private static void Row(Transform page, string name, string title, int row)
    {
        float y = RowY(row);
        Label(page, name + "Label", title, ContentX, y - 30, 500, 60, 26, TextColor);
        Box(page, name + "Divider", Line, ContentX - 6, y + 42, ContentR - ContentX + 6, 2).raycastTarget = false;
    }
    // "< value >" selector box on the right of a row.
    private static TMP_Text Selector(Transform page, string name, int row, string value, out UnityEngine.UI.Button previous, out UnityEngine.UI.Button next)
    {
        float y = RowY(row) - 30, w = ContentR - SelectorX;
        var edge = Box(page, name, BoxEdge, SelectorX, y, w, 60); edge.raycastTarget = false;
        var inside = Box(edge.transform, "Fill", BoxFill, 0, 0, 0, 0); Inset(inside.rectTransform, 2); inside.raycastTarget = false;
        var text = Label(edge.transform, "Value", value, 70, 0, w - 140, 60, 26, TextColor, true);
        text.alignment = TextAlignmentOptions.Center; text.characterSpacing = 4;
        previous = Arrow(edge.transform, "Previous", "<", 0);
        next = Arrow(edge.transform, "Next", ">", w - 64);
        return text;
    }
    private static UnityEngine.UI.Button Arrow(Transform parent, string name, string glyph, float x)
    {
        var hit = Box(parent, name, Color.white, x, 0, 64, 60);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), new Color(1, 1, 1, .06f), new Color(.9f, .3f, .3f, .25f));
        var label = Label(hit.transform, "Label", glyph, 0, 0, 64, 60, 26, RedText, true); label.alignment = TextAlignmentOptions.Center;
        return button;
    }
    private static UnityEngine.UI.Slider Slider(Transform page, string name, int row, out TMP_Text value)
    {
        float y = RowY(row) - 22; const float w = 400;
        var rect = Rect(page, name + "Slider", SelectorX, y, w, 44);
        var background = Box(rect, "Track", new Color(.23f, .245f, .27f), 0, 20, w, 4);
        var fillArea = Rect(rect, "FillArea", 8, 20, w - 16, 4);
        // Slider drives the anchors, so extra width/height would extend beyond the track.
        var fill = Box(fillArea, "Fill", Red, 0, 0, 0, 0);
        var handleArea = Rect(rect, "HandleArea", 8, 7, w - 16, 30);
        var handle = Box(handleArea, "Handle", new Color(.95f, .62f, .6f), 0, 0, 16, 0);
        var handleRect = (RectTransform)handle.transform; handleRect.pivot = new Vector2(.5f, .5f);
        handleRect.anchorMin = new Vector2(0, .2f); handleRect.anchorMax = new Vector2(0, .8f);
        var slider = rect.gameObject.AddComponent<UnityEngine.UI.Slider>(); slider.fillRect = (RectTransform)fill.transform; slider.handleRect = handleRect; slider.targetGraphic = handle;
        slider.minValue = 0; slider.maxValue = 1; slider.value = 1;
        // Hit target includes the whole slider row, not just the thin track.
        var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        background.raycastTarget = fill.raycastTarget = false;
        value = Label(page, name + "Value", "100%", ContentR - 96, y, 96, 44, 26, TextColor); value.alignment = TextAlignmentOptions.MidlineRight;
        return slider;
    }
}
