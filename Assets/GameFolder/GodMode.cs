using System;

// 갓 모드: 설정 > 화면의 '코드' 칸에 prompt를 치면 켜진다(다시 치면 꺼진다).
// 켜져 있으면 배치도에서 층을 바로 넘기고, 전투를 바로 이긴 것으로 넘길 수 있다.
// 이번 실행 동안만 유지한다(게임을 다시 켜면 꺼져 있다).
public static class GodMode
{
    public const string Code = "prompt";
    public static bool Enabled { get; private set; }
    public static event Action Changed;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Enabled = false; Changed = null; }

    /// <summary>코드를 넣는다. 맞으면 켜고 끄기를 바꾸고 true, 틀리면 false.</summary>
    public static bool TryCode(string text)
    {
        if (text == null || !string.Equals(text.Trim(), Code, StringComparison.OrdinalIgnoreCase)) return false;
        Set(!Enabled);
        return true;
    }

    public static void Set(bool on)
    {
        if (Enabled == on) return;
        Enabled = on;
        Changed?.Invoke();
    }
}
