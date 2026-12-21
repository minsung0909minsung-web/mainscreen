using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 층 배치도 화면(FloorMapScreen)을 MainMenuUI.prefab에 만든다. Tools > Main Menu > Install Floor Map
//  - 배치도 그림과 방/문/상자 데이터: Assets/GameFolder/FloorArt~의 SVG(Map-1~5.svg, Map-N-Rooms/*.svg)를 FloorArtParser가 읽는다.
//    그림을 바꾸려면 SVG를 바꾸고 이 메뉴를 다시 실행하면 된다.
public static class FloorMapInstaller
{
    private const string DataFolder = "Assets/GameFolder/Data/Floors";
    private const string ScreenName = "FloorMapScreen";
    private const string FramePath = "Assets/GameFolder/Textures/MapFrame.png"; // FloorArt~/Map-Frame.svg를 2배로 그린 것
    private const float FrameWidth = 1500, FrameHeight = 824;

    private static Texture2D FrameTexture()
    {
        if (AssetImporter.GetAtPath(FramePath) is TextureImporter importer &&
            (importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.wrapMode != TextureWrapMode.Clamp))
        {
            importer.mipmapEnabled = false; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(FramePath);
    }


    [MenuItem("Tools/Main Menu/Install Floor Map")]
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            Build(root, root.GetComponent<MainMenuScreen>());
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("FLOOR_MAP_INSTALLED");
    }

    // 층 데이터 에셋을 (다시) 만든다. 그림과 표가 바뀌었을 수 있으니 매번 덮어쓴다.
    public static FloorLayout[] CreateLayouts()
    {
        if (!AssetDatabase.IsValidFolder("Assets/GameFolder/Data")) AssetDatabase.CreateFolder("Assets/GameFolder", "Data");
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/GameFolder/Data", "Floors");
        var list = new List<FloorLayout>();
        // 그려진 배치도마다 변형 5개(원본 + 4) → 5장 x 5 = 25개 층. 출격할 때 그중 5개를 무작위로 골라 쓴다.
        for (int floor = 1; FloorArtParser.Exists(floor); floor++)
            for (int variant = 0; variant < FloorArtParser.VariantsPerFloor; variant++)
            {
                string path = variant == 0 ? $"{DataFolder}/Floor{floor}.asset" : $"{DataFolder}/Floor{floor}_{(char)('A' + variant)}.asset";
                var layout = AssetDatabase.LoadAssetAtPath<FloorLayout>(path);
                if (layout == null) { layout = ScriptableObject.CreateInstance<FloorLayout>(); AssetDatabase.CreateAsset(layout, path); }
                FloorArtParser.Fill(layout, floor, variant);
                EditorUtility.SetDirty(layout);
                list.Add(layout);
            }
        AssetDatabase.SaveAssets();
        return list.ToArray();
    }

