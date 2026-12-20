using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 도감: 왼쪽 격자에서 아이템을 누르면 오른쪽 창에 그림과 설명이 뜬다. 격자와 설명은 마우스 휠/스크롤바로 움직인다.
// 화면 틀은 ItemCodexInstaller가 MainMenuUI.prefab 안에 만든다(설정창과 같은 파란 CRT 스타일).
// 아이템 칸은 slotTemplate을 items 수만큼 복제해서 채운다. 아이템을 추가하려면 Data/Items에 ItemData를 만들고
// Tools > Main Menu > Install Item Codex 를 다시 실행하면 된다(items 목록을 다시 채움).
public class ItemCodexScreen : MonoBehaviour
{
    public ItemData[] items = new ItemData[0];

    [Header("Window")]
    public SettingsCrtTransition transition;
    public Button closeButton, footerCloseButton;
    public TMP_Text countText;

    [Header("Sort")]
    [Tooltip("기본 순(아이템 목록 순서) 버튼과 희귀도 순(레전더리 → 커먼) 버튼. 현재 정렬은 앞에 '>'가 붙는다.")]
    public Button sortDefaultButton, sortRarityButton;
    public GameObject sortDefaultMark, sortRarityMark;
    public TMP_Text sortDefaultLabel, sortRarityLabel;

    [Header("Grid")]
    public ScrollRect gridScroll;
    public RectTransform gridContent;
    public ItemCodexSlot slotTemplate;
    [Tooltip("격자 칸 안 그림 영역의 크기(픽셀)")]
    public float slotIconBox = 132;

    [Header("Detail")]
    public Image detailIcon;
    public TMP_Text detailMissing;
    public MenuShape detailFrame;
    public float detailIconBox = 184;
    public TMP_Text nameText, rarityText, bodyText;
    public ScrollRect bodyScroll;

    public event Action BackRequested;

    // ---------- 갓 모드: 인게임(출격 중) 도감에서 고른 아이템을 바로 얻기 ----------
    /// <summary>출격 중 일시 정지 창에서 연 도감인지(메인 화면 도감에서는 얻을 수 없다)</summary>
    public bool InRun { get; set; }
    /// <summary>갓 모드로 아이템을 얻었다(배치도가 아이템 칸·조합을 갱신하게)</summary>
    public event Action<ItemData> GodGranted;
    public Button GodGrantButton { get; private set; }
    private TMP_Text godGrantLabel;

    private void RefreshGodGrant()
    {
        bool show = GodMode.Enabled && InRun && footerCloseButton != null;
        if (show && GodGrantButton == null)
        {
            // 바닥글 '닫기' 버튼을 본떠 그 왼쪽에 하나 더
            var go = Instantiate(footerCloseButton.gameObject, footerCloseButton.transform.parent);
            go.name = "GodGrantButton";
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition += new Vector2(-(rt.sizeDelta.x + 20), 0);
            GodGrantButton = go.GetComponent<Button>();
            GodGrantButton.onClick.RemoveAllListeners();
            GodGrantButton.onClick.AddListener(GodGrantSelected);
            godGrantLabel = go.GetComponentInChildren<TMP_Text>();
            if (godGrantLabel != null) { godGrantLabel.color = new Color(1f, .85f, .55f); godGrantLabel.enableAutoSizing = true; godGrantLabel.fontSizeMin = 18; }
        }
        if (GodGrantButton == null) return;
        GodGrantButton.gameObject.SetActive(show);
        if (!show || godGrantLabel == null) return;
        var item = Selected;
        bool owned = item != null && RunInventory.Has(item);
        godGrantLabel.text = owned ? "GOD · 이미 가짐" : "GOD · 아이템 얻기";
        GodGrantButton.interactable = item != null && !owned;
    }

