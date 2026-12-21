using UnityEngine;
using UnityEngine.EventSystems;

// 배치도 테두리 아래 아이템 칸 하나. 마우스를 올리면 그 아이템 설명 창을 띄운다.
public class FloorItemSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public FloorMapScreen screen;
    public int index;

    public void OnPointerEnter(PointerEventData eventData) { if (screen != null) screen.HoverItemSlot(index); }
    public void OnPointerExit(PointerEventData eventData) { if (screen != null) screen.HideItemTip(index); }
    private void OnDisable() { if (screen != null) screen.HideItemTip(index); }
}
