using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 메인 화면의 철문: 마우스를 올리면 문이 살짝 열린 그림(openArt)이 부드럽게 겹쳐 보이고, 낮게 삐걱인다.
// 닫힌 문에 붙어 있던 빛(fadeOut, 예: 간판 빛)은 그만큼 사라진다. forceOpen이면 마우스와 상관없이 열린 채로(문으로 들어갈 때).
public class DoorHoverOpen : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Graphic openArt;
    public CanvasGroup[] fadeOut = new CanvasGroup[0];
    [Tooltip("1초에 열리는 정도(1 = 다 열림)")]
    public float speed = 4.5f;
    public bool forceOpen;

    public float Openness { get; private set; }
    private bool hovered;

    private void OnEnable() { hovered = false; forceOpen = false; Openness = 0; Apply(); }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!hovered && Openness < .5f) MenuSfx.DoorCreak();
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    private void Update()
    {
        float target = hovered || forceOpen ? 1f : 0f;
        if (Mathf.Approximately(Openness, target)) return;
        Openness = Mathf.MoveTowards(Openness, target, Time.unscaledDeltaTime * speed);
        Apply();
    }

    private void Apply()
    {
        float k = Openness * Openness * (3 - 2 * Openness);
        if (openArt != null) { var c = openArt.color; c.a = k; openArt.color = c; }
        foreach (var group in fadeOut) if (group != null) group.alpha = 1 - k;
    }
}
