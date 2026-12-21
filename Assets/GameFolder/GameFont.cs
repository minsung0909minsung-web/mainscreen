using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 기본 글꼴(둥근모꼴). 설정창(SettingsMenu)과 도감(ItemCodexScreen)은 자체 글꼴(갈무리)을 쓰므로 건드리지 않는다.
//  - Legacy: 일반 Text용 (Resources/Fonts/DungGeunMo.ttf)
//  - Tmp: TextMeshPro용. 같은 글꼴로 실행 중에 동적 폰트 에셋을 만든다.
//  - 씬이 열릴 때 씬에 미리 놓인 글자(시작 화면 안내 문구, 로딩 화면 등)도 이 글꼴로 바꾼다.
public static class GameFont
{
    private const string ResourcePath = "Fonts/DungGeunMo";
    private static Font legacy;
    private static TMP_FontAsset tmp;

    public static Font Legacy
    {
        get
        {
            if (legacy == null) legacy = Resources.Load<Font>(ResourcePath);
            if (legacy == null) legacy = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 48);
            return legacy;
        }
    }

    public static TMP_FontAsset Tmp
    {
        get
        {
            if (tmp != null) return tmp;
            var source = Resources.Load<Font>(ResourcePath);
            if (source == null) return null;
            tmp = TMP_FontAsset.CreateFontAsset(source, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            tmp.name = "DungGeunMo (Runtime)";
            return tmp;
        }
    }

    // 설정창/도감 안의 글자인지 (파란 CRT 창은 갈무리 글꼴을 그대로 쓴다)
    public static bool IsSettingsText(Component c) => c.GetComponentInParent<SettingsMenu>(true) != null || c.GetComponentInParent<ItemCodexScreen>(true) != null || c.GetComponentInParent<FloorMapScreen>(true) != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        ApplyToScene(SceneManager.GetActiveScene());
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyToScene(scene);

    public static void ApplyToScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (var root in scene.GetRootGameObjects()) ApplyTo(root);
    }

    public static void ApplyTo(GameObject root)
    {
        foreach (var text in root.GetComponentsInChildren<Text>(true))
            if (!IsSettingsText(text)) { text.font = Legacy; text.fontStyle = FontStyle.Normal; }
        var asset = Tmp;
        if (asset == null) return;
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            if (!IsSettingsText(text)) { text.font = asset; text.fontSharedMaterial = asset.material; }
    }
}
