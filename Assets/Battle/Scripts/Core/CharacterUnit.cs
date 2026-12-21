using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    public readonly struct DamageResult
    {
        public int HealthLost { get; }
        public int ShieldLost { get; }

        public DamageResult(int healthLost, int shieldLost)
        {
            HealthLost = healthLost;
            ShieldLost = shieldLost;
        }
    }

    // 설정 파일(CharacterData)과 실제 전투 중 체력을 분리합니다.
    public sealed class CharacterUnit
    {
        private readonly List<StatusEffect> statuses = new List<StatusEffect>();
        private readonly float baseAttackMultiplier;

        public CharacterData Data { get; }
        public bool IsAlly { get; }
        public int Position { get; }
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }
        public int Shield { get; private set; }
        public int EnemyHealUsesSpent { get; private set; }
        public DragonBattleState Dragon { get; }
        internal void RecordEnemyHealUse() => EnemyHealUsesSpent++;
        public bool IsAlive => CurrentHealth > 0;
        public bool IsBoss => Data != null && Data.isBoss;
        public bool IsStunned => statuses.Exists(status => status.Type == EffectType.Stun
            && status.RemainingTurns > 0);
        public string DisplayName => Data.displayName;
        public IReadOnlyList<StatusEffect> Statuses => statuses.AsReadOnly();

        public CharacterUnit(CharacterData data, bool isAlly, int position, int health, float attackMultiplier = 1f)
        {
            Data = data;
            IsAlly = isAlly;
            Position = position;
            baseAttackMultiplier = attackMultiplier;
            MaxHealth = Mathf.Max(1, data.maxHealth);
            CurrentHealth = Mathf.Clamp(health, 0, MaxHealth);
            if (!isAlly && data.dragonPlumArrow != null) Dragon = new DragonBattleState();
        }

        public int CalculateAttackDamage(int baseDamage)
        {
            float multiplier = 1f;
            foreach (var status in statuses)
            {
                if (status.Type == EffectType.AttackUp)
                    multiplier += status.Amount / 100f;
                else if (status.Type == EffectType.AttackDown)
                    multiplier -= status.Amount / 100f;
            }

            multiplier *= baseAttackMultiplier;
            if (BattleLoadout.Current != null) multiplier *= BattleLoadout.Current.AttackMultiplier(this); // 맵 아이템·능력치
            return Mathf.Max(0, Mathf.RoundToInt(
                Mathf.Max(0, baseDamage) * Mathf.Max(0f, multiplier)));
        }

        internal DamageResult TakeDamage(int amount)
        {
            if (!IsAlive)
                return new DamageResult(0, 0);

            int damage = Mathf.Max(0, amount);
            int shieldLoss = Mathf.Min(Shield, damage);
            Shield -= shieldLoss;
            int healthLoss = Mathf.Min(CurrentHealth, damage - shieldLoss);
            CurrentHealth -= healthLoss;
            Dragon?.ReceiveDamage(healthLoss);

            if (!IsAlive)
            {
                Shield = 0;
                statuses.Clear();
            }

            return new DamageResult(healthLoss, shieldLoss);
        }

        internal int Heal(int amount)
        {
            if (!IsAlive)
                return 0;

            if (IsAlly && BattleLoadout.Current != null) amount = BattleLoadout.Current.HealBonus(amount); // 검은 안대
            int restored = Mathf.Min(MaxHealth - CurrentHealth, Mathf.Max(0, amount));
            CurrentHealth += restored;
            return restored;
        }

        // ---- 맵 보정치(BattleLoadout)용 ----
        internal void ScaleMaxHealth(float multiplier)
        {
            int newMax = Mathf.Max(1, Mathf.RoundToInt(Data.maxHealth * Mathf.Max(.05f, multiplier)));
            int hp = Mathf.RoundToInt(CurrentHealth * (float)newMax / MaxHealth);
            MaxHealth = newMax;
            CurrentHealth = Mathf.Clamp(hp, IsAlive ? 1 : 0, MaxHealth);
        }

        internal void RestoreBaseMaxHealth()
        {
            int baseMax = Mathf.Max(1, Data.maxHealth);
            if (MaxHealth == baseMax) return;
            bool alive = IsAlive;
            int hp = Mathf.RoundToInt(CurrentHealth * (float)baseMax / MaxHealth);
            MaxHealth = baseMax;
            CurrentHealth = Mathf.Clamp(hp, alive ? 1 : 0, MaxHealth);
        }

        internal void Revive(int health)
        {
            CurrentHealth = Mathf.Clamp(health, 1, MaxHealth);
            Shield = 0;
            statuses.Clear();
        }

        internal void RemoveNegativeStatuses()
        {
            statuses.RemoveAll(s => s.Type == EffectType.AttackDown || s.Type == EffectType.DamageOverTime || s.Type == EffectType.Stun);
        }

        internal int AddShield(int amount)
        {
            if (!IsAlive)
                return 0;

            int added = Mathf.Min(int.MaxValue - Shield, Mathf.Max(0, amount));
            Shield += added;
            return added;
        }

        internal void AddStatus(StatusEffect status)
        {
            if (IsAlive && status != null)
                statuses.Add(status);
        }

        internal StatusEffect[] CopyStatuses()
        {
            return statuses.ToArray();
        }

        internal void RemoveExpiredStatuses()
        {
            statuses.RemoveAll(status => status.RemainingTurns <= 0);
        }
    }
}
