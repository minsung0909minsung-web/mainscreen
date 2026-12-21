using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// The generated prefab contains ordinary editable uGUI objects, not runtime-drawn UI.
// 구성: 머리글, 왼쪽 카테고리, 오른쪽 설정 줄, 아래 초기화/취소/적용. SettingsCrtTransition으로 열린다.
// 디자인은 파란 브라운관 메뉴 스타일(BlueCrtStyle).
public static class SettingsUIBuilder
{
    public const string PrefabPath = "Assets/GameFolder/SettingsUI.prefab";
    // 프리팹을 이 버전보다 예전 방식으로 만들었으면 에디터가 열릴 때 한 번 자동으로 다시 만든다.
    public const int LayoutVersion = 6; // 6: 화면 탭에 '코드' 칸(갓 모드)

    // 파란 CRT 스타일(BlueCrtStyle): 흰 픽셀 글자, 상자 없는 글자 버튼, 선택 항목 앞의 '>' 표시
    private static readonly Color TextColor = BlueCrtStyle.Text;
    private static readonly Color Dim = BlueCrtStyle.Dim;
    private static readonly Color Line = BlueCrtStyle.Line;
    private static readonly Color Hover = new Color(1, 1, 1, .13f), Pressed = new Color(1, 1, 1, .26f);

    private const float W = 1536, H = 852, Bezel = 10, HeaderH = 150, FooterY = 750, SideW = 390;
    private const float ContentX = 436, ContentR = 1494, SelectorX = 982, FirstRow = 270, RowStep = 92;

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
        menu.openButton = Button(root.transform, "OpenSettingsButton", "설정", 0, 0, 220, 64, 33, out _);
        var triggerRect = (RectTransform)menu.openButton.transform;
        triggerRect.anchorMin = triggerRect.anchorMax = new Vector2(1, 1);
        triggerRect.pivot = new Vector2(1, 1); triggerRect.anchoredPosition = new Vector2(-32, -32);

        // 뒤의 메뉴가 비쳐 보이도록 옅게만 어둡게 한다(팝업 창 느낌)
        var overlay = Box(root.transform, "SettingsModal", new Color(0, 0, 0, .45f), 0, 0, 0, 0);
        Stretch((RectTransform)overlay.transform); menu.modal = overlay.gameObject; fx.overlay = overlay; fx.overlayAlpha = .45f;

        // CRT power-on line (bright core + soft glow): 파란 화면이 켜지는 흰빛
        var line = Centered(overlay.transform, "CrtLine", W, 18);
        fx.line = line; fx.lineGroup = line.gameObject.AddComponent<CanvasGroup>(); fx.lineGroup.blocksRaycasts = false;
        var lineGlow = Box(line, "Glow", new Color(.45f, .6f, 1f, .32f), 0, 0, 0, 0); Stretch(lineGlow.rectTransform); lineGlow.raycastTarget = false;
        var lineCore = Box(line, "Core", new Color(.9f, .95f, 1f), 0, 0, 0, 0); lineCore.raycastTarget = false;
        Stretch(lineCore.rectTransform); lineCore.rectTransform.offsetMin = new Vector2(0, 7); lineCore.rectTransform.offsetMax = new Vector2(0, -7);
        line.gameObject.SetActive(false);

