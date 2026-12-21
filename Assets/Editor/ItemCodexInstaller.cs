using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 도감(아이템 목록) 설치:
//  1) Items/Icons의 픽셀 그림을 스프라이트로 가져온다(작은 그림은 Point 필터, 압축 없음).
//  2) Data/Items에 아이템 에셋(ItemData)을 만든다. 이미 있는 에셋은 덮어쓰지 않는다(인스펙터에서 고친 글이 지켜진다).
//  3) MainMenuUI.prefab에 도감 창(ItemCodexScreen)을 만들고 메인 화면의 '도감' 버튼에 연결한다.
// 디자인은 설정창과 같은 파란 CRT 스타일(BlueCrtStyle). 다시 실행하면 도감 창만 새로 만든다.
public static partial class ItemCodexInstaller
{
    private const string IconFolder = "Assets/GameFolder/Items/Icons", DataFolder = "Assets/GameFolder/Data/Items";
    private const string ScreenName = "ItemCodexScreen";

    private const float W = 1600, H = 900, Bezel = 10, HeaderH = 140, FooterY = 780;
    private const float GridX = 40, GridY = 160, GridW = 880, GridH = 600, Cell = 180, Gap = 36;
    private const float DetailX = 972, DetailW = 588;
    private static readonly Color TextColor = BlueCrtStyle.Text, Dim = BlueCrtStyle.Dim, Line = BlueCrtStyle.Line;
    private static readonly Color Hover = new Color(1, 1, 1, .13f), Pressed = new Color(1, 1, 1, .26f);

    // (번호, id, 이름, 등급, 그림 파일, 분류, 한 줄 소개, 효과, 조합 재료 id, 안내)
    private struct Entry
    {
        public string id, name, icon, flavor, effect, note; public ItemRarity rarity; public string[] tags, recipe;
    }
    private static Entry E(string id, string name, ItemRarity rarity, string icon, string flavor, string effect, string[] tags = null, string[] recipe = null, string note = null) =>
        new Entry { id = id, name = name, rarity = rarity, icon = icon, flavor = flavor, effect = effect, tags = tags ?? new[] { "패시브" }, recipe = recipe ?? new string[0], note = note };

