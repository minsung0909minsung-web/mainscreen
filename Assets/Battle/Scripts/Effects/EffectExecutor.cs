using System;
using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    // 실제 체력과 방어막을 변경하는 효과 처리 담당입니다.
    public sealed class EffectExecutor
    {
        private readonly IReadOnlyList<CharacterUnit> allies;
        private readonly IReadOnlyList<CharacterUnit> enemies;
        private readonly UltimateGauge gauge;
        private readonly Action<CombatFeedback> feedback;

        public EffectExecutor(
            IReadOnlyList<CharacterUnit> allies,
            IReadOnlyList<CharacterUnit> enemies,
            UltimateGauge gauge,
            Action<CombatFeedback> feedback)
        {
            this.allies = allies;
            this.enemies = enemies;
            this.gauge = gauge;
            this.feedback = feedback;
        }

        public void Execute(
            CharacterUnit caster, SkillData skill,
            CharacterUnit selectedTarget, bool allowGaugeGain)
        {
            if (caster == null || !caster.IsAlive || skill == null || skill.effects == null)
                return;

            // 대상은 스킬 발동 때 한 번 확정합니다.
            // 첫 효과에서 대상이 쓰러져도 남은 효과를 다른 적에게 넘기지 않습니다.
            var primaryTargets = ResolveSkillTargets(caster, skill.target, selectedTarget);
            int damageDealt = 0;
            var lifeStealEffects = new List<EffectData>();

            foreach (var effect in skill.effects)
            {
                if (effect == null || !caster.IsAlive)
                    continue;

                if (effect.type == EffectType.LifeSteal)
                {
                    lifeStealEffects.Add(effect);
                    continue;
                }

                List<CharacterUnit> targets;

                switch (effect.target)
                {
                    case EffectTarget.Caster:
                        targets = LivingSingle(caster);
                        break;
                    case EffectTarget.AllAllies:
                        targets = LivingMembers(OwnTeam(caster));
                        break;
                    case EffectTarget.AllEnemies:
                        targets = LivingMembers(OpponentTeam(caster));
                        break;
                    default:
                        targets = primaryTargets;
                        break;
                }

                foreach (var target in targets)
                    if (target.IsAlive)
                    {
                        int actualDamage = ApplyEffect(caster, target, effect, allowGaugeGain);
                        if (target.IsAlly != caster.IsAlly) damageDealt += actualDamage;
                    }
            }

            // 실제 가한 피해를 모두 계산한 뒤 흡혈합니다. 초과 피해는 포함하지 않습니다.
            foreach (var effect in lifeStealEffects)
                if (caster.IsAlive)
                {
                    int heal = Mathf.FloorToInt(damageDealt * (Mathf.Max(0, effect.amount) / 100f));
                    Report(caster, FeedbackKind.Heal, caster.Heal(heal));
                }

            // 적응성 회로: 아군 공격을 한 턴에 한 번, 확률로 다시 발동
            var loadout = BattleLoadout.Current;
            if (loadout != null && caster.IsAlly && caster.IsAlive && damageDealt > 0 && loadout.UseRepeat())
                Execute(caster, skill, selectedTarget, allowGaugeGain);
        }

        // 공격자와 효과를 실제로 받는 모든 캐릭터를 한 번만 표시합니다.
        // 광역 버프, 방어막, 흡혈처럼 부가 효과가 적용되는 캐릭터도 포함합니다.
        public CharacterUnit[] GetInteractionTargets(CharacterUnit caster, SkillData skill,
            IReadOnlyList<CharacterUnit> primaryTargets)
        {
            var participants = new List<CharacterUnit>();
            if (caster == null || !caster.IsAlive || skill == null)
                return participants.ToArray();
            participants.Add(caster);
            if (skill.effects == null) return participants.ToArray();
            foreach (var effect in skill.effects)
            {
                if (effect == null) continue;
                IReadOnlyList<CharacterUnit> targets;
                if (effect.type == EffectType.LifeSteal || effect.target == EffectTarget.Caster)
                    targets = LivingSingle(caster);
                else if (effect.target == EffectTarget.AllAllies)
                    targets = OwnTeam(caster);
                else if (effect.target == EffectTarget.AllEnemies)
                    targets = OpponentTeam(caster);
                else targets = primaryTargets;
                if (targets == null) continue;
                foreach (var unit in targets)
                    if (unit != null && unit.IsAlive && !participants.Contains(unit))
                        participants.Add(unit);
            }
            return participants.ToArray();
        }

        public CharacterUnit[] GetAttackTargets(CharacterUnit caster, SkillData skill,
            IReadOnlyList<CharacterUnit> primaryTargets)
        {
            var attacked = new List<CharacterUnit>();
            if (caster == null || skill == null || skill.effects == null)
                return attacked.ToArray();
            foreach (var effect in skill.effects)
            {
                if (effect == null || (effect.type != EffectType.Damage &&
                    effect.type != EffectType.AttackDown && effect.type != EffectType.Stun &&
                    effect.type != EffectType.DamageOverTime)) continue;
                IReadOnlyList<CharacterUnit> targets = effect.target == EffectTarget.AllEnemies ? OpponentTeam(caster) :
                    effect.target == EffectTarget.SkillTargets ? primaryTargets : null;
                if (targets == null) continue;
                foreach (var unit in targets)
                    if (unit != null && unit.IsAlly != caster.IsAlly && unit.IsAlive && !attacked.Contains(unit))
                        attacked.Add(unit);
            }
            return attacked.ToArray();
        }

        private int ApplyEffect(
            CharacterUnit caster, CharacterUnit target,
            EffectData effect, bool allowGaugeGain)
        {
            int amount = Mathf.Max(0, effect.amount);
            int turns = Mathf.Max(1, effect.durationTurns);

            switch (effect.type)
            {
                case EffectType.Damage:
                    int damage = caster.CalculateAttackDamage(amount);
                    if (caster.IsAlly && BattleLoadout.Current != null && BattleLoadout.Current.RollCrit())
                        damage = Mathf.RoundToInt(damage * BattleLoadout.CritMultiplier); // 찢어진 안대
                    return DealDamage(caster, target, damage, allowGaugeGain, false);

                case EffectType.Heal:
                    Report(target, FeedbackKind.Heal, target.Heal(amount));
                    break;

                case EffectType.Shield:
                    Report(target, FeedbackKind.Shield, target.AddShield(amount));
                    break;

                case EffectType.AttackUp:
                case EffectType.AttackDown:
                case EffectType.DamageOverTime:
                case EffectType.Stun:
                case EffectType.Taunt:
                    target.AddStatus(new StatusEffect(
                        effect.type, amount, turns, caster, allowGaugeGain));

                    Report(target,
                        effect.type == EffectType.AttackUp || effect.type == EffectType.Taunt
                            ? FeedbackKind.Buff : FeedbackKind.Debuff,
                        effect.type == EffectType.Stun ? 1 : amount);
                    break;
            }
            return 0;
        }

        private int DealDamage(
            CharacterUnit source, CharacterUnit target,
            int amount, bool allowGaugeGain, bool isDamageOverTime, bool itemProcs = true)
        {
            var loadout = BattleLoadout.Current;
            if (loadout != null && target.IsAlly)
            {
                // 장난감 왕관: 적 공격이 빗나감
                if (!isDamageOverTime && source != null && !source.IsAlly && loadout.RollMiss()) return 0;
                amount = Mathf.RoundToInt(amount * loadout.DamageTaken(target)); // 받는 피해 감소·증가
                if (target.IsAlive && amount >= target.CurrentHealth + target.Shield)
                {
                    int undying = loadout.TryUndying(target, allies);
                    if (undying > 0)
                    {
                        amount = Mathf.Max(0, target.CurrentHealth + target.Shield - 1);
                        if (undying == 1) // 황제펭귄 섬광: 적 전원 한 턴 기절
                            foreach (var enemy in enemies)
                                if (enemy.IsAlive && !enemy.IsBoss) { enemy.AddStatus(new StatusEffect(EffectType.Stun, 1, 1, target, false)); Report(enemy, FeedbackKind.Debuff, 1); }
                    }
                }
            }
            bool wasAlive = target.IsAlive;
            DamageResult result = target.TakeDamage(amount);
            if (loadout != null && target.IsAlly && wasAlive && !target.IsAlive) loadout.OnAllyDied(target, allies);

            if (result.ShieldLost > 0)
                Report(target, FeedbackKind.ShieldAbsorb, result.ShieldLost);

            if (result.HealthLost > 0)
            {
                Report(target,
                    isDamageOverTime ? FeedbackKind.DamageOverTime : FeedbackKind.Damage,
                    result.HealthLost);

            }

            int actualDamage = result.HealthLost + result.ShieldLost;
            if (allowGaugeGain && source != null && source.IsAlly && !target.IsAlly)
                gauge.AddDamage(actualDamage);
            if (loadout != null && itemProcs && !isDamageOverTime && source != null && source.IsAlly && !target.IsAlly && actualDamage > 0)
                ItemProcs(loadout, source, target, actualDamage, allowGaugeGain);
            return actualDamage;
        }

        // 아군 공격이 들어간 뒤의 아이템 효과(추가타는 다시 아이템 효과를 일으키지 않는다)
        private void ItemProcs(BattleLoadout l, CharacterUnit source, CharacterUnit target, int dealt, bool gaugeGain)
        {
            int Part(float pct) => Mathf.Max(1, Mathf.RoundToInt(dealt * pct));
            if (l.lifeStealPct > 0 && source.IsAlive) Report(source, FeedbackKind.Heal, source.Heal(Mathf.FloorToInt(dealt * l.lifeStealPct)));
            if (l.bonusDamagePct > 0 && target.IsAlive) DealDamage(source, target, Part(l.bonusDamagePct), gaugeGain, false, false);
            if (l.poisonChance > 0 && target.IsAlive && l.Roll() < l.poisonChance)
            {
                DealDamage(source, target, Part(.3f), gaugeGain, false, false);
                // 독: 일반 몬스터 매 턴 최대 체력 10%, 보스 5%
                if (target.IsAlive) { target.AddStatus(new StatusEffect(EffectType.DamageOverTime, Mathf.Max(1, Mathf.RoundToInt(target.MaxHealth * BattleLoadout.PoisonPct(target))), 3, source, gaugeGain)); Report(target, FeedbackKind.Debuff, 1); }
            }
            if (l.doomBirdChance > 0 && target.IsAlive && l.Roll() < l.doomBirdChance) DealDamage(source, target, Part(.1f), gaugeGain, false, false);
            if (l.kamusariChance > 0 && target.IsAlive && l.Roll() < l.kamusariChance)
            {
                DealDamage(source, target, Part(.5f), gaugeGain, false, false);
                if (target.IsAlive && !target.IsBoss) { target.AddStatus(new StatusEffect(EffectType.DamageOverTime, Mathf.Max(1, Mathf.RoundToInt(target.MaxHealth * .05f)), 3, source, gaugeGain)); Report(target, FeedbackKind.Debuff, 1); }
            }
            if (l.shockwavePct > 0)
                foreach (var enemy in enemies)
                    if (enemy.IsAlive && enemy != target) DealDamage(source, enemy, Part(l.shockwavePct), gaugeGain, false, false);
            if (target.IsAlive && !target.IsBoss && l.UseSuppression()) { target.AddStatus(new StatusEffect(EffectType.Stun, 1, 1, source, false)); Report(target, FeedbackKind.Debuff, 1); }
        }

        // 지속 효과는 영향을 받는 진영의 턴 끝에 처리합니다.
        public void TickEndOfTurn(IReadOnlyList<CharacterUnit> team)
        {
            foreach (var unit in team)
            {
                if (!unit.IsAlive)
                    continue;

                foreach (var status in unit.CopyStatuses())
                {
                    if (!unit.IsAlive)
                        break;

                    if (status.Type == EffectType.DamageOverTime)
                        DealDamage(status.Source, unit, status.Amount, status.AllowGaugeGain, true);

                    // 도발은 아군 턴 끝이 아니라 그 다음 적의 턴이 끝날 때 줄어든다(걸고 나서 적이 한 번은 노리게)
                    if (status.Type == EffectType.Taunt && ReferenceEquals(team, allies)) continue;
                    if (status.RemainingTurns != int.MaxValue) status.RemainingTurns--;
                }

                unit.RemoveExpiredStatuses();
            }
            if (ReferenceEquals(team, allies) && BattleLoadout.Current != null)
            {
                BattleLoadout.Current.OnAllyTurnEnd(allies, Report);
                // 고죠펭귄 허식: 턴마다 1~5 스택, 20을 넘으면 처형
                foreach (var enemy in enemies)
                    if (BattleLoadout.Current.AddHollow(enemy, out int added))
                    {
                        Report(enemy, FeedbackKind.Debuff, added);
                        DealDamage(null, enemy, enemy.CurrentHealth + enemy.Shield, false, true, false);
                    }
                    else if (added > 0) Report(enemy, FeedbackKind.Debuff, added);
            }
            if (ReferenceEquals(team, enemies))
                foreach (var ally in allies)
                {
                    foreach (var status in ally.CopyStatuses())
                        if (status.Type == EffectType.Taunt) status.RemainingTurns--;
                    ally.RemoveExpiredStatuses();
                }
        }

        internal List<CharacterUnit> ResolveSkillTargets(
            CharacterUnit caster, SkillTarget scope, CharacterUnit selected)
        {
            switch (scope)
            {
                case SkillTarget.SingleEnemy:
                    return ChooseSingle(OpponentTeam(caster), selected);

                case SkillTarget.AllEnemies:
                    return LivingMembers(OpponentTeam(caster));

                case SkillTarget.SingleAlly:
                    return ChooseSingle(OwnTeam(caster), selected);

                case SkillTarget.AllAllies:
                    return LivingMembers(OwnTeam(caster));

                case SkillTarget.Self:
                    return LivingSingle(caster);

                default:
                    return new List<CharacterUnit>();
            }
        }

        private List<CharacterUnit> ChooseSingle(
            IReadOnlyList<CharacterUnit> team, CharacterUnit selected)
        {
            if (selected != null && selected.IsAlive)
            {
                foreach (var unit in team)
                    if (unit == selected)
                        return LivingSingle(selected);
            }

            // 앞선 카드가 대상을 쓰러뜨렸다면 같은 진영의 첫 생존자를 선택합니다.
            foreach (var unit in team)
                if (unit.IsAlive)
                    return LivingSingle(unit);

            return new List<CharacterUnit>();
        }

        private IReadOnlyList<CharacterUnit> OwnTeam(CharacterUnit unit)
        {
            return unit.IsAlly ? allies : enemies;
        }

        private IReadOnlyList<CharacterUnit> OpponentTeam(CharacterUnit unit)
        {
            return unit.IsAlly ? enemies : allies;
        }

        private static List<CharacterUnit> LivingMembers(IReadOnlyList<CharacterUnit> team)
        {
            var result = new List<CharacterUnit>();
            foreach (var unit in team)
                if (unit.IsAlive)
                    result.Add(unit);
            return result;
        }

        private static List<CharacterUnit> LivingSingle(CharacterUnit unit)
        {
            var result = new List<CharacterUnit>();
            if (unit != null && unit.IsAlive)
                result.Add(unit);
            return result;
        }

        private void Report(CharacterUnit target, FeedbackKind kind, int amount)
        {
            if (amount > 0)
                feedback?.Invoke(new CombatFeedback(target, kind, amount));
        }
    }
}
