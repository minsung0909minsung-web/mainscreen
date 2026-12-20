using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 캐릭터 관리 창(SUBJECT ARCHIVE). 메인 화면의 '캐릭터' 버튼으로 열린다(MainMenuScreen.MenuPage.Characters).
// 화면 구성은 roster(CharacterData 목록)를 보고 처음 열 때 코드로 만든다. 캐릭터를 추가하려면
// Data/Characters에 CharacterData 에셋을 만들고 roster에 넣으면 된다(Tools > Main Menu > Install Character Archive 가 자동으로 채움).
//  - 해금 여부: CharacterUnlocks.IsUnlocked (기본 해금 + 저장된 해금 기록)
//  - 잠긴 캐릭터는 이름/역할/설명/모습을 가리고, 검색도 분류 번호로만 된다.
//  - portrait가 비어 있으면 기본 픽셀 실루엣을 보여 준다.
public class CharacterArchiveScreen : MonoBehaviour
{
    public CharacterData[] roster = new CharacterData[0];

    // 파란 CRT 화면(설정창·도감과 같은 스타일): 흰 글자, 옅은 파란 보조 글자, 반투명 흰 선
    static readonly Color background = new Color(.008f, .02f, .32f), accent = new Color(.97f, .98f, 1f), accentDark = new Color(.16f, .3f, .9f, .85f),
        frame = new Color(.7f, .78f, 1f, .55f), line = new Color(1f, 1f, 1f, .24f), cardFill = new Color(.02f, .06f, .4f, .62f), cardSelected = new Color(.1f, .22f, .78f, .82f),
        textLight = new Color(.97f, .98f, 1f), textDim = new Color(.68f, .76f, 1f), good = new Color(.62f, 1f, .86f), warn = new Color(1f, .56f, .6f);

    [Header("CRT 스타일 (Install Character Archive가 채움)")]
    public Texture screenTexture;
    public Texture scanlineTexture;
    public Font crtFont;
    private static Font activeFont;

    public event Action BackRequested;

    private class Card
    {
        public CharacterData data;
        public GameObject root, redacted;
        public Button button;
        public MenuShape fill, border;
        public Text[] values = new Text[3];
        public RawImage portrait, statusIcon;
        public Rect portraitBox;
        public Text code, status, title, role, description;
    }

    private const float CardW = 434, CardH = 804, Chamfer = 9;
    private readonly List<Card> cards = new List<Card>();
    private RectTransform layout;
    private InputField search;
    private Button allButton, unlockedButton, backButton;
    private MenuShape allFill, allBorder, unlockedFill, unlockedBorder;
    private Text allText, unlockedText, countText, emptyText;
    private ScrollRect scroll;
    private bool built, unlockedOnly;
    private Card selected;
    private GameObject detailRoot;
    private RectTransform detailPanel;
    private CanvasGroup detailGroup;
    private RawImage detailPortrait;
    private Rect detailPortraitBox;
    private Text noCards;
    private Text detailCode, detailName, detailRole, detailStats, detailDescription;
    private Button detailClose;
    private DetailCard[] detailCards;
    private GameObject profileRoot;
    private Text profileTitle, profileBody;
    private ScrollRect profileScroll;
    private Button profileClose, nameButton;
    private CharacterData detailData;
    private float detailOpenedAt;

    private class DetailCard
    {
        public MenuShape fill, border;
        public Image art;
        public Text index, title, body;
    }

    public bool UnlockedOnly => unlockedOnly;
    public CharacterData Selected => selected?.data;
    public int UnlockedCount { get { int n = 0; foreach (var c in roster) if (CharacterUnlocks.IsUnlocked(c)) n++; return n; } }
    public int VisibleCount { get { int n = 0; foreach (var c in cards) if (c.root.activeSelf) n++; return n; } }
    public Button BackButton { get { Build(); return backButton; } }
    public Button DefaultFocus
    {
        get
        {
            Build();
            foreach (var c in cards) if (c.root.activeSelf) return c.button;
            return backButton;
        }
    }

    public void Open()
    {
        Build();
        CloseDetail();
        search.SetTextWithoutNotify("");
        unlockedOnly = false;
        if (selected == null || !CharacterUnlocks.IsUnlocked(selected.data))
        {
            selected = null;
            foreach (var c in cards) if (CharacterUnlocks.IsUnlocked(c.data)) { selected = c; break; }
        }
        Refresh();
        scroll.verticalNormalizedPosition = 1f;
    }

    public void SetUnlockedOnly(bool value) { Build(); unlockedOnly = value; Refresh(); scroll.verticalNormalizedPosition = 1f; }
    public void SetSearch(string value) { Build(); search.text = value; } // onValueChanged → Refresh
    public void Select(CharacterData data) { Build(); foreach (var c in cards) if (c.data == data) { selected = c; Refresh(); return; } }
    public bool DetailOpen => detailRoot != null && detailRoot.activeSelf;
    public CharacterData DetailCharacter => detailData;
    public Button DetailCloseButton { get { Build(); return detailClose; } }
    public Button NameButton { get { Build(); return nameButton; } }
    public Button ProfileCloseButton { get { Build(); return profileClose; } }
    public bool ProfileOpen => profileRoot != null && profileRoot.activeSelf;
    public string ProfileText => profileBody != null ? profileBody.text : "";
    public ScrollRect ProfileScroll => profileScroll;

