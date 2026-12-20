using TMPro;
using UnityEngine;

// 해킹당함 방의 '방문하기' 버튼에만 붙는 아주 약한 글리치(전조). 몇 초에 한 번, 0.1초도 안 되게
// 글자가 2~4픽셀 옆으로 튀고, 빨강/청록으로 갈라진 잔상이 비치며, 가끔 한 글자가 깨진다. 눈여겨봐야 알 수 있을 정도로만.
public class VisitGlitch : MonoBehaviour
{
    public bool On;
    /// <summary>지금 글리치가 보이는 중인지(검증용)</summary>
    public bool Showing { get; private set; }
    /// <summary>검증용: 다음 프레임에 바로 한 번 튀게</summary>
    public void TriggerNow() => next = 0;

    private TMP_Text label, ghost;
    private RectTransform labelRect;
    private Vector2 home;
    private string text;
    private Color color;
    private float next = -1, until;
    private bool corrupt;

    private void Init()
    {
        if (label != null) return;
        label = GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        labelRect = label.rectTransform; home = labelRect.anchoredPosition; text = label.text; color = label.color;
        ghost = Instantiate(label.gameObject, label.transform.parent).GetComponent<TMP_Text>();
        ghost.name = "GlitchGhost"; ghost.raycastTarget = false;
        ghost.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
        ghost.gameObject.SetActive(false);
    }

    private void Update()
    {
        Init();
        if (label == null) return;
        float t = Time.unscaledTime;
        if (!On) { if (Showing) Restore(); next = -1; return; }
        if (next < 0) next = t + Random.Range(1.2f, 2.6f);
        if (t >= next)
        {
            until = t + Random.Range(.05f, .1f);
            next = t + Random.Range(1.8f, 4.2f);
            corrupt = Random.value < .3f;
        }
        if (t < until)
        {
            Showing = true;
            float dx = Random.Range(2f, 4f) * (Random.value < .5f ? -1 : 1);
            labelRect.anchoredPosition = home + new Vector2(dx, Random.Range(-1f, 1f));
            label.color = Color.Lerp(color, Random.value < .5f ? new Color(1f, .35f, .4f) : new Color(.4f, 1f, 1f), .45f);
            label.text = corrupt ? text.Substring(0, text.Length - 1) + "#" : text;
            ghost.gameObject.SetActive(true);
            ghost.text = text;
            ghost.color = new Color(1f, .2f, .3f, .35f);
            ghost.rectTransform.anchoredPosition = home + new Vector2(-dx * 1.5f, 0);
        }
        else if (Showing) Restore();
    }

    private void Restore()
    {
        Showing = false;
        labelRect.anchoredPosition = home; label.color = color; label.text = text;
        if (ghost != null) ghost.gameObject.SetActive(false);
    }

    private void OnDisable() { if (label != null) Restore(); }
}
