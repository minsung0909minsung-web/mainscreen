using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 특수방 창. 들어가서야 방 이름과 할 일이 보인다. 방마다 한 번씩만 쓸 수 있다(쓰지 않고 나가면 나중에 다시 와서 쓸 수 있다).
//  - 템 합성방: 같은 등급 아이템 2개 → 한 등급 위 아이템(레어 70% / 에픽 30% / 레전더리 10%). 실패하면 같은 등급의 다른 아이템 하나.
//  - 약물방: 대원 한 명에게 약물 → 공격·방어·최대 체력 중 하나가 10~30% 오르거나(50%) 내린다(50%).
//  - 휴게실: 모든 대원이 잃은 체력의 30% / 50% / 70%(무작위)를 회복한다. 빈사도 풀린다.
//  - 통신실: 대원 한 명을 편성에 없는(해금된) 대원으로 교체한다. 방마다 한 명.
//  - 도박장: 뒤집힌 카드 1, 2 중 하나를 고른다. 한쪽은 모든 대원 능력치 +30%, 다른 쪽은 대원 한 명이 빈사(전투에서 2턴 행동 불가). 어느 쪽인지는 모른다.
//  - 시간과 공간의 방: 10분 동안 아무것도 못 한다(나가면 보상 없음). 버티면 아이템 세 개 중 하나를 고른다.
//  - 해킹당함: 들어가는 순간 화면이 깨지며 게임이 정말로 꺼진다.
public class SpecialRoomPanel : MonoBehaviour
{
    public GameObject root;
    public TMP_Text title, body, timer;
    public Button[] options = new Button[0];
    public TMP_Text[] optionLabels = new TMP_Text[0];
    public Button closeButton;
    public TMP_Text closeLabel;
    [Header("아이템 고르기(합성방)")]
    public GameObject itemGrid;
    public Button[] itemButtons = new Button[0];
    public Image[] itemIcons = new Image[0];
    public TMP_Text[] itemMissing = new TMP_Text[0];
    public Graphic[] itemSelected = new Graphic[0];
    public RectTransform window;

    /// <summary>해킹당함 방에서 게임을 끄는 동작. 검증할 때는 바꿔 끼워서 실제로 꺼지지 않게 한다.</summary>
    public static Action QuitOverride;

    public bool IsOpen => root != null && root.activeSelf;
    public string Kind { get; private set; }
    /// <summary>시간과 공간의 방처럼 나갈 수 없는(또는 나가면 손해인) 상태</summary>
    public bool Locked => Kind == "해킹당함" || Choosing;
    /// <summary>시간과 공간의 방 보상: 세 개 중 하나를 고르는 중(고르기 전에는 나갈 수 없다)</summary>
    public bool Choosing => rewardChoices.Count > 0;
    public IReadOnlyList<ItemData> RewardChoices => rewardChoices;
    private readonly List<ItemData> rewardChoices = new List<ItemData>();

    private FloorMapScreen map;
    private int room;
    private Action<int> onUsed;
    private readonly List<int> picked = new List<int>();
    private float timeLeft = -1;
    private int lastSecond = -1;
    private Vector2 home;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearStatics() => QuitOverride = null;

