using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// CRT 모니터가 켜지듯 설정창을 열고 닫는다.
// 열기: 화면이 어두워지며 가운데서 빨간 가로선이 좌우로 퍼지고 → 창이 선에서 위아래로 펼쳐진다(지직거림 포함).
// 닫기: 창이 가로선으로 접히고 → 선이 가운데로 줄어들며 사라진다.
// 설정창이 열려 있으면 Time.timeScale = 0 이므로 모든 시간은 unscaled 로 계산한다.
public class SettingsCrtTransition : MonoBehaviour
{
    [Header("References")]
    public Image overlay;            // 화면 전체를 어둡게 하는 배경
    public RectTransform panel;      // 펼쳐지는 설정창
    public CanvasGroup panelGroup;
    public RectTransform line;       // 빨간 가로선
    public CanvasGroup lineGroup;
    [Tooltip("창 위를 훑고 지나가는 밝은 띠(선택)")]
    public RectTransform scanBand;

    [Header("Timing (seconds)")]
    public float lineDuration = .2f;
    public float expandDuration = .32f;
    public float collapseDuration = .2f;
    public float lineShrinkDuration = .16f;

    [Header("Look")]
    [Range(0, 1)] public float overlayAlpha = .9f;
    public float glitchOffset = 10f;

    public bool IsAnimating => routine != null;
    private Coroutine routine;
    private Action finished;

    public void PlayOpen() => Play(Open(), null);
    public void PlayClose(Action onClosed) => Play(Close(), onClosed);

    // 진행 중인 애니메이션을 즉시 끝 상태로 만든다(검증/스크린샷용).
    public void Complete()
    {
        if (routine == null) return;
        StopCoroutine(routine); routine = null;
        bool closing = finished != null;
        if (closing) { var done = finished; finished = null; done(); }
        else SetOpenState();
    }

    private void Play(IEnumerator sequence, Action onDone)
    {
        if (routine != null) StopCoroutine(routine);
        finished = onDone;
        if (!isActiveAndEnabled) { routine = null; if (onDone != null) { finished = null; onDone(); } else SetOpenState(); return; }
        routine = StartCoroutine(Run(sequence));
    }

    private IEnumerator Run(IEnumerator sequence)
    {
        yield return sequence;
        routine = null;
        var done = finished; finished = null; done?.Invoke();
    }

    private IEnumerator Open()
    {
        float fullWidth = panel.rect.width;
        SetPanel(0f, 0f); SetLine(0f, 1f); SetOverlay(0f);
        panelGroup.interactable = false;
        // 1) 가운데서 가로선이 퍼진다.
        for (float t = 0; t < 1; t += Step(lineDuration))
        {
            float e = EaseOut(t);
            SetLine(e * fullWidth, 1f);
            SetOverlay(e * .6f);
            yield return null;
        }
        SetLine(fullWidth, 1f);
        // 2) 선에서 창이 위아래로 펼쳐진다. 초반엔 줄 단위로 흔들린다.
        for (float t = 0; t < 1; t += Step(expandDuration))
        {
            float e = EaseOutBack(t);
            SetPanel(Mathf.Max(.004f, e), Mathf.Clamp01(.35f + t));
            Jitter(1f - t);
            SetLine(fullWidth, 1f - t);
            SetOverlay(Mathf.Lerp(.6f, 1f, t));
            MoveBand(t);
            yield return null;
        }
        SetOpenState();
    }

    private IEnumerator Close()
    {
        float fullWidth = panel.rect.width;
        panelGroup.interactable = false;
        float startScale = panel.localScale.y;
        // 1) 창이 가로선으로 접힌다.
        for (float t = 0; t < 1; t += Step(collapseDuration))
        {
            float e = t * t;
            SetPanel(Mathf.Max(.004f, Mathf.Lerp(startScale, 0f, e)), 1f - t * .4f);
            Jitter(t);
            SetLine(fullWidth, t);
            MoveBand(1f - t);
            yield return null;
        }
        SetPanel(0f, 0f);
        // 2) 선이 가운데로 줄어들며 꺼진다.
        for (float t = 0; t < 1; t += Step(lineShrinkDuration))
        {
            float e = 1f - EaseOut(t);
            SetLine(e * fullWidth, 1f);
            SetOverlay(e);
            yield return null;
        }
        SetLine(0f, 0f); SetOverlay(0f);
    }

    private void SetOpenState()
    {
        SetPanel(1f, 1f); SetLine(0f, 0f); SetOverlay(1f);
        panel.anchoredPosition = Vector2.zero;
        if (scanBand != null) scanBand.gameObject.SetActive(false);
        panelGroup.interactable = true;
    }

    private static float Step(float duration) => duration <= 0 ? 1f : Mathf.Min(Time.unscaledDeltaTime, .05f) / duration;
    private static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
    private static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t); const float c1 = 1.2f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3) + c1 * Mathf.Pow(t - 1f, 2);
    }

    private void SetPanel(float scaleY, float alpha)
    {
        panel.localScale = new Vector3(1f, scaleY, 1f);
        panelGroup.alpha = alpha;
        panel.gameObject.SetActive(scaleY > 0f);
    }
    private void SetLine(float width, float alpha)
    {
        line.sizeDelta = new Vector2(width, line.sizeDelta.y);
        if (lineGroup != null) lineGroup.alpha = alpha;
        line.gameObject.SetActive(width > 1f && alpha > .01f);
    }
    private void SetOverlay(float amount)
    {
        if (overlay == null) return;
        var c = overlay.color; c.a = overlayAlpha * Mathf.Clamp01(amount); overlay.color = c;
    }
    private void Jitter(float strength)
    {
        // 낮은 확률로 좌우로 튀는 CRT 신호 흔들림
        float x = UnityEngine.Random.value < .45f ? UnityEngine.Random.Range(-1f, 1f) * glitchOffset * strength : 0f;
        panel.anchoredPosition = new Vector2(x, 0f);
    }
    private void MoveBand(float t)
    {
        if (scanBand == null) return;
        scanBand.gameObject.SetActive(t > .02f && t < .98f);
        var parent = (RectTransform)scanBand.parent;
        scanBand.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -parent.rect.height, t));
    }
}
