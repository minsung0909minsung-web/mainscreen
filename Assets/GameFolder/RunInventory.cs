using System.Collections.Generic;
using UnityEngine;

// 이번 판(출격 ~ 메인으로)에 모은 아이템. 상자에서 나온 아이템이 여기에 쌓인다.
public static class RunInventory
{
    private static readonly List<ItemData> items = new List<ItemData>();
    private static readonly HashSet<ItemData> obtained = new HashSet<ItemData>(); // 이번 판에 한 번이라도 얻은 것(조합 재료로 사라져도 남음)

    public static IReadOnlyList<ItemData> Items => items;
    // 얻는 순간 도감에도 등록된다(처음 발견한 아이템은 도감에서 잠금이 풀림)
    public static void Add(ItemData item) { if (item == null) return; items.Add(item); obtained.Add(item); ItemUnlocks.Unlock(item); }
    /// <summary>이번 판에 이미 얻은 적이 있는지(조합으로 사라진 재료 포함). 같은 아이템이 다시 나오지 않게 쓴다.</summary>
    public static bool Obtained(ItemData item) => obtained.Contains(item);
    public static void Clear() { items.Clear(); obtained.Clear(); }
    public static bool Has(ItemData item) => items.Contains(item);
    public static bool Remove(ItemData item) => items.Remove(item);

    // Enter Play Mode Options에서 Domain Reload를 꺼도 이전 플레이의 아이템이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Clear();
}
