using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 게임 시작 화면: 대원 편성(로스터에서 partySize명 선택) + 출격 섹터 선택.
// 출격 버튼(MainMenuScreen.newGameButton)의 클릭은 MainMenuScreen이 처리하고,
// 씬 전환 직전에 TryConfirm()으로 선택 결과를 RunSetup에 넘긴다.
// UI는 Tools > Main Menu > Add or Rebuild Sub Screens 로 생성된다(CharacterSelectBuilder).
public class CharacterSelectScreen : MonoBehaviour
{
    [System.Serializable]
    public class PartyCard
    {
        public Button button;          // 카드 위 투명 클릭 영역. 누르면 해당 슬롯을 활성(포커스) 표시
        public Image background;
        public MenuShape frame;
        public GameObject activeBadge;
        public GameObject details;     // 이름/역할/스탯/설명 묶음. 빈 슬롯이면 숨김
        public Image portrait;
        public Text portraitPlaceholder, nameText, roleText, statsText, descriptionText;
    }

    [System.Serializable]
    public class RosterSlot
    {
        public GameObject root;
        public Button button;
        public MenuShape frame;
        public GameObject checkMark;
        public Image portrait;
        public Text placeholder;
    }

    [Header("Data")]
    public CharacterData[] roster = new CharacterData[0];
    public SectorData[] sectors = new SectorData[0];
    [Min(1)] public int partySize = 3;

    [Header("Party")]
    public PartyCard[] partyCards = new PartyCard[0];
    public Text countText;

    [Header("Roster")]
    public RosterSlot[] rosterSlots = new RosterSlot[0];

    [Header("Sector")]
    public Text sectorNameText;
    public Image sectorImage;
    public Text sectorPlaceholder;
    public Graphic[] threatPips = new Graphic[0];
    public Text areaText, objectiveText, riskText;
    public Button prevSectorButton, nextSectorButton;

    [Header("Footer")]
    public Button deployButton;
    public Text hintText;

    [Header("Colors")]
    public Color accent = new Color(.86f, .16f, .16f);
    public Color frameIdle = new Color(.27f, .28f, .29f);
    public Color cardIdle = new Color(.11f, .115f, .12f);
    public Color cardActive = new Color(.27f, .06f, .07f);
    public Color pipOff = new Color(.22f, .22f, .23f);

    private readonly List<int> selected = new List<int>(); // roster 인덱스. 선택 순서 = 슬롯 순서
    private int activeSlot;
    private int sectorIndex;
    private bool initialized;

    public IReadOnlyList<int> SelectedIndices => selected;
    public bool IsPartyFull => selected.Count == partySize;
    public SectorData CurrentSector => sectors.Length > 0 ? sectors[sectorIndex] : null;

    // 화면을 열었을 때 키보드/게임패드 포커스를 받을 버튼
    public Button DefaultFocus => rosterSlots.Length > 0 && rosterSlots[0].root.activeSelf ? rosterSlots[0].button : deployButton;

    private void Awake() => Init();

    private void Init()
    {
        if (initialized) return;
        initialized = true;

        for (int i = 0; i < rosterSlots.Length; i++)
        {
            var slot = rosterSlots[i];
            bool used = i < roster.Length && roster[i] != null;
            slot.root.SetActive(used);
            if (!used) continue;
            SetPortrait(slot.portrait, slot.placeholder, roster[i], "");
            int index = i;
            slot.button.onClick.AddListener(() => Toggle(index));
        }
        if (roster.Length > rosterSlots.Length)
            Debug.LogWarning($"로스터 캐릭터 {roster.Length}명 중 {rosterSlots.Length}명만 표시됩니다. 슬롯 UI를 늘려야 합니다.", this);

        for (int i = 0; i < partyCards.Length; i++)
        {
            int slot = i;
            partyCards[i].button.onClick.AddListener(() => SetActiveSlot(slot));
        }
        if (partyCards.Length < partySize)
            Debug.LogWarning($"partySize({partySize})보다 파티 카드({partyCards.Length})가 적습니다.", this);

        prevSectorButton.onClick.AddListener(() => ChangeSector(-1));
        nextSectorButton.onClick.AddListener(() => ChangeSector(1));
    }

