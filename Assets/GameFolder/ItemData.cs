using UnityEngine;

public enum ItemRarity { Common, Rare, Epic, Legendary }

// 도감(ItemCodexScreen)에 표시되는 아이템 정의. 효과 수치는 아직 전투 시스템에서 쓰지 않는다(표시용).
[CreateAssetMenu(menuName = "Game/Item", fileName = "Item")]
public class ItemData : ScriptableObject
{
    public string id;
    public string displayName;
    public ItemRarity rarity;
    [Tooltip("비워 두면 도감에 '?'로 보인다.")]
    public Sprite icon;
    [Tooltip("쿨타임 중일 때의 그림(선택). 예: 제압복")]
    public Sprite cooldownIcon;
    [Tooltip("이름 아래 작은 글씨로 붙는 분류. 예: 패시브, 1회 사용")]
    public string[] tags = { "패시브" };
    [TextArea(1, 3)] public string flavor;
    [TextArea(2, 6)] public string effect;
    [Tooltip("조합 아이템이면 재료 목록")]
    public ItemData[] recipe = new ItemData[0];
    [Tooltip("추가 안내. 예: 이벤트방 조합 불가")]
    public string note;

    public static string RarityName(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Rare => "레어",
        ItemRarity.Epic => "에픽",
        ItemRarity.Legendary => "레전더리",
        _ => "커먼",
    };

    // 파란 CRT 화면 위에서 잘 보이는 등급 색
    public static Color RarityColor(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Rare => new Color(.45f, .9f, 1f),
        ItemRarity.Epic => new Color(.86f, .6f, 1f),
        ItemRarity.Legendary => new Color(1f, .84f, .3f),
        _ => new Color(.86f, .89f, .96f),
    };
}
