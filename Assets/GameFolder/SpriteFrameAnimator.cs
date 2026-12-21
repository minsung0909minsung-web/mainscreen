using UnityEngine;
using UnityEngine.UI;

// Image 또는 RawImage에 스프라이트 프레임을 순서대로 돌려 보여 준다(캐릭터 대기 애니메이션).
// 일시정지(Time.timeScale = 0) 중에도 움직이도록 unscaled 시간을 쓴다.
public class SpriteFrameAnimator : MonoBehaviour
{
    public Sprite[] frames = new Sprite[0];
    [Min(1)] public float fps = 6;

    private Image image;
    private RawImage raw;
    private float started;
    private int shown = -1;

    public static SpriteFrameAnimator On(Graphic target)
    {
        var a = target.GetComponent<SpriteFrameAnimator>();
        if (a == null) a = target.gameObject.AddComponent<SpriteFrameAnimator>();
        return a;
    }

    public void Play(Sprite[] newFrames, float newFps)
    {
        frames = newFrames ?? new Sprite[0];
        fps = Mathf.Max(1, newFps);
        started = Time.unscaledTime;
        shown = -1;
        enabled = frames.Length > 1;
        if (frames.Length > 0) Show(0);
    }

    public void Stop() { frames = new Sprite[0]; enabled = false; shown = -1; }

    private void OnEnable() { started = Time.unscaledTime; shown = -1; }

    private void Update()
    {
        if (frames.Length == 0) return;
        int index = (int)((Time.unscaledTime - started) * fps) % frames.Length;
        if (index != shown) Show(index);
    }

    private void Show(int index)
    {
        shown = index;
        var sprite = frames[index];
        if (sprite == null) return;
        if (image == null) image = GetComponent<Image>();
        if (image != null) { image.sprite = sprite; return; }
        if (raw == null) raw = GetComponent<RawImage>();
        if (raw == null) return;
        var t = sprite.texture; var r = sprite.textureRect;
        raw.texture = t;
        raw.uvRect = new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height);
    }
}
