using System.Collections.Generic;
using UnityEngine;

// 이번 판(출격 ~ 메인으로) 대원들의 상태: 체력, 능력치 보정, 빈사.
// 출격할 때 RunSetup.Party로 채우고(FloorMapScreen.Begin), 특수방(약물방·휴게실·통신실·도박장)이 바꾼다. 전투가 생기면 여기서 읽는다.
public class PartyMember
{
    public CharacterData data;
    public int hp;
    /// <summary>능력치 보정(0.5 = +50%). 약물방·도박장이 바꾼다.</summary>
    public float attackBonus, defenseBonus, hpBonus;
    /// <summary>빈사: 체력 1. 이 상태로 전투에 들어가면 stunTurns턴 동안 아무것도 못 한다. 회복하면 풀린다.</summary>
    public bool nearDeath;
    public int stunTurns;

    public PartyMember(CharacterData data) { this.data = data; hp = MaxHp; }

    public int MaxHp => Mathf.Max(1, Mathf.RoundToInt(data.maxHp * (1 + hpBonus)));
    public int Attack => Mathf.Max(0, Mathf.RoundToInt(data.attack * (1 + attackBonus)));
    public int Defense => Mathf.Max(0, Mathf.RoundToInt(data.defense * (1 + defenseBonus)));
    public string Name => data != null ? data.displayName : "?";

    /// <summary>최대 체력 보정을 바꾸고, 현재 체력도 같은 비율로 맞춘다.</summary>
    public void AddHpBonus(float delta)
    {
        float ratio = hp / (float)MaxHp;
        hpBonus = Mathf.Max(-.9f, hpBonus + delta);
        hp = Mathf.Clamp(Mathf.RoundToInt(MaxHp * ratio), 1, MaxHp);
    }

    public int Heal(int amount)
    {
        int before = hp;
        hp = Mathf.Clamp(hp + Mathf.Max(0, amount), 1, MaxHp);
        if (hp > 1 && nearDeath) { nearDeath = false; stunTurns = 0; }
        return hp - before;
    }

    public string Status()
    {
        string s = $"{Name}  체력 {hp}/{MaxHp} · 방어 {data.defense}%";
        if (Mathf.Abs(defenseBonus) > .001f) s += $" ({defenseBonus * 100:+0;-0}%)";
        if (Mathf.Abs(attackBonus) > .001f) s += $" · 공격 {attackBonus * 100:+0;-0}%";
        if (nearDeath) s += " · <color=#ff6a5a>빈사</color>";
        return s;
    }
}

public static class RunParty
{
    private static readonly List<PartyMember> members = new List<PartyMember>();
    public static IReadOnlyList<PartyMember> Members => members;

    public static void Begin(IEnumerable<CharacterData> party)
    {
        members.Clear();
        foreach (var c in party) if (c != null) members.Add(new PartyMember(c));
    }

    public static bool Has(CharacterData data) => members.Exists(m => m.data == data);

    /// <summary>통신실: index번 대원을 새 대원으로 바꾼다(새 대원은 체력이 가득 찬 채로). RunSetup의 편성도 맞춘다.</summary>
    public static void Swap(int index, CharacterData replacement)
    {
        if (index < 0 || index >= members.Count || replacement == null) return;
        members[index] = new PartyMember(replacement);
        var list = new List<CharacterData>(); foreach (var m in members) list.Add(m.data);
        RunSetup.Set(list, RunSetup.Sector);
    }

    public static void Clear() => members.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Clear();
}
