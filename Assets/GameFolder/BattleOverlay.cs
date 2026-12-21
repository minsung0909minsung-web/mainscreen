using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전투 화면 위에 얹는 우리 쪽 화면: 전투 BGM + 왼쪽 위 가방 버튼(지금까지 얻은 아이템 창).
// BattleBridge가 전투를 열 때 만들고, 전투가 끝나면 지운다. 전투 씬과 따로 있는 캔버스라 전투 쪽 파일은 건드리지 않는다.
public class BattleOverlay : MonoBehaviour
{
    public static BattleOverlay Instance { get; private set; }
    public bool BagOpen => panel != null && panel.activeSelf;
    public Button BagButton { get; private set; }
    public Button GodSkipButton { get; private set; }
    public Button CloseButton { get; private set; }
    public int ListedItems { get; private set; }

    private AudioSource bgm;
    private float bgmTarget;
    private TMP_FontAsset font;
    private GameObject panel;
    private RectTransform list;
    private TMP_Text countText, bagCount;

    static readonly Color Text = new Color(.97f, .98f, 1f), Dim = new Color(.68f, .76f, 1f), Line = new Color(1, 1, 1, .24f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    public static BattleOverlay Create(AudioClip music, TMP_FontAsset font)
    {
        if (Instance != null) Destroy(Instance.gameObject);
        var go = new GameObject("BattleOverlay", typeof(RectTransform));
        Instance = go.AddComponent<BattleOverlay>();
        Instance.font = font;
        Instance.Build();
        Instance.PlayMusic(music);
        return Instance;
    }

    public void Close(float fadeSeconds = .6f)
    {
        if (Instance == this) Instance = null;
        if (bgm != null) { bgm.transform.SetParent(null); bgm.gameObject.AddComponent<MusicFadeOut>().Begin(bgm, fadeSeconds); bgm = null; }
        Destroy(gameObject);
    }

    // ---------- 전투 BGM ----------
    private void PlayMusic(AudioClip clip)
    {
        if (clip == null) return;
        var go = new GameObject("BattleBgm");
        go.transform.SetParent(transform, false);
        bgm = go.AddComponent<AudioSource>();
        bgm.clip = clip; bgm.loop = true; bgm.playOnAwake = false; bgm.volume = 0;
        bgmTarget = .7f;
        bgm.Play();
    }

    public float MusicVolume => bgm != null ? bgm.volume : 0f;
    public bool MusicPlaying => bgm != null && bgm.isPlaying;

    private void Update()
    {
        if (bgm != null)
        {
            float target = bgmTarget * GameSettings.Current.master * GameSettings.Current.bgm;
            bgm.volume = Mathf.MoveTowards(bgm.volume, target, Time.unscaledDeltaTime * .8f); // 1초 남짓 서서히 커진다
        }
    }

    private sealed class MusicFadeOut : MonoBehaviour
    {
        public void Begin(AudioSource source, float seconds) => StartCoroutine(Run(source, seconds));
        private IEnumerator Run(AudioSource source, float seconds)
        {
            float start = source.volume;
            for (float t = 0; t < 1 && source != null; t += Time.unscaledDeltaTime / Mathf.Max(.01f, seconds)) { source.volume = start * (1 - t); yield return null; }
            Destroy(gameObject);
        }
    }

    // ---------- 가방 ----------
    public void ToggleBag() { if (BagOpen) CloseBag(); else OpenBag(); }

    public void OpenBag()
    {
        Refresh();
        panel.SetActive(true);
        GameSfx.PauseOpen();
    }

    public void CloseBag()
    {
        if (!BagOpen) return;
        panel.SetActive(false);
        GameSfx.PauseClose();
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 400; // 전투 화면 위, 페이드 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var root = (RectTransform)transform;

        // 왼쪽 위(전투 정보 칸 아래) 가방 버튼
        var bag = Box(root, "BagButton", new Color(.02f, .05f, .26f, .92f), 24, 100, 92, 92);
        Edge(bag.rectTransform, new Color(.7f, .78f, 1f, .7f), 2);
        BagButton = bag.gameObject.AddComponent<Button>(); BagButton.targetGraphic = bag;
        Tint(BagButton);
        BagButton.onClick.AddListener(() => { GameSfx.Press(); ToggleBag(); });
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        Place(icon.rectTransform, bag.transform, 14, 10, 64, 64); icon.texture = BagIcon(); icon.raycastTarget = false;
        bagCount = Label(bag.transform, "Count", "0", 48, 62, 40, 28, 22, Text, TextAlignmentOptions.BottomRight);
        Label(root, "BagHint", "가방", 24, 194, 92, 26, 22, Dim, TextAlignmentOptions.Center);

        // 갓 모드일 때만: 가방 아래 '전투 스킵'(바로 승리)
        if (GodMode.Enabled)
        {
            var skip = Box(root, "GodSkipBattle", new Color(.32f, .06f, .1f, .92f), 24, 230, 200, 56);
            GodSkipButton = skip.gameObject.AddComponent<Button>(); GodSkipButton.targetGraphic = skip;
            Tint(GodSkipButton);
            GodSkipButton.onClick.AddListener(() =>
            {
                GameSfx.Press();
                var bm = FindFirstObjectByType<BattleSystem.BattleManager>();
                if (bm != null) bm.GodWin();
            });
            Label(skip.transform, "Label", "GOD · 전투 스킵 >", 0, 0, 200, 56, 22, new Color(1f, .85f, .55f), TextAlignmentOptions.Center);
        }

        // 아이템 창(설정창·도감과 같은 파란 CRT 느낌)
        panel = new GameObject("BagWindow", typeof(RectTransform));
        var p = (RectTransform)panel.transform; p.SetParent(root, false); Stretch(p);
        var dim = panel.AddComponent<Image>(); dim.color = new Color(0, .01f, .06f, .62f);
        var dimButton = panel.AddComponent<Button>(); dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(CloseBag); // 창 바깥을 누르면 닫힌다
        const float W = 1120, H = 760;
        var win = Box(p, "Window", new Color(.84f, .89f, 1f), 0, 0, W, H);
        var w = win.rectTransform; w.anchorMin = w.anchorMax = w.pivot = new Vector2(.5f, .5f); w.anchoredPosition = Vector2.zero;
        win.raycastTarget = true; // 창 안을 눌러도 닫히지 않게
        var inner = Box(w, "Inner", new Color(.03f, .06f, .32f), 6, 6, W - 12, H - 12);
        var screen = new GameObject("Screen", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        Place(screen.rectTransform, w, 10, 10, W - 20, H - 20); screen.texture = ScreenTexture(); screen.raycastTarget = false;
        Label(w, "Title", "가방  >", 56, 18, 600, 90, 55, Text, TextAlignmentOptions.MidlineLeft);
        countText = Label(w, "Count", "", 60, 96, 600, 30, 22, Dim, TextAlignmentOptions.MidlineLeft);
        var x = Box(w, "CloseButton", new Color(1, 1, 1, 0), W - 120, 30, 80, 70);
        CloseButton = x.gameObject.AddComponent<Button>(); CloseButton.targetGraphic = x; Tint(CloseButton);
        CloseButton.onClick.AddListener(() => { GameSfx.Press(); CloseBag(); });
        Label(x.transform, "Label", "X", 0, 0, 80, 70, 44, Text, TextAlignmentOptions.Center);
        Box(w, "HeaderLine", Line, 40, 134, W - 80, 2);

        // 목록(스크롤)
        var view = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D)).GetComponent<RectTransform>();
        Place(view, w, 40, 150, W - 96, H - 190); view.GetComponent<Image>().color = Color.clear;
        list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
        list.SetParent(view, false); list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(.5f, 1); list.offsetMin = list.offsetMax = Vector2.zero;
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>(); layout.spacing = 12; layout.padding = new RectOffset(8, 8, 8, 8);
        layout.childControlHeight = true; layout.childControlWidth = true; layout.childForceExpandHeight = false;
        list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = view.gameObject.AddComponent<ScrollRect>(); scroll.content = list; scroll.viewport = view; scroll.horizontal = false; scroll.scrollSensitivity = 50; scroll.movementType = ScrollRect.MovementType.Clamped;

        var scan = new GameObject("Scanlines", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        Place(scan.rectTransform, w, 10, 10, W - 20, H - 20); scan.texture = Scanlines(); scan.uvRect = new Rect(0, 0, 1, H / 4f); scan.color = new Color(1, 1, 1, .3f); scan.raycastTarget = false;
        panel.SetActive(false);
        Refresh();
    }

    public void Refresh()
    {
        var items = RunInventory.Items;
        bagCount.text = items.Count.ToString();
        if (list == null) return;
        for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
        countText.text = $"INVENTORY   ·   아이템 {items.Count}개   ·   효과는 전투에 바로 적용됩니다";
        ListedItems = 0;
        if (items.Count == 0)
        {
            var empty = Row(110);
            Label(empty, "Empty", "아직 얻은 아이템이 없습니다.", 20, 0, 900, 110, 33, Dim, TextAlignmentOptions.MidlineLeft);
            return;
        }
        foreach (var item in items)
        {
            if (item == null) continue;
            var row = Row(128);
            var back = row.gameObject.AddComponent<Image>(); back.color = new Color(.02f, .05f, .3f, .55f); back.raycastTarget = false;
            var color = ItemData.RarityColor(item.rarity);
            var frame = Box(row, "IconFrame", new Color(.01f, .03f, .18f, .9f), 12, 12, 104, 104);
            Edge(frame.rectTransform, color, 3);
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            Place(icon.rectTransform, frame.transform, 10, 10, 84, 84); icon.sprite = item.icon; icon.preserveAspect = true; icon.raycastTarget = false;
            icon.enabled = item.icon != null;
            if (item.icon == null) Label(frame.transform, "Unknown", "?", 0, 0, 104, 104, 55, Dim, TextAlignmentOptions.Center);
            Label(row, "Name", $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{item.displayName}</color>   <size=22>{ItemData.RarityName(item.rarity)}</size>", 136, 10, 860, 44, 33, Text, TextAlignmentOptions.MidlineLeft);
            var effect = Label(row, "Effect", item.effect, 136, 54, 860, 70, 22, Dim, TextAlignmentOptions.TopLeft);
            effect.textWrappingMode = TextWrappingModes.Normal;
            ListedItems++;
        }
    }

    private RectTransform Row(float height)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        row.SetParent(list, false);
        row.GetComponent<LayoutElement>().preferredHeight = height;
        return row;
    }

    // ---------- 만들기 도구 ----------
    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    private static void Place(RectTransform r, Transform parent, float x, float y, float w, float h)
    {
        r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
    }
    private static Image Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Place(img.rectTransform, parent, x, y, w, h); img.color = color; img.raycastTarget = color.a > 0 || name.EndsWith("Button");
        return img;
    }
    private static void Edge(RectTransform r, Color color, float width)
    {
        foreach (var (x, y, w, h, n) in new[] { (0f, 0f, 1f, 0f, "T"), (0f, 1f, 1f, 1f, "B"), (0f, 0f, 0f, 1f, "L"), (1f, 0f, 1f, 1f, "R") })
        {
            var e = new GameObject("Edge" + n, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var t = e.rectTransform; t.SetParent(r, false);
            t.anchorMin = new Vector2(x, 1 - h); t.anchorMax = new Vector2(w, 1 - y); t.pivot = new Vector2(.5f, .5f);
            bool horizontal = n == "T" || n == "B";
            t.sizeDelta = horizontal ? new Vector2(0, width) : new Vector2(width, 0); t.anchoredPosition = Vector2.zero;
            e.color = color; e.raycastTarget = false;
        }
    }
    private TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color, TextAlignmentOptions align)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Place(t.rectTransform, parent, x, y, w, h);
        if (font != null) t.font = font;
        t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false; t.richText = true;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
    private static void Tint(Button b)
    {
        var c = b.colors; c.normalColor = Color.white; c.highlightedColor = c.selectedColor = new Color(1.25f, 1.3f, 1.5f); c.pressedColor = new Color(.75f, .8f, 1f); c.colorMultiplier = 1.5f; c.fadeDuration = .06f; b.colors = c;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
    }

