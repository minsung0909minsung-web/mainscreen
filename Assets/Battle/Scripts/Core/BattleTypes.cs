using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace BattleSystem
{
    public enum BattlePhase
    {
        Waiting, Player, ResolvingPlayer, Enemy,
        ResolvingUltimate, Victory, Defeat
    }

    public enum SelectionMode
    {
        None, CardTarget, UltimateCaster, UltimateTarget
    }

    public enum BattleOutcome { Victory, Defeat }

    public enum FeedbackKind
    {
        Damage, Heal, Shield, ShieldAbsorb, Buff, Debuff, DamageOverTime
    }

    // 맵에서 전투를 요청할 때 보내는 정보입니다.
    [Serializable]
    public sealed class BattleRequest
    {
        // 일반 방은 층 번호만 전달합니다. Enemies는 이벤트/보스전 등 수동 지정용입니다.
        public int Floor = 1;
        public CharacterData[] Enemies;
        public LoadSceneMode LoadMode = LoadSceneMode.Additive;
        public string ReturnSceneName = "";
    }

    // 일반 카드 한 장입니다. 동일한 카드라도 서로 다른 객체입니다.
    public sealed class CardInstance
    {
        public CharacterUnit Owner { get; }
        public int Rank { get; }
        public SkillData Skill => Owner.Data.GetSkill(Rank);

        public CardInstance(CharacterUnit owner, int rank)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            if (rank < 1 || rank > 3)
                throw new ArgumentOutOfRangeException(nameof(rank));
            Rank = rank;
        }
    }

    public sealed class QueuedAction
    {
        public CardInstance Card { get; }
        public CharacterUnit Target { get; }
        public bool IsMove { get; }
        public bool IsUltimate { get; }
        public bool IsPass { get; }
        public bool IsRecord => IsMove || IsUltimate || IsPass;
        /// <summary>환원씨 각성 대원의 카드: 행동 횟수를 쓰지 않았다(취소해도 돌려주지 않는다)</summary>
        public bool Free { get; internal set; }
        public CharacterUnit UltimateCaster { get; }

        public QueuedAction(CardInstance card, CharacterUnit target)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            Target = target;
        }

        private QueuedAction(bool move, bool ultimate, bool pass, CharacterUnit caster)
        {
            IsMove = move; IsUltimate = ultimate; IsPass = pass; UltimateCaster = caster;
        }
        public static QueuedAction MoveRecord() => new QueuedAction(true, false, false, null);
        public static QueuedAction UltimateRecord(CharacterUnit caster) =>
            new QueuedAction(false, true, false, caster);
        public static QueuedAction PassRecord() => new QueuedAction(false, false, true, null);
    }

    public sealed class CombatFeedback
    {
        public CharacterUnit Target { get; }
        public FeedbackKind Kind { get; }
        public int Amount { get; }

        public CombatFeedback(CharacterUnit target, FeedbackKind kind, int amount)
        {
            Target = target;
            Kind = kind;
            Amount = amount;
        }
    }

    public sealed class PartyMemberState
    {
        public CharacterData Data { get; }
        public int CurrentHealth { get; internal set; }
        public bool IsAlive => CurrentHealth > 0;

        internal PartyMemberState(CharacterData data, int currentHealth)
        {
            Data = data;
            CurrentHealth = currentHealth;
        }
    }

    // 결과를 전달할 때 파티 정보를 복사해서 보관합니다.
    public sealed class BattleResult
    {
        public BattleOutcome Outcome { get; }
        public bool IsVictory => Outcome == BattleOutcome.Victory;
        public IReadOnlyList<PartyMemberState> Party { get; }
        public int TurnCount { get; }
        public int Floor { get; }

        internal BattleResult(
            BattleOutcome outcome,
            IReadOnlyList<PartyMemberState> party,
            int turnCount, int floor = 1)
        {
            Outcome = outcome;
            TurnCount = turnCount;
            Floor = floor;
            var snapshot = new List<PartyMemberState>();
            foreach (var member in party)
                snapshot.Add(new PartyMemberState(member.Data, member.CurrentHealth));
            Party = snapshot.AsReadOnly();
        }
    }
}
