using UnityEngine;

namespace BattleSystem
{
    [CreateAssetMenu(
        fileName = "NewCharacter",
        menuName = "Battle/Character Data")]
    public class CharacterData : ScriptableObject
    {
        [Header("표시 이름")]
        public string displayName = "새 캐릭터";

        [Header("역할 / 컨셉")]
        public string role = "공격형";

        [Header("최대 체력")]
        [Min(1)]
        public int maxHealth = 100;

        [Header("전투 스프라이트")]
        public Sprite battleSprite;

        [Header("정보창용 초상화")]
        public Sprite portraitSprite;

        [Header("대기 / 피격 연속 그림")]
        public SpriteMotion idleMotion = new SpriteMotion();
        public SpriteMotion hitMotion = new SpriteMotion();

        [Header("연속 그림의 발 위치 / 캐릭터 크기")]
        [Tooltip("원본 PNG의 왼쪽 위를 0,0으로 보는 발 위치 비율")]
        public Vector2 poseAnchor = new Vector2(0.5f, 0.85f);
        [Range(0.1f, 1f)] public float idleHeightFraction = 0.7f;
        [Range(0.4f, 2.5f)] public float displayBodyScale = 0.88f;
        public Vector2 battlePositionOffset;
        [Min(0f)] public float hudLift;

        [Header("스킬 4개")]
        [Tooltip("1단계 카드")]
        public SkillData skill1;
        [Tooltip("2단계 카드")]
        public SkillData skill2;
        [Tooltip("3단계 카드")]
        public SkillData skill3;
        [Tooltip("궁극기")]
        public SkillData ultimateSkill;

        [Tooltip("적의 스킬이 준비되기 전까지 등장만 하고 턴에서 행동하지 않습니다.")]
        public bool enemyActionsDisabled;

        [Header("보스 (아이템 상태이상 무효, 딜 증가)")]
        public bool isBoss;

        [Header("용 보스 전용 역린 반격")]
        public SkillData dragonPlumArrow;

        [Header("적 전용 회복 행동 (선택 사항)")]
        public SkillData enemyHealSkill;
        [Range(0f, 1f)] public float enemyHealHealthFraction = 0.4f;
        [Min(0)] public int enemyHealMaxUses = 0;

        // 1~3은 일반 카드, 4는 궁극기입니다.
        public SkillData GetSkill(int rank)
        {
            switch (rank)
            {
                case 1: return skill1;
                case 2: return skill2;
                case 3: return skill3;
                case 4: return ultimateSkill;
                default: return null;
            }
        }
    }
}