    internal static void Build(GameObject root, MainMenuScreen menu)
    {
        var old = root.transform.Find(ScreenName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var screen = Rect(root.transform, ScreenName, 0, 0, 0, 0); Stretch(screen);
        var map = screen.gameObject.AddComponent<FloorMapScreen>();
        map.floors = CreateLayouts();
        // 상자에서 나오는 아이템: 도감의 아이템 중 조합으로만 만드는 것(조합 재료가 있는 것)은 뺀다
        map.itemPool = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/GameFolder/Data/Items" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).Select(AssetDatabase.LoadAssetAtPath<ItemData>)
            .Where(d => d != null && (d.recipe == null || d.recipe.Length == 0)).ToArray();

        // 배경(방 바깥)을 누르면 전체 보기로. 배치도 그림 바깥 색과 같은 남색.
        var backImage = screen.gameObject.AddComponent<Image>(); backImage.color = new Color(.004f, .008f, .02f); // 배치도 바깥은 어둠과 같은 색
        map.backdrop = screen.gameObject.AddComponent<Button>(); map.backdrop.transition = Selectable.Transition.None;
        var nav = map.backdrop.navigation; nav.mode = Navigation.Mode.None; map.backdrop.navigation = nav;

        // 테두리(1500x824, 화면에 맞게 통째로 크기가 바뀜). 안쪽 창(20, 20, 1460x670)에 배치도, 아래 띠에 얻은 아이템 칸 14개.
        var frame = Rect(screen, "Frame", 0, 0, FrameWidth, FrameHeight);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f); frame.anchoredPosition = Vector2.zero;
        map.frame = frame; map.frameSize = new Vector2(FrameWidth, FrameHeight);
        var area = Rect(frame, "Window", 20, 20, 1460, 670);
        area.gameObject.AddComponent<RectMask2D>();
        map.area = area;

        // 확대/이동되는 판: 배치도 그림(도형 메시) + 특수방 이름 + 방 칸 + 어둠 + 현재 위치 표시. 크기·위치는 FloorMapScreen이 정한다.
        var size = map.floors.Length > 0 ? map.floors[0].artSize : new Vector2(1460, 670);
        map.viewport = Rect(area, "Viewport", 0, 0, size.x, size.y);
        map.mapArt = Rect(map.viewport, "Map", 0, 0, size.x, size.y).gameObject.AddComponent<PixelArtGraphic>();
        map.mapArt.raycastTarget = false;
        if (map.floors.Length > 0) map.mapArt.SetArt(size, map.floors[0].art, map.floors[0].artColors);
        map.labelLayer = Rect(map.mapArt.transform, "Labels", 0, 0, 0, 0); Stretch(map.labelLayer);
        map.cellLayer = Rect(map.mapArt.transform, "Rooms", 0, 0, 0, 0); Stretch(map.cellLayer);
        // 가 보지 않은 곳의 어둠: 칸 단위 값을 흐리게 번진 작은 그림으로 그려 비네트처럼 가장자리가 부드럽다(그림 전체를 덮음)
        map.fogImage = Rect(map.mapArt.transform, "Darkness", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
        Stretch(map.fogImage.rectTransform); map.fogImage.raycastTarget = false; map.fogImage.color = Color.white;
        var marker = Rect(map.cellLayer, "Marker", 0, 0, 40, 40);
        var glow = marker.gameObject.AddComponent<MenuShape>(); glow.ellipse = true; glow.color = new Color(1f, .8f, .3f, .35f); glow.raycastTarget = false;
        var dot = Rect(marker, "Dot", 8, 8, 24, 24).gameObject.AddComponent<MenuShape>();
        dot.ellipse = true; dot.color = new Color(1f, .86f, .42f); dot.raycastTarget = false;
        var ring = Rect(marker, "Ring", 8, 8, 24, 24).gameObject.AddComponent<MenuShape>();
        ring.ellipse = true; ring.outlineWidth = 3; ring.color = new Color(.12f, .08f, .02f); ring.raycastTarget = false;
        map.marker = marker;

        // 왼쪽 위 층 표시(작은 파란 CRT 판)
        var badge = Rect(area, "FloorBadge", 18, 16, 236, 96);
        Panel(badge);
        map.floorBadge = Label(badge, "Floor", "1층", 22, 8, 200, 52, 44, BlueCrtStyle.Text);
        map.floorBadge.richText = true;
        map.floorBadgeSub = Label(badge, "Key", "열쇠 없음", 24, 58, 200, 30, 22, BlueCrtStyle.Dim);
        map.floorBadgeSub.richText = true;
        foreach (var g in badge.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;

        // 방문하기 창: 문 위에 뜨는 작은 파란 CRT 창(아래 가운데가 문을 가리킴)
        var popup = Rect(area, "InfoPopup", 0, 0, 460, 262);
        popup.pivot = new Vector2(.5f, 0);
        Panel(popup);
        map.popupTitle = Label(popup, "Title", "미탐색 구역", 26, 16, 408, 50, 33, BlueCrtStyle.Text);
        Box(popup, "Line", BlueCrtStyle.Line, 26, 68, 408, 2);
        map.popupBody = Label(popup, "Body", "", 26, 78, 408, 104, 22, BlueCrtStyle.Dim);
        map.popupBody.textWrappingMode = TextWrappingModes.Normal; map.popupBody.alignment = TextAlignmentOptions.TopLeft;
        map.popupButton = TextButton(popup, "ActionButton", "확인", 130, 186, 200, 60, out map.popupButtonLabel);
        BottomAnchor((RectTransform)map.popupButton.transform, 130, 18 + 60); // 창 높이가 글 길이에 따라 바뀌어도 아래쪽에 붙어 있게
        var pointer = Rect(popup, "Pointer", 216, 258, 28, 18).gameObject.AddComponent<MenuShape>();
        BottomAnchor(pointer.rectTransform, 216, 4);
        pointer.corners = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 0), new Vector2(.5f, 0) };
        pointer.color = new Color(.85f, .9f, 1f); pointer.raycastTarget = false;
        popup.gameObject.SetActive(false);
        map.popup = popup;

        // 방문하기: 창 없이 문 위에 뜨는 버튼 하나(꼬리가 문을 가리킴)
        var chip = Rect(area, "VisitChip", 0, 0, 196, 62);
        chip.pivot = new Vector2(.5f, 0);
        var chipShadow = Box(chip, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(chipShadow.rectTransform);
        chipShadow.rectTransform.offsetMin = new Vector2(6, -6); chipShadow.rectTransform.offsetMax = new Vector2(6, -6);
        var chipFrame = Box(chip, "Frame", new Color(.85f, .9f, 1f), 0, 0, 0, 0); Stretch(chipFrame.rectTransform);
        map.visitButton = TextButton(chip, "VisitButton", "방문하기", 4, 4, 188, 54, out _);
        var chipPointer = Rect(chip, "Pointer", 84, 60, 28, 16).gameObject.AddComponent<MenuShape>();
        BottomAnchor(chipPointer.rectTransform, 84, 4);
        chipPointer.corners = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 0), new Vector2(.5f, 0) };
        chipPointer.color = new Color(.85f, .9f, 1f); chipPointer.raycastTarget = false;
        chip.gameObject.SetActive(false);
        map.visitChip = chip;

