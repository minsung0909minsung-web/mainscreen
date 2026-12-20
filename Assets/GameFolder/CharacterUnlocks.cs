using UnityEngine;

// 캐릭터 해금 상태. 기본 해금(CharacterData.unlockedByDefault) + PlayerPrefs에 저장된 해금 기록.
public static class CharacterUnlocks
{
    private const string Prefix = "Unlock.Character.";

    public static bool IsUnlocked(CharacterData character) =>
        character != null && (character.unlockedByDefault || PlayerPrefs.GetInt(Prefix + character.id, 0) == 1);

    public static void Unlock(CharacterData character)
    {
        if (character == null || IsUnlocked(character)) return;
        PlayerPrefs.SetInt(Prefix + character.id, 1);
        PlayerPrefs.Save();
    }

    public static void ResetAll(CharacterData[] roster)
    {
        foreach (var character in roster) if (character != null) PlayerPrefs.DeleteKey(Prefix + character.id);
        PlayerPrefs.Save();
    }
}
