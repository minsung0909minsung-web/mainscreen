using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 출격 후 보이는 층 배치도(화면 전체).
//  - 왼쪽 입구에서 시작. 가 보지 않은 곳은 비네트처럼 가장자리가 번지는 어둠에 가려 보이지 않는다.
//  - 방을 누르면 그 방이 화면을 채우도록 부드럽게 확대되고, 갈 수 있는 방이면 문 쪽에 '방문하기' 창이 뜬다.
//    갈 수 있는 방 = 다녀온 방, 또는 다녀온 방과 문으로 이어진 방(다녀온 방들을 거쳐 그 문으로 들어간다).
//  - 들어간 방의 상자(X 표시 네모)를 누르면 아이템이 하나 나온다(상자마다 한 번).
//  - 배경(방 바깥)을 누르면 다시 전체 보기로 돌아간다.
//  - 큰 원 = 계단. 열쇠로 다음 층에 올라간다. 현재는 3층까지 탐사할 수 있다.
//  - Esc: 가운데 일시 정지 창(계속하기 / 설정 / 메인으로). MainMenuScreen이 HandleEscape()를 부른다.
public class FloorMapScreen : MonoBehaviour
{
    public const int LastPlayableFloor = 3;
    [Tooltip("만들어 둔 모든 층(그려진 배치도 5장 x 변형 5 = 25개). 출격할 때 이 중 floorsPerRun개를 무작위 순서로 고른다.")]
    public FloorLayout[] floors = new FloorLayout[0];
    [Min(1)] public int floorsPerRun = 5;
    private readonly List<FloorLayout> run = new List<FloorLayout>();
    /// <summary>이번 판의 층 순서</summary>
    public IReadOnlyList<FloorLayout> RunFloors => run;
    public int RunLength => run.Count > 0 ? run.Count : Mathf.Min(floorsPerRun, floors.Length);
    private bool fusedThisRun; // 한 판에 조합은 한 번만
    [Tooltip("테두리 그림(1500x824). 화면에 맞게 통째로 크기가 바뀐다.")]
    public RectTransform frame;
    public Vector2 frameSize = new Vector2(1500, 824);
    [Tooltip("테두리 안 배치도 창. 확대/이동, 방문하기 버튼, 정보 창이 이 안에 있다.")]
    public RectTransform area;
    [Tooltip("확대/이동되는 판(왼쪽 위 기준). 안에 배치도 그림과 방 칸이 들어 있다.")]
    public RectTransform viewport;
    [Tooltip("배치도 그림. 도형(메시)이라 확대해도 흐려지지 않는다.")]
    public PixelArtGraphic mapArt;
    [Tooltip("특수방 이름 글자가 놓이는 곳(그림 위)")]
    public RectTransform labelLayer;
    public RectTransform cellLayer;
    [Tooltip("가 보지 않은 곳을 가리는 어둠(그림 전체를 덮는 작은 흐린 그림)")]
    public RawImage fogImage;
    [Tooltip("뒤질 곳(상자/책상/선반)에서 나올 수 있는 아이템")]
    public ItemData[] itemPool = new ItemData[0];
    [Header("특수방")]
    public SpecialRoomPanel special;
    [Tooltip("통신실에서 교대할 수 있는 대원 목록(해금된 대원만)")]
    public CharacterData[] roster = new CharacterData[0];
    [Tooltip("시간과 공간의 방에서 버텨야 하는 시간(초)")]
    public float timeRoomSeconds = 600f;
    [Header("자동 조합")]
    [Tooltip("조합 재료(recipe)가 있는 아이템들. 재료를 모두 가지면 자동으로 합쳐진다.")]
    public ItemData[] recipes = new ItemData[0];
    [Tooltip("아이템 등급 확률(커먼, 레어, 에픽, 레전더리)")]
    public float[] rarityWeights = { 70, 20, 10, 0 }; // 커먼·레어·에픽·레전더리
    [Tooltip("층마다 뒤질 곳 중 아이템이 숨어 있는 비율")]
    [Range(0, 1)] public float lootChance = .11f;
    public RectTransform marker;
    [Tooltip("방 바깥을 누르면 전체 보기로")]
    public Button backdrop;

    [Header("Popup (방문하기 창)")]
    public RectTransform popup;
    public TMP_Text popupTitle, popupBody;
    public Button popupButton;
    public TMP_Text popupButtonLabel;

    [Header("방문하기 버튼(문 위)")]
    public RectTransform visitChip;
    public Button visitButton;

    [Header("획득 아이템 칸(테두리 아래)")]
    public Image[] slotIcons = new Image[0];
    [Tooltip("slotIcons와 같은 순서. 그림이 없는 아이템이면 '?'")]
    public TMP_Text[] slotMissing = new TMP_Text[0];
    public TMP_Text itemCountLabel;
    public RectTransform itemTip;
    public TMP_Text itemTipTitle, itemTipBody;

    [Header("Pause (Esc)")]
    public GameObject pauseWindow;
    public TMP_Text pauseInfo;
    public Button resumeButton, settingsButton, mainMenuButton;
    [Tooltip("일시 정지 창이 열릴 때의 CRT 효과(설정창과 같음)")]
    public SettingsCrtTransition pauseTransition;
    [Tooltip("전투 설정(Assets/Battle/Data/BattleSettings). 비어 있으면 전투방은 그냥 통과한다.")]
    public BattleSystem.BattleSettings battleSettings;
    /// <summary>검증용: 전투 없이 전투방을 통과</summary>
    public static bool SkipBattles;
    [Tooltip("전투에 들어갈 때 뜨는 '전투 개시' CRT 창")]
    public GameObject battleIntro;
    public SettingsCrtTransition battleIntroTransition;
    public TMPro.TMP_Text battleIntroBody;
    [Tooltip("왼쪽 위 층 표시")]
    public TMPro.TMP_Text floorBadge, floorBadgeSub;
    [Tooltip("전투 BGM")]
    public AudioClip battleMusic;
    /// <summary>'전투 개시' 창이 떠 있는 동안</summary>
    public bool EnteringBattle { get; private set; }
    /// <summary>파란구슬 확률(검증 때 1로 바꿔 확인)</summary>
    public static float BlueOrbChance = .1f;
    [Tooltip("일시 정지 창의 도감 버튼")]
    public Button codexButton;
    public event System.Action CodexRequested;

    [Header("Colors")]
    [Range(0, 1)] public float darkness = 1f;
    [Tooltip("갈 수 있는 어두운 방에 마우스를 올렸을 때 남는 어둠")]
    [Range(0, 1)] public float hoverDarkness = .6f;
    public Color clearedHover = new Color(1f, 1f, 1f, .07f);
    public Color crateReady = new Color(1f, .85f, .45f, .2f);
    [Min(1)] public float zoomSpeed = 6f;

    public event Action BackRequested;

    private enum PopupMode { None, Visit, Info, Stairs }

    private readonly List<FloorRoomCell> cells = new List<FloorRoomCell>();
    private readonly HashSet<int> cleared = new HashSet<int>();
    private readonly List<Image> crates = new List<Image>();
    private readonly List<PixelArtGraphic> spotArt = new List<PixelArtGraphic>();
    private RectTransform propLayer;
    private readonly HashSet<int> opened = new HashSet<int>();
    private readonly HashSet<int> loot = new HashSet<int>();
    private readonly Dictionary<RectTransform, Vector2> pointerHomes = new Dictionary<RectTransform, Vector2>();
    private int visitRoom = -1, tipSlot = -1;
    private Vector2 visitPoint;
    private Texture2D fog;
    private float[] fogValues, fogBlur;
    private Color32[] fogPixels;
    private const int FogScale = 15; // 그림 15px = 어둠 1칸
    private int floorIndex, hovered = -1, popupRoom = -1;
    private PopupMode popupMode;
    private Vector2 popupPoint;
    private float popupBelow; // 위에 자리가 없어 아래로 뒤집을 때, 가리키는 점에서 아래로 띄울 거리(그림 픽셀)
    private float scale = 1, targetScale = 1;
    private Vector2 offset, targetOffset, lastSize;
    private bool wired;
    private GameObject endingScreen;
    private TMP_Text endingTitle;
    private Button creditsExitButton;
    private RectTransform creditsViewport;
    private TMP_Text creditsRoll;
    public string CreditsText => creditsRoll != null ? creditsRoll.text : "";