    public static readonly string[] Kinds = { "템 합성방", "약물방", "휴게실", "통신실", "도박장", "시간과 공간의 방", "해킹당함" };
    public static string KindOf(string roomName)
    {
        foreach (var k in Kinds) if (!string.IsNullOrEmpty(roomName) && roomName.Contains(k)) return k;
        return null;
    }

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        for (int i = 0; i < itemButtons.Length; i++) { int k = i; itemButtons[i].onClick.AddListener(() => TogglePick(k)); }
        if (window != null) home = window.anchoredPosition;
    }

    /// <summary>room 번 방(특수방)의 창을 연다. 다 쓰면 used(room)을 부른다.</summary>
    public void Open(FloorMapScreen owner, int roomIndex, string roomName, Action<int> used)
    {
        map = owner; room = roomIndex; onUsed = used;
        Kind = KindOf(roomName);
        picked.Clear(); timeLeft = -1; lastSecond = -1; rewardChoices.Clear();
        root.SetActive(true);
        if (window != null) window.anchoredPosition = home;
        SetTimer(null);
        SetGrid(false);
        title.text = roomName;
        title.color = Color.white;
        switch (Kind)
        {
            case "템 합성방": ShowFusion(); break;
            case "약물방": ShowDrug(); break;
            case "휴게실": ShowRest(); break;
            case "통신실": ShowComms(); break;
            case "도박장": ShowGamble(); break;
            case "시간과 공간의 방": ShowTimeRoom(); break;
            case "해킹당함": StartCoroutine(Hacked()); break;
            default: Say("아무것도 없는 방이다.", "나가기"); break;
        }
    }

    public void Close()
    {
        if (Locked) return;
        if (Kind == "시간과 공간의 방" && timeLeft > 0) GameSfx.PauseClose(); // 포기하고 나감: 보상 없음, 나중에 다시 도전할 수 있다
        else GameSfx.Press();
        timeLeft = -1;
        StopAllCoroutines();
        root.SetActive(false);
        if (map != null) map.OnSpecialClosed();
    }

    // ---------- 공통 ----------

    private void Say(string text, string close)
    {
        body.text = text;
        SetOptions();
        if (closeLabel != null) closeLabel.text = close;
        closeButton.gameObject.SetActive(close != null);
    }

    private void SetOptions(params (string label, Action action, bool enabled)[] list)
    {
        // 보이는 버튼만 창 가운데에 나란히(190 폭, 14 간격)
        var parent = options.Length > 0 ? options[0].transform.parent as RectTransform : null;
        float total = list.Length * 190 + Mathf.Max(0, list.Length - 1) * 14, start = parent != null ? (parent.rect.width - total) / 2 : 49;
        for (int i = 0; i < options.Length; i++)
        {
            bool on = i < list.Length;
            var rt = (RectTransform)options[i].transform;
            if (on) rt.anchoredPosition = new Vector2(start + i * 204, rt.anchoredPosition.y);
            options[i].gameObject.SetActive(on);
            options[i].onClick.RemoveAllListeners();
            if (!on) continue;
            optionLabels[i].text = list[i].label;
            options[i].interactable = list[i].enabled;
            var act = list[i].action;
            options[i].onClick.AddListener(() => { GameSfx.Press(); act(); });
        }
    }

    private void Used()
    {
        onUsed?.Invoke(room);
        if (map != null) { map.RefreshItems(); map.RefreshStatus(); }
    }

    private static string PartyText()
    {
        var lines = new List<string>();
        foreach (var m in RunParty.Members) lines.Add(m.Status());
        return string.Join("\n", lines);
    }

    private void SetTimer(string text)
    {
        if (timer == null) return;
        timer.gameObject.SetActive(text != null);
        if (text != null) timer.text = text;
    }

    // ---------- 템 합성방 ----------

    private static readonly float[] FusionChance = { 0f, .7f, .3f, .1f }; // 목표 등급(레어/에픽/레전더리)별 성공 확률

    private void ShowFusion()
    {
        picked.Clear();
        SetGrid(true);
        RefreshFusion("같은 등급의 아이템 두 개를 골라 넣으면 한 등급 위 아이템을 만든다.\n성공 확률: 레어 70% · 에픽 30% · 레전더리 10% (실패하면 같은 등급의 다른 아이템)");
    }

    private void RefreshFusion(string text)
    {
        var items = RunInventory.Items;
        for (int i = 0; i < itemButtons.Length; i++)
        {
            var item = i < items.Count ? items[i] : null;
            itemButtons[i].gameObject.SetActive(item != null);
            if (item == null) continue;
            // 가진 개수에 맞춰 줄마다 가운데 정렬(칸 76, 간격 10, 줄당 7칸)
            int row = i / 7, inRow = Mathf.Min(7, items.Count - row * 7);
            var cell = (RectTransform)itemButtons[i].transform;
            cell.anchoredPosition = new Vector2((592 - (inRow * 86 - 10)) / 2f + (i % 7) * 86, -row * 86);
            itemIcons[i].sprite = item.icon; itemIcons[i].enabled = item.icon != null;
            itemMissing[i].enabled = item.icon == null;
            itemSelected[i].enabled = picked.Contains(i);
            itemSelected[i].color = ItemData.RarityColor(item.rarity);
        }
        bool ok = picked.Count == 2 && items[picked[0]].rarity == items[picked[1]].rarity && items[picked[0]].rarity < ItemRarity.Legendary;
        string hint = picked.Count == 2 && !ok ? "\n<color=#ff8a7a>같은 등급(레전더리 제외) 두 개를 골라야 한다.</color>" : "";
        if (picked.Count == 2 && ok)
        {
            var r = items[picked[0]].rarity + 1;
            hint = $"\n→ <color=#{ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(r))}>{ItemData.RarityName(r)}</color> 도전 (성공 {Mathf.RoundToInt(FusionChance[(int)r] * 100)}%)";
        }
        if (items.Count < 2) hint = "\n<color=#ff8a7a>합성할 아이템이 부족하다(두 개 필요).</color>";
        Say(text + hint, "나가기");
        SetOptions(("합성", Fuse, ok));
    }

    private void TogglePick(int slot)
    {
        if (Kind != "템 합성방" || slot >= RunInventory.Items.Count) return;
        if (!picked.Remove(slot)) { if (picked.Count >= 2) picked.RemoveAt(0); picked.Add(slot); }
        GameSfx.SlotHover();
        RefreshFusion("같은 등급의 아이템 두 개를 골라 넣으면 한 등급 위 아이템을 만든다.\n성공 확률: 레어 70% · 에픽 30% · 레전더리 10% (실패하면 같은 등급의 다른 아이템)");
    }

    public void Fuse()
    {
        var items = RunInventory.Items;
        if (picked.Count != 2) return;
        var a = items[picked[0]]; var b = items[picked[1]];
        if (a.rarity != b.rarity || a.rarity >= ItemRarity.Legendary) return;
        var up = a.rarity + 1;
        bool success = UnityEngine.Random.value < FusionChance[(int)up];
        var result = map.RollItemOf(success ? up : a.rarity, a, b);
        if (result == null && success) { result = map.RollItemOf(a.rarity, a, b); success = false; }
        if (result == null) { Say("넣을 수 있는 아이템이 남아 있지 않다. 재료는 그대로 돌려받았다.", "나가기"); return; }
        RunInventory.Remove(a); RunInventory.Remove(b); RunInventory.Add(result);
        picked.Clear();
        SetGrid(false);
        string color = ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(result.rarity));
        Say((success ? "합성 성공!" : "합성 실패... 같은 등급의 다른 아이템이 나왔다.") +
            $"\n<color=#{color}>{result.displayName}</color>  ({ItemData.RarityName(result.rarity)})\n{result.effect}", "나가기");
        GameSfx.Fuse(); StartCoroutine(Later(.9f, () => { if (success) GameSfx.ItemGet((int)result.rarity); else GameSfx.Lose(); }));
        Used();
    }

    private void SetGrid(bool on) { if (itemGrid != null) itemGrid.SetActive(on); }

    // ---------- 약물방 ----------

    private void ShowDrug()
    {
        Say("라벨이 지워진 앰풀이 줄지어 있다. 누구에게 놓을까?\n(능력치 하나가 오르거나 내린다)\n\n" + PartyText(), "나가기");
        var list = new List<(string, Action, bool)>();
        for (int i = 0; i < RunParty.Members.Count && i < options.Length; i++) { int k = i; list.Add((RunParty.Members[i].Name, () => Inject(k), true)); }
        SetOptions(list.ToArray());
    }

    public void Inject(int index)
    {
        var m = RunParty.Members[index];
        int stat = UnityEngine.Random.Range(0, 3);
        bool up = UnityEngine.Random.value < .5f;
        float amount = UnityEngine.Random.Range(2, 7) * .05f * (up ? 1 : -1); // 10~30%
        string name = stat == 0 ? "공격력" : stat == 1 ? "방어력" : "최대 체력";
        if (stat == 0) m.attackBonus += amount; else if (stat == 1) m.defenseBonus += amount; else m.AddHpBonus(amount);
        GameSfx.Inject(); StartCoroutine(Later(.7f, () => { if (up) GameSfx.Win(); else GameSfx.Lose(); }));
        Say($"{m.Name}에게 약물을 놓았다.\n{name} {(up ? "<color=#8cff9a>+" : "<color=#ff8a7a>")}{Mathf.RoundToInt(amount * 100)}%</color>\n\n" + PartyText(), "나가기");
        Used();
    }

    // ---------- 휴게실 ----------

    private void ShowRest()
    {
        Say("낡은 침상과 식수 배급기가 있다. 잠깐 쉬어 갈 수 있을 것 같다.\n(잃은 체력의 30% / 50% / 70%를 회복)\n\n" + PartyText(), "나가기");
        SetOptions(("쉬기", Rest, true));
    }

    public void Rest()
    {
        float[] rates = { .3f, .5f, .7f };
        float rate = rates[UnityEngine.Random.Range(0, rates.Length)];
        int total = 0;
        foreach (var m in RunParty.Members) total += m.Heal(Mathf.CeilToInt((m.MaxHp - m.hp) * rate));
        GameSfx.Heal();
        Say($"잠시 눈을 붙였다. 잃은 체력의 {Mathf.RoundToInt(rate * 100)}%를 회복했다. (+{total})\n\n" + PartyText(), "나가기");
        Used();
    }

    // ---------- 통신실 ----------

    private void ShowComms()
    {
        var spare = Spare();
        if (spare.Count == 0) { Say("무전기에서 잡음만 흘러나온다. 교대할 수 있는 대원이 없다.\n\n" + PartyText(), "나가기"); return; }
        Say("대원 교대 단말기가 살아 있다. 한 명을 다른 대원과 교대할 수 있다.\n누구를 내보낼까?\n\n" + PartyText(), "나가기");
        var list = new List<(string, Action, bool)>();
        for (int i = 0; i < RunParty.Members.Count && i < options.Length; i++) { int k = i; list.Add((RunParty.Members[i].Name, () => ChooseReplacement(k), true)); }
        SetOptions(list.ToArray());
        GameSfx.Radio();
    }

    private List<CharacterData> Spare()
    {
        var list = new List<CharacterData>();
        if (map == null || map.roster == null) return list;
        foreach (var c in map.roster) if (c != null && !RunParty.Has(c) && CharacterUnlocks.IsUnlocked(c)) list.Add(c);
        return list;
    }

    private void ChooseReplacement(int index)
    {
        var spare = Spare();
        Say($"{RunParty.Members[index].Name} 대신 누구를 부를까?", "나가기");
        var list = new List<(string, Action, bool)>();
        for (int i = 0; i < spare.Count && i < options.Length; i++) { var c = spare[i]; list.Add((c.displayName, () => Swap(index, c), true)); }
        SetOptions(list.ToArray());
    }

    public void Swap(int index, CharacterData replacement)
    {
        string old = RunParty.Members[index].Name;
        RunParty.Swap(index, replacement);
        GameSfx.Radio();
        Say($"{old}이(가) 물러나고 {replacement.displayName}이(가) 합류했다.\n\n" + PartyText(), "나가기");
        Used();
    }

    // ---------- 도박장 ----------

    private void ShowGamble()
    {
        Say("판돈 테이블 위에 카드 두 장이 엎어져 있다.\n한 장은 모든 대원의 능력치를 30% 올려 주고, 다른 한 장은 대원 한 명을 빈사로 만든다.\n어느 쪽이 어느 쪽인지는 모른다.", "그냥 나가기");
        SetOptions(("1", () => Gamble(0), true), ("2", () => Gamble(1), true));
    }

    public void Gamble(int choice)
    {
        bool win = UnityEngine.Random.value < .5f; // 카드는 매번 섞인다(어느 번호를 골라도 반반)
        GameSfx.Card();
        string text;
        if (win)
        {
            foreach (var m in RunParty.Members) { m.attackBonus += .3f; m.defenseBonus += .3f; m.AddHpBonus(.3f); }
            text = $"{choice + 1}번 카드: <color=#8cff9a>모든 대원의 능력치가 30% 올랐다!</color>";
            StartCoroutine(Later(.5f, GameSfx.Win));
        }
        else
        {
            var victim = RunParty.Members[UnityEngine.Random.Range(0, RunParty.Members.Count)];
            victim.hp = 1; victim.nearDeath = true; victim.stunTurns = 2;
            text = $"{choice + 1}번 카드: <color=#ff8a7a>{victim.Name}이(가) 빈사 상태가 되었다.</color>\n(이대로 전투에 들어가면 2턴 동안 아무것도 못 한다)";
            StartCoroutine(Later(.5f, GameSfx.Lose));
        }
        Say(text + "\n\n" + PartyText(), "나가기");
        Used();
    }

    // ---------- 시간과 공간의 방 ----------

    private void ShowTimeRoom()
    {
        Say("벽의 타이머가 10:00을 가리키고 있다. 이곳에서 10분을 버티면 보상 배출기에서 아이템 세 개가 나오고, 그중 하나를 대가 없이 가질 수 있다고 한다.\n버티는 동안에는 아무것도 할 수 없다.", "나가기");
        SetOptions(("버티기 시작", StartWaiting, true));
        SetTimer(Format(map != null ? map.timeRoomSeconds : 600));
    }

    private void StartWaiting()
    {
        timeLeft = map != null ? map.timeRoomSeconds : 600;
        Say("버티는 중... 나가면 처음부터 다시 버텨야 한다.", "포기하고 나가기");
    }

    private void Update()
    {
        if (timeLeft <= 0 || !IsOpen) return;
        timeLeft -= Time.unscaledDeltaTime;
        int sec = Mathf.CeilToInt(Mathf.Max(0, timeLeft));
        if (sec != lastSecond) { lastSecond = sec; SetTimer(Format(sec)); if (sec > 0) GameSfx.Clock(); }
        if (timeLeft > 0) return;
        timeLeft = -1;
        SetTimer("00:00");
        GameSfx.Win();
        ShowRewardChoices();
    }

    // 10분을 버틴 보상: 서로 다른 아이템 세 개 중 하나 고르기
    private void ShowRewardChoices()
    {
        rewardChoices.Clear();
        for (int i = 0; i < 3 && map != null; i++)
        {
            var item = map.RollItem(rewardChoices.ToArray());
            if (item == null) break;
            rewardChoices.Add(item);
        }
        if (rewardChoices.Count == 0) { Say("10분을 버텼다. 하지만 보상 배출기는 비어 있었다.", "나가기"); Used(); return; }
        var lines = new List<string> { "10분을 버텼다. 보상 배출기에서 아이템이 나왔다. 하나만 가질 수 있다." };
        var buttons = new List<(string, Action, bool)>();
        for (int i = 0; i < rewardChoices.Count; i++)
        {
            var item = rewardChoices[i];
            string color = ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(item.rarity));
            lines.Add($"<b>{i + 1}.</b> <color=#{color}>{item.displayName}</color>  ({ItemData.RarityName(item.rarity)})  <size=80%>{item.effect}</size>");
            int k = i;
            buttons.Add(($"{i + 1}. {item.displayName}", () => PickReward(k), true));
        }
        Say(string.Join("\n", lines), null); // 고르기 전에는 나갈 수 없다
        SetOptions(buttons.ToArray());
    }

    public void PickReward(int index)
    {
        if (index < 0 || index >= rewardChoices.Count) return;
        var item = rewardChoices[index];
        rewardChoices.Clear();
        RunInventory.Add(item);
        string color = ColorUtility.ToHtmlStringRGB(ItemData.RarityColor(item.rarity));
        Say($"<color=#{color}>{item.displayName}</color>을(를) 챙겼다.  ({ItemData.RarityName(item.rarity)})\n{item.effect}", "나가기");
        StartCoroutine(Later(.2f, () => GameSfx.ItemGet((int)item.rarity)));
        Used();
    }

    public bool Waiting => timeLeft > 0;
    private static string Format(float seconds) { int s = Mathf.CeilToInt(seconds); return $"{s / 60:00}:{s % 60:00}"; }

    // ---------- 해킹당함 ----------

    private IEnumerator Hacked()
    {
        Say("", null);
        title.color = new Color(1f, .3f, .25f);
        const string glyphs = "#$%&@!?/<>01ERROR";
        GameSfx.Glitch();
        float t = 0;
        while (t < 2.4f)
        {
            t += Time.unscaledDeltaTime;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 6; i++) sb.Append(glyphs[UnityEngine.Random.Range(0, glyphs.Length)]);
            title.text = UnityEngine.Random.value < .5f ? "해킹당함" : "SYS" + sb;
            body.text = "<color=#ff6a5a>SYSTEM COMPROMISED</color>\n외부에서 제어권을 빼앗겼다.\n연결이 끊어집니다" + new string('.', 1 + (int)(t * 4) % 3) + "\n\n" + sb + sb + sb;
            if (window != null) window.anchoredPosition = home + new Vector2(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(-8f, 8f));
            yield return null;
        }
        Used();
        if (QuitOverride != null) { QuitOverride(); yield break; }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static IEnumerator Later(float seconds, Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        action();
    }
}