    /// <summary>갓 모드: 지금 고른 아이템을 이번 판 가방에 넣는다(도감에도 기록)</summary>
    public void GodGrantSelected()
    {
        var item = Selected;
        if (!GodMode.Enabled || !InRun || item == null || RunInventory.Has(item)) return;
        RunInventory.Add(item);
        GameSfx.ItemGet((int)item.rarity);
        GodGranted?.Invoke(item);
        RefreshLocks();
        if (selected != null) Select(selected); // 잠금이 풀린 설명으로 다시 보이게
    }

    private readonly List<ItemCodexSlot> slots = new List<ItemCodexSlot>();
    private bool initialized, closing, sortByRarity;
    private ItemCodexSlot selected;

    public ItemData Selected => selected != null ? selected.item : null;
    public int SlotCount { get { Init(); return slots.Count; } }
    public Button SlotButton(int index) { Init(); return slots[index].button; }
    public bool IsSlotVisible(int index) { Init(); return IsVisible((RectTransform)slots[index].transform); }
    public Button DefaultFocus { get { Init(); return selected != null ? selected.button : closeButton; } }
    public bool IsAnimating => transition != null && transition.IsAnimating;
    public bool SortByRarity => sortByRarity;
    // 지금 화면에 보이는 순서대로의 아이템 목록
    public ItemData[] DisplayOrder
    {
        get
        {
            Init();
            var order = new List<ItemCodexSlot>(slots);
            order.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            return order.ConvertAll(s => s.item).ToArray();
        }
    }

