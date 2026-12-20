using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 배치도 위 한 칸. 같은 방의 칸들이 함께 밝아지도록 FloorMapScreen에 마우스 출입을 알린다.
[RequireComponent(typeof(Button))]
public class FloorRoomCell : MonoBehaviour, IUiSoundGate, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [System.NonSerialized] public FloorMapScreen screen;
    [System.NonSerialized] public int room;
    [System.NonSerialized] public Image image;
    [System.NonSerialized] public Button button;

    // 어둠 속의 고를 수 없는 방은 눌러도 소리가 나지 않는다
    public bool PlaysSound => screen != null && screen.IsSelectable(room);

    public void OnPointerEnter(PointerEventData e) { if (screen != null) screen.Hover(room); }
    public void OnPointerExit(PointerEventData e) { if (screen != null) screen.Unhover(room); }
    public void OnSelect(BaseEventData e) { if (screen != null) screen.Hover(room); }
    public void OnDeselect(BaseEventData e) { if (screen != null) screen.Unhover(room); }
}
