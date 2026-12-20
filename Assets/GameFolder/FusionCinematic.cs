using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 아이템 자동 조합 연출. 재료 아이템들이 아래 아이템 칸에서 화면 가운데로 날아와 원을 그리며 돌다가,
// 점점 빨라지고 좁혀지며 빛을 모은 뒤 섬광·충격파·파편과 함께 결과 아이템이 튀어나온다.
// 화면 요소는 실행 중에 코드로 만든다(FloorMapScreen이 자기 위에 하나 만들어 쓴다). 누르면 마지막 장면으로 건너뛴다.
public class FusionCinematic : MonoBehaviour
{
    public bool Playing { get; private set; }
    /// <summary>연출이 시작된 뒤 흐른 시간(검증용)</summary>
    public float Elapsed { get; private set; }
    public const float BurstTime = 2.35f, EndTime = 5.2f;

    private RectTransform root, stage;
    private Image dim, flash;
    private MenuShape glow, ring, ring2;
    private readonly List<RectTransform> rays = new List<RectTransform>();
    private TMP_Text title, subtitle, hint;
    private TMP_FontAsset font;
    private bool skip;

    public static FusionCinematic Create(RectTransform parent, TMP_FontAsset font)
    {
        var go = new GameObject("FusionCinematic", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
        Stretch(rect);
        var c = go.AddComponent<FusionCinematic>();
        c.root = rect; c.font = font;
        c.Build();
        go.SetActive(false);
        return c;
    }

    private void Build()
    {
        dim = Img(root, "Dim", new Color(0, 0, 0, 0)); Stretch(dim.rectTransform); dim.raycastTarget = true;
        var skipButton = dim.gameObject.AddComponent<Button>(); skipButton.transition = Selectable.Transition.None;
        skipButton.onClick.AddListener(() => skip = true);
        gameObject.AddComponent<NoUiSound>();
        skipButton.gameObject.AddComponent<NoUiSound>();
        stage = Rect(root, "Stage", 0, 0); stage.anchorMin = stage.anchorMax = new Vector2(.5f, .5f);
        for (int i = 0; i < 12; i++)
        {
            var ray = Img(stage, "Ray" + i, Color.clear).rectTransform;
            ray.pivot = new Vector2(.5f, 0); ray.sizeDelta = new Vector2(i % 2 == 0 ? 34 : 18, 900); ray.localEulerAngles = new Vector3(0, 0, i * 30);
            rays.Add(ray);
        }
        glow = Shape(stage, "Glow", true, 0, 520);
        ring = Shape(stage, "Ring", true, 10, 100);
        ring2 = Shape(stage, "Ring2", true, 4, 100);
        title = Text(root, "Title", 64, -260);
        subtitle = Text(root, "Subtitle", 30, -200);
        hint = Text(root, "Hint", 22, -470);
        flash = Img(root, "Flash", new Color(1, 1, 1, 0)); Stretch(flash.rectTransform);
    }

    /// <summary>parts: 재료 그림과 시작 위치(화면 가운데 기준, 이 연출의 좌표). 끝나면 done.</summary>
    public void Play(ItemData result, List<(Sprite icon, Vector2 from)> parts, Action done)
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        StopAllCoroutines();
        StartCoroutine(Run(result, parts, done));
    }