    private static readonly Entry[] Items =
    {
        E("bitter_root", "쓴 뿌리", ItemRarity.Rare, "bitter_root", "쓴 것이 몸에도 좋?다.", "아군 전체 최대 체력 20% 감소, 아군 전체 공격력 40% 증가"),
        E("poison_flower", "독초꽃", ItemRarity.Rare, "poison_flower", "니 꽃에 독을 탔어.",
            "아군이 스킬을 사용하면 20% 확률로 추가타. 추가타에는 독 디버프가 적용되며, 중첩될수록 강해지고, 매 턴마다 체력 10%(보스는 5%) 비례 데미지를 입힌다."),
        E("rebirth_seed", "환원씨", ItemRarity.Legendary, "rebirth_seed", "아카샤의 영향을 오랫동안 받아온 씨앗.",
            "처음 죽은 아군을 각성 상태로 부활. 코스트 제한 없이 스킬을 쓸 수 있지만, 매 턴마다 최대 체력의 20%가 깎인다. (약 5턴간 각성)", new[] { "패시브", "1회 사용" }),
        E("blood_sword", "피를 마시는 마검", ItemRarity.Common, "blood_sword", "여고생이 뭐든 먹여서 만족시켰다는 전설이 있다.",
            "피해가 20% 줄고(아군) 30% 흡혈 기능이 생긴다."),
        E("life_transfer", "생명전이장치", ItemRarity.Legendary, "life_transfer", "등가교환? 정답이다, 연금술사!",
            "아군이 하나 남은 경우 해당 아군에게 불사 적용. 이후 사망 시 공격력이 가장 높은 아군을 최대 체력으로 부활. (단, 피해 배율 50%)"),
        E("auto_pistol", "비상대응용 자동권총", ItemRarity.Common, "auto_pistol", "신식이다.", "공격 후 입힌 대미지의 2%만큼 추가 피해"),
        E("suppression_suit", "제압복", ItemRarity.Rare, "suppression_suit", "찌리찌리 짜라짜라.", "처음 맞은 적군은 한 턴간 스킬 사용 불가 (쿨타임 5턴)"),
        E("purifier", "정화제", ItemRarity.Epic, "purifier", "성스럽지는 않은 인공 성수.", "처음 죽은 아군이 생기면 아군 전원 디버프 해제"),
        E("adaptive_circuit", "적응성 회로", ItemRarity.Epic, "adaptive_circuit", "???: 적응성 회로 가동!", "7% 확률로 마지막 공격을 1회 재사용 (턴당 1회)"),
        E("stimulant", "활력제", ItemRarity.Rare, "stimulant", "디자인 하는 사람의 필수 약물.",
            "전투 시작 시 공격력이 가장 높은 아군 하나를 지정. 지정된 아군의 공격력이 10% 떨어지고, 턴이 지날 때마다 3%씩 증가 (최대 30%)"),
        E("ampoule", "앰플-H1A097", ItemRarity.Common, "ampoule", "뭐가 나올지 몰라서 이름도 뭔지 모른다.",
            "전투 시작 시 무작위로 하나 적용 (각 25%)\n공격력 +20% / 공격력 -20% / 최대 체력 +20% / 최대 체력 -20%"),
        E("dragon_breath", "투명드래곤의 숨결", ItemRarity.Common, "dragon_breath", "‘투명드래곤이 울부짖었다’", "최대 체력 +10%"),
        E("penguin_doll", "펭귄인형", ItemRarity.Common, "penguin_doll", "질기다.", "받는 피해 5% 감소"),
        E("toy_crown", "장난감 왕관", ItemRarity.Common, "toy_crown", "왠지 모르게 반짝인다.", "상대 공격이 5% 확률로 빗나감(미스)"),
        E("gem_stamp", "보석 스템프", ItemRarity.Epic, "gem_stamp", "아카샤의 기운이 담긴 스템프.", "턴 종료 시 남은 체력의 30%만큼 회복"),
        E("red_blanket", "빨간 담요", ItemRarity.Rare, "red_blanket", "왠지 망토로 쓰고 싶다.", "받는 피해 15% 감소"),
        E("emperor_penguin", "황☆제☆펭☆귄", ItemRarity.Legendary, "emperor_penguin", "황제펭귄님 오셨다, 고개를 조아려라!",
            "받는 피해 40% 감소, 한 턴 불사와 섬광\n· 불사: 뒤질 공격을 받았을 때 무조건 체력 1로 한 번 살아남음\n· 섬광: 불사가 터질 때 발동. 상대 한 턴 기절",
            null, new[] { "penguin_doll", "toy_crown", "gem_stamp", "red_blanket" }, "이벤트방에서는 조합할 수 없다."),
        E("torn_eyepatch", "찢어진 안대", ItemRarity.Common, "torn_eyepatch", "왜 반으로 갈라져 있지?", "치명 확률 10%"),
        E("toy_sword", "장난감 칼", ItemRarity.Common, "toy_sword", "말이 칼이지 스티로폼 몽둥이.", "공격력 7%"),
        E("doom_bird", "종말새", ItemRarity.Rare, "doom_bird", "왠지 말도 따라 할 것 같다.", "10% 확률로 아군 공격 데미지의 10%만큼 추가타"),
        E("yonko_penguin", "사☆황☆펭☆귄", ItemRarity.Legendary, "yonko_penguin", "한 팔은 신세계에 선사해 두고 왔다...!",
            "공격력 50% 증가, 30% 확률로 \"카무살이\" 적용\n· 카무살이: 아군 캐릭터 공격 데미지의 50% 추가타. 상처 적용\n· 상처: 턴마다 체력 5%씩 감소",
            null, new[] { "penguin_doll", "torn_eyepatch", "toy_sword", "doom_bird" }, "이벤트방에서는 조합할 수 없다."),
        E("black_blindfold", "검은 안대", ItemRarity.Common, "black_blindfold", "찢어지진 않았구나?", "치유 보너스 5%"),
        E("red_orb", "빨간구슬", ItemRarity.Rare, "red_orb", "아카!", "아군 공격 데미지의 10%만큼 충격파"),
        E("blue_orb", "파란구슬", ItemRarity.Epic, "blue_orb", "아오!", "스테이지 클리어 시 10% 확률로 아이템 하나 획득"),
        E("sorcerer_penguin", "고☆죠☆펭☆귄", ItemRarity.Legendary, "sorcerer_penguin", "허식 「紫」 무라사키",
            "공격 및 체력 30% 증가. 적군은 체력이 30%(보스는 20%) 남았을 때부터 허식 스택이 쌓인다(턴마다 1~5 무작위 중첩). 허식 스택이 20을 넘으면 처형.", new string[0], new[] { "penguin_doll", "black_blindfold", "red_orb", "blue_orb" }),
    };