        // 테두리 그림(창 부분은 투명): 배치도 위에 덮어 창 가장자리를 깔끔하게 자른다
        var frameArt = Rect(frame, "FrameArt", 0, 0, 0, 0); Stretch(frameArt);
        var frameImage = frameArt.gameObject.AddComponent<RawImage>(); frameImage.texture = FrameTexture(); frameImage.raycastTarget = false;

        // 얻은 아이템 칸: 마우스를 올리면 설명 창
        map.slotIcons = new Image[14];
        map.slotMissing = new TMP_Text[14];
        for (int i = 0; i < map.slotIcons.Length; i++)
        {
            var slot = Rect(frame, "ItemSlot" + (i + 1), 162 + 94 * i, 716, 75, 75);
            var hit = slot.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var handler = slot.gameObject.AddComponent<FloorItemSlot>(); handler.screen = map; handler.index = i;
            var icon = Rect(slot, "Icon", 6, 6, 63, 63).gameObject.AddComponent<Image>();
            icon.preserveAspect = true; icon.raycastTarget = false; icon.enabled = false;
            map.slotIcons[i] = icon;
            map.slotMissing[i] = Label(slot, "Missing", "?", 0, 0, 75, 75, 40, BlueCrtStyle.Dim);
            map.slotMissing[i].alignment = TextAlignmentOptions.Center; map.slotMissing[i].enabled = false;
        }
        map.itemCountLabel = Label(frame, "ItemCount", "", 84, 768, 50, 26, 20, new Color(.88f, .95f, .9f));
        map.itemCountLabel.alignment = TextAlignmentOptions.BottomRight;
        var tip = Rect(frame, "ItemTip", 0, 0, 520, 176);
        tip.pivot = new Vector2(.5f, 0);
        Panel(tip);
        foreach (var g in tip.GetComponentsInChildren<Graphic>()) g.raycastTarget = false; // 설명 창이 칸을 가려 깜빡이지 않게
        map.itemTipTitle = Label(tip, "Title", "", 24, 14, 472, 42, 28, BlueCrtStyle.Text);
        Box(tip, "Line", BlueCrtStyle.Line, 24, 58, 472, 2);
        map.itemTipBody = Label(tip, "Body", "", 24, 66, 472, 98, 22, BlueCrtStyle.Dim);
        map.itemTipBody.textWrappingMode = TextWrappingModes.Normal; map.itemTipBody.alignment = TextAlignmentOptions.TopLeft;
        tip.gameObject.SetActive(false);
        map.itemTip = tip;