    // MainMenuScreen이 게임 시작 화면을 보여줄 때 호출한다. 이전 선택은 메뉴를 오가도 유지된다.
    public void Open()
    {
        Init();
        Refresh();
        ShowSector();
    }

    public void Toggle(int rosterIndex)
    {
        int at = selected.IndexOf(rosterIndex);
        if (at >= 0)
        {
            selected.RemoveAt(at);
            activeSlot = Mathf.Clamp(activeSlot > at ? activeSlot - 1 : activeSlot, 0, Mathf.Max(0, selected.Count - 1));
            Refresh();
            return;
        }
        if (selected.Count >= partySize)
        {
            Refresh();
            hintText.text = $"최대 {partySize}명까지 선택할 수 있습니다. 뺄 대원을 다시 누르세요.";
            return;
        }
        selected.Add(rosterIndex);
        activeSlot = selected.Count - 1;
        Refresh();
    }

    public void SetActiveSlot(int slot)
    {
        if (slot >= selected.Count) return;
        activeSlot = slot;
        Refresh();
    }

    public void ChangeSector(int delta)
    {
        if (sectors.Length == 0) return;
        sectorIndex = (sectorIndex + delta % sectors.Length + sectors.Length) % sectors.Length;
        ShowSector();
    }

    // 출격 직전 호출. 인원이 부족하면 안내 문구를 띄우고 false를 반환한다.
    public bool TryConfirm()
    {
        if (!IsPartyFull)
        {
            hintText.text = $"대원 {partySize}명을 모두 선택해야 출격할 수 있습니다.";
            return false;
        }
        var party = new List<CharacterData>(selected.Count);
        foreach (int index in selected) party.Add(roster[index]);
        RunSetup.Set(party, CurrentSector);
        return true;
    }

    private void Refresh()
    {
        for (int s = 0; s < partyCards.Length; s++)
        {
            var card = partyCards[s];
            CharacterData data = s < selected.Count ? roster[selected[s]] : null;
            bool active = data != null && s == activeSlot;
            card.button.interactable = data != null;
            card.background.color = active ? cardActive : cardIdle;
            card.frame.color = active ? accent : frameIdle;
            card.activeBadge.SetActive(active);
            card.details.SetActive(data != null);
            SetPortrait(card.portrait, card.portraitPlaceholder, data, "빈 슬롯");
            if (data == null) continue;
            card.nameText.text = data.displayName;
            card.roleText.text = data.role;
            card.statsText.text = $"HP {data.maxHp}   ATK {data.attack}   DEF {data.defense}";
            card.descriptionText.text = data.description;
        }

        for (int i = 0; i < rosterSlots.Length; i++)
        {
            bool isSelected = selected.Contains(i);
            rosterSlots[i].checkMark.SetActive(isSelected);
            rosterSlots[i].frame.color = isSelected ? accent : frameIdle;
        }

        countText.text = $"{selected.Count} / {partySize}";
        deployButton.interactable = IsPartyFull;
        hintText.text = IsPartyFull
            ? "편성 완료. 출격 버튼을 누르세요."
            : $"아래 목록에서 출격할 대원 {partySize}명을 선택하세요. ({selected.Count}/{partySize})";
    }

    private void ShowSector()
    {
        SectorData sector = CurrentSector;
        sectorNameText.text = sector != null ? sector.displayName : "섹터 데이터 없음";
        Sprite preview = sector != null ? sector.preview : null;
        sectorImage.sprite = preview;
        sectorImage.enabled = preview != null;
        sectorPlaceholder.enabled = preview == null;
        for (int i = 0; i < threatPips.Length; i++)
            threatPips[i].color = sector != null && i < sector.threatLevel ? accent : pipOff;
        areaText.text = sector != null ? sector.area : "-";
        objectiveText.text = sector != null ? sector.objective : "-";
        riskText.text = sector != null ? sector.risk : "-";
        prevSectorButton.interactable = nextSectorButton.interactable = sectors.Length > 1;
    }

    private static void SetPortrait(Image image, Text placeholder, CharacterData data, string emptyLabel)
    {
        Sprite sprite = data != null ? data.portrait : null;
        image.sprite = sprite;
        image.enabled = sprite != null;
        placeholder.enabled = sprite == null;
        placeholder.text = data != null ? data.displayName : emptyLabel;
    }
}
