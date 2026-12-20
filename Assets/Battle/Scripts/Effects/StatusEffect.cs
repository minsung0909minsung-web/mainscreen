namespace BattleSystem
{
    // 지속되는 효과는 원본 SkillData를 변경하지 않고 따로 기록합니다.
    public sealed class StatusEffect
    {
        public EffectType Type { get; }
        public int Amount { get; }
        public int RemainingTurns { get; internal set; }
        public CharacterUnit Source { get; }
        public bool AllowGaugeGain { get; }

        public string Description
        {
            get
            {
                switch (Type)
                {
                    case EffectType.AttackUp: return "공격력 " + Amount + "% 증가";
                    case EffectType.AttackDown: return "공격력 " + Amount + "% 감소";
                    case EffectType.DamageOverTime: return "턴 종료 시 지속 피해 " + Amount;
                    case EffectType.Stun: return "기절: 행동 불가";
                    case EffectType.Taunt: return "도발: 적이 이 대원을 노릴 확률이 크게 오름";
                    default: return "상태 효과";
                }
            }
        }

        public StatusEffect(
            EffectType type, int amount, int turns,
            CharacterUnit source, bool allowGaugeGain)
        {
            Type = type;
            Amount = amount;
            RemainingTurns = turns;
            Source = source;
            AllowGaugeGain = allowGaugeGain;
        }
    }
}