    private void Init()
    {
        if (initialized) return;
        initialized = true;
        slotTemplate.gameObject.SetActive(false);
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) continue;
            var slot = Instantiate(slotTemplate, gridContent);
            slot.name = "Slot_" + items[i].id;
            slot.gameObject.SetActive(true);
            slot.index = slots.Count; slot.item = items[i];
            slot.Chosen += s => { Select(s); EnsureVisible(s); };
            slot.selectedMark.SetActive(false);
            slots.Add(slot);
        }
        RefreshLocks();
        if (closeButton != null) closeButton.onClick.AddListener(RequestClose);
        if (footerCloseButton != null) footerCloseButton.onClick.AddListener(RequestClose);
        if (sortDefaultButton != null) sortDefaultButton.onClick.AddListener(() => SetSort(false));
        if (sortRarityButton != null) sortRarityButton.onClick.AddListener(() => SetSort(true));
        PaintSort();
    }

    // 정렬: 기본 순 = items 순서, 희귀도 순 = 레전더리 → 에픽 → 레어 → 커먼 (같은 등급 안에서는 기본 순)
    public void SetSort(bool byRarity)
    {
        Init();
        sortByRarity = byRarity;
        var order = new List<ItemCodexSlot>(slots);
        if (byRarity) order.Sort((a, b) => a.item.rarity != b.item.rarity ? b.item.rarity.CompareTo(a.item.rarity) : a.index.CompareTo(b.index));
        foreach (var slot in order) slot.transform.SetAsLastSibling();
        PaintSort();
        Canvas.ForceUpdateCanvases();
        ScrollTop(gridScroll);
    }

    private void PaintSort()
    {
        if (sortDefaultMark != null) sortDefaultMark.SetActive(!sortByRarity);
        if (sortRarityMark != null) sortRarityMark.SetActive(sortByRarity);
        Color on = new Color(.97f, .98f, 1f), off = new Color(.62f, .7f, .96f); // 설정창 탭과 같은 색
        if (sortDefaultLabel != null) sortDefaultLabel.color = sortByRarity ? off : on;
        if (sortRarityLabel != null) sortRarityLabel.color = sortByRarity ? on : off;
    }

    // 잠금 상태를 칸에 반영: 발견한 아이템은 그림 + 등급색 테두리, 못 찾은 아이템은 어두운 실루엣 + '?' + 회색 테두리
    public void RefreshLocks()
    {
        int found = 0;
        foreach (var slot in slots)
        {
            bool open = ItemUnlocks.IsUnlocked(slot.item);
            if (open) found++;
            ShowIcon(slot.icon, slot.missing, slot.item.icon, slotIconBox, !open);
            var c = open ? ItemData.RarityColor(slot.item.rarity) : LockedColor; c.a = open ? .75f : .5f;
            slot.frame.color = c;
        }
        if (countText != null) countText.text = $"발견 {found} / {slots.Count}";
        if (selected != null) Select(selected);
    }

    private static readonly Color LockedColor = new Color(.45f, .5f, .62f);
    public bool IsSlotLocked(int index) { Init(); return !ItemUnlocks.IsUnlocked(slots[index].item); }

    public void Open()
    {
        Init();
        RefreshLocks();
        closing = false;
        if (selected == null && slots.Count > 0) Select(slots[0]);
        RefreshGodGrant();
        Canvas.ForceUpdateCanvases();
        gridScroll.StopMovement(); // 지난번에 남은 스크롤 관성이 열자마자 격자를 움직이지 않게
        ScrollTop(gridScroll);
        if (transition != null) transition.PlayOpen();
    }

    // X/닫기/Esc: 닫히는 애니메이션이 끝나면 메인 화면으로
    public void RequestClose()
    {
        if (transition == null || !gameObject.activeInHierarchy) { BackRequested?.Invoke(); return; }
        if (closing) return; // 이미 닫히는 중
        closing = true;
        transition.PlayClose(() => { closing = false; BackRequested?.Invoke(); });
    }

    public void Select(int index) { Init(); if (index >= 0 && index < slots.Count) Select(slots[index]); }

    private void Select(ItemCodexSlot slot)
    {
        if (selected != null) selected.selectedMark.SetActive(false);
        selected = slot;
        slot.selectedMark.SetActive(true);
        var item = slot.item;
        RefreshGodGrant();
        if (!ItemUnlocks.IsUnlocked(item))
        {
            ShowIcon(detailIcon, detailMissing, item.icon, detailIconBox, true);
            detailFrame.color = LockedColor;
            nameText.text = "???";
            rarityText.text = "미발견";
            rarityText.color = LockedColor;
            bodyText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(new Color(.68f, .76f, 1f)) + ">아직 발견하지 못한 아이템이다.\n출격해서 찾으면 이곳에 기록된다.</color>";
            FitBody();
            ScrollTop(bodyScroll);
            return;
        }
        var color = ItemData.RarityColor(item.rarity);
        ShowIcon(detailIcon, detailMissing, item.icon, detailIconBox);
        detailFrame.color = color;
        nameText.text = item.displayName;
        var tags = new StringBuilder(ItemData.RarityName(item.rarity));
        if (item.tags != null) foreach (var t in item.tags) if (!string.IsNullOrEmpty(t)) tags.Append("  ·  ").Append(t);
        rarityText.text = tags.ToString();
        rarityText.color = color;
        bodyText.text = BuildBody(item, color);
        FitBody();
        ScrollTop(bodyScroll);
    }

    // 설명 글 높이를 지금 글에 맞춘다(바로 다시 계산하지 않으면 이전 아이템 높이로 남아 마지막 줄이 잘린다)
    private void FitBody()
    {
        bodyText.ForceMeshUpdate();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bodyText.rectTransform);
        Canvas.ForceUpdateCanvases();
    }

    /// <summary>검증용: 설명 글이 글 상자 안에 다 들어가는지(아래로 잘리지 않는지)</summary>
    public bool BodyFits
    {
        get
        {
            var rect = bodyText.rectTransform.rect;
            return bodyText.preferredHeight <= rect.height + .5f && bodyText.textBounds.min.y >= rect.yMin - .5f;
        }
    }

    // 맨 위로: 비율(verticalNormalizedPosition)은 창이 접혀 있을 때(열고 닫는 애니메이션) 계산이 틀어지므로 위치를 직접 0으로
    private static void ScrollTop(ScrollRect scroll)
    {
        if (scroll == null || scroll.content == null) return;
        scroll.StopMovement();
        var p = scroll.content.anchoredPosition; scroll.content.anchoredPosition = new Vector2(p.x, 0);
    }

    private string BuildBody(ItemData item, Color accent)
    {
        string dim = "#" + ColorUtility.ToHtmlStringRGB(new Color(.68f, .76f, 1f));
        string hi = "#" + ColorUtility.ToHtmlStringRGB(accent);
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(item.flavor)) sb.Append("<color=").Append(dim).Append('>').Append(Escape(item.flavor)).Append("</color>\n\n");
        sb.Append(Escape(string.IsNullOrEmpty(item.effect) ? "효과 미정" : item.effect));
        if (item.recipe != null && item.recipe.Length > 0)
        {
            sb.Append("\n\n<color=").Append(hi).Append(">조합 재료</color>\n");
            for (int i = 0; i < item.recipe.Length; i++)
                if (item.recipe[i] != null) sb.Append(i > 0 ? " + " : "").Append(ItemUnlocks.IsUnlocked(item.recipe[i]) ? Escape(item.recipe[i].displayName) : "???");
        }
        var results = new List<string>();
        foreach (var other in items)
            if (other != null && other.recipe != null && Array.IndexOf(other.recipe, item) >= 0) results.Add(ItemUnlocks.IsUnlocked(other) ? Escape(other.displayName) : "???");
        if (results.Count > 0) sb.Append("\n\n<color=").Append(hi).Append(">조합하면</color>\n").Append(string.Join(", ", results));
        if (!string.IsNullOrEmpty(item.note)) sb.Append("\n\n<color=").Append(dim).Append(">※ ").Append(Escape(item.note)).Append("</color>");
        return sb.ToString();
    }

    private static string Escape(string s) => s.Replace("<", "<\u200B"); // 설명 안의 '<'가 태그로 읽히지 않게

    // 작은 픽셀 그림은 정수 배로 키워 선명하게, 큰 그림은 칸에 맞춘다.
    private static void ShowIcon(Image image, TMP_Text missing, Sprite sprite, float box, bool locked = false)
    {
        image.sprite = sprite;
        image.enabled = sprite != null;
        image.color = locked ? new Color(.02f, .04f, .14f, .85f) : Color.white; // 잠김: 모양만 어렴풋한 실루엣
        missing.gameObject.SetActive(sprite == null || locked);
        if (sprite == null) return;
        float w = sprite.rect.width, h = sprite.rect.height, side = Mathf.Max(w, h);
        float scale = side < 32 ? Mathf.Clamp(Mathf.Floor(box / side), 1, 10) : box / side;
        image.rectTransform.sizeDelta = new Vector2(w * scale, h * scale);
    }

    // 키보드로 화면 밖 칸에 포커스가 가면 그 칸이 보이도록 스크롤한다.
    private void EnsureVisible(ItemCodexSlot slot)
    {
        if (IsAnimating) return; // 열리는 중(창이 납작하게 눌려 있음)에는 위치 계산이 틀어져 엉뚱하게 스크롤된다
        var viewport = gridScroll.viewport;
        var rect = (RectTransform)slot.transform;
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float top = viewport.InverseTransformPoint(corners[1]).y, bottom = viewport.InverseTransformPoint(corners[0]).y;
        float viewTop = viewport.rect.yMax, viewBottom = viewport.rect.yMin;
        float shift = top > viewTop ? top - viewTop + 12 : bottom < viewBottom ? bottom - viewBottom - 12 : 0;
        if (shift == 0) return;
        var pos = gridContent.anchoredPosition;
        float max = Mathf.Max(0, gridContent.rect.height - viewport.rect.height);
        pos.y = Mathf.Clamp(pos.y - shift, 0, max);
        gridContent.anchoredPosition = pos;
    }

    private bool IsVisible(RectTransform rect)
    {
        var viewport = gridScroll.viewport;
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        float top = viewport.InverseTransformPoint(corners[1]).y, bottom = viewport.InverseTransformPoint(corners[0]).y;
        return bottom >= viewport.rect.yMin - 1 && top <= viewport.rect.yMax + 1;
    }

    private void OnDisable()
    {
        if (EventSystem.current != null && selected != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform))
            EventSystem.current.SetSelectedGameObject(null);
    }
}
