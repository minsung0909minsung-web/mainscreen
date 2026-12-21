using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 양옆에서 톱니처럼 맞물리는 방폭문이 '쾅' 닫히고 → 그 뒤에서 씬을 불러온 뒤 → 문이 열리며 새 화면이 보이는 전환.
// 사용: SceneDoorTransition.LoadScene("LoadingScene");  같은 씬 안에서 화면만 바꿀 때: SceneDoorTransition.Play(() => 화면 바꾸기);
// 문 그림과 소리는 DoorArt가 코드로 만든다(게임 시작 시 미리 계산). 소리는 SFX 음량을 따른다.
public class SceneDoorTransition : MonoBehaviour
{
    /// <summary>문이 닫히기 시작할 때. 시작 화면의 음악/분위기 소리를 줄이는 데 쓴다.</summary>
    public static event Action Closing;
    public static bool IsRunning => instance != null;

    [Header("Timing (seconds)")]
    public float closeSeconds = .75f;
    public float holdClosedSeconds = .6f;
    public float openSeconds = .9f;

    [Header("Feel")]
    public float shakePixels = 26f;
    [Range(0, 1)] public float volume = 1f;
    [Tooltip("문이 열릴 때(이미 다음 화면) 공압/모터 소리를 낼지. 로딩 화면을 조용하게 두려고 기본은 끔.")]
    public bool openingSound = false;

    private static SceneDoorTransition instance;
    private static Texture2D leftTex, rightTex, glowTex;
    private static Sprite circle;
    private static AudioClip rumbleClip, slamClip, hissClip;

    private RectTransform leftDoor, rightDoor, shaker;
    private Image[] lenses, glows;
    private Image flash;
    private AudioSource audioSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearStatics() { Closing = null; instance = null; }

    /// <summary>철문 전환으로 씬을 불러온다. 이미 전환 중이면 false.</summary>
    public static bool LoadScene(string sceneName)
    {
        if (instance != null) return false;
        var go = new GameObject("SceneDoorTransition");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneDoorTransition>();
        instance.Build();
        instance.StartCoroutine(instance.Run(sceneName, null));
        return true;
    }

