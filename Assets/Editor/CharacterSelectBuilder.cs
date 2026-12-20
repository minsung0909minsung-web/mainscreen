using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using L = MainMenuLayoutBuilder;

// MainMenuUI.prefab의 StartGameScreen(캐릭터 선택창)을 만든다. MainMenuScreensBuilder.Build에서 호출된다.
// 좌표는 1920x1080 기준, 왼쪽 위 원점(y 아래로 증가)이다.
[InitializeOnLoad]
public static class CharacterSelectBuilder
{
    // 스크립트 컴파일 후, 프리팹에 캐릭터 선택창이 아직 없으면 자동으로 하위 화면을 다시 만든다.
    // (메뉴 Tools > Main Menu > Add or Rebuild Sub Screens 를 직접 실행하지 않아도 되게 함)
    static CharacterSelectBuilder()
    {
        EditorApplication.delayCall += AutoInstallIfMissing;
    }

    private static void AutoInstallIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AutoInstallIfMissing;
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(L.PrefabPath);
        if (prefab == null) return;
        var menu = prefab.GetComponent<MainMenuScreen>();
        if (menu == null || menu.characterSelect != null) return;
        Debug.Log("캐릭터 선택창이 프리팹에 없어 자동으로 생성합니다.");
        MainMenuScreensBuilder.Install();
    }

    public const string DataFolder = "Assets/GameFolder/Data";
    private const string CharacterFolder = DataFolder + "/Characters", SectorFolder = DataFolder + "/Sectors";
    private const int RosterSlotCount = 8;

    static readonly Color Background = CrewPalette.Back, CardIdle = CrewPalette.Card, CardActive = CrewPalette.Selected,
        Inset = CrewPalette.Back, LineColor = CrewPalette.Line, FrameIdle = CrewPalette.Edge, TabColor = CrewPalette.Line,
        Accent = CrewPalette.Signal, AccentDark = CrewPalette.Rust, TextLight = CrewPalette.Ink, TextDim = CrewPalette.Muted;

    [MenuItem("Tools/Main Menu/Rebuild Character Screens")]
    public static void InstallCharacterScreens()
    {
        var root = PrefabUtility.LoadPrefabContents(L.PrefabPath);
        try
        {
            var menu = root.GetComponent<MainMenuScreen>();
            var old = menu.startScreen;
            int index = old.transform.GetSiblingIndex();
            Object.DestroyImmediate(old);
            Build(root, menu);
            menu.startScreen.transform.SetSiblingIndex(index);
            CharacterArchiveInstaller.Build(root, menu);
            PrefabUtility.SaveAsPrefabAsset(root, L.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    [MenuItem("Tools/Character Select/Create Sample Data")]
    public static void CreateSampleDataMenu()
    {
        EnsureSampleData();
        Debug.Log("CHARACTER_SELECT_SAMPLE_DATA_READY");
    }

    internal static void Build(GameObject root, MainMenuScreen menu)
    {
        EnsureSampleData();

        var screen = L.Rect(root.transform, "StartGameScreen", 0, 0, 0, 0); L.Stretch(screen);
        screen.gameObject.AddComponent<Image>().color = Background; // 뒤쪽 클릭 차단 겸 배경
        var layout = L.Rect(screen, "Layout", 0, 0, 1920, 1080);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        var select = screen.gameObject.AddComponent<CharacterSelectScreen>();
        select.roster = LoadAll<CharacterData>(CharacterFolder);
        select.sectors = LoadAll<SectorData>(SectorFolder);
        select.partySize = 3;

        // 헤더
        L.Image(layout, "HeaderAccent", 30, 32, 8, 48, Accent);
        TextAt(layout, "Title", "대원 편성", 60, 16, 300, 80, 46, TextLight, TextAnchor.MiddleLeft);
        TextAt(layout, "Subtitle", "SQUAD SETUP", 328, 18, 420, 80, 24, TextDim, TextAnchor.MiddleLeft);
        TextAt(layout, "CountLabel", "편성 인원", 1460, 16, 260, 80, 24, TextDim, TextAnchor.MiddleRight);
        select.countText = TextAt(layout, "Count", "", 1730, 16, 160, 80, 40, CrewPalette.Mint, TextAnchor.MiddleRight);
        L.Image(layout, "HeaderLine", 30, 108, 1860, 2, LineColor);

        // 파티 카드 3장
        select.partyCards = new CharacterSelectScreen.PartyCard[select.partySize];
        for (int i = 0; i < select.partySize; i++) select.partyCards[i] = PartyCardAt(layout, i, 30 + i * 372, 130, 352, 600);

        // 로스터
        TextAt(layout, "RosterLabel", "대원 목록", 30, 744, 170, 52, 25, TextLight, TextAnchor.MiddleLeft);
        L.Image(layout, "RosterLine", 192, 770, 934, 2, LineColor);
        select.rosterSlots = new CharacterSelectScreen.RosterSlot[RosterSlotCount];
        bool wide = select.roster.Length <= 4;
        for (int i = 0; i < RosterSlotCount; i++)
        {
            float width = wide ? 259 : 123;
            var slot = RosterSlotAt(layout, i, 30 + i * (wide ? 279 : 139), 806, width, 118);
            select.rosterSlots[i] = slot;
            if (wide && i < select.roster.Length)
                slot.caption = TextAt(slot.root.transform, "Name", "", 114, 0, 137, 118, 26, TextLight, TextAnchor.MiddleCenter);
        }

        // 섹터 패널
        SectorPanel(layout, select, 1150, 130, 740, 800);

        // 하단
        L.Image(layout, "FooterLine", 30, 948, 1860, 2, LineColor);
        menu.startBackButton = FlatButton(layout, "BackButton", "<  뒤로", 30, 975, 200, 76, 28);
        select.hintText = TextAt(layout, "Hint", "", 262, 975, 1060, 76, 25, TextDim, TextAnchor.MiddleLeft);
        var deploy = L.Poly(layout, "DeployButton", new[] { new Vector2(1440, 968), new Vector2(1890, 968), new Vector2(1890, 1064), new Vector2(1392, 1064) }, Color.white);
        Fill(deploy.transform, "출격   >>", 44, TextLight);
        select.deployButton = L.AttachButton(deploy);
        var deployColors = select.deployButton.colors;
        deployColors.normalColor = new Color32(191,55,34,255);
        deployColors.selectedColor = deployColors.highlightedColor = new Color32(216,66,38,255);
        deployColors.pressedColor = AccentDark;
        deployColors.disabledColor = LineColor;
        deployColors.fadeDuration = 0;
        select.deployButton.colors = deployColors;

        // 실행 중 색
        select.accent = Accent; select.frameIdle = FrameIdle; select.cardIdle = CardIdle; select.cardActive = CardActive;
        select.pipOff = LineColor; select.lockedFrame = new Color(.2f, .12f, .11f); select.lockedText = Accent;

        menu.startScreen = screen.gameObject;
        menu.newGameButton = select.deployButton;
        menu.startStatusText = select.hintText;
        menu.characterSelect = select;
        screen.gameObject.SetActive(false);
    }

    private static CharacterSelectScreen.PartyCard PartyCardAt(Transform parent, int index, float x, float y, float w, float h)
    {
        var rect = L.Rect(parent, $"PartyCard{index + 1}", x, y, w, h);
        var card = new CharacterSelectScreen.PartyCard();
        card.background = rect.gameObject.AddComponent<Image>();
        card.background.color = CardIdle; card.background.raycastTarget = false;


        card.display = L.Rect(rect, "PortraitBack", 14, 60, w - 28, 300);
        card.display.gameObject.AddComponent<CrewDisplay>().raycastTarget = false;
        card.portrait = L.Image(rect, "Portrait", 22, 74, w - 44, 272, Color.white);
        card.portrait.preserveAspect = true; card.portrait.enabled = false; CenterPivot(card.portrait.rectTransform);
        card.portraitPlaceholder = TextAt(rect, "PortraitPlaceholder", "빈 슬롯", 18, 62, w - 36, 296, 26, TextDim, TextAnchor.MiddleCenter);

        var details = L.Rect(rect, "Details", 0, 370, w, h - 370);
        card.details = details.gameObject;
        card.nameText = TextAt(details, "Name", "", 18, 0, w - 36, 56, 36, TextLight, TextAnchor.MiddleLeft);


        card.roleText = TextAt(details, "Role", "", 18, 50, w - 36, 38, 23, TextDim, TextAnchor.MiddleLeft);
        L.Image(details, "Divider2", 18, 154, w - 36, 2, LineColor);
        card.statsText = TextAt(details, "Stats", "", 18, 163, w - 36, 50, 23, CrewPalette.Mint, TextAnchor.MiddleLeft);
        card.descriptionText = TextAt(details, "Description", "", 18, 93, w - 36, 56, 20, TextLight, TextAnchor.UpperLeft);

        card.frame = Frame(rect, "Frame", 0, 0, w, h, 2, FrameIdle);
        var tab = L.Poly(rect, "NumberTab", new[] { new Vector2(0, 0), new Vector2(84, 0), new Vector2(58, 50), new Vector2(0, 50) }, TabColor);
        Fill(tab.transform, (index + 1).ToString("00"), 28, TextLight).fontStyle = FontStyle.Bold;
        var badge = L.Image(rect, "ActiveBadge", w - 132, 12, 116, 36, AccentDark);
        Fill(badge.transform, "선택 중", 22, TextLight);
        card.activeBadge = badge.gameObject;

        card.button = HitArea(rect, w, h); // 마지막 자식: 가장 위에서 클릭을 받는다
        return card;
    }

    private static CharacterSelectScreen.RosterSlot RosterSlotAt(Transform parent, int index, float x, float y, float width, float size)
    {
        var rect = L.Rect(parent, $"RosterSlot{index + 1}", x, y, width, size);
        var slot = new CharacterSelectScreen.RosterSlot { root = rect.gameObject };
        rect.gameObject.AddComponent<Image>().color = CardIdle;
        slot.portrait = L.Image(rect, "Portrait", 6, 6, size - 12, size - 12, Color.white);
        slot.portrait.preserveAspect = true; slot.portrait.enabled = false; CenterPivot(slot.portrait.rectTransform);
        slot.placeholder = TextAt(rect, "Placeholder", "", 6, 6, size - 12, size - 12, 18, TextLight, TextAnchor.MiddleCenter);
        slot.frame = Frame(rect, "Frame", 0, 0, width, size, 2, FrameIdle);
        slot.checkMark = L.Poly(rect, "CheckMark", new[] { new Vector2(width - 26, size), new Vector2(width, size - 26), new Vector2(width, size) }, Accent).gameObject;
        slot.checkMark.SetActive(false);
        slot.button = HitArea(rect, width, size);
        return slot;
    }

    private static void SectorPanel(Transform parent, CharacterSelectScreen select, float x, float y, float w, float h)
    {
        var panel = L.Rect(parent, "SectorPanel", x, y, w, h);
        panel.gameObject.AddComponent<Image>().color = CardIdle;
        Frame(panel, "Frame", 0, 0, w, h, 2, FrameIdle);
        TextAt(panel, "Section", "작전 구역", 34, 20, 260, 60, 30, TextLight, TextAnchor.MiddleLeft);
        select.prevSectorButton = FlatButton(panel, "PrevSectorButton", "<", 464, 24, 58, 52, 30);
        select.sectorIndexText = TextAt(panel, "Index", "", 522, 24, 124, 52, 24, TextDim, TextAnchor.MiddleCenter);
        select.nextSectorButton = FlatButton(panel, "NextSectorButton", ">", 646, 24, 58, 52, 30);
        L.Image(panel, "TitleLine", 34, 98, w - 68, 2, LineColor);
        L.Image(panel, "SectorInset", 34, 128, w - 68, 186, Inset);
        L.Image(panel, "SectorMark", 34, 128, 6, 186, Accent);
        select.sectorImage = L.Image(panel, "Preview", 456, 132, 244, 178, Color.white);
        select.sectorImage.preserveAspect = true;
        select.sectorPlaceholder = TextAt(panel, "SectorCode", "", 68, 151, 370, 46, 29, CrewPalette.Mint, TextAnchor.MiddleLeft);
        select.sectorNameText = TextAt(panel, "SectorName", "", 66, 195, w - 132, 92, 58, TextLight, TextAnchor.MiddleLeft);
        select.areaText = InfoRow(panel, "Area", "지역", 348, w);
        select.objectiveText = InfoRow(panel, "Objective", "목표", 444, w);
        select.riskText = InfoRow(panel, "Risk", "위험", 540, w);
        TextAt(panel, "ThreatLabel", "위협 등급", 36, 646, 280, 62, 28, TextLight, TextAnchor.MiddleLeft);
        select.threatText = TextAt(panel, "ThreatValue", "", 384, 646, 320, 62, 30, Accent, TextAnchor.MiddleRight);
        select.threatPips = new Graphic[5];
        for (int i = 0; i < 5; i++)
            select.threatPips[i] = L.Image(panel, "ThreatPip" + i, 36 + i * 136, 726, 124, 18, FrameIdle);
    }

    private static Text InfoRow(Transform panel, string name, string label, float y, float w)
    {
        TextAt(panel, name + "Label", label, 36, y, 122, 54, 25, TextDim, TextAnchor.MiddleLeft);
        L.Image(panel, name + "Separator", 36, y + 74, w - 72, 2, LineColor);
        return TextAt(panel, name + "Value", "", 166, y, w - 202, 54, 28, TextLight, TextAnchor.MiddleLeft);
    }

    // 투명 클릭 영역. 기본은 완전 투명, 호버/누름 시 옅게 밝아지고 비활성 시 어두워진다.
    private static Button HitArea(RectTransform parent, float w, float h)
    {
        var image = L.Image(parent, "Hit", 0, 0, w, h, Color.white);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(1, 1, 1, 0);
        colors.highlightedColor = colors.selectedColor = new Color(.6f, 1, .9f, .045f);
        colors.pressedColor = new Color(1, 1, 1, .14f);
        colors.disabledColor = Color.clear;
        colors.fadeDuration = 0;
        button.colors = colors;
        return button;
    }

    private static Button FlatButton(Transform parent, string name, string label, float x, float y, float w, float h, int size)
    {
        var rect = L.Rect(parent, name, x, y, w, h);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white; // 실제 색은 ColorBlock이 정한다
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = CardIdle;
        colors.highlightedColor = colors.selectedColor = new Color(.32f, .1f, .1f);
        colors.pressedColor = new Color(.5f, .1f, .11f);
        colors.disabledColor = new Color(.1f, .1f, .1f, .6f);
        colors.fadeDuration = .08f;
        button.colors = colors;
        Frame(rect, "Frame", 0, 0, w, h, 3, FrameIdle);
        Fill(rect, label, size, TextLight);
        return button;
    }

    private static MenuShape Frame(Transform parent, string name, float x, float y, float w, float h, float width, Color color)
    {
        var shape = L.Rect(parent, name, x, y, w, h).gameObject.AddComponent<MenuShape>();
        shape.outlineWidth = width; shape.color = color; shape.raycastTarget = false;
        return shape;
    }

    // preserveAspect 그림은 피벗 쪽으로 붙으므로, 칸 가운데에 오도록 피벗을 가운데로 옮긴다(위치는 그대로)
    private static void CenterPivot(RectTransform rect)
    {
        var size = rect.sizeDelta;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition += new Vector2(size.x * .5f, -size.y * .5f);
    }

    private static Text TextAt(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color color, TextAnchor anchor)
    {
        var rect = L.Rect(parent, name, x, y, w, h);
        var label = Fill(rect, text, size, color);
        label.alignment = anchor;
        return label;
    }

    // 부모 영역을 꽉 채우는 라벨(MainMenuLayoutBuilder.Label의 12px 여백 제거)
    private static Text Fill(Transform parent, string text, int size, Color color)
    {
        var label = L.Label(parent, "Label", text, size, color);
        var rect = (RectTransform)label.transform;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    private static T[] LoadAll<T>(string folder) where T : Object
    {
        if (!AssetDatabase.IsValidFolder(folder)) return new T[0];
        var paths = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort(System.StringComparer.Ordinal); // 파일명 앞 번호(01_, 02_...) 순서 = 화면 순서
        var result = new T[paths.Count];
        for (int i = 0; i < paths.Count; i++) result[i] = AssetDatabase.LoadAssetAtPath<T>(paths[i]);
        return result;
    }

    // 데이터 폴더가 비어 있을 때만 샘플을 만든다. 직접 만든/수정한 에셋은 덮어쓰지 않는다.
    internal static void EnsureSampleData()
    {
        EnsureFolder(CharacterFolder);
        EnsureFolder(SectorFolder);
        if (AssetDatabase.FindAssets("t:CharacterData", new[] { CharacterFolder }).Length == 0)
        {
            Character(1, "SUBJECT-A17", "실험체", 120, 36, 18, "연구소 탈출 실험체. 높은 적응력.");
            Character(2, "OPS-KELL", "보안 요원", 140, 42, 32, "실험 보안 부대 출신.");
            Character(3, "TECH-MIRA", "사이버 기술자", 110, 28, 20, "강화 시술과 시스템 전문가.");
            Character(4, "DR-HALE", "연구원", 90, 22, 16, "격리 구역 설계에 참여한 연구원.");
            Character(5, "GHOST-04", "침투 요원", 100, 40, 14, "은신과 기습에 특화.");
            Character(6, "RED-VEX", "화염 전문가", 105, 38, 18, "광역 제압 담당.");
            Character(7, "DOC-OKAFOR", "의무관", 115, 20, 24, "현장 치료와 해독 담당.");
            Character(8, "WARD-9", "경비 대장", 150, 30, 36, "단단한 방어의 최전선.");
        }
        if (AssetDatabase.FindAssets("t:SectorData", new[] { SectorFolder }).Length == 0)
        {
            Sector(1, "SECTOR 07 — 격리 구역", 4, "지하 연구소 / 격리 동", "조사 / 실험 데이터 회수", "높은 변이율 / 활성 실험체");
            Sector(2, "SECTOR 03 — 물류 창고", 2, "지상 물류 구역", "보급품 확보", "경비 드론 순찰");
            Sector(3, "SECTOR 11 — 반응로", 5, "최하층 동력 시설", "반응로 정지", "방사능 / 고위험 개체");
        }
        AssetDatabase.SaveAssets();
    }

    private static void Character(int order, string name, string role, int hp, int atk, int def, string description)
    {
        var data = ScriptableObject.CreateInstance<CharacterData>();
        data.id = name.ToLowerInvariant(); data.displayName = name; data.role = role;
        data.maxHp = hp; data.attack = atk; data.defense = def; data.description = description;
        AssetDatabase.CreateAsset(data, $"{CharacterFolder}/{order:00}_{name}.asset");
    }

    private static void Sector(int order, string name, int threat, string area, string objective, string risk)
    {
        var data = ScriptableObject.CreateInstance<SectorData>();
        data.id = "sector_" + order; data.displayName = name; data.threatLevel = threat;
        data.area = area; data.objective = objective; data.risk = risk;
        AssetDatabase.CreateAsset(data, $"{SectorFolder}/{order:00}_{data.id}.asset");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