    // 크레딧 (팀 Prompt)
    public const string Credits =
        "<size=150%><b>Team Prompt</b></size>\n\n" +
        "<color=#8FD3FF>팀장</color>\n이하랑\n\n" +
        "<color=#8FD3FF>개발</color>\nUI  김민성\n전투  정현준\n\n" +
        "<color=#8FD3FF>디자인</color>\n캐릭터 모션 및 몬스터  김근호\n맵 디자인  지현민\n아이템  서한성, 배경준, 이주윤, 김근호\n\n" +
        "<color=#8FD3FF>사운드</color>\nBGM  김민성, 서한성\n효과음  서한성\n\n" +
        "<color=#8FD3FF>세부 효과</color>\n기획팀\n\n" +
        "<color=#8FD3FF>Special Thanks</color>\n담당 선생님  노도균 쌤\nChatGPT, Claude\n\n\n" +
        "플레이해 주셔서 감사합니다.";

    public int CurrentFloor => floorIndex + 1;
    public bool DevelopmentReached => CurrentFloor > LastPlayableFloor;
    public bool CreditsVisible => creditsExitButton != null && creditsExitButton.gameObject.activeInHierarchy;
    public FloorLayout Layout => DevelopmentReached ? null : run.Count > 0 ? run[Mathf.Clamp(floorIndex, 0, run.Count - 1)] : floors.Length > 0 ? floors[0] : null;
    public int CurrentRoom { get; private set; } = -1;
    public int FocusRoom { get; private set; } = -1;
    public int KeyRoom { get; private set; } = -1;
    public bool HasKey { get; private set; }
    public bool IsCleared(int room) => cleared.Contains(room);
    public bool IsCrateOpened(int crate) => opened.Contains(crate);
    public Button CrateButton(int crate) => crates[crate].GetComponent<Button>();
    // 방의 어둠(0 = 보임, 1 = 완전히 가려짐)
    public float FogAt(int room) => cleared.Contains(room) ? 0f : (room == hovered && CanTravel(room) ? hoverDarkness : darkness);
    public bool IsPaused => pauseWindow != null && pauseWindow.activeSelf;
    public bool SpecialOpen => special != null && special.IsOpen;
    /// <summary>일시 정지나 특수방 창이 떠 있어 배치도를 만질 수 없는 상태</summary>
    public bool IsBusy => DevelopmentReached || IsPaused || SpecialOpen || Fusing || EnteringBattle || BattleBridge.InBattle;
    /// <summary>조합 연출 중</summary>
    public bool Fusing { get; private set; }
    private FusionCinematic cinematic;
    public FusionCinematic Cinematic => cinematic;
    private readonly HashSet<int> usedRooms = new HashSet<int>();
    private readonly List<(TMP_Text text, int room)> labelTexts = new List<(TMP_Text, int)>();
    public bool IsRoomUsed(int room) => usedRooms.Contains(room);
    public bool IsLabelShown(int index) => index >= 0 && index < labelTexts.Count && labelTexts[index].text.enabled;
    public int LabelRoom(int index) => labelTexts[index].room;
    public int LabelCount => labelTexts.Count;
    public bool PopupVisible => popup != null && popup.gameObject.activeSelf;
    private VisitGlitch visitGlitch;
    public VisitGlitch VisitGlitchEffect => visitGlitch;
    public bool IsHackedRoom(int room) => Layout != null && room >= 0 && room < Layout.rooms.Length && SpecialRoomPanel.KindOf(Layout.rooms[room].name) == "해킹당함";
    public bool VisitVisible => visitChip != null && visitChip.gameObject.activeSelf;
    public int VisitTarget => VisitVisible ? visitRoom : -1;
    public bool HasLoot(int spot) => loot.Contains(spot);
    public int SpotShapeCount(int spot) => spot < spotArt.Count && spotArt[spot] != null ? spotArt[spot].ShapeCount : 0;
    public bool ItemTipVisible => itemTip != null && itemTip.gameObject.activeSelf;
    public bool IsZoomSettled => Mathf.Abs(scale - targetScale) < .01f && (offset - targetOffset).sqrMagnitude < 1f;
    public Selectable DefaultFocus => null;

    private void Awake() => Wire();

    private void Wire()
    {
        if (wired) return;
        wired = true;
        // 인게임 버튼은 메뉴의 '딸깍'(UiSounds) 대신 GameSfx로 각자 소리를 낸다
        if (backdrop != null) backdrop.onClick.AddListener(() => { if (IsBusy) return; if (FocusRoom >= 0) GameSfx.ZoomOut(); ZoomOut(); });
        if (popupButton != null) popupButton.onClick.AddListener(OnPopupButton);
        if (visitButton != null) visitButton.onClick.AddListener(() => Visit(visitRoom));
        if (resumeButton != null) resumeButton.onClick.AddListener(() => { GameSfx.Press(); SetPaused(false); });
        if (settingsButton != null) settingsButton.onClick.AddListener(() => { GameSfx.Press(); OpenSettings(); });
        if (codexButton != null) codexButton.onClick.AddListener(() => { GameSfx.Press(); CodexRequested?.Invoke(); });
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(() => { GameSfx.Press(); SetPaused(false); BackRequested?.Invoke(); });
    }

    // 새 게임: 1층 입구부터. order를 주면 그 층 순서로(검증용), 아니면 무작위로 고른다.
    public void Begin() => Begin(null);

    public void Begin(IList<FloorLayout> order)
    {
        Wire();
        floorIndex = 0;
        if (endingScreen != null) endingScreen.SetActive(false);
        if (order != null) { run.Clear(); run.AddRange(order); } else PickRunFloors();
        fusedThisRun = false;
        RunInventory.Clear();
        RunParty.Begin(RunSetup.Party);
        Fusing = false; if (cinematic != null) cinematic.gameObject.SetActive(false);
        if (special != null && special.root != null) special.root.SetActive(false);
        SetPaused(false);
        LoadFloor();
        RefreshItems();
    }

    // 이번 판의 층: 그려진 배치도마다 변형 하나씩 무작위로 골라 순서도 섞는다(같은 배치도가 두 번 나오지 않게).
    // 배치도 종류가 floorsPerRun보다 적으면 나머지는 남은 층에서 무작위로.
    public void PickRunFloors()
    {
        run.Clear();
        var byBase = new Dictionary<int, List<FloorLayout>>();
        foreach (var f in floors) if (f != null) { if (!byBase.TryGetValue(f.floor, out var list)) byBase[f.floor] = list = new List<FloorLayout>(); list.Add(f); }
        var bases = new List<int>(byBase.Keys);
        Shuffle(bases);
        foreach (int b in bases) { if (run.Count >= floorsPerRun) break; var v = byBase[b]; run.Add(v[UnityEngine.Random.Range(0, v.Count)]); }
        var rest = new List<FloorLayout>(); foreach (var f in floors) if (f != null && !run.Contains(f)) rest.Add(f);
        Shuffle(rest);
        for (int i = 0; run.Count < floorsPerRun && i < rest.Count; i++) run.Add(rest[i]);
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }

    private void LoadFloor()
    {
        var layout = Layout;
        if (layout == null) return;
        foreach (var cell in cells) if (cell != null) Destroy(cell.gameObject);
        cells.Clear();
        foreach (var crate in crates) if (crate != null) Destroy(crate.gameObject);
        crates.Clear();
        foreach (var art in spotArt) if (art != null) Destroy(art.gameObject);
        spotArt.Clear();
        opened.Clear();
        cleared.Clear();
        usedRooms.Clear();
        hovered = -1;
        HasKey = false;
        mapArt.SetArt(layout.artSize, layout.art, layout.artColors);
        BuildLabels(layout);
        for (int r = 0; r < layout.rows; r++)
            for (int c = 0; c < layout.columns; c++)
                cells.Add(MakeCell(layout, c, r));
        for (int i = 0; i < layout.crates.Length; i++) crates.Add(MakeCrate(layout, i));
        for (int i = 0; i < layout.spots.Length; i++) spotArt.Add(MakeSpotArt(layout, i));
        CurrentRoom = layout.StartRoom;
        cleared.Add(CurrentRoom);
        MapDiscovery.MarkRoom(Layout, CurrentRoom); // 메인 화면 '맵'에 이 층과 입구가 기록된다
        // 열쇠: 입구와 계단 방을 뺀 전투방 중 하나
        var candidates = new List<int>();
        for (int i = 0; i < layout.rooms.Length; i++)
            if (layout.rooms[i].kind == FloorRoomKind.Combat && !layout.rooms[i].hasStairs) candidates.Add(i);
        KeyRoom = candidates.Count > 0 ? candidates[UnityEngine.Random.Range(0, candidates.Count)] : -1;
        // 아이템이 숨은 곳: 뒤질 곳(사물함/캐비닛/선반 ...) 중 무작위로 lootChance만큼(적어도 2곳)
        loot.Clear();
        var spots = new List<int>();
        for (int i = 0; i < layout.crates.Length; i++) spots.Add(i);
        int want = Mathf.Min(spots.Count, Mathf.Max(2, Mathf.RoundToInt(spots.Count * lootChance)));
        while (loot.Count < want) { int k = UnityEngine.Random.Range(0, spots.Count); loot.Add(spots[k]); spots.RemoveAt(k); }
        HidePopup();
        MoveMarker();
        ZoomOut();
        scale = targetScale; offset = targetOffset; // 층이 바뀔 때는 바로 전체 보기
        Apply();
        Paint();
        RefreshBadge();
    }

    // 왼쪽 위 층 표시: 'N층 / 5'와 열쇠
    public void RefreshBadge()
    {
        if (floorBadge != null) floorBadge.text = $"{CurrentFloor}층 <size=60%><color=#a8bcee>/ {RunLength}</color></size>";
        if (floorBadgeSub != null) floorBadgeSub.text = HasKey ? "<color=#ffd27a>열쇠 획득</color>" : "열쇠 없음";
        RefreshGodButton();
    }

    // ---------- 갓 모드: 층 표시 아래 '층 넘기기' ----------
    public Button GodSkipButton { get; private set; }

    private void RefreshGodButton()
    {
        if (GodMode.Enabled && GodSkipButton == null && floorBadge != null) GodSkipButton = MakeGodButton();
        if (GodSkipButton != null) GodSkipButton.gameObject.SetActive(GodMode.Enabled && !DevelopmentReached);
    }

    private Button MakeGodButton()
    {
        var badge = floorBadge.transform.parent as RectTransform;
        var go = new GameObject("GodSkipButton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(badge.parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = badge.pivot;
        rt.anchorMin = badge.anchorMin; rt.anchorMax = badge.anchorMax;
        rt.sizeDelta = new Vector2(badge.sizeDelta.x, 52);
        rt.anchoredPosition = badge.anchoredPosition + new Vector2(0, -(badge.sizeDelta.y + 10));
        var img = go.GetComponent<Image>(); img.color = new Color(.32f, .06f, .1f, .92f);
        var button = go.GetComponent<Button>(); button.targetGraphic = img;
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.gameObject.layer = gameObject.layer;
        label.rectTransform.SetParent(rt, false);
        label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = floorBadge.font; label.fontSize = 24; label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, .85f, .55f); label.raycastTarget = false;
        label.text = "GOD · 층 넘기기 >";
        button.onClick.AddListener(GodSkipFloor);
        return button;
    }

    /// <summary>갓 모드: 열쇠·계단 없이 바로 다음 층으로(마지막 층이면 끝 화면)</summary>
    public void GodSkipFloor()
    {
        if (!GodMode.Enabled || IsBusy) return;
        HasKey = true;
        if (CurrentFloor == LastPlayableFloor) { GameSfx.Climb(); floorIndex++; ShowDevelopmentScreen(); RefreshGodButton(); return; }
        if (floorIndex + 1 >= RunLength) { GameSfx.Locked(); HasKey = false; RefreshBadge(); return; }
        GameSfx.Climb();
        floorIndex++;
        LoadFloor();
    }