        // 특수방 창: 들어가서야 방 이름과 할 일이 보인다. 화면을 어둡게 하고 가운데에(900x660).
        var specialRoot = Rect(screen, "SpecialWindow", 0, 0, 0, 0); Stretch(specialRoot);
        var specialDim = specialRoot.gameObject.AddComponent<Image>(); specialDim.color = new Color(0, 0, 0, .55f);
        var sw = Rect(specialRoot, "Window", 0, 0, 900, 660);
        sw.anchorMin = sw.anchorMax = sw.pivot = new Vector2(.5f, .5f); sw.anchoredPosition = Vector2.zero;
        Panel(sw);
        var sp = specialRoot.gameObject.AddComponent<SpecialRoomPanel>();
        sp.root = specialRoot.gameObject; sp.window = sw;
        sp.title = Label(sw, "Title", "", 40, 22, 820, 64, 42, BlueCrtStyle.Text);
        Box(sw, "Line", BlueCrtStyle.Line, 40, 92, 820, 2);
        sp.body = Label(sw, "Body", "", 40, 106, 820, 250, 22, BlueCrtStyle.Dim);
        sp.body.textWrappingMode = TextWrappingModes.Normal; sp.body.alignment = TextAlignmentOptions.TopLeft; sp.body.richText = true;
        sp.timer = Label(sw, "Timer", "10:00", 40, 330, 820, 120, 96, BlueCrtStyle.Text);
        sp.timer.alignment = TextAlignmentOptions.Center; sp.timer.gameObject.SetActive(false);
        // 합성방: 가진 아이템을 2줄 x 7칸으로 보여 주고 두 개를 고른다
        var grid = Rect(sw, "ItemGrid", 154, 360, 592, 162);
        sp.itemGrid = grid.gameObject;
        sp.itemButtons = new Button[14]; sp.itemIcons = new Image[14]; sp.itemMissing = new TMP_Text[14]; sp.itemSelected = new Graphic[14];
        for (int i = 0; i < 14; i++)
        {
            var cell = Rect(grid, "Item" + (i + 1), (i % 7) * 86, (i / 7) * 86, 76, 76);
            var bg = cell.gameObject.AddComponent<Image>(); bg.color = new Color(.08f, .14f, .4f, .9f);
            var b = cell.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
            var c = b.colors; c.normalColor = new Color(.7f, .75f, .9f); c.highlightedColor = c.selectedColor = Color.white; c.pressedColor = new Color(.5f, .55f, .7f); b.colors = c;
            var icon = Rect(cell, "Icon", 8, 8, 60, 60).gameObject.AddComponent<Image>(); icon.preserveAspect = true; icon.raycastTarget = false;
            var missing = Label(cell, "Missing", "?", 0, 0, 76, 76, 36, BlueCrtStyle.Dim); missing.alignment = TextAlignmentOptions.Center;
            var sel = Rect(cell, "Selected", -4, -4, 84, 84).gameObject.AddComponent<MenuShape>(); sel.outlineWidth = 4; sel.raycastTarget = false; sel.enabled = false;
            sp.itemButtons[i] = b; sp.itemIcons[i] = icon; sp.itemMissing[i] = missing; sp.itemSelected[i] = sel;
        }
        grid.gameObject.SetActive(false);
        sp.options = new Button[4]; sp.optionLabels = new TMP_Text[4];
        for (int i = 0; i < 4; i++) sp.options[i] = TextButton(sw, "Option" + (i + 1), "", 49 + i * 204, 470, 190, 70, out sp.optionLabels[i]);
        sp.closeButton = TextButton(sw, "CloseButton", "나가기", 300, 566, 300, 64, out sp.closeLabel);
        specialRoot.gameObject.SetActive(false);
        map.special = sp;
        // 자동 조합: 조합 재료가 있는 아이템(펭귄 3종 등)
        map.battleSettings = AssetDatabase.LoadAssetAtPath<BattleSystem.BattleSettings>("Assets/Battle/Data/BattleSettings.asset");
        if (map.battleSettings == null) Debug.LogWarning("전투 설정(Assets/Battle/Data/BattleSettings.asset)이 없어 전투방은 그냥 통과합니다.");
        map.recipes = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/GameFolder/Data/Items" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).Select(AssetDatabase.LoadAssetAtPath<ItemData>)
            .Where(d => d != null && d.recipe != null && d.recipe.Length > 0).ToArray();
        map.roster = AssetDatabase.FindAssets("t:CharacterData", new[] { "Assets/GameFolder/Data/Characters" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).Select(AssetDatabase.LoadAssetAtPath<CharacterData>).Where(c => c != null).ToArray();

        // 일시 정지 창(Esc): 화면을 어둡게 하고 가운데에 버튼
        // 설정창·도감과 같은 파란 CRT 창(흰 테두리, 스캔라인, 열릴 때 화면이 켜지는 효과)
        var pause = Rect(screen, "PauseWindow", 0, 0, 0, 0); Stretch(pause);
        const float PW = 1000, PH = 820;
        var window = ItemCodexInstaller.CrtWindow(pause, "Window", PW, PH, "일시 정지", "PAUSED", out var pauseFx);
        map.pauseTransition = pauseFx;
        map.pauseInfo = ItemCodexInstaller.CrtLabel(window, "Info", "", 64, 156, PW - 128, 190, 22, true); // 층·열쇠·아이템 + 대원 체력·능력치
        map.pauseInfo.textWrappingMode = TextWrappingModes.Normal; map.pauseInfo.alignment = TextAlignmentOptions.TopLeft;
        Box(window, "MenuLine", BlueCrtStyle.Line, 40, 356, PW - 80, 2);
        map.resumeButton = ItemCodexInstaller.CrtButton(window, "ResumeButton", "계속하기  >", 300, 380, 400, 78);
        map.codexButton = ItemCodexInstaller.CrtButton(window, "CodexButton", "도감  >", 300, 466, 400, 78);
        map.settingsButton = ItemCodexInstaller.CrtButton(window, "SettingsButton", "설정  >", 300, 552, 400, 78);
        map.mainMenuButton = ItemCodexInstaller.CrtButton(window, "MainMenuButton", "메인으로  >", 300, 638, 400, 78);
        Box(window, "FooterLine", BlueCrtStyle.Line, 40, PH - 100, PW - 80, 2);
        ItemCodexInstaller.CrtLabel(window, "Hint", "Esc: 계속하기", 64, PH - 88, 600, 70, 22, true);
        ItemCodexInstaller.CrtFinish(window, pauseFx, PW, PH);
        pause.gameObject.SetActive(false);

        // 전투 개시 창: 전투방에 들어가면 잠깐 뜨고, 화면이 검게 바뀌며 전투로 넘어간다
        var intro = Rect(screen, "BattleIntro", 0, 0, 0, 0); Stretch(intro);
        const float IW = 900, IH = 420;
        var introWindow = ItemCodexInstaller.CrtWindow(intro, "Window", IW, IH, "전투 개시", "HOSTILE CONTACT", out var introFx);
        var introBody = ItemCodexInstaller.CrtLabel(introWindow, "Body", "적의 반응이 감지되었습니다.\n대원들이 전투 태세에 들어갑니다.", 0, 170, IW, 150, 33, false);
        introBody.alignment = TextAlignmentOptions.Center; introBody.textWrappingMode = TextWrappingModes.Normal;
        ItemCodexInstaller.CrtLabel(introWindow, "Blink", "■ ENGAGING ...", 0, IH - 90, IW, 50, 22, true).alignment = TextAlignmentOptions.Center;
        ItemCodexInstaller.CrtFinish(introWindow, introFx, IW, IH);
        intro.gameObject.SetActive(false);
        map.battleIntro = intro.gameObject;
        map.battleIntroTransition = introFx;
        map.battleIntroBody = introBody;
        const string bgmPath = "Assets/Battle/Art/Audio/BattleBgm.wav";
        if (AssetImporter.GetAtPath(bgmPath) is AudioImporter bgmImporter)
        {
            var bs = bgmImporter.defaultSampleSettings;
            if (bs.loadType != AudioClipLoadType.Streaming) { bs.loadType = AudioClipLoadType.Streaming; bs.compressionFormat = AudioCompressionFormat.Vorbis; bs.quality = .6f; bgmImporter.defaultSampleSettings = bs; bgmImporter.SaveAndReimport(); }
        }
        map.battleMusic = AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath);
        map.pauseWindow = pause.gameObject;

