using UnityEngine;

// 캐릭터 선택창에 표시되는 대원 정의. 현재 수치는 표시용이며 전투 시스템에서는 아직 사용하지 않는다.
[CreateAssetMenu(menuName = "Game/Character Data", fileName = "Character")]
public class CharacterData : ScriptableObject
{
    public string id;
    public string displayName;
    public string role;
    [TextArea(2, 3)] public string description;
    [Tooltip("비워 두면 선택창에 이름이 대신 표시된다.")]
    public Sprite portrait;
    [Min(1)] public int maxHp = 100;
    [Min(0)] public int attack = 10;
    [Min(0)] public int defense = 10;
}