    private IEnumerator Run(ItemData result, List<(Sprite icon, Vector2 from)> parts, Action done)
    {
        Playing = true; skip = false; Elapsed = 0;
        var color = ItemData.RarityColor(result.rarity);
        foreach (Transform child in stage) if (child.name.StartsWith("Part") || child.name.StartsWith("Spark") || child.name == "Result") Destroy(child.gameObject);
        title.text = ""; subtitle.text = ""; hint.text = "";
        ring.color = ring2.color = glow.color = Color.clear;
        foreach (var r in rays) r.GetComponent<Image>().color = Color.clear;

        var icons = new List<RectTransform>();
        foreach (var (icon, from) in parts)
        {
            var img = Img(stage, "Part", Color.white); img.sprite = icon; img.preserveAspect = true; img.enabled = icon != null;
            img.rectTransform.sizeDelta = new Vector2(70, 70); img.rectTransform.anchoredPosition = from;
            icons.Add(img.rectTransform);
        }
        var resultImg = Img(stage, "Result", Color.white); resultImg.sprite = result.icon; resultImg.preserveAspect = true;
        resultImg.rectTransform.sizeDelta = new Vector2(220, 220); resultImg.rectTransform.localScale = Vector3.zero;
        var sparks = new List<(RectTransform rect, Vector2 velocity, float spin)>();
        bool charged = false, burst = false;
        float angle = 0;

        while (Elapsed < EndTime)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (skip && Elapsed < BurstTime + .4f) { Elapsed = BurstTime + .4f; skip = false; }
            else if (skip && Elapsed > BurstTime + .6f) Elapsed = EndTime;
            Elapsed += dt;
            float t = Elapsed;
            dim.color = new Color(0, 0, 0, Mathf.Clamp01(t / .35f) * .9f * (t > EndTime - .45f ? Mathf.Clamp01((EndTime - t) / .45f) : 1));

            // 1) 날아오기(0.3 ~ 0.95초) → 2) 돌면서 빨라지고 좁혀짐(~ 폭발 직전)
            float fly = Smooth(Mathf.InverseLerp(.3f, .95f, t));
            float charge = Mathf.InverseLerp(.95f, BurstTime, t);
            angle += dt * Mathf.Lerp(.6f, 14f, charge * charge);
            float radius = Mathf.Lerp(230, 0, charge * charge * charge);
            for (int i = 0; i < icons.Count; i++)
            {
                if (burst) { icons[i].gameObject.SetActive(false); continue; }
                float a = angle + i * Mathf.PI * 2 / icons.Count;
                var circle = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                icons[i].anchoredPosition = Vector2.Lerp(parts[i].from, circle, fly);
                float size = Mathf.Lerp(70, 120, fly) * Mathf.Lerp(1, .55f, charge);
                icons[i].sizeDelta = new Vector2(size, size);
                var img = icons[i].GetComponent<Image>();
                img.color = Color.Lerp(Color.white, Color.Lerp(color, Color.white, .6f), charge) * new Color(1, 1, 1, 1);
            }
            if (!charged && t >= .95f) { charged = true; GameSfx.FusionCharge(); }

            // 모이는 빛: 점점 커지고 밝아짐
            if (!burst)
            {
                float g = charge * charge;
                glow.color = new Color(color.r, color.g, color.b, g * .55f);
                glow.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(120, 380, g) * (1 + .06f * Mathf.Sin(t * 40));
                stage.anchoredPosition = UnityEngine.Random.insideUnitCircle * 10 * g; // 화면 떨림
            }

            // 3) 폭발: 섬광 + 충격파 + 파편 + 결과 아이템
            if (!burst && t >= BurstTime)
            {
                burst = true;
                GameSfx.FusionBoom();
                for (int i = 0; i < 48; i++)
                {
                    var s = Img(stage, "Spark", i % 3 == 0 ? Color.white : color).rectTransform;
                    float size = UnityEngine.Random.Range(6f, 16f); s.sizeDelta = new Vector2(size, size);
                    float a = UnityEngine.Random.value * Mathf.PI * 2;
                    sparks.Add((s, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(380f, 1100f), UnityEngine.Random.Range(-720f, 720f)));
                }
            }
            if (burst)
            {
                float b = t - BurstTime;
                flash.color = new Color(1, 1, 1, Mathf.Clamp01(1 - b / .45f));
                stage.anchoredPosition = UnityEngine.Random.insideUnitCircle * 26 * Mathf.Clamp01(1 - b / .5f);
                // 충격파 두 겹
                float r1 = Smooth(Mathf.Clamp01(b / .7f)), r2 = Smooth(Mathf.Clamp01((b - .12f) / .9f));
                ring.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(100, 1500, r1);
                ring.color = new Color(1, 1, 1, (1 - r1) * .9f);
                ring2.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(80, 1900, r2);
                ring2.color = new Color(color.r, color.g, color.b, (1 - r2) * .8f);
                // 파편: 바깥으로 튀어 나가며 느려지고 사라짐
                foreach (var (rect, v, spin) in sparks)
                {
                    float k = 1 - Mathf.Exp(-b * 3.2f);
                    rect.anchoredPosition = v / 3.2f * k;
                    rect.localEulerAngles = new Vector3(0, 0, spin * b);
                    var img = rect.GetComponent<Image>(); var c = img.color; c.a = Mathf.Clamp01(1.2f - b * .9f); img.color = c;
                }
                // 결과 아이템: 0 → 1.35 → 1 (튕기듯), 천천히 떠오르듯 흔들림
                float pop = b < .22f ? Mathf.Lerp(0, 1.35f, b / .22f) : Mathf.Lerp(1.35f, 1f, Smooth(Mathf.Clamp01((b - .22f) / .35f)));
                resultImg.rectTransform.localScale = Vector3.one * pop;
                resultImg.rectTransform.anchoredPosition = new Vector2(0, 30 + 8 * Mathf.Sin(b * 2.4f));
                // 뒤에서 도는 빛줄기 + 숨쉬는 빛
                float fadeIn = Mathf.Clamp01(b / .4f), fadeOut = t > EndTime - .45f ? Mathf.Clamp01((EndTime - t) / .45f) : 1;
                stage.localEulerAngles = Vector3.zero;
                for (int i = 0; i < rays.Count; i++)
                {
                    rays[i].localEulerAngles = new Vector3(0, 0, i * 30 + b * 25);
                    rays[i].anchoredPosition = new Vector2(0, 30);
                    rays[i].GetComponent<Image>().color = new Color(color.r, color.g, color.b, (i % 2 == 0 ? .16f : .09f) * fadeIn * fadeOut);
                }
                glow.rectTransform.anchoredPosition = new Vector2(0, 30);
                glow.rectTransform.sizeDelta = Vector2.one * (420 + 30 * Mathf.Sin(b * 3));
                glow.color = new Color(color.r, color.g, color.b, .35f * fadeOut);
                resultImg.color = new Color(1, 1, 1, fadeOut);
                // 글자: 조금 늦게, 아래에서 올라오며
                float tx = Smooth(Mathf.Clamp01((b - .35f) / .4f));
                subtitle.text = "조합 성공!";
                subtitle.color = new Color(1, 1, 1, tx * fadeOut);
                subtitle.rectTransform.anchoredPosition = new Vector2(0, -200 - 30 * (1 - tx));
                title.text = result.displayName;
                title.color = new Color(color.r, color.g, color.b, tx * fadeOut);
                title.rectTransform.anchoredPosition = new Vector2(0, -262 - 30 * (1 - tx));
                title.rectTransform.localScale = Vector3.one * (1 + .04f * Mathf.Sin(b * 4));
                hint.text = ItemData.RarityName(result.rarity) + "   ·   누르면 계속";
                hint.color = new Color(.75f, .82f, 1f, Mathf.Clamp01((b - 1f) / .4f) * fadeOut);
            }
            yield return null;
        }
        Playing = false;
        gameObject.SetActive(false);
        done?.Invoke();
    }

    public void Skip() => skip = true;

    // ---------- 만들기 도구 ----------

    private static float Smooth(float x) => x * x * (3 - 2 * x);

    private static RectTransform Rect(Transform parent, string name, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.layer = parent.gameObject.layer;
        var r = (RectTransform)go.transform; r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(w, h);
        return r;
    }

    private static Image Img(Transform parent, string name, Color color)
    {
        var img = Rect(parent, name, 10, 10).gameObject.AddComponent<Image>();
        img.color = color; img.raycastTarget = false;
        return img;
    }

    private static MenuShape Shape(Transform parent, string name, bool ellipse, float outline, float size)
    {
        var s = Rect(parent, name, size, size).gameObject.AddComponent<MenuShape>();
        s.ellipse = ellipse; s.outlineWidth = outline; s.color = Color.clear; s.raycastTarget = false;
        return s;
    }

    private TMP_Text Text(Transform parent, string name, float size, float y)
    {
        var r = Rect(parent, name, 1400, size * 1.6f); r.anchoredPosition = new Vector2(0, y);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Color.clear;
        return t;
    }

    private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.pivot = new Vector2(.5f, .5f); }
}
