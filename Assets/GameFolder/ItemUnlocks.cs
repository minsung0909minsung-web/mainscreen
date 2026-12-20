using System;
using System.Collections.Generic;
using UnityEngine;

// 도감 아이템 발견 기록. 처음에는 모두 잠겨 있고, 출격해서 아이템을 얻는 순간(RunInventory.Add) 하나씩 열린다.
// 기록은 PlayerPrefs에 남아 게임을 껐다 켜도 유지된다.
public static class ItemUnlocks
{
    private const string Prefix = "Unlock.Item.";
    private static HashSet<string> memory; // 검증용: PlayerPrefs 대신 메모리에만 기록(플레이어의 실제 기록을 건드리지 않게)

    public static event Action<ItemData> Unlocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { memory = null; Unlocked = null; }

    /// <summary>검증할 때 켠다. 켜 있는 동안의 해금은 저장되지 않는다.</summary>
    public static void UseMemoryStore(bool on) => memory = on ? new HashSet<string>() : null;

    public static bool IsUnlocked(ItemData item) =>
        item != null && (memory != null ? memory.Contains(item.id) : PlayerPrefs.GetInt(Prefix + item.id, 0) == 1);

    /// <summary>처음 발견했으면 true.</summary>
    public static bool Unlock(ItemData item)
    {
        if (item == null || IsUnlocked(item)) return false;
        if (memory != null) memory.Add(item.id);
        else { PlayerPrefs.SetInt(Prefix + item.id, 1); PlayerPrefs.Save(); }
        Unlocked?.Invoke(item);
        return true;
    }

    public static void ResetAll(IEnumerable<ItemData> items)
    {
        if (memory != null) { memory.Clear(); return; }
        foreach (var item in items) if (item != null) PlayerPrefs.DeleteKey(Prefix + item.id);
        PlayerPrefs.Save();
    }
}
