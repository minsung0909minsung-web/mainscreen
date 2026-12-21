using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 전체를 검게 덮었다가(페이드 아웃) → 검은 동안 화면을 바꾸고 → 다시 걷는(페이드 인) 전환.
// 사용: ScreenFade.Play(() => 화면 바꾸기);  도는 동안 화면 아래의 클릭은 막는다.
public class ScreenFade : MonoBehaviour
{
    public static bool IsRunning => instance != null;
    private static ScreenFade instance;

    private Image cover;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearStatics() => instance = null;

    /// <summary>이미 전환 중이면 false.</summary>
    public static bool Play(Action whileBlack, float outSeconds = 1f, float holdSeconds = .45f, float inSeconds = .6f) =>
        Play(whileBlack, null, outSeconds, holdSeconds, inSeconds);

    /// <summary>검은 동안 ready()가 true가 될 때까지(최대 8초) 기다렸다가 걷는다. 예: 전투 씬이 다 뜰 때까지</summary>
    public static bool Play(Action whileBlack, Func<bool> ready, float outSeconds = 1f, float holdSeconds = .45f, float inSeconds = .6f)
    {
        if (instance != null) return false;
        Create().StartCoroutine(instance.Run(whileBlack, ready, outSeconds, holdSeconds, inSeconds));
        return true;
    }

    /// <summary>검은 화면에서 시작해 걷기만(이미 화면이 바뀐 뒤)</summary>
    public static void FadeIn(float seconds = .6f)
    {
        if (instance != null) return;
        Create().StartCoroutine(instance.Run(null, null, 0f, 0f, seconds));
    }

    private static ScreenFade Create()
    {
        var go = new GameObject("ScreenFade");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenFade>();
        instance.Build();
        return instance;
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        gameObject.AddComponent<GraphicRaycaster>();
        var rect = new GameObject("Cover", typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        cover = rect.gameObject.AddComponent<Image>();
        cover.color = new Color(0, 0, 0, 0);
        cover.raycastTarget = true;
    }

    private IEnumerator Run(Action whileBlack, Func<bool> ready, float outSeconds, float holdSeconds, float inSeconds)
    {
        if (outSeconds > 0) for (float t = 0; t < 1; t += Time.unscaledDeltaTime / Mathf.Max(.01f, outSeconds)) { Set(t); yield return null; }
        Set(1);
        try { whileBlack?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
        if (holdSeconds > 0) yield return new WaitForSecondsRealtime(holdSeconds);
        float until = Time.realtimeSinceStartup + 8f;
        while (ready != null && !SafeReady(ready) && Time.realtimeSinceStartup < until) yield return null;
        for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / Mathf.Max(.01f, inSeconds)) { Set(t); yield return null; }
        Destroy(gameObject);
    }

    private static bool SafeReady(Func<bool> ready) { try { return ready(); } catch (Exception e) { Debug.LogException(e); return true; } }

    private void Set(float t) => cover.color = new Color(0, 0, 0, t * t * (3 - 2 * t));
}
