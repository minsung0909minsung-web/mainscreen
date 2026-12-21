using System.IO;
using UnityEngine;

// 확인용: 메뉴 효과음을 Logs/Sfx-*.wav로 저장한다(직접 들어 보거나 분석할 때).
public static class MenuSfxExport
{
    [UnityEditor.MenuItem("Tools/Main Menu/Export Menu Sounds")]
    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        foreach (var name in new[] { "click", "tick", "creak", "open", "step" })
        {
            var d = MenuSfx.Render(name);
            using var w = new BinaryWriter(File.Create($"Logs/Sfx-{name}.wav"));
            int rate = 44100, bytes = d.Length * 2;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (var v in d) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767), -32768, 32767));
        }
        foreach (var name in GameSfx.Names) Write($"Logs/Sfx-game-{name}.wav", GameSfx.Render(name));
        Debug.Log("MENU_SFX_EXPORTED");
    }

    private static void Write(string path, float[] d)
    {
        using var w = new BinaryWriter(File.Create(path));
        int rate = 44100, bytes = d.Length * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes);
        foreach (var v in d) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767), -32768, 32767));
    }
}