        screen.gameObject.SetActive(false);
        var quit = root.transform.Find("QuitConfirmScreen");
        if (quit != null) screen.SetSiblingIndex(quit.GetSiblingIndex());
        menu.floorMap = map;
        EditorUtility.SetDirty(menu);
    }

    // 설정창과 같은 구성: 그림자 + 밝은 테두리 + 파란 화면
    private static void Panel(RectTransform panel)
    {
        var shadow = Box(panel, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(10, -10); shadow.rectTransform.offsetMax = new Vector2(10, -10);
        var frame = Box(panel, "Frame", new Color(.85f, .9f, 1f), 0, 0, 0, 0); Stretch(frame.rectTransform); frame.raycastTarget = true;
        var screen = Rect(panel, "Screen", 0, 0, 0, 0); Stretch(screen);
        screen.offsetMin = new Vector2(5, 5); screen.offsetMax = new Vector2(-5, -5);
        var image = screen.gameObject.AddComponent<RawImage>(); image.texture = BlueCrtStyle.ScreenTexture; image.raycastTarget = false;
    }

    private static Button TextButton(Transform parent, string name, string text, float x, float y, float w, float h, out TMP_Text label)
    {
        var rect = Rect(parent, name, x, y, w, h);
        var image = rect.gameObject.AddComponent<Image>(); image.color = new Color(.16f, .3f, .78f);
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(.55f, .6f, .75f); colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.4f, .45f, .6f); colors.fadeDuration = .06f;
        button.colors = colors;
        var edge = Rect(rect, "Edge", 0, 0, 0, 0); Stretch(edge);
        var outline = edge.gameObject.AddComponent<MenuShape>(); outline.outlineWidth = 2; outline.color = new Color(.8f, .87f, 1f, .7f); outline.raycastTarget = false;
        label = Label(rect, "Label", text, 0, 0, w, h, 33, BlueCrtStyle.Text);
        Stretch((RectTransform)label.transform);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
    {
        var rect = Rect(parent, name, x, y, w, h); var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = BlueCrtStyle.TmpFont;
        label.text = text; label.fontSize = BlueCrtStyle.Snap(size); label.color = color; label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; return label;
    }

    private static Image Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    // 왼쪽 아래 기준으로 붙인다(pivot은 왼쪽 위 그대로). y = 아래 가장자리에서 rect 윗변까지의 높이.
    private static void BottomAnchor(RectTransform rect, float x, float y) { rect.anchorMin = rect.anchorMax = Vector2.zero; rect.anchoredPosition = new Vector2(x, y); }

    private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; rect.pivot = new Vector2(0, 1); }
}