    private FloorRoomCell MakeCell(FloorLayout layout, int c, int r)
    {
        var go = new GameObject("Cell_" + c + "_" + r, typeof(RectTransform), typeof(Image), typeof(Button), typeof(FloorRoomCell));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(cellLayer, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(layout.gridOrigin.x + c * layout.cellSize, -(layout.gridOrigin.y + r * layout.cellSize));
        rect.sizeDelta = Vector2.one * layout.cellSize;
        var cell = go.GetComponent<FloorRoomCell>();
        cell.screen = this;
        cell.room = layout.RoomAt(c, r);
        cell.image = go.GetComponent<Image>();
        cell.button = go.GetComponent<Button>();
        cell.button.transition = Selectable.Transition.None;
        var nav = cell.button.navigation; nav.mode = Navigation.Mode.None; cell.button.navigation = nav;
        int room = cell.room;
        cell.button.onClick.AddListener(() => Choose(room));
        return cell;
    }

    // 그림 위 글자: TMP라 확대해도 선명하다. 글꼴은 창 제목과 같은 것.
    private void BuildLabels(FloorLayout layout)
    {
        if (labelLayer == null) return;
        for (int i = labelLayer.childCount - 1; i >= 0; i--) Destroy(labelLayer.GetChild(i).gameObject);
        labelTexts.Clear();
        for (int i = 0; i < layout.labels.Length && i < layout.labelPoints.Length; i++)
        {
            var go = new GameObject("Label_" + layout.labels[i], typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(labelLayer, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(layout.labelPoints[i].x, -layout.labelPoints[i].y);
            rect.sizeDelta = new Vector2(240, 30);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = layout.labels[i];
            if (popupTitle != null) text.font = popupTitle.font;
            text.fontSize = 18; text.color = Color.white; text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.raycastTarget = false;
            // 특수방 이름은 들어가 보기 전에는 보이지 않는다(Paint에서 켠다)
            var p = layout.labelPoints[i];
            int col = Mathf.Clamp((int)((p.x - layout.gridOrigin.x) / layout.cellSize), 0, layout.columns - 1);
            int row = Mathf.Clamp((int)((p.y + 20 - layout.gridOrigin.y) / layout.cellSize), 0, layout.rows - 1);
            labelTexts.Add((text, layout.RoomAt(col, row)));
            text.enabled = false;
        }
    }

    // 뒤질 수 있는 가구 그림: 배치도 그림과 같은 크기·좌표의 도형 그림을 하나씩(뒤지면 '뒤진 뒤' 그림으로 바꾼다)
    private PixelArtGraphic MakeSpotArt(FloorLayout layout, int index)
    {
        if (propLayer == null)
        {
            propLayer = new GameObject("Props", typeof(RectTransform)).GetComponent<RectTransform>();
            propLayer.gameObject.layer = gameObject.layer;
            propLayer.SetParent(mapArt.transform, false);
            propLayer.anchorMin = Vector2.zero; propLayer.anchorMax = Vector2.one; propLayer.offsetMin = propLayer.offsetMax = Vector2.zero;
            propLayer.SetAsFirstSibling(); // 글자·방 칸·어둠보다 아래
        }
        var go = new GameObject("Spot_" + index, typeof(RectTransform), typeof(CanvasRenderer), typeof(PixelArtGraphic));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(propLayer, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = Vector2.zero;
        var art = go.GetComponent<PixelArtGraphic>();
        art.raycastTarget = false;
        var spot = layout.spots[index];
        art.SetArt(layout.artSize, spot.art, spot.colors);
        return art;
    }

    private Image MakeCrate(FloorLayout layout, int index)
    {
        var box = layout.crates[index];
        var go = new GameObject("Crate_" + index, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(cellLayer, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(box.x - 4, -(box.y - 4));
        rect.sizeDelta = box.size + new Vector2(8, 8);
        var button = go.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
        button.onClick.AddListener(() => OpenCrate(index));
        var image = go.GetComponent<Image>(); image.color = Color.clear;
        return image;
    }

    // ---------- 방 고르기 / 확대 ----------

    // 방을 눌렀을 때: 그 방으로 확대하고 알맞은 창을 띄운다
    public void Choose(int room)
    {
        if (Layout == null || IsBusy || !IsSelectable(room)) return; // 어둠 속, 지금 방과 문으로 이어지지 않은 방은 고를 수 없다
        if (room != FocusRoom) GameSfx.Select();
        if (room == CurrentRoom && Layout.rooms[room].hasStairs && !HasKey) GameSfx.Locked();
        Focus(room);
        ShowPopupFor(room);
    }

    public void Focus(int room)
    {
        FocusRoom = room;
        var b = Layout.RoomBounds(room);
        var size = ScreenSize;
        targetScale = Mathf.Min(size.x * .86f / b.width, size.y * .8f / b.height, 5f);
        targetOffset = OffsetFor(b.center, targetScale);
    }

    public void ZoomOut()
    {
        FocusRoom = -1;
        HidePopup();
        ZoomTarget();
    }

    private void ZoomTarget()
    {
        var size = ScreenSize;
        var map = MapSize;
        targetScale = Mathf.Min(size.x / map.x, size.y / map.y);
        targetOffset = OffsetFor(map / 2, targetScale);
    }

    private Vector2 ScreenSize => (area != null ? area : (RectTransform)transform).rect.size;
    private Vector2 MapSize => mapArt.rectTransform.sizeDelta;
    // 그림 좌표(위가 0) point가 화면 가운데에 오도록 하는 판 위치
    private Vector2 OffsetFor(Vector2 point, float s) => new Vector2(ScreenSize.x / 2 - s * point.x, -ScreenSize.y / 2 + s * point.y);
    // 그림 좌표 → 화면(이 오브젝트) 좌표(왼쪽 위 기준, 아래가 -)
    private Vector2 ToScreen(Vector2 point) => offset + new Vector2(point.x, -point.y) * scale;

    private void Apply()
    {
        viewport.localScale = new Vector3(scale, scale, 1);
        viewport.anchoredPosition = offset;
    }

    // ---------- 방문하기 창 ----------

    private void ShowPopupFor(int room)
    {
        var layout = Layout;
        if (room == CurrentRoom)
        {
            if (layout.rooms[room].kind == FloorRoomKind.Special && !usedRooms.Contains(room)) { HidePopup(); OpenSpecial(room); }
            else if (layout.rooms[room].hasStairs) ShowStairs(null);
            else HidePopup();
            return;
        }
        var path = TravelPath(room);
        if (path != null)
        {
            int from = path.Count > 1 ? path[path.Count - 2] : CurrentRoom;
            HidePopup();
            visitRoom = room; visitPoint = layout.doorPoints[layout.DoorIndex(from, room)];
            visitChip.gameObject.SetActive(true);
            PlaceAt(visitChip, visitPoint, 0);
        }
        else
        {
            Show(PopupMode.Info, room, layout.RoomBounds(room).center, RoomTitle(room), "어둠에 가려 가는 길을 알 수 없습니다.\n이어진 방을 먼저 다녀오세요.", null, false);
        }
    }

    private string RoomTitle(int room) => cleared.Contains(room) ? Layout.rooms[room].name : "미탐색 구역";

    private void ShowStairs(string prefix)
    {
        var layout = Layout;
        bool last = CurrentFloor >= RunLength && CurrentFloor != LastPlayableFloor;
        string state = HasKey ? (last ? "열쇠로 계단 문을 열 수 있습니다. 위는 아직 준비 중입니다." : "열쇠로 계단 문을 열 수 있습니다.") : "잠겨 있습니다. 이 층 어딘가에서 열쇠를 찾아야 합니다.";
        Show(PopupMode.Stairs, CurrentRoom, layout.stairsPoint, "계단",
            string.IsNullOrEmpty(prefix) ? state : prefix + "\n" + state, last ? "탈출" : (floorIndex + 2) + "층으로", HasKey);
    }

    private void Show(PopupMode mode, int room, Vector2 point, string title, string body, string button, bool interactable, float below = 0)
    {
        popupMode = mode; popupRoom = room; popupPoint = point; popupBelow = below;
        popupTitle.text = title;
        popupBody.text = body;
        popupButton.gameObject.SetActive(button != null);
        if (button != null) popupButtonLabel.text = button;
        popupButton.interactable = interactable;
        // 글 길이에 맞춰 창 높이를 줄인다(버튼과 꼬리는 창 아래쪽에 붙어 있다)
        var bodyRect = popupBody.rectTransform;
        float bodyHeight = Mathf.Max(26f, popupBody.GetPreferredValues(body ?? "", bodyRect.rect.width, 0).y);
        bodyRect.sizeDelta = new Vector2(bodyRect.sizeDelta.x, bodyHeight);
        popup.sizeDelta = new Vector2(popup.sizeDelta.x, 78 + bodyHeight + 22 + (button != null ? 80 : 0));
        visitRoom = -1;
        if (visitChip != null) visitChip.gameObject.SetActive(false);
        popup.gameObject.SetActive(true);
        PlacePopup();
    }

    private void HidePopup()
    {
        popupMode = PopupMode.None; popupRoom = -1;
        if (popup != null) popup.gameObject.SetActive(false);
        visitRoom = -1;
        if (visitChip != null) visitChip.gameObject.SetActive(false);
    }

    private void PlacePopup()
    {
        if (PopupVisible) PlaceAt(popup, popupPoint, popupBelow);
        if (VisitVisible) PlaceAt(visitChip, visitPoint, 0);
    }

    // box(아래 가운데 기준)를 그림 좌표 point 바로 위에 놓는다. 위에 자리가 없으면 아래로 뒤집어서(below만큼 더 내려)
    // 가리키는 것을 덮지 않게 하고, 꼬리(Pointer)도 위를 가리키게 뒤집는다.
    private void PlaceAt(RectTransform box, Vector2 point, float below)
    {
        var size = ScreenSize;
        var p = ToScreen(point) + new Vector2(0, 18);
        var half = box.rect.size;
        bool flip = p.y > -half.y - 12;
        if (flip) p = ToScreen(point) - new Vector2(0, below * scale + 18 + half.y);
        p.x = Mathf.Clamp(p.x, half.x / 2 + 12, size.x - half.x / 2 - 12);
        p.y = Mathf.Clamp(p.y, -size.y + 12, -half.y - 12);
        box.anchoredPosition = p;
        var pointer = box.Find("Pointer") as RectTransform;
        if (pointer == null) return;
        if (!pointerHomes.TryGetValue(pointer, out var home)) pointerHomes[pointer] = home = pointer.anchoredPosition;
        // 꼬리: 평소엔 창 아래에 붙어 아래를 가리키고, 뒤집히면 창 위에 붙어 위를 가리킨다
        pointer.anchorMin = pointer.anchorMax = new Vector2(0, flip ? 1 : 0);
        pointer.localScale = new Vector3(1, flip ? -1 : 1, 1);
        pointer.anchoredPosition = new Vector2(home.x, 4);
    }

    private void OnPopupButton()
    {
        switch (popupMode)
        {
            case PopupMode.Visit: Visit(popupRoom); break;
            case PopupMode.Stairs: Climb(); break;
        }
    }

    // ---------- 이동 / 계단 ----------

    // room까지 가는 길(room 포함, 지금 방 제외). 못 가면 null.
    // 다녀온 방은 다녀온 방들만 지나서 갈 수 있고, 처음 가는(어두운) 방은 지금 방과 문으로 바로 이어져 있어야 한다.
    public List<int> TravelPath(int room)
    {
        var layout = Layout;
        if (layout == null || room == CurrentRoom || room < 0 || room >= layout.rooms.Length) return null;
        if (!cleared.Contains(room)) return layout.Connected(CurrentRoom, room) ? new List<int> { room } : null;
        var prev = new Dictionary<int, int> { { CurrentRoom, -1 } };
        var queue = new Queue<int>(); queue.Enqueue(CurrentRoom);
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            if (u == room)
            {
                var path = new List<int>();
                for (int v = u; v != CurrentRoom; v = prev[v]) path.Insert(0, v);
                return path;
            }
            if (u != CurrentRoom && !cleared.Contains(u)) continue; // 가 보지 않은 방은 지나갈 수 없다
            for (int i = 0; i < layout.rooms.Length; i++)
                if (!prev.ContainsKey(i) && layout.Connected(u, i)) { prev[i] = u; queue.Enqueue(i); }
        }
        return null;
    }

    public bool CanTravel(int room) => TravelPath(room) != null;

    // 갈 수 있는 방에 들어간다. 성공하면 true.
    public bool Visit(int room)
    {
        var layout = Layout;
        if (layout == null || !CanTravel(room)) return false;
        CurrentRoom = room;
        bool first = cleared.Add(room);
        MapDiscovery.MarkRoom(layout, room);
        var info = layout.rooms[room];
        string message = info.kind switch
        {
            FloorRoomKind.Combat when first => "전투에서 승리했습니다.",
            FloorRoomKind.Combat => "이미 정리한 방입니다.",
            FloorRoomKind.Special => usedRooms.Contains(room) ? "이미 들른 방입니다." : "",
            _ => "입구로 돌아왔습니다.",
        };
        bool key = first && room == KeyRoom;
        bool fight = first && info.kind == FloorRoomKind.Combat && battleSettings != null && !SkipBattles;
        // 소리: 문이 열리고 → 두 걸음 → 방에 따라(처음 들어간 전투방 / 특수방 / 열쇠 / 잠긴 계단)
        GameSfx.DoorSlide();
        Later(.3f, GameSfx.Step); Later(.55f, GameSfx.Step);
        if (first && info.kind == FloorRoomKind.Combat) Later(.8f, GameSfx.Combat);
        if (first && info.kind == FloorRoomKind.Special) Later(.8f, GameSfx.Special);
        MoveMarker();
        Paint();
        Focus(room);
        if (fight)
        {
            // 처음 들어간 전투방: 문이 열리고 걸어 들어간 뒤 전투 화면으로. 돌아오면 결과를 보여 준다.
            // 처음 들어간 전투방: '전투 개시' CRT 창 → 화면이 검게 → 전투 씬이 다 뜨면 걷힌다
            HidePopup();
            int visitedRoom = room;
            EnteringBattle = true;
            Later(.9f, () =>
            {
                var boss = BossFor(visitedRoom);
                if (battleIntroBody != null)
                    battleIntroBody.text = boss != null ? $"강력한 반응이 감지되었습니다.\n<color=#ffb27a>{boss.displayName}</color>이(가) 길을 막고 있습니다." : "적의 반응이 감지되었습니다.\n대원들이 전투 태세에 들어갑니다.";
                if (battleIntro != null) { battleIntro.SetActive(true); if (battleIntroTransition != null) battleIntroTransition.PlayOpen(); GameSfx.PauseOpen(); }
                Later(battleIntro != null ? 1.6f : 0f, () =>
                {
                    bool started = false;
                    void Launch()
                    {
                        if (battleIntro != null) battleIntro.SetActive(false);
                        EnteringBattle = false;
                        BattleBridge.Music = battleMusic;
                        BattleBridge.Font = popupTitle != null ? popupTitle.font : null;
                        started = BattleBridge.Start(battleSettings, CurrentFloor, GetComponentInParent<Canvas>().rootCanvas, r => AfterBattle(visitedRoom, r), boss != null ? new[] { boss } : null);
                        if (!started) AfterRoom(visitedRoom, key, "전투를 열지 못해 그냥 지나갔습니다.");
                    }
                    if (!ScreenFade.Play(Launch, () => !started || BattleBridge.BattleReady, .7f, .15f, .7f)) Launch();
                });
            });
            return true;
        }
        AfterRoom(room, key, message);
        return true;
    }

    // 층 보스: 2층(거대 꽈리)·3층(용)의 계단 방 전투
    /// <summary>검증용: 다음 전투를 이 보스로</summary>
    public static BattleSystem.CharacterData ForceBoss;
    public BattleSystem.CharacterData BossFor(int room)
    {
        if (ForceBoss != null) return ForceBoss;
        var layout = Layout;
        if (battleSettings == null || layout == null || room < 0 || room >= layout.rooms.Length || !layout.rooms[room].hasStairs) return null;
        return CurrentFloor == 2 ? battleSettings.floor2Boss : CurrentFloor == 3 ? battleSettings.floor3Boss : null;
    }

    // 전투에서 돌아왔을 때
    private void AfterBattle(int room, BattleSystem.BattleResult result)
    {
        if (!result.IsVictory)
        {
            // 전멸 또는 포기: 이번 판은 끝. 잠깐 보여 주고 메인 화면으로
            GameSfx.Locked();
            if (BattleBridge.Forfeited) Show(PopupMode.Info, room, Layout.RoomBounds(room).center, "탐사 포기", "전투를 포기하고 후퇴했습니다.\n이번 탐사는 여기까지입니다.", null, false);
            else Show(PopupMode.Info, room, Layout.RoomBounds(room).center, "전멸", "대원들이 모두 쓰러졌습니다.\n이번 탐사는 여기까지입니다.", null, false);
            Later(3f, () => { if (gameObject.activeInHierarchy) BackRequested?.Invoke(); });
            return;
        }
        var boss = BossFor(room);
        string message = boss != null ? $"{boss.displayName}을(를) 쓰러뜨리고 승리했습니다! ({result.TurnCount}턴)" : $"전투에서 승리했습니다. ({result.TurnCount}턴)";
        // 파란구슬: 전투에서 이기면 10% 확률로 아이템 하나
        var blueOrb = System.Linq.Enumerable.FirstOrDefault(RunInventory.Items, i => i != null && i.id == "blue_orb");
        if (blueOrb != null && UnityEngine.Random.value < BlueOrbChance)
        {
            var bonus = RollItem();
            if (bonus != null) { RunInventory.Add(bonus); RefreshItems(); message += $"\n파란구슬: {bonus.displayName}을(를) 얻었다!"; int rarity = (int)bonus.rarity; Later(1.1f, () => GameSfx.ItemGet(rarity)); }
        }
        AfterRoom(room, room == KeyRoom, message);
    }

    // 방에 들어간 뒤(전투가 있으면 이긴 뒤) 안내 창·열쇠·계단
    private void AfterRoom(int room, bool key, string message)
    {
        var layout = Layout;
        var info = layout.rooms[room];
        if (key) { HasKey = true; message += "\n열쇠를 찾았습니다!"; GameSfx.Key(); RefreshBadge(); }
        if (info.hasStairs && !HasKey) Later(.2f, GameSfx.Locked);
        if (info.kind == FloorRoomKind.Special && !usedRooms.Contains(room)) { HidePopup(); OpenSpecial(room); return; }
        if (info.hasStairs) ShowStairs(message);
        else Show(PopupMode.Info, room, layout.RoomBounds(room).center, info.name, message, null, false);
    }

    public void Climb()
    {
        if (!CanClimb || IsBusy) return;
        if (CurrentFloor == LastPlayableFloor)
        {
            GameSfx.Climb();
            floorIndex++;
            ShowDevelopmentScreen();
            return;
        }
        if (floorIndex + 1 >= RunLength)
        {
            GameSfx.Locked();
            popupBody.text = "마지막 층입니다. 탈출은 아직 준비 중입니다.";
            return;
        }
        GameSfx.Climb();
        floorIndex++;
        LoadFloor();
    }

    // 검증용: 열쇠 없이 계단을 써 보려면 false
    public bool CanClimb => Layout != null && CurrentRoom >= 0 && Layout.rooms[CurrentRoom].hasStairs && HasKey;

    private void ShowDevelopmentScreen()
    {
        HidePopup();
        HideItemTip(-1);
        CurrentRoom = FocusRoom = KeyRoom = hovered = -1;
        HasKey = false;
        RefreshBadge();

        if (endingScreen == null)
        {
            endingScreen = new GameObject("DevelopmentAndCredits", typeof(RectTransform), typeof(Image));
            endingScreen.layer = gameObject.layer;
            var rect = (RectTransform)endingScreen.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            endingScreen.GetComponent<Image>().color = Color.black;

            var title = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            title.layer = gameObject.layer;
            endingTitle = title.GetComponent<TextMeshProUGUI>();
            endingTitle.rectTransform.SetParent(rect, false);
            endingTitle.rectTransform.sizeDelta = new Vector2(1000, 180);
            endingTitle.font = GameFont.Tmp;
            endingTitle.fontSize = 48;
            endingTitle.alignment = TextAlignmentOptions.Center;
            endingTitle.color = Color.white;
            endingTitle.raycastTarget = false;

            creditsExitButton = Instantiate(mainMenuButton, rect, false);
            creditsExitButton.name = "CreditsExitButton";
            var buttonRect = (RectTransform)creditsExitButton.transform;
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(.5f, .12f);
            buttonRect.pivot = new Vector2(.5f, .5f);
            buttonRect.anchoredPosition = Vector2.zero;
            creditsExitButton.onClick.RemoveAllListeners();
            creditsExitButton.onClick.AddListener(ExitCredits);
        }

        endingScreen.transform.SetAsLastSibling();
        creditsExitButton.gameObject.SetActive(false);
        if (creditsViewport != null) creditsViewport.gameObject.SetActive(false);
        endingTitle.rectTransform.anchorMin = endingTitle.rectTransform.anchorMax = new Vector2(.5f, .5f);
        endingTitle.rectTransform.anchoredPosition = Vector2.zero;
        endingTitle.text = "4층\n개발 중입니다.";
        endingScreen.SetActive(true);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        Later(3f, ShowCredits);
    }

    private void ShowCredits()
    {
        if (!DevelopmentReached || CreditsVisible) return;
        endingTitle.rectTransform.anchorMin = endingTitle.rectTransform.anchorMax = new Vector2(.5f, .82f);
        endingTitle.rectTransform.anchoredPosition = Vector2.zero;
        endingTitle.text = "크레딧";
        if (creditsViewport == null)
        {
            var view = new GameObject("CreditsViewport", typeof(RectTransform), typeof(RectMask2D));
            view.layer = gameObject.layer;
            creditsViewport = (RectTransform)view.transform;
            creditsViewport.SetParent(endingScreen.transform, false);
            creditsViewport.anchorMin = new Vector2(.15f, .2f);
            creditsViewport.anchorMax = new Vector2(.85f, .76f);
            creditsViewport.offsetMin = creditsViewport.offsetMax = Vector2.zero;
            var roll = new GameObject("CreditsRoll", typeof(RectTransform), typeof(TextMeshProUGUI));
            roll.layer = gameObject.layer;
            creditsRoll = roll.GetComponent<TextMeshProUGUI>();
            var r = creditsRoll.rectTransform;
            r.SetParent(creditsViewport, false);
            r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(.5f, 1);
            creditsRoll.font = GameFont.Tmp;
            creditsRoll.fontSize = 30;
            creditsRoll.lineSpacing = 12;
            creditsRoll.alignment = TextAlignmentOptions.Top;
            creditsRoll.color = new Color(.9f, .94f, 1f);
            creditsRoll.raycastTarget = false;
            creditsRoll.richText = true;
        }
        creditsRoll.text = Credits;
        creditsViewport.gameObject.SetActive(true);
        StartCoroutine(RollCredits());
        creditsExitButton.gameObject.SetActive(true);
        creditsExitButton.Select();
    }

    // 크레딧이 아래에서 올라와, 끝까지 보이면 멈춘다
    private System.Collections.IEnumerator RollCredits()
    {
        var r = creditsRoll.rectTransform;
        yield return null;
        float viewH = creditsViewport.rect.height;
        float textH = creditsRoll.preferredHeight;
        r.sizeDelta = new Vector2(0, textH);
        float y = -viewH, end = Mathf.Max(0f, textH - viewH);
        while (creditsRoll != null && CreditsVisible && y < end)
        {
            y = Mathf.Min(end, y + 70f * Time.unscaledDeltaTime);
            r.anchoredPosition = new Vector2(0, y);
            yield return null;
        }
    }

    private void ExitCredits()
    {
        GameSfx.Press();
        BackRequested?.Invoke();
    }

    // ---------- 일시 정지 ----------

    public void HandleEscape()
    {
        if (DevelopmentReached) { if (CreditsVisible) ExitCredits(); else ShowCredits(); return; }
        if (BattleBridge.InBattle || EnteringBattle) return; // 전투 화면에서는 전투 쪽이 Esc를 쓴다
        var settings = FindFirstObjectByType<SettingsMenu>();
        if (settings != null && settings.IsOpen) return;
        if (Fusing) { if (cinematic != null) cinematic.Skip(); return; } // 조합 연출: Esc = 건너뛰기
        if (SpecialOpen) { if (!special.Waiting && !special.Locked) special.Close(); return; } // 특수방 창: Esc = 나가기(버티는 중에는 버튼으로만)
        SetPaused(!IsPaused);
    }

    public void SetPaused(bool paused)
    {
        if (pauseWindow == null) return;
        if (pauseWindow.activeSelf != paused) { if (paused) GameSfx.PauseOpen(); else GameSfx.PauseClose(); }
        bool opening = paused && !pauseWindow.activeSelf;
        pauseWindow.SetActive(paused);
        if (paused) RefreshStatus();
        if (opening && pauseTransition != null) pauseTransition.PlayOpen();
    }

    // 일시 정지 창의 상태 글: 층, 열쇠, 아이템 수, 대원 체력·능력치
    public void RefreshStatus()
    {
        if (pauseInfo == null) return;
        var layout = Layout;
        var lines = new List<string> { (layout != null ? CurrentFloor + "층" : "") + "   ·   열쇠 " + (HasKey ? "있음" : "없음") + "   ·   아이템 " + RunInventory.Items.Count + "개" };
        foreach (var m in RunParty.Members) lines.Add(m.Status());
        if (RunParty.Members.Count == 0) foreach (var member in RunSetup.Party) if (member != null) lines.Add(member.displayName);
        pauseInfo.text = string.Join("\n", lines);
    }

    // ---------- 특수방 ----------

    private void OpenSpecial(int room)
    {
        if (special == null) return;
        ZoomOut();
        Focus(room);
        special.Open(this, room, Layout.rooms[room].name, r => usedRooms.Add(r));
    }

    public void OnSpecialClosed() { HidePopup(); Paint(); TryFuse(); }

    // ---------- 자동 조합 ----------

    /// <summary>지금 가진 아이템으로 만들 수 있는(아직 없는) 조합 아이템. 없으면 null.</summary>
    public ItemData ReadyRecipe()
    {
        foreach (var r in recipes)
        {
            if (fusedThisRun) return null; // 한 판에 조합 아이템은 하나만
            if (r == null || r.recipe == null || r.recipe.Length == 0 || RunInventory.Has(r)) continue;
            bool all = true;
            foreach (var part in r.recipe) if (part == null || !RunInventory.Has(part)) { all = false; break; }
            if (all) return r;
        }
        return null;
    }

    /// <summary>재료가 다 모였으면 합친다: 아이템 칸에서 재료가 날아와 화면 가운데에서 합쳐지는 연출. 연달아 되면 차례로.</summary>
    public bool TryFuse()
    {
        if (Fusing || !isActiveAndEnabled) return false;
        var result = ReadyRecipe();
        if (result == null) return false;
        Fusing = true;
        fusedThisRun = true;
        HidePopup();
        HideItemTip(-1);
        if (cinematic == null) cinematic = FusionCinematic.Create((RectTransform)transform, popupTitle != null ? popupTitle.font : null);
        // 재료 그림과 시작 위치(지금 아이템 칸 자리)를 먼저 잡아 두고 인벤토리를 바꾼다
        var parts = new List<(Sprite, Vector2)>();
        var root = (RectTransform)transform;
        foreach (var part in result.recipe)
        {
            int slot = -1; var items = RunInventory.Items;
            for (int i = 0; i < items.Count; i++) if (items[i] == part) { slot = i; break; }
            Vector2 from = new Vector2(0, -root.rect.height * .42f);
            if (slot >= 0 && slot < slotIcons.Length)
            {
                var world = ((RectTransform)slotIcons[slot].transform.parent).TransformPoint(((RectTransform)slotIcons[slot].transform.parent).rect.center);
                from = (Vector2)root.InverseTransformPoint(world) - root.rect.center; // 연출은 화면 가운데 기준
            }
            parts.Add((part.icon, from));
        }
        foreach (var part in result.recipe) RunInventory.Remove(part);
        RunInventory.Add(result);
        RefreshItems();
        cinematic.Play(result, parts, () =>
        {
            Fusing = false;
            RefreshItems();
            GameSfx.ItemGet((int)result.rarity);
            TryFuse(); // 다른 조합도 다 모였으면 이어서
        });
        return true;
    }

    /// <summary>rarity 등급에서, 이번 판에 아직 없는 아이템 하나(조합 전용 제외). exclude는 빼고. 없으면 null.</summary>
    public ItemData RollItemOf(ItemRarity rarity, params ItemData[] exclude)
    {
        var pick = new List<ItemData>();
        foreach (var item in itemPool)
            if (item != null && item.rarity == rarity && !RunInventory.Obtained(item) && System.Array.IndexOf(exclude, item) < 0) pick.Add(item);
        return pick.Count > 0 ? pick[UnityEngine.Random.Range(0, pick.Count)] : null;
    }

    private void OpenSettings()
    {
        var settings = FindFirstObjectByType<SettingsMenu>();
        if (settings != null) settings.Open();
    }

    // ---------- 그리기 ----------

    // ---------- 상자 ----------


    public void OpenCrate(int index)
    {
        var layout = Layout;
        if (layout == null || IsBusy) return;
        int room = layout.CrateRoom(index);
        if (room != CurrentRoom) { Choose(room); return; } // 다른 방의 가구 = 그 방을 누른 것
        Focus(room);
        var spot = layout.spots[index];
        var point = new Vector2(layout.crates[index].center.x, layout.crates[index].yMin);
        float below = layout.crates[index].height;
        if (!opened.Add(index))
        {
            GameSfx.AlreadySearched();
            Show(PopupMode.Info, room, point, spot.name, "이미 뒤져 본 곳입니다.", null, false, below);
            return;
        }
        var item = loot.Contains(index) ? RollItem() : null;
        GameSfx.Search(GameSfx.Material(spot.name));
        if (item == null) Later(.42f, GameSfx.Empty);
        else { int rarity = (int)item.rarity; Later(.42f, () => GameSfx.ItemGet(rarity)); }
        if (index < spotArt.Count && spotArt[index] != null) spotArt[index].SetArt(layout.artSize, spot.openedArt, spot.openedColors);
        PaintCrates();
        if (item == null) { Show(PopupMode.Info, room, point, spot.name, spot.empty, null, false, below); return; }
        bool discovered = !ItemUnlocks.IsUnlocked(item);
        RunInventory.Add(item);
        RefreshItems();
        string color = ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(item.rarity));
        Show(PopupMode.Info, room, point, spot.found,
            $"<color=#{color}>{item.displayName}</color>  ({ItemData.RarityName(item.rarity)})\n{item.effect}" + (discovered ? "\n<color=#8cff9a>도감에 새로 기록되었다.</color>" : ""), null, false, below);
        if (ReadyRecipe() != null) Later(1.1f, () => TryFuse()); // 재료가 다 모였으면 잠시 뒤 자동 조합
    }

    // ---------- 획득 아이템 칸 ----------

    // 테두리 아래 칸에 얻은 순서대로 아이템 그림. 칸보다 많으면 가방 옆에 전체 개수.
    public void RefreshItems()
    {
        var items = RunInventory.Items;
        for (int i = 0; i < slotIcons.Length; i++)
        {
            var item = i < items.Count ? items[i] : null;
            slotIcons[i].sprite = item != null ? item.icon : null;
            slotIcons[i].enabled = item != null && item.icon != null;
            if (i < slotMissing.Length && slotMissing[i] != null) slotMissing[i].enabled = item != null && item.icon == null;
        }
        if (itemCountLabel != null) itemCountLabel.text = items.Count > 0 ? items.Count.ToString() : "";
        if (tipSlot >= 0) ShowItemTip(tipSlot);
    }

    // 아이템 칸에 마우스를 올렸을 때(아이템이 있는 칸만 소리)
    public void HoverItemSlot(int slot)
    {
        if (slot >= 0 && slot < RunInventory.Items.Count && slot != tipSlot) GameSfx.SlotHover();
        ShowItemTip(slot);
    }

    // 잠시 뒤에 소리 내기(문 → 발소리 → 방 소리처럼 이어지게). 화면이 꺼지면 같이 멈춘다.
    private void Later(float seconds, System.Action action)
    {
        if (isActiveAndEnabled) StartCoroutine(LaterRoutine(seconds, action));
    }
    private System.Collections.IEnumerator LaterRoutine(float seconds, System.Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        action();
    }

    public void ShowItemTip(int slot)
    {
        var items = RunInventory.Items;
        if (itemTip == null || slot < 0 || slot >= items.Count || items[slot] == null || slot >= slotIcons.Length) { HideItemTip(slot); return; }
        tipSlot = slot;
        var item = items[slot];
        string color = ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(item.rarity));
        itemTipTitle.text = $"<color=#{color}>{item.displayName}</color>";
        itemTipBody.text = $"{ItemData.RarityName(item.rarity)}\n{item.effect}";
        itemTip.gameObject.SetActive(true);
        // 설명 길이에 맞춰 창 높이를 늘린다(긴 효과 글이 창 밖으로 넘치지 않게)
        var bodyRect = itemTipBody.rectTransform;
        itemTipBody.ForceMeshUpdate();
        float bodyHeight = Mathf.Ceil(itemTipBody.GetPreferredValues(itemTipBody.text, bodyRect.sizeDelta.x, 0).y) + 4;
        bodyRect.sizeDelta = new Vector2(bodyRect.sizeDelta.x, bodyHeight);
        itemTip.sizeDelta = new Vector2(itemTip.sizeDelta.x, 66 + bodyHeight + 18);
        // 칸 바로 위(테두리 좌표), 테두리 밖으로 나가지 않게
        var slotRect = (RectTransform)slotIcons[slot].transform.parent;
        float x = slotRect.anchoredPosition.x + slotRect.sizeDelta.x / 2, half = itemTip.sizeDelta.x / 2;
        itemTip.anchoredPosition = new Vector2(Mathf.Clamp(x, half + 24, frameSize.x - half - 24), slotRect.anchoredPosition.y + 10);
        itemTip.SetAsLastSibling();
    }

    /// <summary>검증용: 설명 글이 창 안에 다 들어가는지</summary>
    public bool ItemTipFits => itemTip != null && itemTipBody.GetPreferredValues(itemTipBody.text, itemTipBody.rectTransform.sizeDelta.x, 0).y <= itemTipBody.rectTransform.sizeDelta.y + 1 && 66 + itemTipBody.rectTransform.sizeDelta.y <= itemTip.sizeDelta.y;

    public void HideItemTip(int slot)
    {
        if (slot >= 0 && slot != tipSlot) return;
        tipSlot = -1;
        if (itemTip != null) itemTip.gameObject.SetActive(false);
    }

    // 등급을 먼저 뽑고(rarityWeights), 그 등급의 아이템 중 하나. 그 등급이 없으면 아무거나.
    // 이번 판에 이미 얻은 아이템은 다시 나오지 않는다(다 모았으면 빈손).
    public ItemData RollItem(params ItemData[] exclude)
    {
        if (itemPool == null || itemPool.Length == 0) return null;
        var available = new List<ItemData>();
        foreach (var item in itemPool) if (item != null && !RunInventory.Obtained(item) && (exclude == null || System.Array.IndexOf(exclude, item) < 0)) available.Add(item);
        if (available.Count == 0) return null;
        float total = 0; foreach (var w in rarityWeights) total += Mathf.Max(0, w);
        float roll = UnityEngine.Random.value * total;
        int rarity = 0;
        for (; rarity < rarityWeights.Length - 1; rarity++) { roll -= Mathf.Max(0, rarityWeights[rarity]); if (roll < 0) break; }
        var pick = new List<ItemData>();
        foreach (var item in available) if ((int)item.rarity == rarity) pick.Add(item);
        // 그 등급을 다 모았으면 방에서 나올 수 있는 다른 등급(가중치 > 0) 중에서
        if (pick.Count == 0)
            foreach (var item in available)
                if ((int)item.rarity < rarityWeights.Length && rarityWeights[(int)item.rarity] > 0) pick.Add(item);
        if (pick.Count == 0) return null;
        return pick[UnityEngine.Random.Range(0, pick.Count)];
    }

    private void PaintCrates()
    {
        var layout = Layout;
        if (layout == null) return;
        float pulse = .6f + .4f * Mathf.Sin(Time.unscaledTime * 3f);
        for (int i = 0; i < crates.Count; i++)
        {
            bool here = layout.CrateRoom(i) == CurrentRoom;
            crates[i].color = opened.Contains(i) ? Color.clear : here ? crateReady * new Color(1, 1, 1, pulse) : Color.clear;
            crates[i].raycastTarget = here; // 다른 방의 상자는 클릭이 아래 방 칸으로 간다
        }
    }

    public void Hover(int room)
    {
        if (!IsSelectable(room) || IsBusy) return;
        if (room != hovered && room != CurrentRoom) GameSfx.Hover();
        hovered = room; Paint();
    }

    // 고를 수 있는 방: 지금 방, 다녀온 방, 지금 방과 문으로 바로 이어진 방
    public bool IsSelectable(int room)
    {
        var layout = Layout;
        return layout != null && room >= 0 && room < layout.rooms.Length && (room == CurrentRoom || cleared.Contains(room) || layout.Connected(CurrentRoom, room));
    }
    public void Unhover(int room) { if (hovered == room) { hovered = -1; Paint(); } }

    private void Paint()
    {
        foreach (var (text, labelRoom) in labelTexts) if (text != null) text.enabled = cleared.Contains(labelRoom);
        foreach (var cell in cells)
            cell.image.color = cell.room != CurrentRoom && cell.room == hovered && cleared.Contains(cell.room) ? clearedHover : Color.clear;
        PaintCrates();
        PaintFog();
    }

    // 칸마다 어둠 값을 정하고(바깥 테두리는 가장 가까운 칸 값), 두 번 흐리게 번져서 가장자리가 부드러운 비네트처럼 만든다
    private void PaintFog()
    {
        var layout = Layout;
        if (fogImage == null || layout == null) return;
        var size = MapSize;
        int w = Mathf.CeilToInt(size.x / FogScale), h = Mathf.CeilToInt(size.y / FogScale);
        if (fog == null || fog.width != w || fog.height != h)
        {
            fog = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "FloorDarkness" };
            fogValues = new float[w * h]; fogBlur = new float[w * h]; fogPixels = new Color32[w * h];
            fogImage.texture = fog;
        }
        var roomFog = new float[layout.rooms.Length];
        for (int i = 0; i < roomFog.Length; i++) roomFog[i] = FogAt(i);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + .5f) * FogScale, py = size.y - (y + .5f) * FogScale; // 텍스처는 아래가 0
                int c = Mathf.Clamp(Mathf.FloorToInt((px - layout.gridOrigin.x) / layout.cellSize), 0, layout.columns - 1);
                int r = Mathf.Clamp(Mathf.FloorToInt((py - layout.gridOrigin.y) / layout.cellSize), 0, layout.rows - 1);
                fogValues[y * w + x] = roomFog[layout.RoomAt(c, r)];
            }
        for (int pass = 0; pass < 2; pass++) { Blur(fogValues, fogBlur, w, h, 1, 0); Blur(fogBlur, fogValues, w, h, 0, 1); }
        for (int i = 0; i < fogPixels.Length; i++) fogPixels[i] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(fogValues[i]) * 255));
        fog.SetPixels32(fogPixels);
        fog.Apply(false);
    }

    private static void Blur(float[] src, float[] dst, int w, int h, int dx, int dy)
    {
        const int radius = 2;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float sum = 0; int n = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sx = Mathf.Clamp(x + k * dx, 0, w - 1), sy = Mathf.Clamp(y + k * dy, 0, h - 1);
                    sum += src[sy * w + sx]; n++;
                }
                dst[y * w + x] = sum / n;
            }
    }

    private void OnDestroy() { if (fog != null) Destroy(fog); }

    private void Update()
    {
        if (DevelopmentReached) return;
        // 설정에서 갓 모드를 켜고 끄면 버튼도 바로 따라간다
        if (GodMode.Enabled != (GodSkipButton != null && GodSkipButton.gameObject.activeSelf)) RefreshGodButton();
        // 전투 중 Esc: 전투 일시정지 창(계속하기·다시 시작·포기하고 나가기)
        if (BattleBridge.InBattle)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (BattleOverlay.Instance != null && BattleOverlay.Instance.BagOpen) BattleOverlay.Instance.CloseBag(); // 가방 창부터 닫는다
                else BattleBridge.TogglePause();
            }
            return;
        }
        // 해킹당함 방으로 가는 '방문하기'에만 아주 약한 글리치(가 보기 전에 알아챌 수 있는 전조)
        if (visitButton != null)
        {
            if (visitGlitch == null) { visitGlitch = visitButton.GetComponent<VisitGlitch>(); if (visitGlitch == null) visitGlitch = visitButton.gameObject.AddComponent<VisitGlitch>(); }
            visitGlitch.On = VisitVisible && IsHackedRoom(visitRoom);
        }
        // 화면 크기가 바뀌어도(창 크기, 해상도) 맞도록 목표를 매 프레임 다시 계산
        if (Layout != null)
        {
            if (FocusRoom >= 0) Focus(FocusRoom);
            else ZoomTarget();
        }
        if (frame != null) // 테두리를 화면에 맞춘다(비율 유지)
        {
            var screen = ((RectTransform)transform).rect.size;
            float fs = Mathf.Min(screen.x / frameSize.x, screen.y / frameSize.y);
            frame.localScale = new Vector3(fs, fs, 1);
        }
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * zoomSpeed);
        if (ScreenSize != lastSize) { lastSize = ScreenSize; k = 1f; } // 화면 크기가 바뀌면 천천히 따라가지 않고 바로 맞춘다
        scale = Mathf.Lerp(scale, targetScale, k);
        offset = Vector2.Lerp(offset, targetOffset, k);
        Apply();
        PlacePopup();
        if (crates.Count > 0) PaintCrates();
        if (marker != null)
        {
            float s = (1f + .08f * Mathf.Sin(Time.unscaledTime * 4f)) / Mathf.Max(1f, scale * .7f);
            marker.localScale = new Vector3(s, s, 1); // 확대해도 표시가 너무 커지지 않게
        }
    }

    // 방의 무게중심에 가장 가까운, 그 방에 속한 칸 위에 표시를 놓는다
    private void MoveMarker()
    {
        var cell = AnchorCell(CurrentRoom);
        if (marker == null || cell == null) return;
        marker.SetParent(cellLayer, false);
        marker.SetAsLastSibling();
        var r = (RectTransform)cell.transform;
        marker.anchorMin = marker.anchorMax = new Vector2(0, 1);
        marker.pivot = new Vector2(.5f, .5f);
        marker.anchoredPosition = r.anchoredPosition + new Vector2(r.sizeDelta.x / 2, -r.sizeDelta.y / 2);
    }

    public FloorRoomCell AnchorCell(int room)
    {
        Vector2 sum = Vector2.zero; int n = 0;
        foreach (var cell in cells) if (cell.room == room) { sum += ((RectTransform)cell.transform).anchoredPosition; n++; }
        if (n == 0) return null;
        sum /= n;
        FloorRoomCell best = null; float bestD = float.MaxValue;
        foreach (var cell in cells)
        {
            if (cell.room != room) continue;
            float d = (((RectTransform)cell.transform).anchoredPosition - sum).sqrMagnitude;
            if (d < bestD) { bestD = d; best = cell; }
        }
        return best;
    }

    // 검증용: 지금 방에서 문으로 바로 갈 수 있는 방들
    public List<int> Neighbors()
    {
        var list = new List<int>();
        var layout = Layout;
        for (int i = 0; i < layout.rooms.Length; i++) if (i != CurrentRoom && layout.Connected(CurrentRoom, i)) list.Add(i);
        return list;
    }

    // 검증용: 지금 방에서 target 방까지 가는 길(방 번호, 지금 방 제외). 되도록 특수방을 지나지 않는 길.
    public List<int> PathTo(int target)
    {
        var path = PathTo(target, true);
        return path.Count > 0 || target == CurrentRoom ? path : PathTo(target, false);
    }

    private List<int> PathTo(int target, bool avoidSpecial)
    {
        var layout = Layout;
        var prev = new Dictionary<int, int> { { CurrentRoom, -1 } };
        var queue = new Queue<int>(); queue.Enqueue(CurrentRoom);
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            if (u == target)
            {
                var path = new List<int>();
                for (int v = u; v != CurrentRoom; v = prev[v]) path.Insert(0, v);
                return path;
            }
            if (avoidSpecial && u != CurrentRoom && layout.rooms[u].kind == FloorRoomKind.Special && !cleared.Contains(u)) continue;
            for (int i = 0; i < layout.rooms.Length; i++)
                if (!prev.ContainsKey(i) && layout.Connected(u, i)) { prev[i] = u; queue.Enqueue(i); }
        }
        return new List<int>();
    }
}