    // 메인 메뉴의 Esc/뒤로: 상세창이 열려 있으면 그것만 닫고 true
    public bool HandleBack()
    {
        if (!DetailOpen) return false;
        if (ProfileOpen) { CloseProfile(); return true; } // 설정 기록부터 닫는다
        CloseDetail();
        return true;
    }

    public bool IsCardVisible(CharacterData data) { Build(); foreach (var c in cards) if (c.data == data) return c.root.activeSelf; return false; }

    // ---------- 표시 갱신 ----------
    private void Refresh()
    {
        string query = search.text.Trim();
        foreach (var c in cards)
        {
            bool unlocked = CharacterUnlocks.IsUnlocked(c.data);
            bool match = query.Length == 0 || Contains(c.data.code, query) ||
                         (unlocked && (Contains(c.data.displayName, query) || Contains(c.data.role, query) || Contains(c.data.id, query)));
            c.root.SetActive(match && (!unlockedOnly || unlocked));
            Paint(c, unlocked);
        }
        Style(allFill, allBorder, allText, !unlockedOnly);
        Style(unlockedFill, unlockedBorder, unlockedText, unlockedOnly);
        countText.text = $"해금한 대원    {UnlockedCount:00} / {roster.Length:00}";
        emptyText.gameObject.SetActive(VisibleCount == 0);
    }

    private static bool Contains(string source, string query) =>
        !string.IsNullOrEmpty(source) && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

    private void Style(MenuShape fill, MenuShape border, Text text, bool active)
    {
        fill.color = active ? accentDark : new Color(.02f, .05f, .32f, .7f);
        border.color = active ? accent : frame;
        text.color = active ? textLight : textDim;
    }

    private void Paint(Card c, bool unlocked)
    {
        var d = c.data;
        bool isSelected = c == selected;
        c.code.text = string.IsNullOrEmpty(d.code) ? "UNKNOWN" : d.code;
        c.status.text = unlocked ? "해금 완료" : "잠김";
        c.status.color = unlocked ? good : warn;
        c.statusIcon.texture = unlocked ? PixelArt.Person : PixelArt.Padlock;
        c.statusIcon.color = unlocked ? good : warn;
        var iconRect = c.statusIcon.rectTransform;
        iconRect.anchoredPosition = new Vector2(CardW - 24 - c.status.preferredWidth - 30, iconRect.anchoredPosition.y);

        c.redacted.SetActive(!unlocked);
        var art = FirstSprite(d);
        var cardAnimator = SpriteFrameAnimator.On(c.portrait);
        if (unlocked && art != null)
        {
            ShowSprite(c.portrait, art, c.portraitBox);
            c.portrait.color = Color.white;
            if (d.idleFrames != null && d.idleFrames.Length > 1) cardAnimator.Play(d.idleFrames, d.idleFps); else cardAnimator.Stop();
        }
        else
        {
            cardAnimator.Stop();
            Place(c.portrait.rectTransform, new Rect((CardW - 224) / 2, 100, 224, 336));
            c.portrait.texture = unlocked ? PixelArt.Figure : PixelArt.LockedFigure;
            c.portrait.uvRect = new Rect(0, 0, 1, 1);
            c.portrait.color = Color.white;
        }

        if (unlocked)
        {
            c.title.text = d.displayName;
            c.role.text = d.role;
            c.description.text = d.description;
        }
        else
        {
            c.title.text = "미확인 대원";
            c.role.text = "접근 제한";
            c.description.text = "해금 후 확인할 수 있습니다.";
        }
        c.title.color = textLight;
        c.role.color = textDim;
        c.description.color = unlocked ? textLight * .92f : textDim;
        c.fill.color = isSelected ? cardSelected : cardFill;
        c.border.color = isSelected ? accent : frame;
        c.border.outlineWidth = isSelected ? 4 : 2;
        c.border.SetVerticesDirty();
        c.values[0].text = unlocked ? d.maxHp.ToString() : "--";
        c.values[1].text = unlocked ? d.defense + "%" : "--";
    }

    // ---------- 화면 만들기 ----------
    private void Build()
    {
        if (built) return;
        built = true;
        var bg = GetComponent<Image>();
        if (bg == null) bg = gameObject.AddComponent<Image>();
        bg.color = background; bg.raycastTarget = true; // 뒤쪽 메인 화면 클릭 차단
        activeFont = crtFont;
        if (screenTexture != null) { var scr = Raw(transform, "CrtScreen", 0, 0, 0, 0, screenTexture); Stretch(scr.rectTransform); scr.color = Color.white; }

        layout = Rect(transform, "ArchiveLayout", 0, 0, 1920, 1080);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        BuildHeader();
        BuildGrid();
        BuildFooter();
        foreach (var d in roster) if (d != null) cards.Add(BuildCard(d));
        BuildDetail();
        // 맨 위: 스캔라인(입력은 통과)
        if (scanlineTexture != null)
        {
            var scan = Raw(transform, "Scanlines", 0, 0, 0, 0, scanlineTexture); Stretch(scan.rectTransform);
            scan.uvRect = new Rect(0, 0, 1, 1080 / 4f); scan.color = new Color(1, 1, 1, .32f);
        }
    }

