using System;
using UnityEngine;

// 캐릭터 선택창에 표시되는 대원 정의. 현재 수치는 표시용이며 전투 시스템에서는 아직 사용하지 않는다.
// 방어력 = 받는 피해 감소 %. 방어력 20이면 받는 피해 × 0.8 (최대 90%)
public static class CharacterDefense
{
    public static float DamageFactor(int defense) => 1f - Mathf.Clamp(defense, 0, 90) / 100f;
    public static int ReductionPercent(int defense) => Mathf.Clamp(defense, 0, 90);
}

[CreateAssetMenu(menuName = "Game/Character Data", fileName = "Character")]
public class CharacterData : ScriptableObject
{
    public string id;
    [Tooltip("캐릭터 관리 창(SUBJECT ARCHIVE)에 표시되는 분류 번호. 예: K-204")]
    public string code;
    public string displayName;
    public string role;
    [TextArea(2, 3)] public string description;
    [Tooltip("캐릭터 상세창에서 이름을 누르면 뜨는 설정 기록. <color> 태그를 쓸 수 있다.")]
    [TextArea(6, 30)] public string profile;
    [Tooltip("비워 두면 선택창에 이름이 대신 표시된다.")]
    public Sprite portrait;
    [Tooltip("대기 애니메이션 프레임(순서대로 재생). 비어 있으면 portrait만 보여 준다.")]
    public Sprite[] idleFrames = new Sprite[0];
    [Min(1)] public float idleFps = 6;
    [Min(1)] public int maxHp = 100;
    [Min(0)] public int attack = 10;
    [Min(0)] public int defense = 10;
    [Tooltip("꺼 두면 CharacterUnlocks.Unlock()으로 해금하기 전까지 관리 창에서 LOCKED로 표시된다.")]
    public bool unlockedByDefault = true;

    [Tooltip("캐릭터 상세창에 보이는 고유 카드 4장. 아직 비어 있으면 빈 카드 틀로 보인다.")]
    public UniqueCard[] uniqueCards = new UniqueCard[UniqueCardCount];
    public const int UniqueCardCount = 4;

    [Serializable]
    public class UniqueCard
    {
        public string cardName;
        [TextArea(2, 4)] public string description;
        public Sprite art;
        public bool IsEmpty => string.IsNullOrEmpty(cardName) && art == null;
    }
}
