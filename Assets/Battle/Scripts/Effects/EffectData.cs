using System;
using UnityEngine;

namespace BattleSystem
{
    [Serializable]
    public class EffectData
    {
        [Header("효과 종류")]
        public EffectType type = EffectType.Damage;

        [Header("효과 대상")]
        public EffectTarget target = EffectTarget.SkillTargets;

        [Header("효과 수치")]
        [Min(0)]
        public int amount = 10;

        [Header("지속 턴 수")]
        [Min(1)]
        [Tooltip("공격력 증가/감소, 기절 및 지속 데미지에 사용합니다.")]
        public int durationTurns = 1;

        // 직접 인스펙터에서 넣을 때 사용할 기본 생성자입니다.
        public EffectData() { }

        // 자동 생성 도구가 샘플 효과를 만들 때 사용합니다.
        public EffectData(
            EffectType type,
            int amount,
            EffectTarget target = EffectTarget.SkillTargets,
            int durationTurns = 1)
        {
            this.type = type;
            this.amount = Mathf.Max(0, amount);
            this.target = target;
            this.durationTurns = Mathf.Max(1, durationTurns);
        }

        public string GetDescription()
        {
            int value = Mathf.Max(0, amount);
            int turns = Mathf.Max(1, durationTurns);
            string description;

            switch (type)
            {
                case EffectType.Damage:
                    description = $"데미지 {value}";
                    break;
                case EffectType.Heal:
                    description = $"체력 {value} 회복";
                    break;
                case EffectType.Shield:
                    description = $"방어막 {value} 부여";
                    break;
                case EffectType.AttackUp:
                    description = turns == int.MaxValue ? $"공격력 {value}% 증가 (전투 종료까지)" : $"공격력 {value}% 증가 ({turns}턴)";
                    break;
                case EffectType.AttackDown:
                    description = $"공격력 {value}% 감소 ({turns}턴)";
                    break;
                case EffectType.DamageOverTime:
                    description = $"매 턴 데미지 {value} ({turns}턴)";
                    break;
                case EffectType.Stun:
                    description = $"기절: 행동 불가 ({turns}턴)";
                    break;
                case EffectType.LifeSteal:
                    return $"자기 자신: 가한 피해의 {value}%만큼 체력 회복";
                case EffectType.Taunt:
                    description = $"도발: 적이 우선 노림 ({turns}턴)";
                    break;
                default:
                    description = "알 수 없는 효과";
                    break;
            }

            switch (target)
            {
                case EffectTarget.Caster:
                    return "자기 자신: " + description;
                case EffectTarget.AllAllies:
                    return "아군 전체: " + description;
                case EffectTarget.AllEnemies:
                    return "적 전체: " + description;
                default:
                    return description;
            }
        }
    }
}
