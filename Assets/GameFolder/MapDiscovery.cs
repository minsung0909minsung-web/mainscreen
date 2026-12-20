using System.Collections.Generic;
using UnityEngine;

// 층 발견 기록: 층(변형 포함)마다 지금까지 들어가 본 방들을 비트로 저장한다(PlayerPrefs, 게임을 꺼도 남음).
// 메인 화면의 '맵'(MapAtlasScreen)이 이 기록으로 지금까지 발견한 층 구조를 보여 준다.
public static class MapDiscovery
{
    private const string Prefix = "Discover.Floor.";
    private static Dictionary<string, int> memory; // 검증용: 저장하지 않고 메모리에만

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => memory = null;

    public static void UseMemoryStore(bool on) => memory = on ? new Dictionary<string, int>() : null;

    private static string Key(FloorLayout floor) => Prefix + (string.IsNullOrEmpty(floor.id) ? floor.floor.ToString() : floor.id);

    public static int Mask(FloorLayout floor)
    {
        if (floor == null) return 0;
        if (memory != null) return memory.TryGetValue(Key(floor), out var m) ? m : 0;
        return PlayerPrefs.GetInt(Key(floor), 0);
    }

    public static bool IsFound(FloorLayout floor) => Mask(floor) != 0;
    public static bool IsRoomFound(FloorLayout floor, int room) => room >= 0 && room < 31 && (Mask(floor) & (1 << room)) != 0;
    public static int RoomCount(FloorLayout floor) { int m = Mask(floor), n = 0; while (m != 0) { n += m & 1; m >>= 1; } return n; }

    public static void MarkRoom(FloorLayout floor, int room)
    {
        if (floor == null || room < 0 || room >= 31) return;
        int before = Mask(floor), after = before | (1 << room);
        if (after == before) return;
        if (memory != null) memory[Key(floor)] = after;
        else { PlayerPrefs.SetInt(Key(floor), after); PlayerPrefs.Save(); }
    }

    public static void ResetAll(IEnumerable<FloorLayout> floors)
    {
        if (memory != null) { memory.Clear(); return; }
        foreach (var f in floors) if (f != null) PlayerPrefs.DeleteKey(Key(f));
        PlayerPrefs.Save();
    }
}
