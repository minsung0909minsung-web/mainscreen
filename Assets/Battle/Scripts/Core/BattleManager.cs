using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    // 화면, 입력, 전투 규칙 사이를 연결하는 중심 스크립트입니다.
    [DefaultExecutionOrder(-100)]
    public sealed class BattleManager : MonoBehaviour
    {
        [Header("전투 설정")]
        public BattleSettings settings;
        public bool autoStart = true;
        [Range(1, 3)]
        [Tooltip("맵 없이 전투 씬을 단독 실행할 때만 적용할 층입니다.")]
        public int testFloor = 1;

        public int Floor { get; private set; } = 1;

        [Header("체크하면 전투 종료 후 맵으로 복귀")]
        public bool returnToMapOnEnd = false;

        [Header("승리 / 패배 사운드 (비워도 됩니다)")]
        public AudioClip victoryClip;
        public AudioClip defeatClip;
        public AudioSource audioSource;

        [Header("공격 연출 시간")]
        [Min(0f)] public float actionWindup = 0.15f;
        [Min(0f)] public float actionRecovery = 0.35f;
        [Min(0f)] public float betweenActionSeconds = 0.28f;
        [Min(0f)] public float mapReturnDelay = 0.8f;

        private readonly List<CharacterUnit> allies = new List<CharacterUnit>();
        private readonly List<CharacterUnit> enemies = new List<CharacterUnit>();

        [Header("피격 연출")]
        [Range(0f, 0.25f)] public float hitStopSeconds = 0.085f;
        private float impactPauseRemaining;
        private float hitMotionRecovery;
        private bool resolvingSkillHit;
        public float PresentationDeltaTime => IsPaused || impactPauseRemaining > 0f
            ? 0f : Time.deltaTime;

        // 맵 씬과 카메라에는 영향을 주지 않는 전투 전용 히트스톱입니다.
        private void Update()
        {
            if (!IsPaused && impactPauseRemaining > 0f)
                impactPauseRemaining = Mathf.Max(0f, impactPauseRemaining - Time.unscaledDeltaTime);
        }

        private void ReceiveFeedback(CombatFeedback feedback)
        {
            if (feedback.Kind == FeedbackKind.Damage ||
                feedback.Kind == FeedbackKind.ShieldAbsorb ||
                feedback.Kind == FeedbackKind.DamageOverTime)
            {
                impactPauseRemaining = Mathf.Max(impactPauseRemaining, hitStopSeconds);
                if (resolvingSkillHit && feedback.Target != null)
                {
                    var hit = feedback.Target.Data.hitMotion;
                    hitMotionRecovery = Mathf.Max(hitMotionRecovery,
                        hit != null && hit.HasFrames ? Mathf.Max(0.20f, hit.Duration) : 0.20f);
                }
            }
            FeedbackProduced?.Invoke(feedback);
        }

        private IEnumerator WaitForImpactPause()
        {
            while (impactPauseRemaining > 0f || IsPaused) yield return null;
        }

        private EffectExecutor executor;
        private TurnPlan turnPlan;
        private bool hasStarted;
        private bool returnOperationStarted;
        private bool ownsLaunch;
        private CharacterData[] requestedEnemies;

        public IReadOnlyList<CharacterUnit> Allies => allies.AsReadOnly();
        public IReadOnlyList<CharacterUnit> Enemies => enemies.AsReadOnly();
        public HandManager Hand { get; private set; }
        public TurnManager Turns { get; private set; }
        public UltimateGauge Gauge { get; private set; }

        public BattlePhase Phase { get; private set; } = BattlePhase.Waiting;
        public SelectionMode Selection { get; private set; } = SelectionMode.None;
        public CardInstance SelectedCard { get; private set; }
        public CharacterUnit SelectedUltimateCaster { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsReturningToMap { get; private set; }
        public BattleResult Result { get; private set; }
        public string Message { get; private set; } = "전투 준비 중";

        public bool CanInteract => Phase == BattlePhase.Player && !IsPaused;
        public bool HasEnded => Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat;
        public bool CanEndTurn => CanInteract && Turns != null && Turns.CanEndTurn;
        public bool CanUseUltimate
        {
            get
            {
                if (!CanInteract || Turns == null || Gauge == null
                    || Turns.ActionsRemaining <= 0 || !Turns.HasFreeSlot || !Gauge.IsReady)
                    return false;

                foreach (var ally in allies)
                    if (ally.IsAlive && !ally.IsStunned && ally.Data.ultimateSkill != null)
                        return true;

                return false;
            }
        }

        public bool NeedsPartySelection { get; private set; }
        public event Action StateChanged;
        public event Action<CharacterUnit, SkillData> SkillAnimationStarted;
        // 시전자, 모든 효과 대상, 공격 표시 대상은 서로 별도로 전달합니다.
        public event Action<CharacterUnit, CharacterUnit[], CharacterUnit[]> ActionInteractionChanged;
        public event Action<CharacterUnit, SkillData, int> ExactSkillFrameChanged;
        public event Action<CharacterUnit> ExactSkillAnimationEnded;
        public event Action<CharacterUnit, CharacterUnit, SkillData> PortalTeleported;
        public event Action<CharacterUnit, SkillData, int> PortalFrameChanged;
        public event Action<CharacterUnit> PortalAnimationEnded;
        public event Action<CharacterUnit, CharacterUnit, SkillData> SkillTravelStarted;
        public event Action<CharacterUnit, SkillData> SkillTravelReturned;
        public event Action<CharacterUnit, CharacterUnit, SkillData> SkillTravelArrived;
        public event Action<CharacterUnit> SkillTravelCompleted;
        public event Action<CharacterUnit, SkillData, CharacterUnit[], SkillTimeline, float> SkillTimelineUpdated;
        public event Action SkillTimelineEnded;
        public event Action<CharacterUnit, SkillData, CharacterUnit[]> ProjectileLaunched;
        public event Action<CharacterUnit, SkillData, CharacterUnit[]> SkillImpact;
        public event Action<CharacterUnit> ActionStarted;
        public event Action<CombatFeedback> FeedbackProduced;

        private void Awake()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
        }

        private void Start()
        {
            var launch = BattleSession.ActiveLaunch;
            ownsLaunch = launch != null &&
                gameObject.scene.path == BattleLauncher.ScenePath;
            requestedEnemies = ownsLaunch ? launch.Request.Enemies : null;
            Floor = ownsLaunch ? launch.Request.Floor : Mathf.Clamp(testFloor, 1, 3);

            if (autoStart || ownsLaunch)
            {
                // 맵에서 호출했다면 지정한 파티를 이용하고, 단독 시연에서만 선택창을 표시합니다.
                if (!ownsLaunch && settings != null && settings.availableParty != null
                    && settings.availableParty.Length > BattleSettings.PartySize
                    && BattleSession.Party.Count == 0)
                {
                    NeedsPartySelection = true;
                    Message = "출전할 아군 3명을 선택해 주세요.";
                    Notify();
                }
                else StartTestBattle();
            }
        }

        public void StartTestBattle()
        {
            if (hasStarted || NeedsPartySelection || Phase != BattlePhase.Waiting)
                return;

            BeginBattle(false, requestedEnemies);
        }

        public bool ChooseParty(CharacterData[] selected)
        {
            if (!NeedsPartySelection || settings == null || selected == null ||
                selected.Length != BattleSettings.PartySize) return false;
            var seen = new HashSet<CharacterData>();
            foreach (CharacterData data in selected)
                if (data == null || Array.IndexOf(settings.availableParty, data) < 0
                    || !seen.Add(data)) return false;
            if (!BattleSession.InitializeParty(selected))
                return false;
            NeedsPartySelection = false;
            StartTestBattle();
            return true;
        }

        private void BeginBattle(bool healParty, CharacterData[] specifiedEnemies)
        {
            if (settings == null)
            {
                FailSetup("BattleSettings가 연결되어 있지 않습니다.");
                return;
            }

            if (!BattleSession.EnsureParty(settings.defaultParty))
            {
                FailSetup("출전 아군 데이터와 스킬을 확인해 주세요.");
                return;
            }

            if (!TryCreateEnemyList(specifiedEnemies, out var enemyData))
                return;

            StopAllCoroutines();
            if (audioSource != null)
                audioSource.Stop();

            impactPauseRemaining = 0f;
            IsPaused = false;
            Time.timeScale = 1f;
            IsReturningToMap = false;
            returnOperationStarted = false;
            Result = null;
            ClearSelection();

            if (healParty)
                BattleSession.HealPartyFully();

            allies.Clear();
            enemies.Clear();

            for (int i = 0; i < BattleSession.Party.Count; i++)
            {
                var state = BattleSession.Party[i];
                allies.Add(new CharacterUnit(state.Data, true, i, state.CurrentHealth));
            }

            // 일반 몬스터는 층마다 체력·공격이 강해지고, 보스는 체력은 그대로·공격은 층 배율 × 딜 증가
            float normalMultiplier = settings.NormalEnemyMultiplier(BattleLoadout.ShownFloor(Floor));
            float bossMultiplier = settings.EnemyStatMultiplier(Floor);
            for (int i = 0; i < enemyData.Count; i++)
            {
                var data = enemyData[i];
                float hpMul = data.isBoss ? 1f : normalMultiplier; // 보스 체력은 정해 둔 값 그대로(용 1000)
                float atkMul = data.isBoss ? bossMultiplier * settings.bossDamageMultiplier : normalMultiplier;
                var enemy = new CharacterUnit(data, false, i, data.maxHealth, atkMul);
                enemy.ScaleMaxHealth(hpMul);
                enemies.Add(enemy);
            }

            Hand = new HandManager();
            Turns = new TurnManager(settings.actionPointsPerTurn);
            turnPlan = new TurnPlan(Hand, Turns);
            Gauge = new UltimateGauge(settings.ultimateGaugeMax, settings.ultimateGainPerDamage);
            executor = new EffectExecutor(allies, enemies, Gauge,
                ReceiveFeedback);
            BattleLoadout.Current?.OnBattleStart(allies); // 맵에서 넘어온 아이템·능력치·빈사

            hasStarted = true;
            Phase = BattlePhase.Player;

            if (!CheckOutcome())
                BeginPlayerTurn();
        }

        private bool TryCreateEnemyList(
            CharacterData[] specifiedEnemies, out List<CharacterData> result)
        {
            result = new List<CharacterData>();

            if (specifiedEnemies != null && specifiedEnemies.Length > 0)
            {
                if (!BattleLauncher.ValidateEnemies(specifiedEnemies))
                {
                    FailSetup("적 목록의 캐릭터 또는 스킬 설정을 확인해 주세요.");
                    return false;
                }

                result.AddRange(specifiedEnemies);
                return true;
            }

            if (!settings.TryRollEncounter(Floor, out var rolled, out _))
            {
                FailSetup("층별 몬스터 데이터가 없습니다. Tools > Update Battle Layout을 실행해 주세요.");
                return false;
            }
            result.AddRange(rolled);

            return true;
        }

        private void FailSetup(string reason)
        {
            Message = reason;
            Debug.LogError("[Battle] " + reason);
            Notify();
        }

        private void BeginPlayerTurn()
        {
            Turns.BeginPlayerTurn();
            turnPlan.BeginTurn();
            Hand.Draw(allies, settings.cardsPerTurn);
            Phase = BattlePhase.Player;
            ClearSelection();
            Message = "카드를 선택하거나 순서를 옮겨 주세요.";
            Notify();
        }

        // 카드 클릭: 단일 대상은 선택을 기다리고, 전체 대상은 바로 중앙 칸에 올립니다.
        public bool ClickCard(CardInstance card)
        {
            if (!CanInteract || card == null || !card.Owner.IsAlive || !Hand.Contains(card))
                return false;

            if (card.Owner.IsStunned)
            {
                SetMessage(card.Owner.DisplayName + "은(는) 기절 상태입니다.");
                return false;
            }

            if (Selection == SelectionMode.CardTarget && SelectedCard == card)
            {
                CancelSelection();
                return true;
            }

            if (!CanQueueCard())
            {
                SetMessage("행동횟수 또는 빈 카드 칸이 부족합니다.");
                return false;
            }

            SkillData skill = card.Skill;

            if (skill == null)
                return false;

            ClearSelection();

            if (skill.RequiresTargetSelection)
            {
                SelectedCard = card;
                Selection = SelectionMode.CardTarget;
                SetMessage("대상을 선택해 주세요: " + skill.GetTargetDescription());
                return true;
            }

            return QueueCard(card, null);
        }

        // true이면 전투의 대상 선택으로 처리된 클릭입니다.
        // false이면 UI가 평상시 아군 정보창을 열어도 됩니다.
        public bool ClickCharacter(CharacterUnit unit)
        {
            if (!CanInteract)
                return true;

            if (Selection == SelectionMode.None)
                return false;

            if (unit == null || !unit.IsAlive || !ContainsUnit(unit))
            {
                SetMessage("살아 있는 대상을 선택해 주세요.");
                return true;
            }

            switch (Selection)
            {
                case SelectionMode.CardTarget:
                    if (SelectedCard == null || !Hand.Contains(SelectedCard))
                    {
                        CancelSelection();
                        return true;
                    }

                    if (!IsValidTarget(SelectedCard.Owner, SelectedCard.Skill, unit))
                    {
                        SetMessage("이 스킬의 대상이 아닙니다.");
                        return true;
                    }

                    QueueCard(SelectedCard, unit);
                    return true;

                case SelectionMode.UltimateCaster:
                    if (!unit.IsAlly || unit.IsStunned || unit.Data.ultimateSkill == null)
                    {
                        SetMessage("궁극기를 사용할 아군을 선택해 주세요.");
                        return true;
                    }

                    SelectedUltimateCaster = unit;

                    if (unit.Data.ultimateSkill.RequiresTargetSelection)
                    {
                        Selection = SelectionMode.UltimateTarget;
                        SetMessage("궁극기 대상: " +
                            unit.Data.ultimateSkill.GetTargetDescription());
                    }
                    else
                    {
                        ActivateUltimate(unit, null);
                    }

                    return true;

                case SelectionMode.UltimateTarget:
                    if (SelectedUltimateCaster == null ||
                        !IsValidTarget(SelectedUltimateCaster,
                            SelectedUltimateCaster.Data.ultimateSkill, unit))
                    {
                        SetMessage("올바른 궁극기 대상을 선택해 주세요.");
                        return true;
                    }

                    ActivateUltimate(SelectedUltimateCaster, unit);
                    return true;
            }

            return true;
        }

        public bool IsSelectableCharacter(CharacterUnit unit)
        {
            if (!CanInteract || unit == null || !unit.IsAlive || !ContainsUnit(unit))
                return false;

            switch (Selection)
            {
                case SelectionMode.CardTarget:
                    return SelectedCard != null &&
                        IsValidTarget(SelectedCard.Owner, SelectedCard.Skill, unit);

                case SelectionMode.UltimateCaster:
                    return unit.IsAlly && !unit.IsStunned && unit.Data.ultimateSkill != null;

                case SelectionMode.UltimateTarget:
                    return SelectedUltimateCaster != null &&
                        IsValidTarget(SelectedUltimateCaster,
                            SelectedUltimateCaster.Data.ultimateSkill, unit);

                default:
                    return false;
            }
        }

        private bool ContainsUnit(CharacterUnit unit)
        {
            return allies.Contains(unit) || enemies.Contains(unit);
        }

        private static bool IsValidTarget(
            CharacterUnit caster, SkillData skill, CharacterUnit target)
        {
            if (caster == null || skill == null || target == null || !target.IsAlive)
                return false;

            if (skill.target == SkillTarget.SingleEnemy)
                return caster.IsAlly != target.IsAlly;

            if (skill.target == SkillTarget.SingleAlly)
                return caster.IsAlly == target.IsAlly;

            return true;
        }

        private bool CanQueueCard()
        {
            return CanInteract && (Turns.ActionsRemaining > 0 || (BattleLoadout.Current != null && BattleLoadout.Current.AnyAwakened)) && Turns.HasFreeSlot;
        }

        private bool QueueCard(CardInstance card, CharacterUnit target)
        {
            if (!CanQueueCard() || !Hand.Contains(card) || !card.Owner.IsAlive)
                return false;

            if (!turnPlan.Queue(card, target))
                return false;
            ClearSelection();
            SetMessage("카드를 중앙 칸에 올렸습니다.");
            return true;
        }

        // 손패 안에서 드래그를 끝냈을 때 호출합니다.
        // finalIndex는 이동이 끝난 카드의 위치입니다(왼쪽 0번부터).
        public bool MoveCard(CardInstance card, int finalIndex)
        {
            if (!CanInteract || !Hand.CanMove(card, finalIndex))
                return false;

            if (!turnPlan.Move(card, finalIndex))
            {
                SetMessage("남은 행동횟수 또는 중앙 칸이 없습니다.");
                return false;
            }

            ClearSelection();
            SetMessage("카드 순서를 옮겼습니다.");
            return true;
        }

        // 중앙 칸을 클릭: 사용 예약을 취소하고 행동횟수를 돌려줍니다.
        public bool ReturnSlot(int index)
        {
            if (!CanInteract)
                return false;

            QueuedAction action = Turns.GetSlot(index);
            if (action == null || turnPlan == null || !turnPlan.Undo(index, out int canceled))
                return false;

            ClearSelection();
            SetMessage(canceled > 1
                ? "관련 행동 " + canceled + "개를 취소하고 손패를 복구했습니다."
                : action.IsMove ? "이동과 합성을 되돌렸습니다." : "카드를 원래 자리로 되돌렸습니다.");
            return true;
        }

        public bool BeginUltimateSelection()
        {
            if (!CanUseUltimate)
                return false;

            if (Selection == SelectionMode.UltimateCaster ||
                Selection == SelectionMode.UltimateTarget)
            {
                CancelSelection();
                return true;
            }

            ClearSelection();
            Selection = SelectionMode.UltimateCaster;
            SetMessage("궁극기를 사용할 아군을 선택해 주세요.");
            return true;
        }

        private void ActivateUltimate(CharacterUnit caster, CharacterUnit target)
        {
            if (!CanUseUltimate || caster == null || !caster.IsAlly
                || !caster.IsAlive || caster.IsStunned || caster.Data.ultimateSkill == null)
                return;

            if (!Turns.TryRecordUltimate(caster))
                return;

            Gauge.Reset();
            ClearSelection();
            Phase = BattlePhase.ResolvingUltimate;
            Notify();
            StartCoroutine(UltimateRoutine(caster, target));
        }

        private IEnumerator UltimateRoutine(CharacterUnit caster, CharacterUnit target)
        {
            yield return PerformSkill(caster, caster.Data.ultimateSkill, target, false);

            if (CheckOutcome())
                yield break;

            Phase = BattlePhase.Player;
            SetMessage("궁극기를 사용했습니다.");
        }

        public void CancelSelection()
        {
            if (!CanInteract)
                return;

            ClearSelection();
            SetMessage("선택을 취소했습니다.");
        }

        private void ClearSelection()
        {
            Selection = SelectionMode.None;
            SelectedCard = null;
            SelectedUltimateCaster = null;
        }

        public bool EndTurn()
        {
            if (!CanEndTurn)
                return false;

            ClearSelection();
            Phase = BattlePhase.ResolvingPlayer;
            SetMessage("아군의 카드가 발동합니다.");
            StartCoroutine(ResolveTurn());
            return true;
        }

        private IEnumerator ResolveTurn()
        {
            // 중앙 칸의 왼쪽부터 순서대로 발동합니다.
            for (int index = 0; index < BattleSettings.QueueSlotCount; index++)
            {
                QueuedAction action = Turns.GetSlot(index);
                if (action == null)
                    continue;

                if (action.IsRecord)
                {
                    // 이동/궁극기는 이미 처리했고 대기는 효과가 없습니다.
                    Turns.ClearSlot(index);
                    Notify();
                    continue;
                }

                CardInstance card = action.Card;

                if (card.Owner.IsAlive && card.Skill != null)
                    yield return PerformSkill(card.Owner, card.Skill, action.Target, true);

                Turns.ClearSlot(index);
                CleanDeadCards();
                Notify();

                if (CheckOutcome())
                    yield break;
            }

            executor.TickEndOfTurn(allies);
            CleanDeadCards();
            Notify();
            if (impactPauseRemaining > 0f) yield return WaitForImpactPause();

            if (CheckOutcome())
                yield break;

            Phase = BattlePhase.Enemy;
            SetMessage("적의 턴입니다.");

            foreach (var enemy in enemies)
            {
                if (!enemy.IsAlive)
                    continue;
                enemy.Dragon?.BeginTurn();
                if (enemy.IsStunned)
                {
                    SetMessage(enemy.DisplayName + "은(는) 기절하여 행동하지 못합니다.");
                    yield return new WaitForSeconds(0.45f);
                    continue;
                }

                SkillData skill = EnemyAI.ChooseSkill(enemy);

                if (skill == null)
                    continue;

                var target = EnemyAI.ChooseTarget(enemy, skill, allies, enemies);
                yield return PerformSkill(enemy, skill, target, false);

                if (CheckOutcome())
                    yield break;
            }

            executor.TickEndOfTurn(enemies);
            foreach (var enemy in enemies) enemy.Dragon?.EndTurn();
            CleanDeadCards();
            Notify();
            if (impactPauseRemaining > 0f) yield return WaitForImpactPause();

            if (CheckOutcome())
                yield break;

            if (actionRecovery > 0f)
                yield return new WaitForSeconds(actionRecovery);

            BeginPlayerTurn();
        }

        private IEnumerator PerformSkill(
            CharacterUnit caster, SkillData skill,
            CharacterUnit target, bool allowGaugeGain)
        {
            if (caster == null || !caster.IsAlive || skill == null)
                yield break;

            if (caster.IsStunned)
            {
                SetMessage(caster.DisplayName + "은(는) 기절하여 행동하지 못합니다.");
                yield return new WaitForSeconds(0.35f);
                yield break;
            }

            Message = caster.DisplayName + " : " + skill.displayName;
            Notify();

            // 스킬과 실제 대상에 맞춰 연출합니다. 앞 카드로 대상이 죽었으면
            // 효과 처리기와 같은 규칙으로 첫 생존자에게 바꿉니다.
            CharacterUnit[] visualTargets = executor.ResolveSkillTargets(caster, skill.target, target).ToArray();
            ActionInteractionChanged?.Invoke(caster,
                executor.GetInteractionTargets(caster, skill, visualTargets),
                executor.GetAttackTargets(caster, skill, visualTargets));

            var timeline = new SkillTimeline(skill, actionWindup, visualTargets.Length > 0,
                visualTargets.Length > 0 && visualTargets[0] != caster);
            bool moved = skill.moveToTarget && !timeline.HasPortal &&
                visualTargets.Length > 0 && visualTargets[0] != caster;
            float moveSeconds = Mathf.Max(0.05f, skill.moveSeconds);
            if (moved)
            {
                SkillTravelStarted?.Invoke(caster, visualTargets[0], skill);
                yield return WaitPresentation(moveSeconds);
                SkillTravelArrived?.Invoke(caster, visualTargets[0], skill);
            }

            ActionStarted?.Invoke(caster);
            if (skill.sound != null && audioSource != null)
                audioSource.PlayOneShot(skill.sound, skill.soundVolume * BattleLoadout.SfxVolume);
            SkillAnimationStarted?.Invoke(caster, skill);
            float elapsed = 0f;
            int bodyFrame = -1;
            bool bodyEnded = false, departed = false, returned = false;
            bool hit = false, launched = false, effectSoundPlayed = false;
            hitMotionRecovery = 0f;

            while (true)
            {
                int index = SkillTimeline.FrameIndex(skill.bodyMotion, elapsed);
                if (index >= 0 && index != bodyFrame)
                {
                    bodyFrame = index;
                    if (skill.HasPortalTimeline) PortalFrameChanged?.Invoke(caster, skill, index);
                    else ExactSkillFrameChanged?.Invoke(caster, skill, index);
                }
                if (timeline.HasPortal)
                {
                    if (!departed && elapsed >= timeline.PortalDepartureTime)
                    {
                        departed = true;
                        PortalTeleported?.Invoke(caster, visualTargets[0], skill);
                    }
                    if (!returned && elapsed >= timeline.PortalReturnTime)
                    {
                        returned = true;
                        PortalTeleported?.Invoke(caster, null, skill);
                    }
                }
                if (!bodyEnded && elapsed >= timeline.BodyDuration)
                {
                    bodyEnded = true;
                    // 포탈 애니메이션이 있어도 대상이 없다면 일반 포즈만 종료합니다.
                    if (skill.HasPortalTimeline) PortalAnimationEnded?.Invoke(caster);
                    else ExactSkillAnimationEnded?.Invoke(caster);
                }

                // 화면의 몸/이펙트/투사체를 실제 타격 프레임으로 먼저 바꿉니다.
                SkillTimelineUpdated?.Invoke(caster, skill, visualTargets, timeline, elapsed);
                if (!effectSoundPlayed && elapsed >= timeline.EffectStartTime && skill.effectStartSound != null)
                {
                    effectSoundPlayed = true;
                    if (audioSource != null) audioSource.PlayOneShot(skill.effectStartSound, skill.soundVolume * BattleLoadout.SfxVolume);
                }
                if (!launched && timeline.HasProjectile && elapsed >= timeline.LaunchTime)
                {
                    launched = true;
                    ProjectileLaunched?.Invoke(caster, skill, visualTargets);
                }
                if (!hit && elapsed >= timeline.HitTime)
                {
                    hit = true;
                    SkillImpact?.Invoke(caster, skill, visualTargets);
                    // 같은 프레임에 HP, 실드, 피격 모션, 숫자, 화이트 플래시를 발동합니다.
                    resolvingSkillHit = true;
                    try
                    {
                        executor.Execute(caster, skill, target, allowGaugeGain);
                        if (!caster.IsAlly) EnemyAI.RecordSkillUsed(caster, skill);
                    }
                    finally { resolvingSkillHit = false; }
                    CleanDeadCards();
                    Notify();
                    // 히트스톱 동안 아래 Advance의 공통 delta가 0이므로 모든 그림이 정지합니다.
                }
                if (elapsed >= timeline.EndTime) break;
                yield return null;
                elapsed = timeline.Advance(elapsed, PresentationDeltaTime);
            }

            SkillTimelineEnded?.Invoke();
            // 실제 맞은 대상이 피격 모션을 끝낼 때까지 기다립니다.
            float recovery = Mathf.Max(actionRecovery, hitMotionRecovery - (elapsed - timeline.HitTime));
            if (recovery > 0f) yield return WaitPresentation(recovery);
            if (moved)
            {
                SkillTravelReturned?.Invoke(caster, skill);
                yield return WaitPresentation(moveSeconds);
                SkillTravelCompleted?.Invoke(caster);
            }
            yield return EndActionInteraction();
        }

        private IEnumerator WaitPresentation(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                yield return null;
                elapsed += PresentationDeltaTime;
            }
        }

        private IEnumerator EndActionInteraction()
        {
            ActionInteractionChanged?.Invoke(null, null, null);
            if (betweenActionSeconds > 0f) yield return WaitPresentation(betweenActionSeconds);
        }

        private void CleanDeadCards()
        {
            Hand.RemoveDeadOwners();
            Turns.RemoveDeadOwners();
        }

        private bool CheckOutcome()
        {
            bool anyAlly = HasLiving(allies);
            bool anyEnemy = HasLiving(enemies);

            if (!anyAlly)
            {
                FinishBattle(BattleOutcome.Defeat);
                return true;
            }

            if (!anyEnemy)
            {
                FinishBattle(BattleOutcome.Victory);
                return true;
            }

            return false;
        }

        private static bool HasLiving(IReadOnlyList<CharacterUnit> units)
        {
            foreach (var unit in units)
                if (unit.IsAlive)
                    return true;
            return false;
        }

        /// <summary>맵의 갓 모드: 전투를 바로 이긴 것으로 끝낸다</summary>
        public void GodWin()
        {
            if (!hasStarted || HasEnded) return;
            FinishBattle(BattleOutcome.Victory);
        }

        private void FinishBattle(BattleOutcome outcome)
        {
            if (HasEnded)
                return;

            ClearSelection();

            for (int i = 0; i < BattleSettings.QueueSlotCount; i++)
                Turns.ClearSlot(i);

            if (IsPaused)
            {
                IsPaused = false;
                Time.timeScale = 1f;
            }

            bool victory = outcome == BattleOutcome.Victory;
            Phase = victory ? BattlePhase.Victory : BattlePhase.Defeat;
            Message = victory ? "승리!" : "패배...";
            BattleLoadout.Current?.BeforeSave(allies);
            BattleSession.SaveHealth(allies);
            Result = new BattleResult(outcome, BattleSession.Party, Turns.TurnNumber, Floor);

            AudioClip clip = victory ? victoryClip : defeatClip;

            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);

            IsReturningToMap = returnToMapOnEnd && ownsLaunch
                && BattleLauncher.CanReturnToMap(gameObject.scene);

            Notify();

            if (IsReturningToMap)
            {
                StartCoroutine(ReturnToMapRoutine(clip));
            }
            else
            {
                if (returnToMapOnEnd && ownsLaunch)
                    Debug.LogWarning("[Battle] 돌아갈 맵 씬이 없어 시연 모드로 전환합니다.");

                BattleLauncher.PublishResult(Result);
            }
        }

        private IEnumerator ReturnToMapRoutine(AudioClip clip)
        {
            float delay = Mathf.Max(mapReturnDelay, clip == null ? 0f : clip.length);

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            // 씬이 제거되기 전에 복귀 중이라는 상태를 먼저 기록합니다.
            returnOperationStarted = true;

            if (!BattleLauncher.ReturnToMap(gameObject.scene, Result))
            {
                returnOperationStarted = false;
                IsReturningToMap = false;
                SetMessage("맵 복귀 실패. 씬 설정을 확인해 주세요.");
                BattleLauncher.PublishResult(Result);
            }
        }

        public bool NextBattle()
        {
            if (Phase != BattlePhase.Victory || IsReturningToMap)
                return false;

            BeginBattle(false, null);
            return true;
        }

        public bool RestartBattle()
        {
            if ((!IsPaused && !HasEnded) || IsReturningToMap)
                return false;

            BeginBattle(true, requestedEnemies);
            return true;
        }

        // 전투 포기: 패배로 끝내고 맵으로 돌아간다(맵에서 연 전투면 탐사가 끝난다)
        public bool Forfeit()
        {
            if (HasEnded || Phase == BattlePhase.Waiting || IsReturningToMap)
                return false;
            StopAllCoroutines();
            FinishBattle(BattleOutcome.Defeat);
            return true;
        }

        public void SetPaused(bool paused)
        {
            if (HasEnded || Phase == BattlePhase.Waiting || IsReturningToMap)
                return;

            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            Notify();
        }

        private void SetMessage(string message)
        {
            Message = message;
            Notify();
        }

        private void RefreshForcedPassRecords()
        {
            if (!CanInteract || Hand == null || Turns == null) return;
            Turns.ClearPassRecords();
            if (Turns.CanEndTurn || CanUseUltimate) return;
            // 카드 이동 또는 사용이 가능한 한 빈 칸을 자동으로 채우지 않습니다.
            if (Hand.Count >= 2) return;
            foreach (var card in Hand.Cards)
                if (card.Owner.IsAlive && !card.Owner.IsStunned && card.Skill != null)
                    return;
            // 남은 카드가 없거나 기절한 카드밖에 없을 때 턴이 막히지 않게 합니다.
            Turns.FillPassRecords();
        }

        private void Notify()
        {
            RefreshForcedPassRecords();
            if (hasStarted)
                BattleSession.SaveHealth(allies);

            StateChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (IsPaused)
                Time.timeScale = 1f;

            // 맵이 강제로 전투 씬을 닫았을 경우 다음 전투가 막히지 않게 정리합니다.
            if (ownsLaunch && !returnOperationStarted && BattleSession.ActiveLaunch != null)
            {
                Time.timeScale = BattleSession.ActiveLaunch.PreviousTimeScale;
                BattleSession.ClearLaunch();
            }
        }
    }
}
