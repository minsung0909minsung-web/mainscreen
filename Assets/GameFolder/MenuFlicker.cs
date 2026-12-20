using UnityEngine;
using UnityEngine.UI;

// 메인 화면의 은은한 깜빡임(경고등, 형광등, CRT 화면 밝기). 눈이 피로하지 않게 아주 약하게만 흔든다.
// 시간은 unscaled(설정창이 열려 Time.timeScale = 0이어도 계속 움직임).
[RequireComponent(typeof(Graphic))]
public class MenuFlicker : MonoBehaviour
{
    [Tooltip("밝기가 흔들리는 정도(0~1). 0.1이면 원래 알파의 90~100% 사이")]
    [Range(0, 1)] public float depth = .1f;
    [Tooltip("천천히 숨 쉬듯 바뀌는 속도")]
    public float speed = .8f;
    [Tooltip("가끔 한순간 툭 꺼졌다 켜지는 정도(형광등). 0이면 없음")]
    [Range(0, 1)] public float stutter;

    private Graphic graphic;
    private float baseAlpha, seed, stutterUntil, nextStutter;

    private void Awake()
    {
        graphic = GetComponent<Graphic>();
        baseAlpha = graphic.color.a;
        seed = Random.value * 100f;
        nextStutter = Time.unscaledTime + Random.Range(3f, 8f);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        float k = 1f - depth * Mathf.PerlinNoise(seed, t * speed);
        if (stutter > 0)
        {
            if (t > nextStutter) { stutterUntil = t + Random.Range(.04f, .12f); nextStutter = t + Random.Range(4f, 11f); }
            if (t < stutterUntil) k *= 1f - stutter;
        }
        var c = graphic.color; c.a = baseAlpha * k; graphic.color = c;
    }

    private void OnDisable()
    {
        if (graphic == null) return;
        var c = graphic.color; c.a = baseAlpha; graphic.color = c;
    }
}