        // Window = 팝업 창: 그림자 + 밝은 바깥 테두리 + 진한 안쪽 선 + 파란 화면
        var panel = Centered(overlay.transform, "SettingsPanel", W, H);
        fx.panel = panel; fx.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        var shadow = Box(panel, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(16, -16); shadow.rectTransform.offsetMax = new Vector2(16, -16); shadow.raycastTarget = false;
        var frame = Box(panel, "Frame", new Color(.84f, .89f, 1f), 0, 0, 0, 0); Stretch(frame.rectTransform);
        var frameInner = Box(panel, "FrameInner", new Color(.03f, .06f, .32f), 0, 0, 0, 0); Inset(frameInner.rectTransform, 6);
        var screen = Rect(panel, "Screen", 0, 0, 0, 0); Inset(screen, Bezel);
        var screenImage = screen.gameObject.AddComponent<RawImage>(); screenImage.texture = BlueCrtStyle.ScreenTexture; screenImage.raycastTarget = false;

        // Header: "설정 >" + 버전
        Label(panel, "Title", "설정  >", 64, 18, 600, 96, 66, TextColor);
        Label(panel, "Version", BlueCrtStyle.Version, 68, 100, 300, 30, 22, Dim);
        Label(panel, "TerminalId", "TERMINAL // 07", 1110, 40, 300, 30, 22, Dim);
        Label(panel, "Connected", "CONNECTED", 1110, 76, 300, 30, 22, TextColor);
        menu.closeButton = Button(panel, "CloseButton", "X", 1440, 36, 60, 60, 44, out _);
        Box(panel, "HeaderLine", Line, 40, HeaderH, W - 80, 2).raycastTarget = false;

        // Sidebar categories
        Box(panel, "SidebarLine", Line, SideW, HeaderH + 20, 2, FooterY - HeaderH - 40).raycastTarget = false;
        menu.tabButtons = new UnityEngine.UI.Button[2];
        menu.tabMarkers = new GameObject[2];
        string[] tabs = { "화면", "소리" }, names = { "DISPLAY", "AUDIO" };
        for (int i = 0; i < tabs.Length; i++)
            menu.tabButtons[i] = Tab(panel, names[i] + "Tab", tabs[i], 182 + i * 92, out menu.tabMarkers[i]);

        // Pages
        var display = Rect(panel, "DisplayPage", 0, 0, W, H);
        Section(display, "SYSTEM: DISPLAY CONFIGURATION");
        Row(display, "WindowMode", "창 모드", 0);
        menu.fullscreenLabel = Selector(display, "WindowModeSelector", 0, "전체 화면", out menu.previousFullscreen, out menu.fullscreenButton);
        Row(display, "Resolution", "해상도", 1);
        menu.resolutionLabel = Selector(display, "ResolutionSelector", 1, "1920 x 1080", out menu.previousResolution, out menu.nextResolution);
        Row(display, "Code", "코드", 2);
        menu.codeInput = CodeField(display, "CodeInput", 2);

        var audio = Rect(panel, "AudioPage", 0, 0, W, H);
        Section(audio, "SYSTEM: AUDIO CONFIGURATION");
        Row(audio, "Master", "전체 음량", 0);
        menu.master = Slider(audio, "Master", 0, out menu.masterValue);
        Row(audio, "BGM", "배경 음악", 1);
        menu.bgm = Slider(audio, "BGM", 1, out menu.bgmValue);
        Row(audio, "SFX", "효과음", 2);
        menu.sfx = Slider(audio, "SFX", 2, out menu.sfxValue);
        audio.gameObject.SetActive(false);
        menu.tabPages = new[] { display.gameObject, audio.gameObject };

        // Footer: 참고 화면의 '끝내기 / 설정'처럼 아래 모서리에 글자 버튼
        menu.resetButton = TextButton(panel, "ResetAudio", "소리 초기화", 40, FooterY + 14, 300, 74);
        menu.status = Label(panel, "Status", "", 350, FooterY + 14, 560, 74, 22, Dim);
        menu.status.alignment = TextAlignmentOptions.MidlineRight;
        menu.status.textWrappingMode = TextWrappingModes.Normal;
        menu.cancelButton = Button(panel, "CancelButton", "취소", 1000, FooterY + 14, 200, 70, 44, out _);
        menu.applyDisplayButton = Button(panel, "ApplyButton", "적용  >", 1220, FooterY + 14, 270, 70, 44, out _);

        // CRT texture over the window: fine scanlines + a bright band that sweeps while it opens
        var scan = Rect(panel, "Scanlines", 0, 0, 0, 0); Inset(scan, Bezel);
        var scanImage = scan.gameObject.AddComponent<RawImage>(); scanImage.raycastTarget = false;
        scanImage.texture = ScanlineTexture(); scanImage.uvRect = new UnityEngine.Rect(0, 0, 1, H / 4f); scanImage.color = new Color(1, 1, 1, .32f);
        var band = Box(panel, "ScanBand", new Color(.75f, .85f, 1f, .08f), 0, 0, W, 70);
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
        label.font = BlueCrtStyle.TmpFont;
        label.text = text; label.fontSize = BlueCrtStyle.Snap(size); label.color = color; label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; return label;
    }
    private static void Tint(UnityEngine.UI.Button button, Color normal, Color hover, Color pressed)
    {
        var colors = button.colors;
        colors.normalColor = normal; colors.highlightedColor = hover; colors.selectedColor = hover;
        colors.pressedColor = pressed; colors.disabledColor = normal * .6f; colors.colorMultiplier = 1; colors.fadeDuration = .06f;
        button.colors = colors;
    }
    // 상자 없는 글자 버튼. 마우스를 올리거나 포커스되면 옅은 흰 띠가 깔린다.
    private static UnityEngine.UI.Button Button(Transform parent, string name, string text, float x, float y, float w, float h, float size, out TMP_Text label)
    {
        var hit = Box(parent, name, Color.white, x, y, w, h);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        label = Label(hit.transform, "Label", text, 4, 0, w - 8, h, size, TextColor);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }
    private static UnityEngine.UI.Button TextButton(Transform parent, string name, string text, float x, float y, float w, float h)
    {
        var hit = Box(parent, name, Color.white, x, y, w, h);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        Label(hit.transform, "Label", text, 16, 0, w - 20, h, 44, TextColor);
        return button;
    }
    // 카테고리: 현재 탭은 앞에 '>'가 붙는다(marker). 글자 색은 SettingsMenu.ShowTab이 바꾼다.
    private static UnityEngine.UI.Button Tab(Transform parent, string name, string text, float y, out GameObject marker)
    {
        var hit = Box(parent, name, Color.white, 36, y, SideW - 66, 80);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        var colors = button.colors; colors.selectedColor = colors.normalColor; button.colors = colors;
        var selected = Label(hit.transform, "Selected", ">", 14, 0, 40, 80, 44, TextColor);
        marker = selected.gameObject; marker.SetActive(false);
        Label(hit.transform, "Label", text, 62, 0, SideW - 140, 80, 55, TextColor);
        return button;
    }
    private static float RowY(int row) => FirstRow + row * RowStep;
    private static void Section(Transform page, string text)
    {
        Label(page, "SectionTitle", text, ContentX, 176, 900, 40, 33, TextColor);
    }
    private static void Row(Transform page, string name, string title, int row)
    {
        float y = RowY(row);
        Label(page, name + "Label", title, ContentX, y - 30, 500, 60, 44, TextColor);
    }
    // "<  value  >" 글자 선택기
    private static TMP_Text Selector(Transform page, string name, int row, string value, out UnityEngine.UI.Button previous, out UnityEngine.UI.Button next)
    {
        float y = RowY(row) - 30, w = ContentR - SelectorX;
        var area = Rect(page, name, SelectorX, y, w, 60);
        var text = Label(area, "Value", value, 70, 0, w - 140, 60, 44, TextColor);
        text.alignment = TextAlignmentOptions.Center;
        previous = Arrow(area, "Previous", "<", 0);
        next = Arrow(area, "Next", ">", w - 64);
        return text;
    }
    // 글자를 쳐 넣는 칸(밑줄 + 흐린 안내 글). Enter로 보낸다.
    private static TMP_InputField CodeField(Transform page, string name, int row)
    {
        float y = RowY(row) - 30, w = ContentR - SelectorX;
        var back = Box(page, name, new Color(1, 1, 1, .06f), SelectorX, y, w, 60);
        Box(back.transform, "Underline", Line, 0, 58, w, 2).raycastTarget = false;
        var area = Rect(back.transform, "TextArea", 18, 0, w - 36, 60);
        area.gameObject.AddComponent<RectMask2D>();
        var placeholder = Label(area, "Placeholder", "코드 입력 후 Enter", 0, 0, w - 36, 60, 33, Dim);
        var text = Label(area, "Text", "", 0, 0, w - 36, 60, 44, TextColor);
        var field = back.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = back; field.textViewport = area; field.textComponent = text; field.placeholder = placeholder;
        field.fontAsset = BlueCrtStyle.TmpFont; field.pointSize = text.fontSize;
        field.lineType = TMP_InputField.LineType.SingleLine; field.characterLimit = 24;
        field.caretColor = TextColor; field.customCaretColor = true; field.selectionColor = new Color(1, 1, 1, .25f);
        return field;
    }