    [MenuItem("Tools/Main Menu/Install Item Codex")]
    public static void Install()
    {
        var items = CreateItems();
        var root = PrefabUtility.LoadPrefabContents(MainMenuLayoutBuilder.PrefabPath);
        try
        {
            var menu = root.GetComponent<MainMenuScreen>();
            Build(root, menu, items);
            PrefabUtility.SaveAsPrefabAsset(root, MainMenuLayoutBuilder.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        Debug.Log($"ITEM_CODEX_INSTALLED items={items.Length}");
    }

    // ---------- 데이터 ----------
    private static ItemData[] CreateItems()
    {
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/GameFolder/Data", "Items");
        var byId = new System.Collections.Generic.Dictionary<string, ItemData>();
        for (int i = 0; i < Items.Length; i++)
        {
            var e = Items[i];
            string path = $"{DataFolder}/{i + 1:00}_{e.id}.asset";
            var data = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ItemData>();
                data.id = e.id; data.displayName = e.name; data.rarity = e.rarity; data.tags = e.tags;
                data.flavor = e.flavor; data.effect = e.effect; data.note = e.note;
                AssetDatabase.CreateAsset(data, path);
            }
            // 그림은 항상 다시 연결한다(그림 파일을 바꿔 넣었을 때 반영되게).
            if (e.icon != null) data.icon = ImportIcon($"{IconFolder}/{e.icon}.png");
            if (e.id == "suppression_suit") data.cooldownIcon = ImportIcon($"{IconFolder}/suppression_suit_cooldown.png");
            byId[e.id] = data;
        }
        foreach (var e in Items)
        {
            var data = byId[e.id];
            if (e.recipe.Length > 0 && (data.recipe == null || data.recipe.Length == 0))
                data.recipe = e.recipe.Select(id => byId[id]).ToArray();
            EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
        return AssetDatabase.FindAssets("t:ItemData", new[] { DataFolder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<ItemData>).Where(d => d != null).ToArray();
    }

    private static Sprite ImportIcon(string path)
    {
        if (!File.Exists(path)) { Debug.LogWarning("ITEM_CODEX: missing icon " + path); return null; }
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
        var size = new Texture2D(2, 2); size.LoadImage(File.ReadAllBytes(path));
        bool pixel = size.width <= 256; Object.DestroyImmediate(size);
        bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
            || importer.filterMode != (pixel ? FilterMode.Point : FilterMode.Bilinear) || importer.textureCompression != TextureImporterCompression.Uncompressed
            || importer.mipmapEnabled == pixel || !importer.alphaIsTransparency;
        if (changed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = !pixel; // 큰 그림은 줄여 보여 주므로 밉맵
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ---------- 화면 ----------
    internal static void Build(GameObject root, MainMenuScreen menu, ItemData[] items = null)
    {
        items ??= AssetDatabase.FindAssets("t:ItemData", new[] { DataFolder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<ItemData>).Where(d => d != null).ToArray();
        var old = root.transform.Find(ScreenName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var screen = Rect(root.transform, ScreenName, 0, 0, 0, 0); Stretch(screen);
        var codex = screen.gameObject.AddComponent<ItemCodexScreen>();
        codex.items = items;
        var fx = screen.gameObject.AddComponent<SettingsCrtTransition>();
        codex.transition = fx;

        // 뒤의 메인 화면이 비쳐 보이도록 옅게 어둡게(클릭은 막음)
        var overlay = Box(screen, "Overlay", new Color(0, 0, 0, .45f), 0, 0, 0, 0); Stretch(overlay.rectTransform);
        fx.overlay = overlay; fx.overlayAlpha = .45f;

        var line = Centered(screen, "CrtLine", W, 18);
        fx.line = line; fx.lineGroup = line.gameObject.AddComponent<CanvasGroup>(); fx.lineGroup.blocksRaycasts = false;
        var glow = Box(line, "Glow", new Color(.45f, .6f, 1f, .32f), 0, 0, 0, 0); Stretch(glow.rectTransform); glow.raycastTarget = false;
        var core = Box(line, "Core", new Color(.9f, .95f, 1f), 0, 0, 0, 0); core.raycastTarget = false;
        Stretch(core.rectTransform); core.rectTransform.offsetMin = new Vector2(0, 7); core.rectTransform.offsetMax = new Vector2(0, -7);
        line.gameObject.SetActive(false);

        // 창: 그림자 + 밝은 테두리 + 진한 안쪽 선 + 파란 화면 (설정창과 같은 구성)
        var panel = Centered(screen, "CodexPanel", W, H);
        fx.panel = panel; fx.panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        var shadow = Box(panel, "Shadow", new Color(0, 0, 0, .5f), 0, 0, 0, 0); Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(16, -16); shadow.rectTransform.offsetMax = new Vector2(16, -16); shadow.raycastTarget = false;
        Box(panel, "Frame", new Color(.84f, .89f, 1f), 0, 0, 0, 0).rectTransform.Let(Stretch);
        Box(panel, "FrameInner", new Color(.03f, .06f, .32f), 0, 0, 0, 0).rectTransform.Let(r => Inset(r, 6));
        var crt = Rect(panel, "Screen", 0, 0, 0, 0); Inset(crt, Bezel);
        var crtImage = crt.gameObject.AddComponent<RawImage>(); crtImage.texture = BlueCrtStyle.ScreenTexture; crtImage.raycastTarget = false;

        // 머리글
        Label(panel, "Title", "도감  >", 64, 18, 600, 96, 66, TextColor);
        Label(panel, "Subtitle", "ITEM ARCHIVE", 68, 100, 400, 30, 22, Dim);
        codex.countText = Label(panel, "Count", "", 1040, 52, 380, 40, 22, Dim);
        codex.countText.alignment = TextAlignmentOptions.MidlineRight;
        codex.closeButton = TextButton(panel, "CloseButton", "X", 1460, 36, 80, 70, 44, TextAlignmentOptions.Center);
        // 정렬: 설정창 카테고리처럼 현재 항목 앞에 '>'
        Label(panel, "SortTitle", "정렬", 560, 52, 90, 40, 22, Dim);
        codex.sortDefaultButton = SortButton(panel, "SortDefaultButton", "기본 순", 640, 180, out codex.sortDefaultMark, out codex.sortDefaultLabel);
        codex.sortRarityButton = SortButton(panel, "SortRarityButton", "희귀도 순", 830, 210, out codex.sortRarityMark, out codex.sortRarityLabel);
        Box(panel, "HeaderLine", Line, 40, HeaderH, W - 80, 2).raycastTarget = false;

        BuildGrid(panel, codex);
        BuildDetail(panel, codex);

        // 바닥글
        Box(panel, "FooterLine", Line, 40, FooterY, W - 80, 2).raycastTarget = false;
        Label(panel, "Hint", "아이템을 누르면 오른쪽에 설명이 나옵니다.   휠: 스크롤", 64, FooterY + 14, 900, 74, 22, Dim);
        codex.footerCloseButton = TextButton(panel, "FooterCloseButton", "닫기  >", 1250, FooterY + 14, 300, 74, 44, TextAlignmentOptions.Center);

        // 스캔라인 + 열릴 때 훑는 밝은 띠
        var scan = Rect(panel, "Scanlines", 0, 0, 0, 0); Inset(scan, Bezel);
        var scanImage = scan.gameObject.AddComponent<RawImage>(); scanImage.raycastTarget = false;
        scanImage.texture = ScanlineTexture(); scanImage.uvRect = new UnityEngine.Rect(0, 0, 1, H / 4f); scanImage.color = new Color(1, 1, 1, .32f);
        var band = Box(panel, "ScanBand", new Color(.75f, .85f, 1f, .08f), 0, 0, W, 70);
        band.raycastTarget = false; band.rectTransform.pivot = new Vector2(0, .5f);
        fx.scanBand = band.rectTransform; band.gameObject.SetActive(false);

        // 설정창(별도 캔버스)은 그대로 맨 위. 하위 화면들 사이(나가기 확인 앞)에 둔다.
        var quit = root.transform.Find("QuitConfirmScreen");
        if (quit != null) screen.SetSiblingIndex(quit.GetSiblingIndex());
        screen.gameObject.SetActive(false);
        menu.codex = codex;
        EditorUtility.SetDirty(menu);
    }

    private static void BuildGrid(Transform panel, ItemCodexScreen codex)
    {
        var view = Rect(panel, "GridViewport", GridX, GridY, GridW, GridH);
        view.gameObject.AddComponent<Image>().color = Color.clear; // 휠/드래그 입력 받기
        view.gameObject.AddComponent<RectMask2D>();
        var content = Rect(view, "Content", 0, 0, 0, 0);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(Cell, Cell); grid.spacing = new Vector2(Gap, Gap);
        grid.padding = new RectOffset(16, 16, 12, 12);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        codex.gridContent = content;
        codex.slotTemplate = BuildSlot(content);
        codex.slotTemplate.gameObject.SetActive(false); // 실행 중에 아이템 수만큼 복제
        codex.slotIconBox = 132;

        var bar = Scrollbar(panel, "GridScrollbar", GridX + GridW + 14, GridY + 6, GridH - 12);
        codex.gridScroll = Scroll(view, content, bar, 60);
    }

    private static ItemCodexSlot BuildSlot(Transform parent)
    {
        var rect = Rect(parent, "SlotTemplate", 0, 0, Cell, Cell);
        var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.white;
        var slot = rect.gameObject.AddComponent<ItemCodexSlot>();
        slot.button = rect.gameObject.AddComponent<Button>(); slot.button.targetGraphic = hit;
        Tint(slot.button, new Color(1, 1, 1, 0), Hover, Pressed);
        var colors = slot.button.colors; colors.selectedColor = colors.normalColor; slot.button.colors = colors; // 선택 표시는 SelectedMark가 한다

        var back = Box(rect, "Back", new Color(0, .02f, .12f, .35f), 0, 0, 0, 0); Inset(back.rectTransform, 12); back.raycastTarget = false;
        slot.frame = Outline(rect, "Frame", 3, new Color(1, 1, 1, .75f)); Inset(slot.frame.rectTransform, 12);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)) { layer = 5 };
        var iconRect = (RectTransform)icon.transform; iconRect.SetParent(rect, false);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f); iconRect.sizeDelta = new Vector2(132, 132);
        slot.icon = icon.GetComponent<Image>(); slot.icon.preserveAspect = true; slot.icon.raycastTarget = false;
        slot.missing = Label(rect, "Missing", "?", 0, 0, Cell, Cell, 66, Dim); slot.missing.alignment = TextAlignmentOptions.Center;
        var mark = Outline(rect, "SelectedMark", 5, TextColor); Stretch(mark.rectTransform);
        slot.selectedMark = mark.gameObject; mark.gameObject.SetActive(false);
        return slot;
    }

    private static void BuildDetail(Transform panel, ItemCodexScreen codex)
    {
        var detail = Rect(panel, "Detail", DetailX, GridY, DetailW, GridH);
        Box(detail, "Back", new Color(0, .02f, .14f, .3f), 0, 0, DetailW, GridH).raycastTarget = false;
        Outline(detail, "Border", 2, new Color(1, 1, 1, .4f)).rectTransform.Let(Stretch);

        const float box = 204;
        var iconBox = Rect(detail, "IconBox", (DetailW - box) / 2, 22, box, box);
        Box(iconBox, "Back", new Color(0, .02f, .12f, .45f), 0, 0, box, box).raycastTarget = false;
        codex.detailFrame = Outline(iconBox, "Frame", 3, TextColor); Stretch(codex.detailFrame.rectTransform);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)) { layer = 5 };
        var iconRect = (RectTransform)icon.transform; iconRect.SetParent(iconBox, false);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f); iconRect.sizeDelta = new Vector2(184, 184);
        codex.detailIcon = icon.GetComponent<Image>(); codex.detailIcon.preserveAspect = true; codex.detailIcon.raycastTarget = false;
        codex.detailIconBox = 184;
        codex.detailMissing = Label(iconBox, "Missing", "?", 0, 0, box, box, 88, Dim); codex.detailMissing.alignment = TextAlignmentOptions.Center;

        codex.nameText = Label(detail, "Name", "", 20, 236, DetailW - 40, 60, 44, TextColor);
        codex.nameText.alignment = TextAlignmentOptions.Center;
        codex.rarityText = Label(detail, "Rarity", "", 20, 294, DetailW - 40, 34, 22, TextColor);
        codex.rarityText.alignment = TextAlignmentOptions.Center;
        Box(detail, "Divider", Line, 24, 340, DetailW - 48, 2).raycastTarget = false;

        // 설명(길면 휠로 스크롤)
        const float bodyY = 356, bodyH = GridH - bodyY - 14;
        var view = Rect(detail, "BodyViewport", 28, bodyY, DetailW - 70, bodyH);
        view.gameObject.AddComponent<Image>().color = Color.clear;
        view.gameObject.AddComponent<RectMask2D>();
        var content = Rect(view, "Content", 0, 0, 0, 0);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var body = content.gameObject.AddComponent<TextMeshProUGUI>();
        body.font = BlueCrtStyle.TmpFont; body.fontSize = 22; body.color = TextColor; body.lineSpacing = 18;
        body.alignment = TextAlignmentOptions.TopLeft; body.textWrappingMode = TextWrappingModes.Normal; body.richText = true; body.raycastTarget = false;
        // 픽셀 글꼴의 아랫부분(받침·밑줄)과 마지막 줄이 가림막(RectMask2D)에 잘리지 않게 위아래·오른쪽에 여유를 둔다
        body.margin = new Vector4(0, 4, 6, 18);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        codex.bodyText = body;
        var bar = Scrollbar(detail, "BodyScrollbar", DetailW - 30, bodyY, bodyH);
        codex.bodyScroll = Scroll(view, content, bar, 40);
        codex.bodyScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    // ---------- 도우미 ----------
    private static UnityEngine.UI.Scrollbar Scrollbar(Transform parent, string name, float x, float y, float h)
    {
        var track = Rect(parent, name, x, y, 10, h);
        track.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, .14f);
        var area = Rect(track, "SlidingArea", 0, 0, 0, 0); Stretch(area);
        var handle = Rect(area, "Handle", 0, 0, 0, 0); Stretch(handle);
        var handleImage = handle.gameObject.AddComponent<Image>(); handleImage.color = new Color(.9f, .94f, 1f, .85f);
        var bar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
        bar.handleRect = handle; bar.targetGraphic = handleImage; bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        Tint(bar, new Color(.9f, .94f, 1f, .85f), Color.white, new Color(.75f, .85f, 1f));
        return bar;
    }

    private static ScrollRect Scroll(RectTransform view, RectTransform content, UnityEngine.UI.Scrollbar bar, float sensitivity)
    {
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content; scroll.viewport = view; scroll.horizontal = false;
        scroll.verticalScrollbar = bar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = sensitivity;
        return scroll;
    }

    internal static Texture2D SharedScanlines() => ScanlineTexture();
    private static Texture2D ScanlineTexture()
    {
        const string path = "Assets/GameFolder/SettingsScanlines.asset"; // 설정창과 같은 텍스처
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        var tex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { name = "SettingsScanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        tex.SetPixels(new[] { new Color(0, 0, 0, .35f), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), new Color(0, 0, 0, .12f) });
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    private static MenuShape Outline(Transform parent, string name, float width, Color color)
    {
        var shape = Rect(parent, name, 0, 0, 10, 10).gameObject.AddComponent<MenuShape>();
        shape.outlineWidth = width; shape.color = color; shape.raycastTarget = false;
        return shape;
    }

    private static UnityEngine.UI.Button TextButton(Transform parent, string name, string text, float x, float y, float w, float h, float size, TextAlignmentOptions align)
    {
        var hit = Box(parent, name, Color.white, x, y, w, h);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        var label = Label(hit.transform, "Label", text, 4, 0, w - 8, h, size, TextColor); label.alignment = align;
        return button;
    }

    private static UnityEngine.UI.Button SortButton(Transform parent, string name, string text, float x, float w, out GameObject mark, out TMP_Text label)
    {
        var hit = Box(parent, name, Color.white, x, 38, w, 66);
        var button = hit.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = hit;
        Tint(button, new Color(1, 1, 1, 0), Hover, Pressed);
        var colors = button.colors; colors.selectedColor = colors.normalColor; button.colors = colors;
        mark = Label(hit.transform, "Selected", ">", 6, 0, 30, 66, 33, TextColor).gameObject;
        label = Label(hit.transform, "Label", text, 36, 0, w - 40, 66, 33, TextColor);
        return button;
    }

    private static void Tint(Selectable selectable, Color normal, Color hover, Color pressed)
    {
        var colors = selectable.colors;
        colors.normalColor = normal; colors.highlightedColor = colors.selectedColor = hover;
        colors.pressedColor = pressed; colors.disabledColor = normal * .6f; colors.colorMultiplier = 1; colors.fadeDuration = .06f;
        selectable.colors = colors;
    }

    private static TMP_Text Label(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color color)
    {
        var rect = Rect(parent, name, x, y, w, h); var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = BlueCrtStyle.TmpFont;
        label.text = text; label.fontSize = BlueCrtStyle.Snap(size); label.color = color; label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap; return label;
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
    private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    private static void Inset(RectTransform rect, float border) { Stretch(rect); rect.offsetMin = new Vector2(border, border); rect.offsetMax = new Vector2(-border, -border); }
    private static Image Box(Transform parent, string name, Color color, float x, float y, float w, float h)
    {
        var rect = Rect(parent, name, x, y, w, h); var image = rect.gameObject.AddComponent<Image>(); image.color = color; return image;
    }
    private static void Let(this RectTransform rect, System.Action<RectTransform> action) => action(rect);
}
