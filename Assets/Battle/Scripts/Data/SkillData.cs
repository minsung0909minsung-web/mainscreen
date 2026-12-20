using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BattleSystem
{
    [CreateAssetMenu(
        fileName = "NewSkill",
        menuName = "Battle/Skill Data")]
    public class SkillData : ScriptableObject
    {
        [Header("스킬 이름")]
        public string displayName = "새 스킬";

        [Header("카드 그림")]
        public Sprite cardSprite;

        [Header("추가 설명 (선택 사항)")]
        [TextArea(2, 4)]
        public string description = "";

        [Header("기본 대상")]
        public SkillTarget target = SkillTarget.SingleEnemy;

        [Header("전투 애니메이션 (비워도 됩니다)")]
        public SpriteMotion bodyMotion = new SpriteMotion();
        public SpriteMotion castEffect = new SpriteMotion();
        public SpriteMotion impactEffect = new SpriteMotion();
        [Range(0f, 1f)] public float impactFraction = 0.55f;
        [Tooltip("원본 타격 프레임 번호(1부터 시작). 0이면 기존 타격 비율을 사용합니다. 포탈/투사체 스킬에는 적용하지 않습니다.")]
        [Min(0)] public int exactImpactFrame;
        [Tooltip("시전 모션의 원본 프레임 번호(1부터 시작). 이때 대상 이펙트가 나타납니다. 0은 기존 타격 비율을 사용합니다.")]
        [Min(0)] public int effectStartFrame;
        [Tooltip("대상 이펙트의 실제 타격/효과 발생 프레임 번호(1부터 시작). 0이면 기존 타격 순간에 이펙트를 시작합니다.")]
        [Min(0)] public int impactEffectHitFrame;
        [Tooltip("투사체가 손/무기에서 나오는 원본 프레임 번호(1부터 시작). 0은 기존 타격 비율을 사용합니다.")]
        [Min(0)] public int projectileLaunchFrame;
        [Min(20f)] public float effectSize = 300f;
        public Sprite projectileSprite;
        [Tooltip("투사체를 대상의 머리 위에서 수직으로 떨어뜨립니다.")]
        public bool projectileFromAbove;
        [Min(0.05f)] public float projectileSeconds = 0.35f;
        [Min(20f)] public float projectileSize = 180f;

        [Header("대상에게 이동한 뒤 공격 (선택 사항)")]
        public bool moveToTarget;
        [Min(0.05f)] public float moveSeconds = 0.30f;
        [Min(20f)] public float stopDistance = 140f;

        [Header("포탈 순간이동 (원본 프레임 번호, 1부터 시작)")]
        public bool teleportOnFrames;
        [Min(1)] public int teleportDepartureFrame = 14;
        [Min(1)] public int teleportImpactFrame = 24;
        [Min(1)] public int teleportReturnFrame = 28;

        public bool HasPortalTimeline => teleportOnFrames && bodyMotion != null && bodyMotion.HasFrames
            && teleportDepartureFrame >= 1 && teleportImpactFrame > teleportDepartureFrame
            && teleportReturnFrame > teleportImpactFrame && teleportReturnFrame <= bodyMotion.frames.Length;

        public bool HasExactImpactFrame => !HasPortalTimeline && projectileSprite == null &&
            bodyMotion != null && bodyMotion.HasFrames &&
            exactImpactFrame >= 1 && exactImpactFrame <= bodyMotion.frames.Length;

        public float BodyDuration => bodyMotion == null ? 0f : bodyMotion.Duration;
        public float CastDuration => castEffect == null ? 0f : castEffect.Duration;
        public float ImpactDuration => impactEffect == null ? 0f : impactEffect.Duration;
        public float WindupDuration => Mathf.Max(BodyDuration, CastDuration);

        [Header("효과 목록")]
        public List<EffectData> effects = new List<EffectData>();

        [Header("효과음 (스킬이 발동할 때)")]
        public AudioClip sound;
        [Range(0f, 1f)] public float soundVolume = 0.8f;
        [Tooltip("대상 이펙트가 시작되는 순간에 재생할 추가 효과음")]
        public AudioClip effectStartSound;

        public bool RequiresTargetSelection
        {
            get
            {
                return target == SkillTarget.SingleEnemy
                    || target == SkillTarget.SingleAlly;
            }
        }

        public string GetTargetDescription()
        {
            switch (target)
            {
                case SkillTarget.SingleEnemy: return "적 1명";
                case SkillTarget.AllEnemies: return "적 전체";
                case SkillTarget.SingleAlly: return "아군 1명";
                case SkillTarget.AllAllies: return "아군 전체";
                case SkillTarget.Self: return "자기 자신";
                default: return "대상 없음";
            }
        }

        public string GetTooltipText()
        {
            StringBuilder builder = new StringBuilder();

            builder.AppendLine(displayName);
            builder.AppendLine("대상: " + GetTargetDescription());

            if (!string.IsNullOrWhiteSpace(description))
                builder.AppendLine(description);

            if (effects != null)
            {
                foreach (EffectData effect in effects)
                {
                    if (effect != null)
                        builder.AppendLine("• " + effect.GetDescription());
                }
            }

            return builder.ToString().TrimEnd();
        }
    }
}
