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

    [Header("Ruined lab theme")]
    [Tooltip("금 간 콘크리트(배경과 카드 질감). CharacterArchiveInstaller가 RuinedLabArt에서 채운다.")]
    public Texture2D concrete;
    [Tooltip("벽과 카드에 번진 얼룩 그림들")]
    public Texture2D[] stains = new Texture2D[0];

    [Header("Colors")]
    public Color background = new Color(.05f, .048f, .046f);
    public Color accent = new Color(.72f, .1f, .08f);
    public Color accentDark = new Color(.36f, .045f, .035f);
    public Color frame = new Color(.43f, .41f, .38f);
    public Color line = new Color(.32f, .3f, .28f);
    [Tooltip("콘크리트 텍스처가 있으면 카드 질감에 곱해지는 색")]
    public Color cardFill = new Color(.3f, .29f, .275f);
    public Color cardSelected = new Color(.5f, .1f, .08f);
    public Color textLight = new Color(.88f, .86f, .81f);
    public Color textDim = new Color(.62f, .6f, .56f);

    public event Action BackRequested;

    private class Card
    {
        public CharacterData data;
        public GameObject root, redacted;
        public Button button;
        public MenuShape fill, border;
        public MenuShape[] glow;
        public RawImage portrait, statusIcon;
        public Rect portraitBox;
        public Text code, status, title, role, description;
    }

    private const float CardW = 434, CardH = 680, Chamfer = 14;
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
    private Text detailCode, detailName, detailRole, detailStats, detailDescription;
    private Button detailClose;
    private DetailCard[] detailCards;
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

    // 메인 메뉴의 Esc/뒤로: 상세창이 열려 있으면 그것만 닫고 true
    public bool HandleBack()
    {
        if (!DetailOpen) return false;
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
        countText.text = $"{UnlockedCount:00} / {roster.Length:00} SUBJECTS UNLOCKED";
        emptyText.gameObject.SetActive(VisibleCount == 0);
    }

    private static bool Contains(string source, string query) =>
        !string.IsNullOrEmpty(source) && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

    private void Style(MenuShape fill, MenuShape border, Text text, bool active)
    {
        fill.color = active ? accentDark : new Color(.06f, .058f, .055f, .9f);
        border.color = active ? accent : frame;
        text.color = active ? textLight : textDim;
    }

    private void Paint(Card c, bool unlocked)
    {
        var d = c.data;
        bool isSelected = c == selected;
        c.code.text = string.IsNullOrEmpty(d.code) ? "UNKNOWN" : d.code;
        c.status.text = unlocked ? "UNLOCKED" : "LOCKED";
        c.status.color = unlocked ? textDim : accent;
        c.statusIcon.texture = unlocked ? PixelArt.Person : PixelArt.Padlock;
        c.statusIcon.color = unlocked ? textDim : accent;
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
            c.title.text = $"{c.code.text} \u201C{d.displayName}\u201D";
            c.role.text = d.role;
            c.description.text = d.description;
        }
        else
        {
            c.title.text = "UNKNOWN SUBJECT";
            c.role.text = "IDENTITY REDACTED";
            c.description.text = "Insufficient data.\nAccess restricted.";
        }
        c.title.color = textLight;
        c.role.color = textDim;
        c.description.color = unlocked ? textLight * .92f : textDim;
        c.fill.color = isSelected ? cardSelected : cardFill;
        c.border.color = isSelected ? accent : frame;
        foreach (var g in c.glow) g.enabled = isSelected;
    }

    // ---------- 화면 만들기 ----------
    private void Build()
    {
        if (built) return;
        built = true;
        var bg = GetComponent<Image>();
        if (bg == null) bg = gameObject.AddComponent<Image>();
        bg.color = background; bg.raycastTarget = true; // 뒤쪽 메인 화면 클릭 차단

        if (concrete != null)
        {
            var wall = Rect(transform, "ConcreteWall", 0, 0, 0, 0); Stretch(wall);
            var wallImage = wall.gameObject.AddComponent<RawImage>(); wallImage.raycastTarget = false;
            wallImage.texture = concrete; wallImage.color = new Color(.62f, .6f, .58f); wallImage.uvRect = new Rect(0, 0, 3f, 1.7f);
        }
        else cardFill = new Color(.055f, .057f, .062f);
        layout = Rect(transform, "ArchiveLayout", 0, 0, 1920, 1080);
        layout.anchorMin = layout.anchorMax = layout.pivot = Vector2.one * .5f;
        layout.anchoredPosition = Vector2.zero;
        // 벽에 번진 얼룩(카드 뒤)
        Stain(layout, 4, 260, 1010, 900, 0, .8f);
        Stain(layout, 3, 820, 110, 420, 0, .7f);
        Stain(layout, 0, 1650, 980, 640, 20, .6f);

        BuildHeader();
        BuildGrid();
        BuildFooter();
        foreach (var d in roster) if (d != null) cards.Add(BuildCard(d));
        BuildDetail();
    }

    private RawImage Stain(Transform parent, int variant, float x, float y, float size, float rotation, float alpha)
    {
        if (stains == null || stains.Length == 0) return null;
        var tex = stains[Mathf.Abs(variant) % stains.Length];
        if (tex == null) return null;
        var rect = Rect(parent, "Stain", 0, 0, size, size);
        rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = new Vector2(x, -y);
        rect.localEulerAngles = new Vector3(0, 0, rotation);
        var image = rect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false;
        image.texture = tex; image.color = new Color(1, 1, 1, alpha);
        return image;
    }

    private void BuildHeader()
    {
        Shape(layout, "Slash1", 26, 18, 28, 40, accent * .85f, new[] { V(.55f, 1), V(1, 1), V(.45f, 0), V(0, 0) });
        Shape(layout, "Slash2", 50, 18, 28, 40, accent * .85f, new[] { V(.55f, 1), V(1, 1), V(.45f, 0), V(0, 0) });
        Label(layout, "Title", 100, 6, 700, 64, "SUBJECT ARCHIVE", 42, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        Img(layout, "HeaderLine", 0, 76, 1920, 2, line);

        // 검색창
        var box = Rect(layout, "Search", 1158, 15, 398, 48);
        var boxFill = box.gameObject.AddComponent<Image>(); boxFill.color = new Color(.045f, .046f, .05f);
        Outline(box, frame * .9f, 2);
        var icon = Raw(box, "Icon", 16, 12, 24, 24, PixelArt.Magnifier); icon.color = textDim;
        var placeholder = Label(box, "Placeholder", 54, 0, 330, 48, "Search subject...", 22, textDim * .9f, TextAnchor.MiddleLeft);
        var input = Label(box, "Text", 54, 0, 330, 48, "", 22, textLight, TextAnchor.MiddleLeft);
        input.supportRichText = false;
        search = box.gameObject.AddComponent<InputField>();
        search.targetGraphic = boxFill; search.textComponent = input; search.placeholder = placeholder;
        search.caretColor = accent; search.selectionColor = new Color(accent.r, accent.g, accent.b, .35f);
        search.characterLimit = 24;
        search.onValueChanged.AddListener(_ => { Refresh(); scroll.verticalNormalizedPosition = 1f; });

        Img(layout, "SearchDivider", 1590, 22, 2, 34, line * 1.4f);
        allButton = Toggle("AllButton", 1622, 100, "ALL", out allFill, out allBorder, out allText);
        allButton.onClick.AddListener(() => SetUnlockedOnly(false));
        unlockedButton = Toggle("UnlockedButton", 1734, 162, "UNLOCKED", out unlockedFill, out unlockedBorder, out unlockedText);
        unlockedButton.onClick.AddListener(() => SetUnlockedOnly(true));
    }

    private Button Toggle(string name, float x, float w, string text, out MenuShape fill, out MenuShape border, out Text label)
    {
        var rect = Rect(layout, name, x, 15, w, 48);
        fill = rect.gameObject.AddComponent<MenuShape>(); fill.raycastTarget = true;
        border = Outline(rect, frame, 2);
        label = Label(rect, "Label", 0, 0, w, 48, text, 22, textLight, TextAnchor.MiddleCenter);
        return MakeButton(fill.gameObject, border);
    }

    private void BuildGrid()
    {
        var view = Rect(layout, "Viewport", 50, 108, 1810, 896);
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

        emptyText = Label(view, "Empty", 0, 380, 1810, 60, "NO MATCHING SUBJECTS", 28, textDim, TextAnchor.MiddleCenter);

        // 오른쪽 스크롤바
        var track = Rect(layout, "Scrollbar", 1874, 112, 8, 884);
        track.gameObject.AddComponent<Image>().color = new Color(.16f, .165f, .17f);
        var area = Rect(track, "SlidingArea", 0, 0, 0, 0); Stretch(area);
        var handle = Rect(area, "Handle", 0, 0, 0, 0); Stretch(handle);
        var handleImage = handle.gameObject.AddComponent<Image>(); handleImage.color = accent * .9f;
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle; bar.targetGraphic = handleImage; bar.direction = Scrollbar.Direction.BottomToTop;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };

        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = view; scroll.horizontal = false;
        scroll.verticalScrollbar = bar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
    }

    private void BuildFooter()
    {
        Img(layout, "FooterLine", 0, 1008, 1920, 2, line);
        var back = Rect(layout, "BackButton", 18, 1016, 176, 58);
        var fill = back.gameObject.AddComponent<Image>(); fill.color = Color.clear;
        Raw(back, "Arrow", 14, 17, 14, 24, PixelArt.Chevron).color = textLight;
        Label(back, "Label", 46, 0, 130, 58, "BACK", 32, textLight, TextAnchor.MiddleLeft);
        backButton = MakeButton(back.gameObject, fill);
        var colors = backButton.colors; colors.normalColor = Color.clear;
        colors.highlightedColor = colors.selectedColor = new Color(accent.r, accent.g, accent.b, .18f);
        colors.pressedColor = new Color(accent.r, accent.g, accent.b, .35f); backButton.colors = colors;
        backButton.onClick.AddListener(() => BackRequested?.Invoke());
        Img(layout, "FooterDivider", 198, 1022, 2, 46, line * 1.4f);
        countText = Label(layout, "Count", 1000, 1016, 890, 58, "", 32, textLight, TextAnchor.MiddleRight);
    }

    private Card BuildCard(CharacterData data)
    {
        var c = new Card { data = data };
        var root = new GameObject(data.name, typeof(RectTransform)) { layer = 5 };
        root.transform.SetParent(scroll.content, false);
        c.root = root;
        var corners = ChamferCorners(CardW, CardH, Chamfer);
        c.glow = new MenuShape[3];
        for (int i = 0; i < 3; i++)
        {
            float grow = 4 + i * 4;
            var g = Shape(root.transform, "Glow" + i, -grow, -grow, CardW + grow * 2, CardH + grow * 2, new Color(accent.r, accent.g, accent.b, .16f - i * .045f),
                ChamferCorners(CardW + grow * 2, CardH + grow * 2, Chamfer + grow * .6f));
            c.glow[i] = g;
        }
        c.fill = Shape(root.transform, "Fill", 0, 0, CardW, CardH, cardFill, corners); c.fill.raycastTarget = true;
        int seed = cards.Count;
        if (concrete != null)
        {
            // 카드마다 콘크리트의 다른 부분을 쓴다
            var rng = new System.Random(seed * 31 + 5);
            c.fill.texture = concrete;
            c.fill.uvRect = new Rect((float)rng.NextDouble(), (float)rng.NextDouble(), CardW / 512f, CardH / 512f);
        }
        c.border = Shape(root.transform, "Border", 0, 0, CardW, CardH, frame, corners); c.border.outlineWidth = 2;
        c.border.wear = .5f; c.border.wearSeed = seed * 97 + 3; // 군데군데 벗겨진 테두리
        var t = root.transform;

        c.code = Label(t, "Code", 24, 12, 240, 44, "", 30, textLight, TextAnchor.MiddleLeft);
        c.status = Label(t, "Status", 180, 16, CardW - 24 - 180, 36, "", 22, textDim, TextAnchor.MiddleRight);
        c.statusIcon = Raw(t, "StatusIcon", 300, 23, 22, 22, PixelArt.Person);
        Img(t, "LineTop", 18, 60, CardW - 36, 2, line);

        c.portraitBox = new Rect(24, 84, CardW - 48, 376);
        c.portrait = Raw(t, "Portrait", (CardW - 224) / 2, 100, 224, 336, PixelArt.Figure);

        // 잠긴 캐릭터: 모서리 괄호 + REDACTED 표시
        var red = Rect(t, "Redacted", 0, 0, CardW, CardH); c.redacted = red.gameObject;
        float bl = 92, bt = 172, br = CardW - 92, bb = 392, arm = 26, thick = 3;
        foreach (var (x, y, sx, sy) in new[] { (bl, bt, 1, 1), (br, bt, -1, 1), (bl, bb, 1, -1), (br, bb, -1, -1) })
        {
            Img(red, "BracketH", sx > 0 ? x : x - arm, sy > 0 ? y : y - thick, arm, thick, accent);
            Img(red, "BracketV", sx > 0 ? x : x - thick, sy > 0 ? y : y - arm, thick, arm, accent);
        }
        var tag = Rect(red, "Tag", (CardW - 206) / 2, 258, 206, 50);
        tag.gameObject.AddComponent<Image>().color = new Color(.12f, .02f, .03f, .92f);
        Outline(tag, accent, 2);
        Label(tag, "Label", 0, 0, 206, 50, "REDACTED", 28, accent, TextAnchor.MiddleCenter);

        Img(t, "LineMid", 18, 474, CardW - 36, 2, line);
        c.title = Label(t, "Name", 22, 484, CardW - 40, 48, "", 31, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        c.role = Label(t, "Role", 24, 530, CardW - 44, 32, "", 21, textDim, TextAnchor.MiddleLeft);
        Img(t, "LineBottom", 18, 570, CardW - 36, 2, line);
        c.description = Label(t, "Description", 24, 580, CardW - 46, 88, "", 21, textLight, TextAnchor.UpperLeft);
        c.description.lineSpacing = 1.1f;

        // 몇몇 카드에는 옅은 물자국(글자를 덜 가리도록 모서리 쪽)
        if (seed % 3 == 0) Stain(t, seed % 3, seed % 2 == 0 ? CardW - 90 : 100, seed % 4 == 0 ? 170 : 430, 220, seed * 47, .45f);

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
        var dim = root.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, .72f);
        var dimButton = root.gameObject.AddComponent<Button>(); dimButton.transition = Selectable.Transition.None;
        dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
        dimButton.onClick.AddListener(CloseDetail); // 창 바깥을 누르면 닫힌다
        detailGroup = root.gameObject.AddComponent<CanvasGroup>();

        detailPanel = Rect(root, "Panel", 0, 0, DW, DH);
        detailPanel.anchorMin = detailPanel.anchorMax = detailPanel.pivot = new Vector2(.5f, .5f);
        detailPanel.anchoredPosition = Vector2.zero;
        var block = detailPanel.gameObject.AddComponent<Image>(); block.color = new Color(.045f, .043f, .041f, .97f); // 창 안 클릭은 닫지 않음
        if (concrete != null)
        {
            var slab = Raw(detailPanel, "Concrete", 0, 0, DW, DH, concrete);
            slab.color = new Color(.42f, .4f, .38f, .55f); slab.uvRect = new Rect(.2f, .3f, DW / 512f, DH / 512f);
        }
        Stain(detailPanel, 4, 300, DH - 60, 640, 0, .55f);
        Stain(detailPanel, 0, DW - 380, 120, 300, 40, .35f);
        var outer = Outline(detailPanel, frame, 4); outer.wear = .4f; outer.wearSeed = 11;

        // 왼쪽: 캐릭터
        var pBox = Rect(detailPanel, "PortraitFrame", 44, 40, 416, 540);
        var pFill = pBox.gameObject.AddComponent<Image>(); pFill.color = new Color(.025f, .024f, .023f, .92f);
        var pLine = Outline(pBox, frame, 3); pLine.wear = .45f; pLine.wearSeed = 21;
        detailPortraitBox = new Rect(56, 52, 392, 516);
        detailPortrait = Raw(detailPanel, "Portrait", 56, 52, 392, 516, PixelArt.Figure);

        var nameBar = Rect(detailPanel, "NameBar", 44, 600, 416, 86);
        nameBar.gameObject.AddComponent<Image>().color = accentDark;
        var nLine = Outline(nameBar, accent, 3); nLine.wear = .35f; nLine.wearSeed = 31;
        detailCode = Label(nameBar, "Code", 22, 6, 380, 30, "", 22, textDim, TextAnchor.MiddleLeft);
        detailName = Label(nameBar, "Name", 22, 32, 380, 50, "", 38, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);

        // 오른쪽 위: 정보
        float rx = 520, rw = DW - BarW - rx - 44;
        detailRole = Label(detailPanel, "Role", rx, 40, rw, 40, "", 28, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        detailStats = Label(detailPanel, "Stats", rx, 84, rw, 34, "", 24, textDim, TextAnchor.MiddleLeft);
        detailDescription = Label(detailPanel, "Description", rx, 124, rw, 64, "", 22, textLight * .92f, TextAnchor.UpperLeft);
        Img(detailPanel, "InfoLine", rx, 196, rw, 2, line);
        Label(detailPanel, "CardsTitle", rx, 206, rw, 34, "UNIQUE CARDS", 24, textDim, TextAnchor.MiddleLeft, FontStyle.Bold);

        // 오른쪽: 고유 카드 4칸
        const float cw = 232, ch = 368, gap = 24;
        detailCards = new DetailCard[CharacterData.UniqueCardCount];
        for (int i = 0; i < detailCards.Length; i++)
            detailCards[i] = BuildDetailCard(i, rx + i * (cw + gap), 260, cw, ch);

        // 오른쪽 끝 세로 띠 = 닫기
        var bar = Rect(detailPanel, "CloseBar", DW - BarW, 0, BarW, DH);
        var barFill = bar.gameObject.AddComponent<Image>(); barFill.color = new Color(.02f, .02f, .02f, .96f);
        Img(bar, "Edge", 0, 0, 3, DH, frame * .8f);
        Raw(bar, "X", (BarW - 26) / 2, 26, 26, 26, PixelArt.Cross).color = textLight;
        var vertical = Label(bar, "Label", 0, 70, BarW, DH - 140, "C\nL\nO\nS\nE", 26, textDim, TextAnchor.MiddleCenter);
        vertical.lineSpacing = .9f;
        detailClose = MakeButton(bar.gameObject, barFill);
        var colors = detailClose.colors; colors.normalColor = Color.white;
        colors.highlightedColor = colors.selectedColor = new Color(1.6f, .5f, .45f); colors.pressedColor = new Color(2f, .4f, .35f);
        colors.colorMultiplier = 3; detailClose.colors = colors;
        detailClose.onClick.AddListener(CloseDetail);

        detailRoot.SetActive(false);
    }

    private DetailCard BuildDetailCard(int index, float x, float y, float w, float h)
    {
        var rect = Rect(detailPanel, "UniqueCard" + (index + 1), x, y, w, h);
        var dc = new DetailCard();
        var corners = ChamferCorners(w, h, 12);
        dc.fill = Shape(rect, "Fill", 0, 0, w, h, new Color(.03f, .029f, .028f, .92f), corners);
        dc.art = Rect(rect, "Art", 12, 48, w - 24, 200).gameObject.AddComponent<Image>();
        dc.art.preserveAspect = true; dc.art.raycastTarget = false;
        dc.index = Label(rect, "Index", 14, 8, w - 28, 32, $"CARD {index + 1:00}", 20, textDim, TextAnchor.MiddleLeft);
        dc.title = Label(rect, "Name", 14, 258, w - 28, 40, "", 24, textLight, TextAnchor.MiddleLeft, FontStyle.Bold);
        dc.body = Label(rect, "Description", 14, 300, w - 28, h - 310, "", 18, textDim, TextAnchor.UpperLeft);
        dc.border = Shape(rect, "Border", 0, 0, w, h, frame, corners); dc.border.outlineWidth = 2;
        dc.border.wear = .45f; dc.border.wearSeed = 40 + index * 7;
        return dc;
    }

    public void OpenDetail(CharacterData data)
    {
        Build();
        if (data == null) return;
        detailData = data;
        detailCode.text = string.IsNullOrEmpty(data.code) ? "UNKNOWN" : data.code;
        detailName.text = data.displayName;
        detailRole.text = data.role;
        detailStats.text = $"HP {data.maxHp}    ATK {data.attack}    DEF {data.defense}";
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

        for (int i = 0; i < detailCards.Length; i++)
        {
            var card = data.uniqueCards != null && i < data.uniqueCards.Length ? data.uniqueCards[i] : null;
            var dc = detailCards[i];
            bool empty = card == null || card.IsEmpty;
            dc.art.sprite = empty ? null : card.art;
            dc.art.enabled = !empty && card.art != null;
            dc.title.text = empty ? "EMPTY" : card.cardName;
            dc.title.color = empty ? textDim * .8f : textLight;
            dc.body.text = empty ? "카드 정보 없음" : card.description;
        }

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
    private static Font ArchiveFont => GameFont.Legacy; // 게임 기본 글꼴(둥근모꼴)

    private Button MakeButton(GameObject go, Graphic target)
    {
        var b = go.AddComponent<Button>();
        b.targetGraphic = target;
        var colors = b.colors;
        colors.normalColor = Color.white; colors.highlightedColor = colors.selectedColor = new Color(1f, .6f, .6f);
        colors.pressedColor = new Color(.8f, .45f, .45f); colors.fadeDuration = .08f;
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
        t.font = ArchiveFont; t.text = text; t.fontSize = size; t.color = color; t.alignment = anchor; t.fontStyle = FontStyle.Normal; // 픽셀 글꼴은 굵게 하면 뭉개진다(style은 무시)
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