    private void BuildHeader()
    {
        Img(layout, "HeaderAccent", 52, 34, 8, 48, accent);
        Label(layout, "Title", 82, 18, 340, 80, "캐릭터 관리", 46, textLight, TextAnchor.MiddleLeft);
        Label(layout, "Section", 394, 20, 400, 80, "SUBJECT ARCHIVE", 24, textDim, TextAnchor.MiddleLeft);
        Img(layout, "HeaderLine", 52, 112, 1808, 2, line);

        // 검색창
        var box = Rect(layout, "Search", 1122, 34, 398, 48);
        var boxFill = box.gameObject.AddComponent<Image>(); boxFill.color = new Color(.01f, .03f, .22f, .9f);
        Outline(box, frame * .9f, 2);
        var icon = Raw(box, "Icon", 16, 12, 24, 24, PixelArt.Magnifier); icon.color = textDim;
        var placeholder = Label(box, "Placeholder", 54, 0, 330, 48, "이름 또는 코드 검색", 22, textDim * .9f, TextAnchor.MiddleLeft);
        var input = Label(box, "Text", 54, 0, 330, 48, "", 22, textLight, TextAnchor.MiddleLeft);
        input.supportRichText = false;
        search = box.gameObject.AddComponent<InputField>();
        search.targetGraphic = boxFill; search.textComponent = input; search.placeholder = placeholder;
        search.caretColor = accent; search.selectionColor = new Color(accent.r, accent.g, accent.b, .35f);
        search.characterLimit = 24;
        search.onValueChanged.AddListener(_ => { Refresh(); scroll.verticalNormalizedPosition = 1f; });

        Img(layout, "SearchDivider", 1554, 41, 2, 34, line * 1.4f);
        allButton = Toggle("AllButton", 1586, 100, "전체", out allFill, out allBorder, out allText);
        allButton.onClick.AddListener(() => SetUnlockedOnly(false));
        unlockedButton = Toggle("UnlockedButton", 1698, 162, "해금만 보기", out unlockedFill, out unlockedBorder, out unlockedText);
        unlockedButton.onClick.AddListener(() => SetUnlockedOnly(true));
    }

    private Button Toggle(string name, float x, float w, string text, out MenuShape fill, out MenuShape border, out Text label)
    {
        var rect = Rect(layout, name, x, 34, w, 48);
        fill = rect.gameObject.AddComponent<MenuShape>(); fill.raycastTarget = true;
        border = Outline(rect, frame, 2);
        label = Label(rect, "Label", 0, 0, w, 48, text, 22, textLight, TextAnchor.MiddleCenter);
        return MakeButton(fill.gameObject, border);
    }

    private void BuildGrid()
    {
        var view = Rect(layout, "Viewport", 50, 146, 1810, 842);
        view.gameObject.AddComponent<Image>().color = Color.clear; // 드래그/휠 입력 받기
        view.gameObject.AddComponent<RectMask2D>().padding = new Vector4(0, 0, 0, -20); // 선택 카드 빛이 위에서 잘리지 않게 약간 여유

        var content = Rect(view, "Content", 0, 0, 0, 0);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero; content.anchoredPosition = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CardW, CardH); grid.spacing = new Vector2(24, 40);
        grid.padding = new RectOffset(2, 2, 6, 24);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        emptyText = Label(view, "Empty", 0, 380, 1810, 60, "검색 결과가 없습니다", 28, textDim, TextAnchor.MiddleCenter);

