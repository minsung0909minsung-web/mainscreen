using UnityEngine;

namespace BattleSystem
{
    public enum SkillTarget
    {
        [InspectorName("적 1명")] SingleEnemy,
        [InspectorName("적 전체")] AllEnemies,
        [InspectorName("아군 1명")] SingleAlly,
        [InspectorName("아군 전체")] AllAllies,
        [InspectorName("자기 자신")] Self
    }

    public enum EffectType
    {
        [InspectorName("데미지")] Damage,
        [InspectorName("회복")] Heal,
        [InspectorName("방어막")] Shield,
        [InspectorName("공격력 증가")] AttackUp,
        [InspectorName("공격력 감소")] AttackDown,
        [InspectorName("지속 데미지")] DamageOverTime,
        [InspectorName("기절")] Stun,
        [InspectorName("피해량 비례 체력 회복")] LifeSteal,
        [InspectorName("도발")] Taunt
    }

    public enum EffectTarget
    {
        [InspectorName("스킬의 대상")] SkillTargets,
        [InspectorName("사용자 자신")] Caster,
        [InspectorName("아군 전체")] AllAllies,
        [InspectorName("적 전체")] AllEnemies
    }
}
