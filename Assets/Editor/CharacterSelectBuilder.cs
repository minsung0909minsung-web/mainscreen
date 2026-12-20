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

    // 폐허가 된 실험실 테마: 금 간 콘크리트 위의 낡은 패널, 핏빛 강조색, 번진 얼룩(RuinedLabArt)
    private static readonly Color Background = new Color(.05f, .048f, .046f), CardIdle = new Color(.075f, .072f, .068f, .84f);
    private static readonly Color CardActive = new Color(.3f, .045f, .04f, .88f);
    private static readonly Color Inset = new Color(.035f, .033f, .031f, .88f), LineColor = new Color(.34f, .32f, .3f, .85f);
    private static readonly Color FrameIdle = new Color(.4f, .38f, .35f), TabColor = new Color(.3f, .285f, .27f);
    private static readonly Color Accent = new Color(.66f, .08f, .065f), AccentDark = new Color(.3f, .035f, .03f);
    private static readonly Color TextLight = new Color(.88f, .86f, .81f), TextDim = new Color(.62f, .6f, .56f);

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
        var wall = L.Rect(screen, "ConcreteWall", 0, 0, 0, 0); L.Stretch(wall);
        var wallImage = wall.gameObject.AddComponent<RawImage>(); wallImage.raycastTarget = false;
        wallImage.texture = RuinedLabArt.Concrete; wallImage.color = new Color(.7f, .68f, .66f); wallImage.uvRect = new Rect(0, 0, 3f, 1.7f);
        var layout = L.Rect(screen, "Layout", 0, 0, 1920, 1080);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        // 벽에 번진 얼룩(패널 뒤)
        Stain(layout, 4, 300, 1000, 900, 0, .8f);
        Stain(layout, 3, 1050, 120, 420, 0, .7f);
        Stain(layout, 0, 1700, 960, 620, 30, .6f);

        var select = screen.gameObject.AddComponent<CharacterSelectScreen>();
        select.roster = LoadAll<CharacterData>(CharacterFolder);
        select.sectors = LoadAll<SectorData>(SectorFolder);
        select.partySize = 3;

        // 헤더
        L.Image(layout, "HeaderAccent", 30, 24, 12, 66, Accent);
        TextAt(layout, "Title", "대원 편성", 58, 12, 360, 90, 64, TextLight, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        TextAt(layout, "Subtitle", "출격할 대원을 선택하세요", 420, 22, 600, 70, 28, TextDim, TextAnchor.MiddleLeft);
        var counter = L.Poly(layout, "CountBadge", new[] { new Vector2(1700, 14), new Vector2(1890, 14), new Vector2(1890, 86), new Vector2(1670, 86) }, AccentDark);
        select.countText = Fill(counter.transform, "0 / 3", 54, Accent);
        select.countText.fontStyle = FontStyle.Bold;
        L.Image(layout, "HeaderLine", 30, 104, 1860, 3, LineColor);

        // 파티 카드 3장
        select.partyCards = new CharacterSelectScreen.PartyCard[select.partySize];
        for (int i = 0; i < select.partySize; i++) select.partyCards[i] = PartyCardAt(layout, i, 30 + i * 372, 130, 352, 600);

        // 로스터
        L.Image(layout, "RosterLine", 30, 752, 1096, 3, LineColor);
        select.rosterSlots = new CharacterSelectScreen.RosterSlot[RosterSlotCount];
        for (int i = 0; i < RosterSlotCount; i++) select.rosterSlots[i] = RosterSlotAt(layout, i, 34 + i * 137, 778, 122);

        // 섹터 패널
        SectorPanel(layout, select, 1150, 130, 740, 800);

        // 하단
        L.Image(layout, "FooterLine", 30, 948, 1240, 3, LineColor);
        menu.startBackButton = FlatButton(layout, "BackButton", "< 뒤로 (Esc)", 30, 978, 260, 76, 34);
        select.hintText = TextAt(layout, "Hint", "", 320, 978, 1040, 76, 28, TextDim, TextAnchor.MiddleLeft);
        var deploy = L.Poly(layout, "DeployButton", new[] { new Vector2(1440, 968), new Vector2(1890, 968), new Vector2(1890, 1064), new Vector2(1392, 1064) }, Accent);
        Fill(deploy.transform, "출격  >>", 60, TextLight).fontStyle = FontStyle.Bold;
        select.deployButton = L.AttachButton(deploy);
        var deployColors = select.deployButton.colors; deployColors.disabledColor = new Color(.38f, .38f, .38f); select.deployButton.colors = deployColors;

        // 패널 위로 번진 옅은 얼룩(클릭은 통과)
        Stain(layout, 3, 1760, 230, 300, 0, .55f);
        Stain(layout, 1, 250, 650, 260, 70, .45f);
        Stain(layout, 2, 900, 220, 220, 140, .4f);

        // 실행 중 색
        select.accent = Accent; select.frameIdle = FrameIdle; select.cardIdle = CardIdle; select.cardActive = CardActive;
        select.pipOff = new Color(.2f, .19f, .18f); select.lockedFrame = new Color(.2f, .12f, .11f); select.lockedText = new Color(.58f, .14f, .12f);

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
        Slab(rect, w, h, index * 7 + 1);

        L.Image(rect, "PortraitBack", 18, 62, w - 36, 296, Inset);
        card.portrait = L.Image(rect, "Portrait", 18, 62, w - 36, 296, Color.white);
        card.portrait.preserveAspect = true; card.portrait.enabled = false; CenterPivot(card.portrait.rectTransform);
        card.portraitPlaceholder = TextAt(rect, "PortraitPlaceholder", "빈 슬롯", 18, 62, w - 36, 296, 34, TextDim, TextAnchor.MiddleCenter);

        var details = L.Rect(rect, "Details", 0, 370, w, h - 370);
        card.details = details.gameObject;
        card.nameText = TextAt(details, "Name", "", 18, 0, w - 36, 56, 40, TextLight, TextAnchor.MiddleLeft);
        card.nameText.fontStyle = FontStyle.Bold;
        L.Image(details, "Divider1", 18, 58, w - 36, 2, LineColor);
        card.roleText = TextAt(details, "Role", "", 18, 64, w - 36, 48, 28, TextLight, TextAnchor.MiddleLeft);
        L.Image(details, "Divider2", 18, 116, w - 36, 2, LineColor);
        card.statsText = TextAt(details, "Stats", "", 18, 122, w - 36, 48, 24, TextLight, TextAnchor.MiddleLeft);
        card.descriptionText = TextAt(details, "Description", "", 18, 174, w - 36, 52, 20, TextDim, TextAnchor.UpperLeft);

        card.frame = Frame(rect, "Frame", 0, 0, w, h, 4, FrameIdle);
        var tab = L.Poly(rect, "NumberTab", new[] { new Vector2(0, 0), new Vector2(84, 0), new Vector2(58, 50), new Vector2(0, 50) }, TabColor);
        Fill(tab.transform, (index + 1).ToString(), 38, TextLight).fontStyle = FontStyle.Bold;
        var badge = L.Image(rect, "ActiveBadge", w - 132, 14, 116, 36, Accent);
        Fill(badge.transform, "선택 중", 22, TextLight);
        card.activeBadge = badge.gameObject;

        card.button = HitArea(rect, w, h); // 마지막 자식: 가장 위에서 클릭을 받는다
        return card;
    }

    private static CharacterSelectScreen.RosterSlot RosterSlotAt(Transform parent, int index, float x, float y, float size)
    {
        var rect = L.Rect(parent, $"RosterSlot{index + 1}", x, y, size, size);
        var slot = new CharacterSelectScreen.RosterSlot { root = rect.gameObject };
        rect.gameObject.AddComponent<Image>().color = Inset;
        slot.portrait = L.Image(rect, "Portrait", 6, 6, size - 12, size - 12, Color.white);
        slot.portrait.preserveAspect = true; slot.portrait.enabled = false; CenterPivot(slot.portrait.rectTransform);
        slot.placeholder = TextAt(rect, "Placeholder", "", 6, 6, size - 12, size - 12, 18, TextLight, TextAnchor.MiddleCenter);
        slot.frame = Frame(rect, "Frame", 0, 0, size, size, 4, FrameIdle);
        slot.checkMark = L.Poly(rect, "CheckMark", new[] { new Vector2(size - 46, size), new Vector2(size, size - 46), new Vector2(size, size) }, Accent).gameObject;
        slot.checkMark.SetActive(false);
        slot.button = HitArea(rect, size, size);
        return slot;
    }

    private static void SectorPanel(Transform parent, CharacterSelectScreen select, float x, float y, float w, float h)
    {
        var panel = L.Rect(parent, "SectorPanel", x, y, w, h);
        panel.gameObject.AddComponent<Image>().color = CardIdle;
        Slab(panel, w, h, 99);
        Frame(panel, "Frame", 0, 0, w, h, 3, FrameIdle);
        select.sectorNameText = TextAt(panel, "SectorName", "", 28, 8, w - 56, 72, 42, TextLight, TextAnchor.MiddleLeft);
        select.sectorNameText.fontStyle = FontStyle.Bold;
        L.Image(panel, "TitleLine", 0, 80, w, 3, LineColor);

        L.Image(panel, "PreviewBack", 14, 96, w - 28, 440, Inset);
        select.sectorImage = L.Image(panel, "Preview", 14, 96, w - 28, 440, Color.white);
        select.sectorImage.preserveAspect = true; select.sectorImage.enabled = false;
        select.sectorPlaceholder = TextAt(panel, "PreviewPlaceholder", "섹터 이미지", 14, 96, w - 28, 440, 40, TextDim, TextAnchor.MiddleCenter);

        select.prevSectorButton = FlatButton(panel, "PrevSectorButton", "<", 28, 556, 90, 62, 40);
        select.nextSectorButton = FlatButton(panel, "NextSectorButton", ">", w - 118, 556, 90, 62, 40);
        TextAt(panel, "ThreatLabel", "위협 등급", 150, 556, 210, 62, 30, TextLight, TextAnchor.MiddleRight);
        select.threatPips = new Graphic[5];
        for (int i = 0; i < 5; i++) select.threatPips[i] = L.Image(panel, "ThreatPip" + (i + 1), 380 + i * 46, 570, 34, 34, FrameIdle);

        L.Image(panel, "InfoLine", 28, 636, w - 56, 2, LineColor);
        select.areaText = InfoRow(panel, "Area", "지역", 652, w);
        select.objectiveText = InfoRow(panel, "Objective", "목표", 700, w);
        select.riskText = InfoRow(panel, "Risk", "위험", 748, w);
    }

    private static Text InfoRow(Transform panel, string name, string label, float y, float w)
    {
        TextAt(panel, name + "Label", label, 40, y, 120, 44, 28, TextLight, TextAnchor.MiddleLeft);
        L.Image(panel, name + "Separator", 170, y + 10, 2, 24, LineColor);
        return TextAt(panel, name + "Value", "", 192, y, w - 220, 44, 24, TextLight, TextAnchor.MiddleLeft);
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
        colors.highlightedColor = colors.selectedColor = new Color(1, 1, 1, .07f);
        colors.pressedColor = new Color(1, 1, 1, .14f);
        colors.disabledColor = new Color(0, 0, 0, .35f);
        colors.fadeDuration = .08f;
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
        colors.normalColor = new Color(.14f, .145f, .15f);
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
        shape.wear = .5f; shape.wearSeed = (parent.name + name).GetHashCode(); // 군데군데 벗겨진 테두리
        return shape;
    }

    // preserveAspect 그림은 피벗 쪽으로 붙으므로, 칸 가운데에 오도록 피벗을 가운데로 옮긴다(위치는 그대로)
    private static void CenterPivot(RectTransform rect)
    {
        var size = rect.sizeDelta;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition += new Vector2(size.x * .5f, -size.y * .5f);
    }

    // 패널에 콘크리트 질감을 한 겹(패널마다 다른 부분)
    private static RawImage Slab(Transform parent, float w, float h, int seed)
    {
        var rect = L.Rect(parent, "Concrete", 0, 0, w, h);
        rect.SetSiblingIndex(0);
        var image = rect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
        image.texture = RuinedLabArt.Concrete; image.color = new Color(.5f, .48f, .46f, .42f);
        var r = new System.Random(seed);
        image.uvRect = new Rect((float)r.NextDouble(), (float)r.NextDouble(), w / 512f, h / 512f);
        return image;
    }

    // 얼룩 하나. (x, y)는 가운데 위치(1920x1080 기준), rotation은 도 단위.
    private static RawImage Stain(Transform parent, int variant, float x, float y, float size, float rotation, float alpha)
    {
        var rect = L.Rect(parent, "Stain" + (variant + 1), 0, 0, size, size);
        rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = new Vector2(x, -y);
        rect.localEulerAngles = new Vector3(0, 0, rotation);
        var image = rect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
        image.texture = RuinedLabArt.Stains[variant]; image.color = new Color(1, 1, 1, alpha);
        return image;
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
