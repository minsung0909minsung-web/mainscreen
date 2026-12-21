using System.Collections.Generic;
using UnityEngine;

// 캐릭터 선택 결과를 다음 씬(게임플레이)으로 넘기는 정적 보관소.
// 씬에 오브젝트를 두지 않아도 되고, 게임플레이 씬에서 RunSetup.Party / RunSetup.Sector로 읽는다.
public static class RunSetup
{
    private static readonly List<CharacterData> party = new List<CharacterData>();

    public static IReadOnlyList<CharacterData> Party => party;
    public static SectorData Sector { get; private set; }

    public static void Set(IEnumerable<CharacterData> members, SectorData sector)
    {
        party.Clear();
        party.AddRange(members);
        Sector = sector;
    }

    public static void Clear()
    {
        party.Clear();
        Sector = null;
    }

    // Enter Play Mode Options에서 Domain Reload를 꺼도 이전 플레이의 선택이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => Clear();
}
