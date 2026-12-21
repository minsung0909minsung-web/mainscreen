using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    public static class EnemyAI
    {
        public static SkillData ChooseSkill(CharacterUnit enemy)
        {
            if (enemy == null || !enemy.IsAlive || enemy.IsStunned) return null;
            CharacterData data = enemy.Data;
            if (!enemy.IsAlly && data.enemyActionsDisabled) return null;
            if (enemy.Dragon != null) return enemy.Dragon.ChooseSkill(enemy);
            if (!enemy.IsAlly && data.enemyHealSkill != null
                && enemy.EnemyHealUsesSpent < Mathf.Max(0, data.enemyHealMaxUses)
                && enemy.CurrentHealth < enemy.MaxHealth
                && enemy.CurrentHealth <= enemy.MaxHealth * Mathf.Clamp01(data.enemyHealHealthFraction))
                return data.enemyHealSkill;

            return data.skill1;
        }

        // 선택만으로 소모하지 않고 실제 회복 스킬이 발동한 뒤 기록합니다.
        public static void RecordSkillUsed(CharacterUnit enemy, SkillData skill)
        {
            if (enemy != null && skill != null) enemy.Dragon?.RecordSkill(enemy.Data, skill);
            if (enemy != null && !enemy.IsAlly && skill != null
                && skill == enemy.Data.enemyHealSkill)
                enemy.RecordEnemyHealUse();
        }

        public static CharacterUnit ChooseTarget(
            CharacterUnit enemy,
            SkillData skill,
            IReadOnlyList<CharacterUnit> allies,
            IReadOnlyList<CharacterUnit> enemies)
        {
            if (skill == null)
                return null;
            if (enemy.Dragon != null && skill == enemy.Data.dragonPlumArrow)
                return RandomLiving(allies);

            switch (skill.target)
            {
                case SkillTarget.SingleEnemy:
                    return Taunted(enemy.IsAlly ? enemies : allies) ?? RandomLiving(enemy.IsAlly ? enemies : allies);
                case SkillTarget.SingleAlly:
                    return RandomLiving(enemy.IsAlly ? allies : enemies);
                case SkillTarget.Self:
                    return enemy;
                default:
                    return null;
            }
        }

        // 도발: 도발 중인 대상이 있으면 80% 확률로 그 대상을 노린다
        public const float TauntChance = 0.8f;
        private static CharacterUnit Taunted(IReadOnlyList<CharacterUnit> units)
        {
            var taunting = new List<CharacterUnit>();
            foreach (var unit in units)
                if (unit.IsAlive)
                    foreach (var status in unit.Statuses)
                        if (status.Type == EffectType.Taunt && status.RemainingTurns > 0) { taunting.Add(unit); break; }
            if (taunting.Count == 0 || Random.value >= TauntChance) return null;
            return taunting[Random.Range(0, taunting.Count)];
        }

        private static CharacterUnit RandomLiving(IReadOnlyList<CharacterUnit> units)
        {
            var living = new List<CharacterUnit>();

            foreach (var unit in units)
                if (unit.IsAlive)
                    living.Add(unit);

            return living.Count == 0
                ? null : living[Random.Range(0, living.Count)];
        }
    }
}
