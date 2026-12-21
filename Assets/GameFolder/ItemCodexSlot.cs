using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 도감 격자의 아이템 칸 하나. 누르거나(클릭) 키보드/패드로 포커스가 오면 선택된다.
public class ItemCodexSlot : MonoBehaviour, ISelectHandler
{
    public Button button;
    public MenuShape frame;
    public Image icon;
    public TMP_Text missing;
    public GameObject selectedMark;

    [NonSerialized] public int index;
    [NonSerialized] public ItemData item;
    public event Action<ItemCodexSlot> Chosen;

    private void Awake() { if (button != null) button.onClick.AddListener(() => Chosen?.Invoke(this)); }
    public void OnSelect(BaseEventData eventData) => Chosen?.Invoke(this);
}