    /// <summary>철문이 닫혔다 열리는 동안(닫혀 있을 때) whileClosed를 실행한다. 씬은 바꾸지 않는다. 이미 전환 중이면 false.
    /// 시작 화면 음악을 줄이는 Closing 이벤트는 보내지 않는다(같은 씬에 남으므로).</summary>
    public static bool Play(Action whileClosed)
    {
        if (instance != null) return false;
        var go = new GameObject("SceneDoorTransition");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneDoorTransition>();
        instance.Build();
        instance.StartCoroutine(instance.Run(null, whileClosed ?? (() => { })));
        return true;
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private IEnumerator Run(string sceneName, Action whileClosed)
    {
        GameSettings.Initialize();
        audioSource.volume = volume * GameSettings.Current.sfx;
        if (whileClosed == null) Closing?.Invoke();
        yield return null; // 캔버스 크기가 정해진 뒤에 문 위치를 계산한다
        float width = OpenOffset();

        // 1) 모터 소리와 함께 양옆에서 가속하며 밀려온다
        audioSource.PlayOneShot(rumbleClip, 1f);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / closeSeconds)
        {
            float e = t * t * (2.2f * t - 1.2f); // 처음엔 묵직하게 느리고 끝에서 빠르게
            SetDoors(width * (1f - Mathf.Clamp01(e)));
            yield return null;
        }
        SetDoors(0f);

        // 2) 쾅 — 충돌음, 이음새 섬광, 강한 흔들림, 맞물림 반동, 경고등 빨강
        audioSource.PlayOneShot(slamClip, 1f);
        SetLamps(new Color(1f, .16f, .1f));
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .5f)
        {
            float strength = (1f - t) * (1f - t) * (1f - t);
            shaker.anchoredPosition = new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-.6f, .6f)) * shakePixels * strength;
            SetDoors(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 7f * strength);
            flash.color = new Color(1f, .55f, .3f, .55f * Mathf.Clamp01(1f - t * 4f));
            yield return null;
        }
        shaker.anchoredPosition = Vector2.zero; SetDoors(0f); flash.color = Color.clear;

        // 3) 닫힌 동안 다음 씬을 불러온다 (경고등은 천천히 깜빡)
        float closedAt = Time.realtimeSinceStartup;
        if (whileClosed != null) whileClosed();
        else
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (operation != null && !operation.isDone) { Pulse(closedAt); yield return null; }
        }
        yield return null; // 새 씬이 첫 프레임을 그리게 한 번 기다림
        while (Time.realtimeSinceStartup - closedAt < holdClosedSeconds) { Pulse(closedAt); yield return null; }

        // 4) 잠금 해제(초록) → 열린다. 기본은 소리 없이(로딩 화면은 조용하게): 남은 잔향을 짧게 줄여 끈다.
        SetLamps(new Color(.25f, 1f, .45f));
        if (openingSound)
        {
            audioSource.volume = volume * GameSettings.Current.sfx;
            audioSource.PlayOneShot(hissClip, 1f);
            audioSource.PlayOneShot(rumbleClip, .5f);
        }
        else
        {
            float start = audioSource.volume;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .2f) { audioSource.volume = start * (1f - t); yield return null; }
            audioSource.Stop();
        }
        yield return new WaitForSecondsRealtime(.15f);
        width = OpenOffset();
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / openSeconds)
        {
            float e = t < .5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3) / 2f; // ease-in-out
            SetDoors(width * e);
            yield return null;
        }
        SetDoors(width);
        if (openingSound) yield return new WaitForSecondsRealtime(.5f);
        Destroy(gameObject);
    }

    // offset: 0 = 완전히 닫힘(맞물림), 클수록 화면 밖
    private void SetDoors(float offset)
    {
        leftDoor.anchoredPosition = new Vector2(DoorArt.Inner - offset, 0f);
        rightDoor.anchoredPosition = new Vector2(-DoorArt.Inner + offset, 0f);
    }
    private float OpenOffset() => ((RectTransform)transform).rect.width * .5f + DoorArt.Teeth + 40f;
    private void SetLamps(Color color)
    {
        foreach (var lens in lenses) lens.color = color;
        foreach (var glow in glows) glow.color = new Color(color.r, color.g, color.b, .55f);
    }
    private void Pulse(float since)
    {
        float k = .55f + .45f * Mathf.Cos((Time.realtimeSinceStartup - since) * 7f);
        foreach (var glow in glows) { var c = glow.color; c.a = .55f * k; glow.color = c; }
    }

    // ───────────── 화면 구성 ─────────────
    private void Build()
    {
        var art = DoorArt.Get();
        if (leftTex == null)
        {
            leftTex = MakeTexture("BlastDoorLeft", art.left);
            rightTex = MakeTexture("BlastDoorRight", art.right);
            glowTex = MakeGlow();
            circle = Sprite.Create(glowTex, new UnityEngine.Rect(0, 0, glowTex.width, glowTex.height), new Vector2(.5f, .5f), 100f);
            rumbleClip = Clip("DoorRumble", art.rumble);
            slamClip = Clip("DoorSlam", art.slam);
            hissClip = Clip("DoorHiss", art.hiss);
        }

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f; // 높이 기준: 톱니 비율 유지
        gameObject.AddComponent<GraphicRaycaster>(); // 전환 중 클릭 차단

        shaker = NewRect("Shaker", transform); Stretch(shaker);
        lenses = new Image[2]; glows = new Image[2];
        leftDoor = BuildDoor("LeftDoor", false, leftTex, "SEC", out lenses[0], out glows[0]);
        rightDoor = BuildDoor("RightDoor", true, rightTex, "07", out lenses[1], out glows[1]);

        // 맞물리는 순간 이음새에서 번쩍이는 빛
        var flashRect = NewRect("SeamFlash", shaker);
        flashRect.anchorMin = new Vector2(.5f, 0f); flashRect.anchorMax = new Vector2(.5f, 1f); flashRect.sizeDelta = new Vector2(DoorArt.Teeth * 2f + 60f, 0f);
        flash = flashRect.gameObject.AddComponent<Image>(); flash.sprite = circle; flash.type = Image.Type.Simple;
        flash.color = Color.clear; flash.raycastTarget = false;

        SetDoors(100000f); // 첫 프레임엔 화면 밖에 둔다
        SetLamps(new Color(.3f, .05f, .04f));
        foreach (var glow in glows) glow.color = Color.clear;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false; audioSource.spatialBlend = 0f; audioSource.priority = 0;
    }

    private RectTransform BuildDoor(string name, bool right, Texture2D texture, string stencil, out Image lens, out Image glow)
    {
        // 화면 절반 + 맞물리는 톱니 폭. 텍스처의 투명한 부분이 상대 문짝의 톱니와 맞물린다.
        // 화면 가운데에 안쪽 끝을 맞춘 고정 폭(늘이지 않음) → 어떤 화면 비율에서도 톱니가 정확히 맞물린다.
        var door = NewRect(name, shaker);
        door.anchorMin = new Vector2(.5f, 0f); door.anchorMax = new Vector2(.5f, 1f);
        door.pivot = new Vector2(right ? 0f : 1f, .5f);
        door.sizeDelta = new Vector2(DoorArt.DoorWidth, 0f);
        float extra = DoorArt.Inner;
        var image = door.gameObject.AddComponent<RawImage>(); image.texture = texture;

        // 페인트로 쓴 구역 표기 (옅게)
        var label = NewRect("Stencil", door);
        label.anchorMin = label.anchorMax = new Vector2(right ? 0f : 1f, .65f);
        label.anchoredPosition = new Vector2(right ? extra + 420f : -(extra + 470f), 0f);
        label.sizeDelta = new Vector2(600f, 260f);
        var text = label.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = stencil; text.fontSize = 230; text.fontStyle = FontStyles.Bold; text.characterSpacing = 12;
        text.alignment = TextAlignmentOptions.Center; text.color = new Color(.85f, .82f, .74f, .09f); text.raycastTarget = false;

        // 경고등: 가운데 빔 위, 맞물림 가장자리 근처
        float inner = right ? 0f : 1f;
        var lamp = NewRect("WarningLamp", door);
        lamp.anchorMin = lamp.anchorMax = new Vector2(inner, .5f);
        lamp.anchoredPosition = new Vector2(right ? extra + 120f : -(extra + 120f), 0f);
        glow = Circle(lamp, "Glow", 150f, Color.clear);
        Circle(lamp, "Housing", 46f, new Color(.04f, .04f, .045f));
        lens = Circle(lamp, "Lens", 30f, Color.red);
        Circle(lamp, "Shine", 10f, new Color(1f, 1f, 1f, .35f)).rectTransform.anchoredPosition = new Vector2(-5f, 6f);
        return door;
    }

    private static Image Circle(Transform parent, string name, float size, Color color)
    {
        var rect = NewRect(name, parent); rect.sizeDelta = new Vector2(size, size);
        var image = rect.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false;
        image.sprite = name == "Glow" ? circle : HardCircle(); // 빛 번짐은 부드럽게, 나머지는 또렷한 원
        return image;
    }

    private static Sprite hard;
    private static Sprite HardCircle()
    {
        if (hard != null) return hard;
        const int s = 64; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "LampCircle" };
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
            tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - d) * s / 2f)));
        }
        tex.Apply();
        return hard = Sprite.Create(tex, new UnityEngine.Rect(0, 0, s, s), new Vector2(.5f, .5f), 100f);
    }
    private static Texture2D MakeGlow()
    {
        const int s = 64; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "DoorGlow", wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
            float a = Mathf.Clamp01(1f - d); tex.SetPixel(x, y, new Color(1, 1, 1, a * a));
        }
        tex.Apply(); return tex;
    }
    private static Texture2D MakeTexture(string name, Color32[] pixels)
    {
        var tex = new Texture2D(DoorArt.DoorWidth, DoorArt.Height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels); tex.Apply(false, true); return tex;
    }
    private static AudioClip Clip(string name, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, DoorArt.Rate, false); c.SetData(data, 0); return c;
    }
    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false); return rect;
    }
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
