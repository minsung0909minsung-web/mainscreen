using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 메인 화면 '맵' 창(MapAtlasScreen): 지금까지 발견한 층 구조. 도감과 같은 파란 CRT 창이라 도감 설치 코드의 도구를 함께 쓴다.
// Tools > Main Menu > Install Map Atlas 로 다시 만들 수 있다(층 데이터는 Install Floor Map이 만든다).
public static partial class ItemCodexInstaller
{
    private const string AtlasName = "MapAtlasScreen";

    [MenuItem("Tools/Main Menu/Install Map Atlas")]
    public static void InstallAtlas()
    {
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            BuildAtlas(root, root.GetComponent<MainMenuScreen>());
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("MAP_ATLAS_INSTALLED");
    }

    // 설정창·도감과 같은 파란 CRT 창(그림자·흰 테두리·파란 화면·스캔라인·열릴 때 훑는 띠). screen은 화면 전체를 덮는 부모.
    internal static RectTransform CrtWindow(RectTransform screen, string name, float w, float h, string title, string subtitle, out SettingsCrtTransition fx)
    {
        fx = screen.gameObject.AddComponent<SettingsCrtTransition>();
        var overlay = Box(screen, "Overlay", new Color(0, 0, 0, .55f), 0, 0, 0, 0); Stretch(overlay.rectTransform);
        fx.overlay = overlay; fx.overlayAlpha = .55f;
        var line = Centered(screen, "CrtLine", w, 18);
        fx.line = line; fx.lineGroup = line.gameObject.AddComponent<CanvasGroup>(); fx.lineGroup.blocksRaycasts = false;
        var glow = Box(line, "Glow", new Color(.45f, .6f, 1f, .32f), 0, 0, 0, 0); Stretch(glow.rectTransform); glow.raycastTarget = false;
        var core = Box(line, "Core", new Color(.9f, .95f, 1f), 0, 0, 0, 0); core.raycastTarget = false;
        Stretch(core.rectTransform); core.rectTransform.offsetMin = new Vector2(0, 7); core.rectTransform.offsetMax = new Vector2(0, -7);
        line.gameObject.SetActive(false);
        var panel = Centered(screen, name, w, h);
        fx.panel = panel; fx.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        var shadow = Box(panel, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(16, -16); shadow.rectTransform.offsetMax = new Vector2(16, -16); shadow.raycastTarget = false;
        Box(panel, "Frame", new Color(.84f, .89f, 1f), 0, 0, 0, 0).rectTransform.Let(Stretch);
        Box(panel, "FrameInner", new Color(.03f, .06f, .32f), 0, 0, 0, 0).rectTransform.Let(r => Inset(r, 6));
        var crt = Rect(panel, "Screen", 0, 0, 0, 0); Inset(crt, Bezel);
        var crtImage = crt.gameObject.AddComponent<RawImage>(); crtImage.texture = BlueCrtStyle.ScreenTexture; crtImage.raycastTarget = false;
        Label(panel, "Title", title + "  >", 56, 18, w - 200, 90, 55, TextColor);
        Label(panel, "Subtitle", subtitle, 60, 96, 400, 30, 22, Dim);
        Box(panel, "HeaderLine", Line, 40, 134, w - 80, 2).raycastTarget = false;
        return panel;
    }

    // CRT 창 위에 마지막으로 스캔라인·훑는 띠를 얹는다(버튼보다 위, 입력은 통과)
    internal static void CrtFinish(RectTransform panel, SettingsCrtTransition fx, float w, float h)
    {
        var scan = Rect(panel, "Scanlines", 0, 0, 0, 0); Inset(scan, Bezel);
        var scanImage = scan.gameObject.AddComponent<RawImage>(); scanImage.raycastTarget = false;
        scanImage.texture = ScanlineTexture(); scanImage.uvRect = new UnityEngine.Rect(0, 0, 1, h / 4f); scanImage.color = new Color(1, 1, 1, .32f);
        var band = Box(panel, "ScanBand", new Color(.75f, .85f, 1f, .08f), 0, 0, w, 70);
        band.raycastTarget = false; band.rectTransform.pivot = new Vector2(0, .5f);
        fx.scanBand = band.rectTransform; band.gameObject.SetActive(false);
    }

    internal static UnityEngine.UI.Button CrtButton(Transform parent, string name, string text, float x, float y, float w, float h) =>
        TextButton(parent, name, text, x, y, w, h, 44, TextAlignmentOptions.Center);

    internal static TMP_Text CrtLabel(Transform parent, string name, string text, float x, float y, float w, float h, float size, bool dim) =>
        Label(parent, name, text, x, y, w, h, size, dim ? Dim : TextColor);

    internal static void BuildAtlas(GameObject root, MainMenuScreen menu)
    {
        var old = root.transform.Find(AtlasName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var floors = AssetDatabase.FindAssets("t:FloorLayout", new[] { "Assets/GameFolder/Data/Floors" }).Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<FloorLayout>).Where(f => f != null).OrderBy(f => f.floor).ThenBy(f => f.variant).ToArray();

        var screen = Rect(root.transform, AtlasName, 0, 0, 0, 0); Stretch(screen);
        var atlas = screen.gameObject.AddComponent<MapAtlasScreen>();
        atlas.floors = floors;
        var fx = screen.gameObject.AddComponent<SettingsCrtTransition>();
        atlas.transition = fx;
        var overlay = Box(screen, "Overlay", new Color(0, 0, 0, .45f), 0, 0, 0, 0); Stretch(overlay.rectTransform);
        fx.overlay = overlay; fx.overlayAlpha = .45f;
        var line = Centered(screen, "CrtLine", W, 18);
        fx.line = line; fx.lineGroup = line.gameObject.AddComponent<CanvasGroup>(); fx.lineGroup.blocksRaycasts = false;
        var glow = Box(line, "Glow", new Color(.45f, .6f, 1f, .32f), 0, 0, 0, 0); Stretch(glow.rectTransform); glow.raycastTarget = false;
        var core = Box(line, "Core", new Color(.9f, .95f, 1f), 0, 0, 0, 0); core.raycastTarget = false;
        Stretch(core.rectTransform); core.rectTransform.offsetMin = new Vector2(0, 7); core.rectTransform.offsetMax = new Vector2(0, -7);
        line.gameObject.SetActive(false);

        var panel = Centered(screen, "AtlasPanel", W, H);
        fx.panel = panel; fx.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        var shadow = Box(panel, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(16, -16); shadow.rectTransform.offsetMax = new Vector2(16, -16); shadow.raycastTarget = false;
        Box(panel, "Frame", new Color(.84f, .89f, 1f), 0, 0, 0, 0).rectTransform.Let(Stretch);
        Box(panel, "FrameInner", new Color(.03f, .06f, .32f), 0, 0, 0, 0).rectTransform.Let(r => Inset(r, 6));
        var crt = Rect(panel, "Screen", 0, 0, 0, 0); Inset(crt, Bezel);
        var crtImage = crt.gameObject.AddComponent<RawImage>(); crtImage.texture = BlueCrtStyle.ScreenTexture; crtImage.raycastTarget = false;

        Label(panel, "Title", "맵  >", 64, 18, 600, 96, 66, TextColor);
        Label(panel, "Subtitle", "FLOOR ARCHIVE", 68, 100, 400, 30, 22, Dim);
        atlas.countText = Label(panel, "Count", "", 980, 52, 440, 40, 22, Dim);
        atlas.countText.alignment = TextAlignmentOptions.MidlineRight;
        atlas.closeButton = TextButton(panel, "CloseButton", "X", 1460, 36, 80, 70, 44, TextAlignmentOptions.Center);
        Box(panel, "HeaderLine", Line, 40, HeaderH, W - 80, 2).raycastTarget = false;

        // 왼쪽: 층 목록(배치도마다 한 줄, 변형 5칸)
        int rows = floors.Select(f => f.floor).Distinct().Count(), per = FloorArtParser.VariantsPerFloor;
        atlas.floorButtons = new UnityEngine.UI.Button[floors.Length]; atlas.floorLabels = new TMP_Text[floors.Length]; atlas.floorFrames = new Graphic[floors.Length];
        for (int i = 0; i < floors.Length; i++)
        {
            int row = floors[i].floor - 1, col = floors[i].variant;
            if (col == 0) Label(panel, "Row" + (row + 1), $"배치도 {floors[i].floor}", 56, 168 + row * 118, 300, 30, 22, Dim);
            var b = TextButton(panel, "Floor_" + floors[i].id, "", 56 + col * 98, 200 + row * 118, 88, 70, 22, TextAlignmentOptions.Center);
            var back = Box(b.transform, "Back", new Color(.05f, .1f, .38f, .7f), 0, 0, 88, 70); back.raycastTarget = false; back.transform.SetAsFirstSibling();
            var edge = Outline(b.transform, "Edge", 2, new Color(.7f, .78f, 1f, .5f)); Stretch(edge.rectTransform);
            var sel = Outline(b.transform, "Selected", 4, TextColor); Stretch(sel.rectTransform); sel.rectTransform.offsetMin = new Vector2(-5, -5); sel.rectTransform.offsetMax = new Vector2(5, 5); sel.enabled = false;
            atlas.floorButtons[i] = b; atlas.floorLabels[i] = b.GetComponentInChildren<TMP_Text>(); atlas.floorFrames[i] = sel;
        }
        Box(panel, "Divider", Line, 580, HeaderH + 20, 2, FooterY - HeaderH - 40).raycastTarget = false;

        // 오른쪽: 고른 층
        atlas.floorTitle = Label(panel, "FloorTitle", "", 620, 160, 900, 56, 44, TextColor);
        atlas.floorInfo = Label(panel, "FloorInfo", "", 622, 216, 900, 34, 22, Dim);
        var box = Rect(panel, "MapBox", 620, 262, 920, 500);
        Box(box, "Back", new Color(0, .01f, .06f, .85f), 0, 0, 0, 0).rectTransform.Let(Stretch);
        var edge2 = Outline(box, "Edge", 2, new Color(.7f, .78f, 1f, .5f)); Stretch(edge2.rectTransform);
        box.gameObject.AddComponent<RectMask2D>();
        atlas.mapBox = box;
        var art = new GameObject("Map", typeof(RectTransform), typeof(CanvasRenderer), typeof(PixelArtGraphic)) { layer = 5 };
        var artRect = (RectTransform)art.transform; artRect.SetParent(box, false);
        artRect.anchorMin = artRect.anchorMax = artRect.pivot = new Vector2(.5f, .5f); artRect.anchoredPosition = Vector2.zero; artRect.sizeDelta = new Vector2(1460, 670);
        atlas.mapArt = art.GetComponent<PixelArtGraphic>(); atlas.mapArt.raycastTarget = false;
        atlas.spotLayer = Rect(artRect, "Spots", 0, 0, 0, 0); Stretch(atlas.spotLayer); atlas.spotLayer.pivot = new Vector2(.5f, .5f);
        atlas.labelLayer = Rect(artRect, "Labels", 0, 0, 0, 0); Stretch(atlas.labelLayer);
        var fog = new GameObject("Darkness", typeof(RectTransform), typeof(RawImage)) { layer = 5 };
        ((RectTransform)fog.transform).SetParent(artRect, false); Stretch((RectTransform)fog.transform);
        atlas.fogImage = fog.GetComponent<RawImage>(); atlas.fogImage.raycastTarget = false;
        atlas.emptyText = Label(panel, "Empty", "?", 620, 262, 920, 500, 88, Dim); atlas.emptyText.alignment = TextAlignmentOptions.Center;

        Box(panel, "FooterLine", Line, 40, FooterY, W - 80, 2).raycastTarget = false;
        Label(panel, "Hint", "들어가 본 층만 기록됩니다. 가 보지 않은 방은 어둠에 가려집니다.", 64, FooterY + 14, 1100, 74, 22, Dim);
        atlas.footerCloseButton = TextButton(panel, "FooterCloseButton", "닫기  >", 1250, FooterY + 14, 300, 74, 44, TextAlignmentOptions.Center);

        var scan = Rect(panel, "Scanlines", 0, 0, 0, 0); Inset(scan, Bezel);
        var scanImage = scan.gameObject.AddComponent<RawImage>(); scanImage.raycastTarget = false;
        scanImage.texture = ScanlineTexture(); scanImage.uvRect = new UnityEngine.Rect(0, 0, 1, H / 4f); scanImage.color = new Color(1, 1, 1, .32f);
        var band = Box(panel, "ScanBand", new Color(.75f, .85f, 1f, .08f), 0, 0, W, 70);
        band.raycastTarget = false; band.rectTransform.pivot = new Vector2(0, .5f);
        fx.scanBand = band.rectTransform; band.gameObject.SetActive(false);

        var quit = root.transform.Find("QuitConfirmScreen");
        if (quit != null) screen.SetSiblingIndex(quit.GetSiblingIndex());
        screen.gameObject.SetActive(false);
        menu.atlas = atlas;
        EditorUtility.SetDirty(menu);
    }
}
