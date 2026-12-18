using UnityEngine;
using UnityEngine.SceneManagement;

// 시작 화면(SampleScene)과 메인 화면(MainGameScene)에 배경음악을 깐다. 로딩 화면에서는 재생하지 않는다.
// 음악 파일: Assets/GameFolder/Resources/Audio/MainBGM.wav (같은 이름으로 바꿔 넣으면 다른 곡이 된다)
// 해당 씬이 열리면 자동으로 생기고, 씬이 바뀌면 함께 사라진다. 설정의 BGM 음량을 따른다.
// 철문 전환이 시작되면 문이 닫히는 동안 소리를 줄여 로딩 화면이 조용하게 시작되도록 한다.
public class MenuMusic : MonoBehaviour
{
    public const string ClipResource = "Audio/MainBGM";
    private static readonly string[] Scenes = { "SampleScene", "MainGameScene" };

    [Range(0, 1)] public float volume = .7f;
    public float fadeInSeconds = 1.5f;
    public float fadeOutSeconds = .45f;

    private AudioSource source;
    private float fade, fadeTarget = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (System.Array.IndexOf(Scenes, scene.name) < 0 || FindFirstObjectByType<MenuMusic>() != null) return;
        var go = new GameObject("MenuMusic");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<MenuMusic>();
    }

    private void Awake()
    {
        GameSettings.Initialize();
        var clip = Resources.Load<AudioClip>(ClipResource);
        if (clip == null) { Debug.LogWarning("Background music not found at Resources/" + ClipResource, this); enabled = false; return; }
        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip; source.loop = true; source.playOnAwake = false;
        source.spatialBlend = 0f; source.priority = 0; // 다른 소리에 밀려 끊기지 않게
        source.ignoreListenerPause = true;
        source.volume = 0f;
        source.Play();
        SceneDoorTransition.Closing += FadeOut;
    }

    private void OnDestroy() { SceneDoorTransition.Closing -= FadeOut; }
    private void FadeOut() { fadeTarget = 0f; }

    public bool IsPlaying => source != null && source.isPlaying;

    private void Update()
    {
        float seconds = fadeTarget > fade ? fadeInSeconds : fadeOutSeconds;
        fade = Mathf.MoveTowards(fade, fadeTarget, Time.unscaledDeltaTime / Mathf.Max(.01f, seconds));
        source.volume = volume * GameSettings.Current.bgm * fade;
    }
}