        // 오른쪽 스크롤바
        var track = Rect(layout, "Scrollbar", 1876, 152, 5, 804);
        track.gameObject.AddComponent<Image>().color = new Color(.16f, .165f, .17f);
        var area = Rect(track, "SlidingArea", 0, 0, 0, 0); Stretch(area);
        var handle = Rect(area, "Handle", 0, 0, 0, 0); Stretch(handle);
        var handleImage = handle.gameObject.AddComponent<Image>(); handleImage.color = accent * .9f;
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle; bar.targetGraphic = handleImage; bar.direction = Scrollbar.Direction.BottomToTop;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };

        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = view; scroll.horizontal = false;
        scroll.verticalScrollbar = bar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
    }

    private void BuildFooter()
    {
        Img(layout, "FooterLine", 52, 992, 1808, 2, line);
        var back = Rect(layout, "BackButton", 40, 1006, 176, 58);
        var fill = back.gameObject.AddComponent<Image>(); fill.color = Color.clear;
        Raw(back, "Arrow", 14, 17, 14, 24, PixelArt.Chevron).color = textLight;
        Label(back, "Label", 46, 0, 130, 58, "뒤로", 28, textLight, TextAnchor.MiddleLeft);
        backButton = MakeButton(back.gameObject, fill);
        var colors = backButton.colors; colors.normalColor = Color.clear;
        colors.highlightedColor = colors.selectedColor = new Color(accent.r, accent.g, accent.b, .18f);
        colors.pressedColor = new Color(accent.r, accent.g, accent.b, .35f); backButton.colors = colors;
        backButton.onClick.AddListener(() => BackRequested?.Invoke());
        Img(layout, "FooterDivider", 196, 1018, 2, 36, line * 1.4f);
        Label(layout, "Hint", 230, 1006, 760, 58, "카드를 선택하면 상세 기록을 볼 수 있습니다.", 23, textDim, TextAnchor.MiddleLeft);
        countText = Label(layout, "Count", 1000, 1006, 860, 58, "", 26, textLight, TextAnchor.MiddleRight);
    }

    private Card BuildCard(CharacterData data)
    {
        var c = new Card { data = data };
        var root = new GameObject(data.name, typeof(RectTransform)) { layer = 5 };
        root.transform.SetParent(scroll.content, false);
        c.root = root;
        var corners = ChamferCorners(CardW, CardH, Chamfer);
        c.fill = Shape(root.transform, "Fill", 0, 0, CardW, CardH, cardFill, corners); c.fill.raycastTarget = true;
        c.border = Shape(root.transform, "Border", 0, 0, CardW, CardH, frame, corners); c.border.outlineWidth = 2;
        var t = root.transform;

        c.code = Label(t, "Code", 24, 12, 240, 44, "", 30, textLight, TextAnchor.MiddleLeft);
        c.status = Label(t, "Status", 180, 16, CardW - 24 - 180, 36, "", 22, textDim, TextAnchor.MiddleRight);
        c.statusIcon = Raw(t, "StatusIcon", 300, 23, 22, 22, PixelArt.Person);
        var display = Rect(t, "Display", 16, 66, CardW - 32, 410).gameObject.AddComponent<CrewDisplay>(); display.raycastTarget = false; display.crt = true;

        c.portraitBox = new Rect(32, 90, CardW - 64, 362);
        c.portrait = Raw(t, "Portrait", (CardW - 224) / 2, 100, 224, 336, PixelArt.Figure);

        // 잠긴 캐릭터: 모서리 괄호 + REDACTED 표시
        var red = Rect(t, "Redacted", 0, 0, CardW, CardH); c.redacted = red.gameObject;
        float bl = 92, bt = 172, br = CardW - 92, bb = 392, arm = 26, thick = 3;
        foreach (var (x, y, sx, sy) in new[] { (bl, bt, 1, 1), (br, bt, -1, 1), (bl, bb, 1, -1), (br, bb, -1, -1) })
        {
            Img(red, "BracketH", sx > 0 ? x : x - arm, sy > 0 ? y : y - thick, arm, thick, warn);
            Img(red, "BracketV", sx > 0 ? x : x - thick, sy > 0 ? y : y - arm, thick, arm, warn);
        }
        var tag = Rect(red, "Tag", (CardW - 206) / 2, 258, 206, 50);
        tag.gameObject.AddComponent<Image>().color = new Color(.2f, .03f, .12f, .9f);
        Outline(tag, warn, 2);
        Label(tag, "Label", 0, 0, 206, 50, "REDACTED", 28, warn, TextAnchor.MiddleCenter);

        c.title = Label(t, "Name", 24, 495, CardW - 48, 54, "", 40, textLight, TextAnchor.MiddleLeft);
        c.role = Label(t, "Role", 24, 550, CardW - 48, 34, "", 24, textDim, TextAnchor.MiddleLeft);
        c.description = Label(t, "Description", 24, 606, CardW - 48, 72, "", 22, textLight, TextAnchor.UpperLeft);
        Img(t, "LineBottom", 24, 680, CardW - 48, 2, line);
        string[] titles = { "체력", "방어력" };
        for (int i = 0; i < 2; i++)
        {
            float x = 22 + i * 195;
            if (i > 0) Img(t, "Divider", x, 710, 2, 62, line);
            Label(t, titles[i], x, 700, 195, 30, titles[i], 22, textDim, TextAnchor.MiddleCenter);
            c.values[i] = Label(t, "Value", x, 731, 195, 48, "", 34, textLight, TextAnchor.MiddleCenter);
        }
        c.button = MakeButton(c.fill.gameObject, c.border);
        c.button.onClick.AddListener(() =>
        {
            selected = c; Refresh();
            if (CharacterUnlocks.IsUnlocked(c.data)) OpenDetail(c.data); // 해금된 대원만 상세창을 연다
        });
        return c;
    }

    // ---------- 캐릭터 상세창 ----------
    // 카드를 누르면 화면 가운데 뜨는 팝업:
    //   왼쪽 큰 칸 = 캐릭터(대기 애니메이션), 그 아래 = 이름표
    //   오른쪽 = 캐릭터 정보 + 고유 카드 4칸, 오른쪽 끝 세로 띠 = 닫기
    private const float DW = 1640, DH = 726, BarW = 58;

    private void BuildDetail()
    {
        var root = Rect(transform, "CharacterDetail", 0, 0, 0, 0); Stretch(root);
        detailRoot = root.gameObject;
        var dim = root.gameObject.AddComponent<Image>(); dim.color = new Color(0, .01f, .08f, .78f);
        var dimButton = root.gameObject.AddComponent<Button>(); dimButton.transition = Selectable.Transition.None;
        dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
        dimButton.onClick.AddListener(CloseDetail); // 창 바깥을 누르면 닫힌다
        detailGroup = root.gameObject.AddComponent<CanvasGroup>();

        detailPanel = Rect(root, "Panel", 0, 0, DW, DH);
        detailPanel.anchorMin = detailPanel.anchorMax = detailPanel.pivot = new Vector2(.5f, .5f);
        detailPanel.anchoredPosition = Vector2.zero;
        var block = detailPanel.gameObject.AddComponent<Image>(); block.color = new Color(.01f, .04f, .3f, .97f);
        if (screenTexture != null) { var pscr = Raw(detailPanel, "CrtScreen", 0, 0, DW, DH, screenTexture); pscr.color = new Color(1, 1, 1, .9f); }
        Outline(detailPanel, frame, 2);

        // 왼쪽: 캐릭터
        var pBox = Rect(detailPanel, "PortraitFrame", 44, 40, 416, 540);
        var pDisplay = pBox.gameObject.AddComponent<CrewDisplay>(); pDisplay.raycastTarget = false; pDisplay.crt = true;
        Outline(pBox, frame, 2);
        detailPortraitBox = new Rect(56, 52, 392, 516);
        detailPortrait = Raw(detailPanel, "Portrait", 56, 52, 392, 516, PixelArt.Figure);

        var nameBar = Rect(detailPanel, "NameBar", 44, 600, 416, 86);
        nameBar.gameObject.AddComponent<Image>().color = accentDark;
        Outline(nameBar, accent, 2);
        detailCode = Label(nameBar, "Code", 22, 6, 380, 30, "", 22, textDim, TextAnchor.MiddleLeft);
        detailName = Label(nameBar, "Name", 22, 32, 380, 50, "", 38, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        // 이름 칸을 누르면 설정 기록이 뜬다
        var nameFill = nameBar.GetComponent<Image>(); nameFill.raycastTarget = true;
        nameButton = MakeButton(nameBar.gameObject, nameFill);
        nameButton.onClick.AddListener(OpenProfile);
        Label(nameBar, "Hint", 196, 6, 200, 30, "기록 보기 >", 22, accent, TextAnchor.MiddleRight);

        // 오른쪽 위: 정보
        float rx = 520, rw = DW - BarW - rx - 44;
        detailRole = Label(detailPanel, "Role", rx, 40, rw, 40, "", 28, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        detailStats = Label(detailPanel, "Stats", rx, 84, rw, 34, "", 24, textDim, TextAnchor.MiddleLeft);
        detailDescription = Label(detailPanel, "Description", rx, 124, rw, 64, "", 22, textLight * .92f, TextAnchor.UpperLeft);
        Img(detailPanel, "InfoLine", rx, 196, rw, 2, line);
        Label(detailPanel, "CardsTitle", rx, 206, rw, 34, "고유 카드", 24, textDim, TextAnchor.MiddleLeft, FontStyle.Bold);

        noCards = Label(detailPanel, "NoCards", rx, 284, rw, 76, "등록된 고유 카드가 없습니다.", 26, textDim, TextAnchor.MiddleLeft);
        // 오른쪽: 고유 카드 4칸
        const float cw = 232, ch = 368, gap = 24;
        detailCards = new DetailCard[CharacterData.UniqueCardCount];
        for (int i = 0; i < detailCards.Length; i++)
            detailCards[i] = BuildDetailCard(i, rx + i * (cw + gap), 260, cw, ch);

        // 오른쪽 끝 세로 띠 = 닫기
        var bar = Rect(detailPanel, "CloseBar", DW - BarW, 0, BarW, DH);
        var barFill = bar.gameObject.AddComponent<Image>(); barFill.color = new Color(.01f, .03f, .2f, .96f);
        Img(bar, "Edge", 0, 0, 3, DH, frame * .8f);
        Raw(bar, "X", (BarW - 26) / 2, 26, 26, 26, PixelArt.Cross).color = textLight;
        var vertical = Label(bar, "Label", 0, 70, BarW, DH - 140, "C\nL\nO\nS\nE", 26, textDim, TextAnchor.MiddleCenter);
        vertical.lineSpacing = .9f;
        detailClose = MakeButton(bar.gameObject, barFill);
        var colors = detailClose.colors; colors.normalColor = Color.white;
        colors.highlightedColor = colors.selectedColor = new Color(1.8f, 1.9f, 1.7f); colors.pressedColor = new Color(2.6f, 2.7f, 2.4f);
        colors.colorMultiplier = 3; detailClose.colors = colors;
        detailClose.onClick.AddListener(CloseDetail);

        BuildProfile();
        detailRoot.SetActive(false);
    }

    // 설정 기록 창: 상세창 위(닫기 띠는 남겨 둠)에 겹쳐 뜨고, 글이 길면 스크롤
    private void BuildProfile()
    {
        const float W = DW - BarW;
        var root = Rect(detailPanel, "Profile", 0, 0, W, DH);
        profileRoot = root.gameObject;
        var bg = root.gameObject.AddComponent<Image>(); bg.color = new Color(.01f, .04f, .3f, .99f); bg.raycastTarget = true;
        if (screenTexture != null) { var scr = Raw(root, "CrtScreen", 0, 0, W, DH, screenTexture); scr.color = new Color(1, 1, 1, .92f); }
        profileTitle = Label(root, "Title", 56, 30, W - 220, 60, "", 44, textLight, TextAnchor.MiddleLeft);
        Label(root, "Sub", 58, 92, W - 220, 30, "SUBJECT RECORD", 22, textDim, TextAnchor.MiddleLeft);
        Img(root, "Line", 44, 130, W - 88, 2, line);
        var x = Rect(root, "CloseButton", W - 130, 30, 86, 76);
        var xFill = x.gameObject.AddComponent<Image>(); xFill.color = new Color(1, 1, 1, .02f);
        Raw(x, "X", 30, 25, 26, 26, PixelArt.Cross).color = textLight;
        profileClose = MakeButton(x.gameObject, xFill);
        profileClose.onClick.AddListener(CloseProfile);

        var view = Rect(root, "Viewport", 56, 148, W - 112, DH - 176);
        view.gameObject.AddComponent<Image>().color = Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        var content = Rect(view, "Content", 0, 0, W - 140, 10);
        profileBody = content.gameObject.AddComponent<Text>();
        profileBody.font = ArchiveFont; profileBody.fontSize = 22; profileBody.color = textLight * .95f; profileBody.lineSpacing = 1.15f;
        profileBody.alignment = TextAnchor.UpperLeft; profileBody.supportRichText = true; profileBody.raycastTarget = false;
        profileBody.horizontalOverflow = HorizontalWrapMode.Wrap; profileBody.verticalOverflow = VerticalWrapMode.Overflow;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        profileScroll = view.gameObject.AddComponent<ScrollRect>();
        profileScroll.content = content; profileScroll.viewport = view; profileScroll.horizontal = false;
        profileScroll.movementType = ScrollRect.MovementType.Clamped; profileScroll.scrollSensitivity = 40;
        if (scanlineTexture != null) { var scan = Raw(root, "Scanlines", 0, 0, W, DH, scanlineTexture); scan.uvRect = new Rect(0, 0, 1, DH / 4f); scan.color = new Color(1, 1, 1, .25f); scan.raycastTarget = false; }
        profileRoot.SetActive(false);
    }

    public void OpenProfile()
    {
        if (detailData == null) return;
        profileTitle.text = detailData.displayName + "  >";
        profileBody.text = string.IsNullOrEmpty(detailData.profile) ? "기록된 정보가 없습니다." : detailData.profile;
        profileRoot.SetActive(true);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(profileScroll.content);
        profileScroll.verticalNormalizedPosition = 1f;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(profileClose.gameObject);
    }

    public void CloseProfile()
    {
        if (!ProfileOpen) return;
        profileRoot.SetActive(false);
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(nameButton.gameObject);
    }

    private DetailCard BuildDetailCard(int index, float x, float y, float w, float h)
    {
        var rect = Rect(detailPanel, "UniqueCard" + (index + 1), x, y, w, h);
        var dc = new DetailCard();
        var corners = ChamferCorners(w, h, 12);
        dc.fill = Shape(rect, "Fill", 0, 0, w, h, new Color(.02f, .06f, .36f, .8f), corners);
        dc.art = Rect(rect, "Art", 12, 44, w - 24, 150).gameObject.AddComponent<Image>();
        dc.art.preserveAspect = true; dc.art.raycastTarget = false;
        dc.index = Label(rect, "Index", 14, 8, w - 28, 32, index == CharacterData.UniqueCardCount - 1 ? "ULTIMATE" : $"CARD {index + 1:00}", 20, textDim, TextAnchor.MiddleLeft);
        dc.title = Label(rect, "Name", 14, 200, w - 28, 40, "", 22, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        dc.body = Label(rect, "Description", 14, 242, w - 28, h - 250, "", 11, textDim, TextAnchor.UpperLeft);
        dc.body.fontSize = 22; dc.body.resizeTextForBestFit = true; dc.body.resizeTextMinSize = 11; dc.body.resizeTextMaxSize = 22; dc.body.lineSpacing = .95f; // 길면 작은 글씨로 줄여서 다 들어가게
        dc.border = Shape(rect, "Border", 0, 0, w, h, frame, corners); dc.border.outlineWidth = 2;
        return dc;
    }

    public void OpenDetail(CharacterData data)
    {
        Build();
        if (data == null) return;
        detailData = data;
        if (profileRoot != null) profileRoot.SetActive(false);
        detailCode.text = string.IsNullOrEmpty(data.code) ? "UNKNOWN" : data.code;
        detailName.text = data.displayName;
        detailRole.text = data.role;
        detailStats.text = $"체력 {data.maxHp}    방어력 {data.defense}%  (받는 피해 -{CharacterDefense.ReductionPercent(data.defense)}%)";
        detailDescription.text = data.description;

        var art = FirstSprite(data);
        var animator = SpriteFrameAnimator.On(detailPortrait);
        if (art != null)
        {
            ShowSprite(detailPortrait, art, detailPortraitBox);
            if (data.idleFrames != null && data.idleFrames.Length > 1) animator.Play(data.idleFrames, data.idleFps); else animator.Stop();
        }
        else
        {
            animator.Stop();
            Place(detailPortrait.rectTransform, new Rect(detailPortraitBox.x + 70, detailPortraitBox.y + 40, 252, 378));
            detailPortrait.texture = PixelArt.Figure; detailPortrait.uvRect = new Rect(0, 0, 1, 1);
        }

        bool anyCards = false;
        for (int i = 0; i < detailCards.Length; i++)
        {
            var card = data.uniqueCards != null && i < data.uniqueCards.Length ? data.uniqueCards[i] : null;
            var dc = detailCards[i];
            bool empty = card == null || card.IsEmpty;
            anyCards |= !empty;
            dc.fill.transform.parent.gameObject.SetActive(!empty);
            dc.art.sprite = empty ? null : card.art;
            dc.art.enabled = !empty && card.art != null;
            dc.title.text = empty ? "" : card.cardName;
            dc.title.color = empty ? textDim * .8f : textLight;
            dc.body.text = empty ? "" : card.description;
        }

        noCards.enabled = !anyCards;
        detailRoot.SetActive(true);
        detailRoot.transform.SetAsLastSibling();
        detailOpenedAt = Time.unscaledTime;
        AnimateDetail(0);
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(detailClose.gameObject);
    }

    public void CloseDetail()
    {
        if (detailRoot == null || !detailRoot.activeSelf) return;
        detailRoot.SetActive(false);
        SpriteFrameAnimator.On(detailPortrait).Stop();
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && selected != null && selected.root.activeInHierarchy) es.SetSelectedGameObject(selected.button.gameObject);
    }

    private void Update()
    {
        if (DetailOpen) AnimateDetail(Time.unscaledTime - detailOpenedAt);
    }

    // 짧게 커지며 나타난다(0.16초)
    private void AnimateDetail(float t)
    {
        float k = Mathf.Clamp01(t / .16f);
        float e = 1f - (1f - k) * (1f - k);
        detailGroup.alpha = e;
        detailPanel.localScale = Vector3.one * Mathf.Lerp(.94f, 1f, e);
    }

    private static Sprite FirstSprite(CharacterData d)
    {
        if (d == null) return null;
        if (d.portrait != null) return d.portrait;
        return d.idleFrames != null && d.idleFrames.Length > 0 ? d.idleFrames[0] : null;
    }

    // 스프라이트 비율을 지키며 box 안에 최대한 크게 넣는다
    private static void ShowSprite(RawImage target, Sprite sprite, Rect box)
    {
        var t = sprite.texture; var r = sprite.textureRect;
        target.texture = t;
        target.uvRect = new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height);
        float scale = Mathf.Min(box.width / r.width, box.height / r.height);
        float w = r.width * scale, h = r.height * scale;
        Place(target.rectTransform, new Rect(box.x + (box.width - w) / 2, box.y + (box.height - h) / 2, w, h));
    }

    private static void Place(RectTransform rect, Rect box)
    {
        rect.anchoredPosition = new Vector2(box.x, -box.y);
        rect.sizeDelta = new Vector2(box.width, box.height);
    }

    // ---------- 작은 도우미 ----------
    private static Font ArchiveFont => activeFont != null ? activeFont : GameFont.Legacy; // CRT: 갈무리(설정창·도감과 같은 글꼴)

    private Button MakeButton(GameObject go, Graphic target)
    {
        var b = go.AddComponent<Button>();
        b.targetGraphic = target;
        var colors = b.colors;
        colors.normalColor = Color.white; colors.highlightedColor = colors.selectedColor = new Color(.8f, .88f, 1f);
        colors.pressedColor = new Color(.6f, .7f, 1f); colors.fadeDuration = .08f;
        b.colors = colors;
        return b;
    }

    private static Vector2 V(float x, float y) => new Vector2(x, y);
    private static Vector2[] ChamferCorners(float w, float h, float c)
    {
        float cx = c / w, cy = c / h;
        return new[] { V(cx, 1), V(1 - cx, 1), V(1, 1 - cy), V(1, cy), V(1 - cx, 0), V(cx, 0), V(0, cy), V(0, 1 - cy) };
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

    private static Image Img(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = false; return image;
    }
    private static RawImage Raw(Transform parent, string name, float x, float y, float w, float h, Texture texture)
    {
        var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
        image.texture = texture; image.raycastTarget = false; return image;
    }
    private static MenuShape Shape(Transform parent, string name, float x, float y, float w, float h, Color color, Vector2[] corners)
    {
        var shape = Rect(parent, name, x, y, w, h).gameObject.AddComponent<MenuShape>();
        shape.corners = corners; shape.color = color; shape.raycastTarget = false; return shape;
    }
    private static MenuShape Outline(RectTransform target, Color color, float width)
    {
        var r = Rect(target, "Outline", 0, 0, 0, 0); Stretch(r);
        var s = r.gameObject.AddComponent<MenuShape>(); s.outlineWidth = width; s.color = color; s.raycastTarget = false; return s;
    }
    private static Text Label(Transform parent, string name, float x, float y, float w, float h, string text, int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal)
    {
        var t = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        t.font = ArchiveFont; t.text = text; t.fontSize = activeFont != null ? Mathf.Max(11, Mathf.RoundToInt(size / 11f) * 11) : size; // 픽셀 글꼴은 11의 배수 크기에서 선명하다
        t.color = color; t.alignment = anchor; t.fontStyle = FontStyle.Normal; // 픽셀 글꼴은 굵게 하면 뭉개진다(style은 무시)
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false;
        return t;
    }

    // ---------- 픽셀 그림 (코드로 생성) ----------
    private static class PixelArt
    {
        private static Texture2D figure, lockedFigure, person, padlock, magnifier, chevron, cross;
        public static Texture2D Figure => figure != null ? figure : figure = Silhouette(false);
        public static Texture2D LockedFigure => lockedFigure != null ? lockedFigure : lockedFigure = Silhouette(true);
        public static Texture2D Person => person != null ? person : person = Icon(12, (x, y) =>
            Sq(x - 5.5f, y - 3.2f, 2.6f) || (y >= 7 && Sq((x - 5.5f) * .75f, y - 12.5f, 5.6f)));
        public static Texture2D Padlock => padlock != null ? padlock : padlock = Icon(12, (x, y) =>
            (y >= 5 && y <= 11 && x >= 1 && x <= 10 && !(x >= 5 && x <= 6 && y >= 7 && y <= 9)) ||
            (y < 5 && y >= 0 && ((x >= 2 && x <= 3) || (x >= 8 && x <= 9) || (y <= 1 && x >= 3 && x <= 8))));
        public static Texture2D Magnifier => magnifier != null ? magnifier : magnifier = Icon(12, (x, y) =>
        { float d = Mathf.Sqrt((x - 4.5f) * (x - 4.5f) + (y - 4.5f) * (y - 4.5f)); return (d >= 2.6f && d <= 4.2f) || (x >= 7 && y >= 7 && Mathf.Abs(x - y) <= 1); });
        public static Texture2D Chevron => chevron != null ? chevron : chevron = Icon(12, (x, y) =>
            Mathf.Abs((2.5f + Mathf.Abs(y - 5.5f) * .9f) - x) <= 1.2f);

        public static Texture2D Cross => cross != null ? cross : cross = Icon(12, (x, y) =>
            Mathf.Abs(x - y) <= 1 || Mathf.Abs(x - (11 - y)) <= 1);

        private static bool Sq(float dx, float dy, float r) => dx * dx + dy * dy <= r * r;

        private static Texture2D Icon(int size, Func<int, int, bool> on)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[(size - 1 - y) * size + x] = on(x, y) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            return Make(size, size, px);
        }

        // 32x48 픽셀 인물 실루엣. y는 위에서부터.
        private static bool Body(int x, int y)
        {
            float cx = 15.5f;
            if (Sq((x - cx) / 6.3f, (y - 9f) / 7.4f, 1f)) return true;             // 머리
            if (Mathf.Abs(x - cx) <= 2.5f && y >= 15 && y <= 19) return true;      // 목
            if (y >= 18 && y <= 21 && Mathf.Abs(x - cx) <= 10.5f - (21 - y) * 1.2f) return true; // 어깨
            if (y >= 20 && y <= 33 && Mathf.Abs(x - cx) <= 7.5f - (y - 20) * .08f) return true;  // 몸통
            if (y >= 21 && y <= 35 && Mathf.Abs(x - cx) >= 8.5f && Mathf.Abs(x - cx) <= 11.5f) return true; // 팔
            if (y >= 33 && y <= 45 && Mathf.Abs(x - cx) >= 1f && Mathf.Abs(x - cx) <= 6.5f) return true;  // 다리
            if (y >= 45 && y <= 47 && Mathf.Abs(x - cx) >= 1f && Mathf.Abs(x - cx) <= 7.5f) return true;  // 발
            return false;
        }

        private static Texture2D Silhouette(bool locked)
        {
            const int W = 32, H = 48;
            var rng = new System.Random(locked ? 91 : 17);
            var shift = new int[H];
            for (int y = 0; y < H; y++) shift[y] = locked && rng.NextDouble() < .16 ? rng.Next(-1, 2) : 0;
            bool On(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && Body(x - shift[y], y);
            var px = new Color32[W * H];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color32 c = clear;
                    if (On(x, y))
                    {
                        bool edge = !On(x - 1, y) || !On(x + 1, y) || !On(x, y - 1) || !On(x, y + 1);
                        if (locked)
                            c = edge ? new Color32(150, 26, 30, 255) : (y % 3 == 0 ? new Color32(48, 7, 9, 255) : new Color32(70, 11, 14, 255));
                        else
                        {
                            bool lit = !On(x - 2, y) && !edge;                 // 왼쪽 위 빛
                            bool shade = !On(x + 2, y) && !edge;               // 오른쪽 그늘
                            c = edge ? new Color32(18, 19, 21, 255) : lit ? new Color32(112, 118, 126, 255)
                                : shade ? new Color32(58, 62, 68, 255) : new Color32(82, 87, 94, 255);
                            if (!edge && y >= 21 && y <= 23 && x >= 10 && x <= 21) c = new Color32(66, 70, 77, 255); // 어깨 띠
                        }
                    }
                    px[(H - 1 - y) * W + x] = c;
                }
            return Make(W, H, px);
        }

        private static Texture2D Make(int w, int h, Color32[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }
    }
}
