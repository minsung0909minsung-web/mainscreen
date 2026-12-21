using UnityEngine;

namespace BattleSystem
{
    // 역린과 진화의 진행 상태는 매 전투마다 새로 생성합니다.
    public sealed class DragonBattleState
    {
        public const int DamageThreshold = 100;
        public const int ReverseScaleDuration = 2;
        public const int ReverseScaleCooldown = 4;

        public int ScaleTurns { get; private set; }
        public int Cooldown { get; private set; }
        public int AccumulatedDamage { get; private set; }
        public bool ArrowReady { get; private set; }
        public bool Evolved { get; private set; }
        public bool CanCreateScale => Cooldown == 0 && ScaleTurns == 0 && !ArrowReady;

        private bool createdThisTurn;

        internal void BeginTurn()
        {
            createdThisTurn = false;
            if (Cooldown > 0) Cooldown--;
        }

        internal void EndTurn()
        {
            if (!createdThisTurn && ScaleTurns > 0)
            {
                ScaleTurns--; // 역린이 사라져도 쌓인 피해는 남는다(다음 역린 때 이어서 쌓임)
            }
        }

        internal void ReceiveDamage(int healthLost)
        {
            if (ScaleTurns == 0 || ArrowReady) return;
            AccumulatedDamage += healthLost;
            if (AccumulatedDamage >= DamageThreshold) ArrowReady = true;
        }

        internal SkillData ChooseSkill(CharacterUnit dragon)
        {
            var data = dragon.Data;
            if (ArrowReady) return data.dragonPlumArrow;
            if (!Evolved && dragon.CurrentHealth <= dragon.MaxHealth * .5f) return data.ultimateSkill;
            int roll = Random.Range(0, CanCreateScale ? 3 : 2);
            return roll == 0 ? data.skill1 : roll == 1 ? data.skill2 : data.skill3;
        }

        internal void RecordSkill(CharacterData data, SkillData skill)
        {
            if (skill == data.skill3)
            {
                ScaleTurns = ReverseScaleDuration;
                Cooldown = ReverseScaleCooldown;
                createdThisTurn = true;
            }
            else if (skill == data.dragonPlumArrow)
            {
                ScaleTurns = 0;
                AccumulatedDamage = 0;
                ArrowReady = false;
            }
            else if (skill == data.ultimateSkill) Evolved = true;
        }
    }
}
