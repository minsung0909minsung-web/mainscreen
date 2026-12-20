using System.Collections.Generic;
using UnityEngine;

// 이번 판(출격 ~ 메인으로)에 모은 아이템. 상자에서 나온 아이템이 여기에 쌓인다.
public static class RunInventory
{
    private static readonly List<ItemData> items = new List<ItemData>();

    public static IReadOnlyList<ItemData> Items => items;
    public static void Add(ItemData item) { if (item != null) items.Add(item); }
    public static void Clear() => items.Clear();
    public static bool Has(ItemData item) => items.Contains(item);
    public static bool Remove(ItemData item) => items.Remove(item);

    // Enter Play Mode Options에서 Domain Reload를 꺼도 이전 플레이의 아이템이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Clear();
}