    private static UnityEngine.UI.Button Arrow(Transform parent, string name, string glyph, float x)
    {
        var hit = Box(parent, name, Color.white, x, 0, 64, 60);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        var label = Label(hit.transform, "Label", glyph, 0, 0, 64, 60, 44, TextColor); label.alignment = TextAlignmentOptions.Center;
        return button;
    }
    private static UnityEngine.UI.Slider Slider(Transform page, string name, int row, out TMP_Text value)
    {
        float y = RowY(row) - 22; const float w = 340;
        var rect = Rect(page, name + "Slider", SelectorX, y, w, 44);
        var background = Box(rect, "Track", new Color(1, 1, 1, .28f), 0, 18, w, 8);
        var fillArea = Rect(rect, "FillArea", 8, 18, w - 16, 8);
        // Slider drives the anchors, so extra width/height would extend beyond the track.
        var fill = Box(fillArea, "Fill", TextColor, 0, 0, 0, 0);
        var handleArea = Rect(rect, "HandleArea", 8, 7, w - 16, 30); // Slider가 손잡이 세로 앵커를 0~1로 맞추므로 높이 = 이 영역 높이
        var handle = Box(handleArea, "Handle", Color.white, 0, 0, 16, 0);
        var handleRect = (RectTransform)handle.transform; handleRect.pivot = new Vector2(.5f, .5f);
        handleRect.anchorMin = new Vector2(0, .1f); handleRect.anchorMax = new Vector2(0, .9f);
        var slider = rect.gameObject.AddComponent<UnityEngine.UI.Slider>(); slider.fillRect = (RectTransform)fill.transform; slider.handleRect = handleRect; slider.targetGraphic = handle;
        var sc = slider.colors; sc.highlightedColor = sc.selectedColor = new Color(.75f, .85f, 1f); slider.colors = sc;
        slider.minValue = 0; slider.maxValue = 1; slider.value = 1;
        // Hit target includes the whole slider row, not just the thin track.
        var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        background.raycastTarget = fill.raycastTarget = false;
        value = Label(page, name + "Value", "100%", ContentR - 130, y - 10, 130, 64, 44, TextColor); value.alignment = TextAlignmentOptions.MidlineRight;
        return slider;
    }
}