    private static Texture2D screenTex, scanTex, bagTex;
    private static Texture2D ScreenTexture()
    {
        if (screenTex != null) return screenTex;
        const int W = 128, H = 72;
        screenTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
        var px = new Color[W * H];
        Color edge = new Color(.008f, .02f, .32f), mid = new Color(.03f, .09f, .72f), hot = new Color(.2f, .38f, 1f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f), v = y / (H - 1f), dx = (u - .55f) * 1.15f, dy = (v - .52f) * 1.05f;
                float glow = Mathf.Exp(-(dx * dx + dy * dy) * 9f);
                var c = Color.Lerp(edge, mid, Mathf.Clamp01(.35f + glow)); c = Color.Lerp(c, hot, glow * .5f); c.a = 1; px[y * W + x] = c;
            }
        screenTex.SetPixels(px); screenTex.Apply();
        return screenTex;
    }
    private static Texture2D Scanlines()
    {
        if (scanTex != null) return scanTex;
        scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        scanTex.SetPixels(new[] { new Color(0, 0, 0, .35f), Color.clear, Color.clear, new Color(0, 0, 0, .12f) }); scanTex.Apply();
        return scanTex;
    }
    // 16x16 픽셀 배낭
    private static Texture2D BagIcon()
    {
        if (bagTex != null) return bagTex;
        string[] art =
        {
            "................",
            "......####......",
            ".....#....#.....",
            ".....#....#.....",
            "...##########...",
            "..#oooooooooo#..",
            ".#oooooooooooo#.",
            ".#oo########oo#.",
            ".#oo#hhhhhh#oo#.",
            ".#oo#hh##hh#oo#.",
            ".#oo########oo#.",
            ".#oooooooooooo#.",
            ".#oooooooooooo#.",
            ".#dddddddddddd#.",
            "..############..",
            "................",
        };
        bagTex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                char c = art[15 - y][x];
                bagTex.SetPixel(x, y, c == '#' ? new Color32(40, 26, 16, 255) : c == 'o' ? new Color32(150, 104, 58, 255) : c == 'h' ? new Color32(201, 151, 86, 255) : c == 'd' ? new Color32(104, 70, 38, 255) : new Color32(0, 0, 0, 0));
            }
        bagTex.Apply();
        return bagTex;
    }
}
