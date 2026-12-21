using System;
using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    // 4부의 씬 생성 도구에서 호출할 간단한 전투 규칙 검사입니다.
    // 별도의 패키지, 프로젝트 설정, 저장 파일이 필요하지 않습니다.
    internal static class BattleLogicChecks
    {
        internal static void RunOrThrow()
        {
            var temporaryAssets = new List<ScriptableObject>();
            UnityEngine.Random.State oldRandomState = UnityEngine.Random.state;

            try
            {
                UnityEngine.Random.InitState(12345);
                CheckSkillTimelines(temporaryAssets);
                CheckFloorEncounters(temporaryAssets);
                CharacterData fighter = MakeCharacter(temporaryAssets);
                CharacterData defender = MakeCharacter(temporaryAssets);
                CharacterData support = MakeCharacter(temporaryAssets);

                var a = new CharacterUnit(fighter, true, 0, 100);
                var b = new CharacterUnit(defender, true, 1, 100);
                var c = new CharacterUnit(support, true, 2, 100);
                var enemy = new CharacterUnit(fighter, false, 0, 100);

                var chain = new List<CardInstance>
                {
                    new CardInstance(a, 1), new CardInstance(a, 1),
                    new CardInstance(a, 2)
                };

                var chainEvents = new List<CardMergeEvent>();
                CardMerger.MergeAll(chain, chainEvents.Add);
                Require(chain.Count == 1 && chain[0].Rank == 3,
                    "1단계 카드의 연쇄 합성");
                Require(chainEvents.Count == 2 && chainEvents[0].Result == chainEvents[1].Left
                    && chainEvents[1].Result == chain[0], "연쇄 합성 연출 순서");

                chain.Add(new CardInstance(a, 3));
                CardMerger.MergeAll(chain);
                Require(chain.Count == 2, "3단계 카드는 합성되지 않음");

                chain = new List<CardInstance>
                {
                    new CardInstance(a, 1), new CardInstance(b, 1)
                };

                CardMerger.MergeAll(chain);
                Require(chain.Count == 2, "다른 캐릭터 카드는 합성되지 않음");

                var hand = new HandManager();
                hand.Return(new CardInstance(a, 1));
                hand.Return(new CardInstance(b, 1));
                var moved = new CardInstance(a, 1);
                hand.Return(moved);

                Require(hand.Move(moved, 1) && hand.Count == 2
                    && hand.Cards[0].Rank == 2, "이동 후 자동 합성");
                var moveMerges = hand.ConsumeMergeEvents();
                Require(moveMerges.Count == 1 && moveMerges[0].Result == hand.Cards[0]
                    && moveMerges[0].LeftIndex == 0, "합성 연출 기록");

                hand.Clear();
                hand.Draw(new[] { a, b, c }, 5);

                int total = 0;
                var received = new Dictionary<CharacterUnit, int>();
                foreach (var card in hand.Cards)
                {
                    int count = 1 << (card.Rank - 1);
                    total += count;
                    if (!received.ContainsKey(card.Owner))
                        received[card.Owner] = 0;
                    received[card.Owner] += count;
                }

                Require(total == 5 && received.Count == 3, "첫 턴 카드 5장 지급");
                foreach (var count in received.Values)
                    Require(count >= 1 && count <= 2, "균등 카드 지급");

                hand.Clear();
                for (int i = 0; i < BattleSettings.MaxHandSize; i++)
                    Require(hand.Return(new CardInstance(i % 2 == 0 ? a : b, 1)),
                        "손패 공간 확인");

                hand.Draw(new[] { a, b, c }, 5);
                Require(hand.Count == BattleSettings.MaxHandSize
                    && !hand.Return(new CardInstance(c, 1)), "손패 최대 장수 제한");

                var turns = new TurnManager(3);
                turns.BeginPlayerTurn();

                var first = new QueuedAction(new CardInstance(a, 1), enemy);
                var second = new QueuedAction(new CardInstance(b, 1), a);
                var third = new QueuedAction(new CardInstance(c, 1), a);

                Require(turns.TryQueue(first) && turns.TryQueue(second)
                    && turns.TryQueue(third), "중앙 카드 칸 3개");
                Require(turns.ActionsRemaining == 0 && !turns.TrySpendAction()
                    && !turns.TryQueue(first), "행동횟수 초과 제한");

                Require(turns.TryCancelSlot(0, out var returned)
                    && returned == first && turns.ActionsRemaining == 1,
                    "중앙 카드 취소와 행동횟수 반환");

                Require(turns.TryQueue(first) && turns.GetSlot(0) == first,
                    "첫 번째 빈 칸 채우기");

                // 이동은 실제 행동을 소비하지만 카드 효과를 다시 발동하지 않습니다.
                var moveTurns = new TurnManager(3);
                moveTurns.BeginPlayerTurn();
                Require(moveTurns.TryRecordMove(out int moveIndex) && moveIndex == 0 &&
                    moveTurns.GetSlot(0).IsMove && moveTurns.ActionsRemaining == 2,
                    "이동 카드 표시 및 행동횟수 차감");
                Require(!moveTurns.TryCancelSlot(0, out _) && moveTurns.ActionsRemaining == 2,
                    "이미 실행된 이동 카드 취소 불가");
                moveTurns.RemoveDeadOwners();
                Require(moveTurns.GetSlot(0).IsMove, "이동 기록에 캐릭터 소유자가 필요 없음");
                Require(moveTurns.TryQueue(first) && moveTurns.GetSlot(1) == first &&
                    moveTurns.TryRecordMove(out int lastMove) && lastMove == 2 &&
                    moveTurns.ActionsRemaining == 0 && !moveTurns.TryRecordMove(out _),
                    "이동과 일반 카드가 같은 행동 칸 사용");
                moveTurns.RollbackMove(2);
                Require(moveTurns.GetSlot(2) == null && moveTurns.ActionsRemaining == 1,
                    "실패한 이동은 기록 및 행동횟수 원상 복구");
                moveTurns.BeginPlayerTurn();
                Require(moveTurns.GetSlot(0) == null && moveTurns.GetSlot(1) == null &&
                    moveTurns.ActionsRemaining == 3, "다음 턴 이동 기록 제거");

                // 선택한 행동부터 뒤쪽 행동까지 함께 취소하고 손패 순서를 복원합니다.
                var undoHand = new HandManager();
                var undoTurns = new TurnManager(3);
                undoTurns.BeginPlayerTurn();
                var plan = new TurnPlan(undoHand, undoTurns);
                plan.BeginTurn();
                var a1 = new CardInstance(a, 1);
                var b1 = new CardInstance(b, 1);
                var a2 = new CardInstance(a, 1);
                var c1 = new CardInstance(c, 1);
                undoHand.Return(a1); undoHand.Return(b1); undoHand.Return(a2); undoHand.Return(c1);
                Require(plan.Move(a2, 1) && undoHand.Cards[0].Rank == 2,
                    "이동으로 카드 합성");
                Require(plan.Queue(undoHand.Cards[0], enemy) && plan.Queue(c1, enemy),
                    "합성 카드와 독립 카드 예약");
                Require(plan.Undo(0, out int undone) && undone == 3 &&
                    undoTurns.ActionsRemaining == 3 && undoTurns.GetSlot(0) == null &&
                    undoTurns.GetSlot(1) == null && undoTurns.GetSlot(2) == null &&
                    undoHand.Count == 4 && undoHand.Cards[0] == a1 &&
                    undoHand.Cards[1] == b1 && undoHand.Cards[2] == a2 &&
                    undoHand.Cards[3] == c1,
                    "이동+합성 복구, 뒤쪽 카드 모두 취소 및 원래 위치 복원");
                Require(plan.Queue(b1, enemy) && undoHand.Cards[0].Rank == 2 &&
                    plan.Undo(0, out undone) && undoHand.Count == 4 &&
                    undoHand.Cards[0] == a1 && undoHand.Cards[1] == b1 &&
                    undoHand.Cards[2] == a2 && undoHand.Cards[3] == c1,
                    "스킬 예약 때문에 발생한 합성도 취소되며 원래 자리 복원");
                Require(plan.Move(a2, 1) && undoTurns.TrySpendAction() &&
                    plan.Undo(0, out undone) && undoTurns.ActionsRemaining == 2,
                    "즉시 발동한 궁극기 행동은 환불하지 않음");

                var moveUndoHand = new HandManager();
                var moveUndoTurns = new TurnManager(3);
                moveUndoTurns.BeginPlayerTurn();
                var moveUndoPlan = new TurnPlan(moveUndoHand, moveUndoTurns);
                moveUndoPlan.BeginTurn();
                var m1 = new CardInstance(a, 1);
                var m2 = new CardInstance(b, 1);
                var m3 = new CardInstance(c, 1);
                moveUndoHand.Return(m1); moveUndoHand.Return(m2); moveUndoHand.Return(m3);
                Require(moveUndoPlan.Move(m1, 1) && moveUndoPlan.Move(m3, 0) &&
                    moveUndoPlan.Undo(0, out int moveCanceled) && moveCanceled == 2 &&
                    moveUndoTurns.ActionsRemaining == 3 && moveUndoTurns.GetSlot(0) == null &&
                    moveUndoTurns.GetSlot(1) == null && moveUndoHand.Count == 3 &&
                    moveUndoHand.Cards[0] == m1 && moveUndoHand.Cards[1] == m2 && moveUndoHand.Cards[2] == m3,
                    "첫 이동을 취소하면 두 번째 이동도 함께 정확히 복구");

                var prefixHand = new HandManager();
                var prefixTurns = new TurnManager(3);
                prefixTurns.BeginPlayerTurn();
                var prefixPlan = new TurnPlan(prefixHand, prefixTurns);
                prefixPlan.BeginTurn();
                var p1 = new CardInstance(a, 1);
                var p2 = new CardInstance(b, 1);
                var p3 = new CardInstance(c, 1);
                prefixHand.Return(p1); prefixHand.Return(p2); prefixHand.Return(p3);
                Require(!prefixTurns.CanEndTurn, "빈 행동 칸에서는 턴 종료 불가");
                Require(prefixPlan.Queue(p1, enemy) && prefixPlan.Queue(p2, enemy) &&
                    !prefixTurns.CanEndTurn && prefixPlan.Queue(p3, enemy) && prefixTurns.CanEndTurn,
                    "행동 칸 3개 모두 채우면 턴 종료 활성화");
                Require(prefixPlan.Undo(1, out int prefixCanceled) && prefixCanceled == 2 &&
                    prefixTurns.GetSlot(0).Card == p1 && prefixTurns.GetSlot(1) == null &&
                    prefixTurns.GetSlot(2) == null && prefixHand.Count == 2 &&
                    prefixHand.Cards[0] == p2 && prefixHand.Cards[1] == p3 &&
                    prefixTurns.ActionsRemaining == 2 &&
                    !prefixTurns.CanEndTurn, "선택한 두 번째 행동부터 뒤쪽만 취소");
                Require(prefixTurns.TryRecordUltimate(a) && prefixTurns.GetSlot(1).IsUltimate &&
                    !prefixTurns.CancelRecordedAction(prefixTurns.GetSlot(1)),
                    "궁극기 행동 기록은 취소 불가");
                prefixTurns.FillPassRecords();
                Require(prefixTurns.GetSlot(2).IsPass && prefixTurns.CanEndTurn,
                    "사용 불가능한 남은 행동은 대기 기록으로 채우기");
                prefixTurns.ClearPassRecords();
                Require(prefixTurns.ActionsRemaining == 1 && !prefixTurns.CanEndTurn,
                    "대기 기록 재계산 및 턴 종료 비활성화");

                var portal = ScriptableObject.CreateInstance<SkillData>();
                temporaryAssets.Add(portal);
                portal.teleportOnFrames = true;
                portal.bodyMotion = new SpriteMotion { frames = new Sprite[31], secondsPerFrame = 0.075f };
                portal.teleportDepartureFrame = 14;
                portal.teleportImpactFrame = 24;
                portal.teleportReturnFrame = 28;
                Require(portal.HasPortalTimeline, "포탈 타임라인 14→24→28");
                portal.teleportReturnFrame = 20;
                Require(!portal.HasPortalTimeline, "포탈 타임라인 잘못된 순서 거부");
                portal.teleportReturnFrame = 32;
                Require(!portal.HasPortalTimeline, "포탈 프레임 범위 초과 거부");

                var gauge = new UltimateGauge(100f, 0.5f);
                var executor = new EffectExecutor(new[] { a, b, c },
                    new[] { enemy }, gauge, null);

                SkillData shield = MakeSkill(temporaryAssets,
                    SkillTarget.Self, EffectType.Shield, 15);

                executor.Execute(enemy, shield, null, false);

                SkillData hit = MakeSkill(temporaryAssets,
                    SkillTarget.SingleEnemy, EffectType.Damage, 40);

                executor.Execute(a, hit, enemy, true);

                Require(enemy.Shield == 0 && enemy.CurrentHealth == 75,
                    "방어막이 체력보다 먼저 감소");

                Require(Mathf.Approximately(gauge.Value, 20f),
                    "실제 체력 및 방어막 피해의 절반 궁극기 충전");

                var thief = new CharacterUnit(fighter, true, 0, 50);
                var victim = new CharacterUnit(fighter, false, 0, 30);
                var bystander = new CharacterUnit(fighter, false, 1, 100);
                var alliedBystander = new CharacterUnit(fighter, true, 1, 100);
                var stealGauge = new UltimateGauge(100f, 0.5f);
                var stealExecutor = new EffectExecutor(new[] { thief, alliedBystander },
                    new[] { victim, bystander }, stealGauge, null);
                var smallShield = MakeSkill(temporaryAssets, SkillTarget.Self, EffectType.Shield, 10);
                stealExecutor.Execute(victim, smallShield, null, false);
                var steal = MakeSkill(temporaryAssets, SkillTarget.SingleEnemy, EffectType.Damage, 100);
                steal.effects.Add(new EffectData(EffectType.LifeSteal, 25, EffectTarget.Caster));
                var marked = stealExecutor.GetAttackTargets(thief, steal, new[] { victim });
                Require(marked.Length == 1 && marked[0] == victim, "단일 공격 표시 대상");
                var participants = stealExecutor.GetInteractionTargets(thief, steal, new[] { victim });
                Require(participants.Length == 2 && participants[0] == thief && participants[1] == victim,
                    "공격자와 피격자만 불투명하게 표시");
                var enemyParticipants = stealExecutor.GetInteractionTargets(victim, steal, new[] { thief });
                Require(enemyParticipants.Length == 2 && enemyParticipants[0] == victim &&
                    enemyParticipants[1] == thief, "적 공격에도 공격자/피격자 표시");
                var area = MakeSkill(temporaryAssets, SkillTarget.AllEnemies, EffectType.Damage, 10);
                area.effects.Add(new EffectData(EffectType.Shield, 5, EffectTarget.AllAllies));
                var areaParticipants = stealExecutor.GetInteractionTargets(thief, area, new[] { victim, bystander });
                Require(areaParticipants.Length == 4 && Array.IndexOf(areaParticipants, alliedBystander) >= 0,
                    "광역 공격/추가 방어막 효과 대상 표시");
                var enemyMarked = stealExecutor.GetAttackTargets(victim, steal, new[] { thief });
                Require(enemyMarked.Length == 1 && enemyMarked[0] == thief, "적 공격의 아군 표시 대상");
                stealExecutor.Execute(thief, steal, victim, true);
                Require(!victim.IsAlive && thief.CurrentHealth == 60 &&
                    Mathf.Approximately(stealGauge.Value, 20f) && bystander.CurrentHealth == 100,
                    "실제 피해 40의 25% 흡혈과 50% 게이지 충전, 초과 피해 제외");

                SkillData buff = MakeSkill(temporaryAssets,
                    SkillTarget.Self, EffectType.AttackUp, 50, 2);

                executor.Execute(a, buff, null, true);

                Require(a.CalculateAttackDamage(20) == 30, "공격력 증가 적용");

                executor.TickEndOfTurn(new[] { a });
                executor.TickEndOfTurn(new[] { a });
                Require(a.CalculateAttackDamage(20) == 20, "공격력 증가 만료");

                SkillData dot = MakeSkill(temporaryAssets,
                    SkillTarget.SingleEnemy, EffectType.DamageOverTime, 8, 2);

                executor.Execute(a, dot, enemy, false);
                executor.TickEndOfTurn(new[] { enemy });
                executor.TickEndOfTurn(new[] { enemy });

                Require(enemy.CurrentHealth == 59 && enemy.Statuses.Count == 0,
                    "지속 데미지 2회 및 만료");

                Require(Mathf.Approximately(gauge.Value, 20f),
                    "궁극기로 부여된 지속 데미지는 게이지 충전 안 함");

                SkillData weaken = MakeSkill(temporaryAssets,
                    SkillTarget.SingleEnemy, EffectType.AttackDown, 20, 2);
                executor.Execute(a, weaken, enemy, false);
                Require(enemy.CalculateAttackDamage(100) == 80, "시계 공격력 감소");
                executor.TickEndOfTurn(new[] { enemy });
                Require(enemy.CalculateAttackDamage(100) == 80, "공격력 감소 유지");
                executor.TickEndOfTurn(new[] { enemy });
                Require(enemy.CalculateAttackDamage(100) == 100, "공격력 감소 만료");

                SkillData stun = MakeSkill(temporaryAssets,
                    SkillTarget.AllEnemies, EffectType.Stun, 1, 1);
                executor.Execute(a, stun, null, false);
                Require(enemy.IsStunned && EnemyAI.ChooseSkill(enemy) == null, "기절 시 적 행동 건너뛰기");
                executor.TickEndOfTurn(new[] { enemy });
                Require(!enemy.IsStunned, "1턴 기절 만료");

                SkillData teamBuff = MakeSkill(temporaryAssets,
                    SkillTarget.AllAllies, EffectType.AttackUp, 10, 2);
                executor.Execute(c, teamBuff, null, false);
                Require(a.CalculateAttackDamage(100) == 110 &&
                    b.CalculateAttackDamage(100) == 110 &&
                    c.CalculateAttackDamage(100) == 110, "아군 전체 10% 공격력 증가");
                for (int i = 0; i < 2; i++)
                    executor.TickEndOfTurn(new[] { a, b, c });
                Require(a.CalculateAttackDamage(100) == 100, "아군 공격력 증가 만료");

                SkillData fatal = MakeSkill(temporaryAssets,
                    SkillTarget.SingleEnemy, EffectType.Damage, 1000);

                executor.Execute(a, fatal, enemy, true);

                SkillData heal = MakeSkill(temporaryAssets,
                    SkillTarget.SingleEnemy, EffectType.Heal, 100);

                executor.Execute(a, heal, enemy, true);

                Require(!enemy.IsAlive && enemy.CurrentHealth == 0,
                    "회복으로 쓰러진 캐릭터 부활 불가");

                executor.Execute(enemy, hit, a, false);
                Require(a.CurrentHealth == 100, "쓰러진 캐릭터는 공격할 수 없음");

                gauge.AddDamage(10000);
                Require(gauge.IsReady && Mathf.Approximately(gauge.Value, 100f),
                    "궁극기 게이지 최대치");
                gauge.Reset();
                Require(!gauge.IsReady && Mathf.Approximately(gauge.Value, 0f),
                    "궁극기 게이지 초기화");

                Require(fighter.maxHealth == 100, "원본 캐릭터 데이터 유지");

                // 쓰러진 아군의 카드와 지급 후보가 같이 제거되는지 검사합니다.
                var vulnerable = new CharacterUnit(support, true, 2, 1);
                var liveEnemy = new CharacterUnit(fighter, false, 0, 100);
                var deathExecutor = new EffectExecutor(new[] { a, vulnerable },
                    new[] { liveEnemy }, gauge, null);

                hand.Clear();
                hand.Return(new CardInstance(vulnerable, 1));
                hand.Return(new CardInstance(a, 1));

                deathExecutor.Execute(liveEnemy, hit, vulnerable, false);
                hand.RemoveDeadOwners();
                hand.Draw(new[] { a, vulnerable }, 5);

                foreach (var card in hand.Cards)
                    Require(card.Owner == a, "쓰러진 아군 카드 제거 및 지급 제외");

                var settings = ScriptableObject.CreateInstance<BattleSettings>();
                temporaryAssets.Add(settings);
                settings.oneEnemyWeight = 0;
                settings.twoEnemyWeight = 100;
                settings.threeEnemyWeight = 0;

                Require(settings.RollEnemyCount() == 2, "적 등장 확률 설정");

                Debug.Log("[Battle] 기본 전투 규칙 자동 검사 통과");
            }
            finally
            {
                UnityEngine.Random.state = oldRandomState;

                for (int i = temporaryAssets.Count - 1; i >= 0; i--)
                    if (temporaryAssets[i] != null)
                        UnityEngine.Object.DestroyImmediate(temporaryAssets[i]);
            }
        }

        private static void CheckFloorEncounters(List<ScriptableObject> assets)
        {
            var rules = ScriptableObject.CreateInstance<BattleSettings>();
            assets.Add(rules);
            rules.mutantRat = MakeCharacter(assets);
            rules.enhancedMutantRat = MakeCharacter(assets);
            rules.kkwari = MakeCharacter(assets);
            rules.enhancedRatRoomPercent = 30;

            int kkwariRooms = 0, ratRooms = 0, eliteRooms = 0;
            for (int family = 0; family < 100; family++)
                for (int variant = 0; variant < 100; variant++)
                {
                    Require(rules.ChooseRoomType(1, family, variant) != EnemyRoomType.Kkwari, "1층 쥐 방만 등장");
                    Require(rules.ChooseRoomType(2, family, variant) == EnemyRoomType.Kkwari, "2층 꽈리 방만 등장");
                    var room = rules.ChooseRoomType(3, family, variant);
                    if (room == EnemyRoomType.Kkwari) kkwariRooms++;
                    else if (room == EnemyRoomType.MutantRat) ratRooms++;
                    else if (room == EnemyRoomType.EnhancedMutantRat) eliteRooms++;
                }
            Require(kkwariRooms == 5000 && ratRooms == 3500 && eliteRooms == 1500, "3층 꽈리:쥐 50:50 / 강화 쥐 30%");

            for (int floor = 1; floor <= 3; floor++)
                for (int sample = 0; sample < 200; sample++)
                {
                    Require(rules.TryRollEncounter(floor, out var encounter, out var room), "층별 랜덤 적 생성");
                    Require(encounter.Length >= 1 && encounter.Length <=
                        (room == EnemyRoomType.EnhancedMutantRat ? 2 : 3), "강화 쥐 최대 2마리");
                    CharacterData expected = room == EnemyRoomType.Kkwari ? rules.kkwari
                        : room == EnemyRoomType.EnhancedMutantRat ? rules.enhancedMutantRat : rules.mutantRat;
                    foreach (var data in encounter) Require(data == expected, "한 전투는 동일 종류 몬스터");
                    Require(floor != 1 || room != EnemyRoomType.Kkwari, "1층 꽈리 미등장");
                    Require(floor != 2 || room == EnemyRoomType.Kkwari, "2층 쥐 미등장");
                }

            rules.enhancedOneEnemyWeight = 100;
            rules.enhancedTwoEnemyWeight = 0;
            Require(rules.RollEnemyCount(EnemyRoomType.EnhancedMutantRat) == 1, "강화 1마리 가중치");
            rules.enhancedOneEnemyWeight = 0;
            rules.enhancedTwoEnemyWeight = 100;
            Require(rules.RollEnemyCount(EnemyRoomType.EnhancedMutantRat) == 2, "강화 2마리 가중치");
            Require(!rules.TryRollEncounter(0, out _, out _), "잘못된 층 번호 거절");

            var rat = rules.mutantRat;
            rat.enemyHealSkill = MakeSkill(assets, SkillTarget.Self, EffectType.Heal, 20);
            rat.enemyHealHealthFraction = 0.4f;
            rat.enemyHealMaxUses = 1;
            var healthy = new CharacterUnit(rat, false, 0, 100);
            var injured = new CharacterUnit(rat, false, 1, 40);
            Require(EnemyAI.ChooseSkill(healthy) == rat.skill1, "건강한 쥐는 기본 공격");
            Require(EnemyAI.ChooseSkill(injured) == rat.enemyHealSkill, "40% 이하 쥐는 회복");
            Require(EnemyAI.ChooseSkill(injured) == rat.enemyHealSkill, "선택만으로 회복 횟수 소모 금지");
            EnemyAI.RecordSkillUsed(injured, rat.enemyHealSkill);
            Require(EnemyAI.ChooseSkill(injured) == rat.skill1, "회복은 전투당 1회");
            var anotherRat = new CharacterUnit(rat, false, 2, 40);
            Require(EnemyAI.ChooseSkill(anotherRat) == rat.enemyHealSkill, "회복 횟수는 개체별 관리");

            Color32 purple = MutantRatArt.EnhancedColor(new Color32(75, 72, 71, 255));
            Require(purple.b > purple.r && purple.r > purple.g && purple.a == 255, "강화 쥐 보라색 팔레트 생성");
            Color32 transparent = MutantRatArt.EnhancedColor(new Color32(75, 72, 71, 0));
            Require(transparent.a == 0, "강화 쥐 투명도 유지");
        }

        private static void CheckSkillTimelines(List<ScriptableObject> assets)
        {
            var skill = MakeSkill(assets, SkillTarget.SingleEnemy, EffectType.Damage, 10);
            skill.bodyMotion = new SpriteMotion { frames = new Sprite[10], secondsPerFrame = 0.1f };
            skill.exactImpactFrame = 5;
            var direct = new SkillTimeline(skill, 0.15f, true, true);
            Require(Mathf.Approximately(direct.HitTime, 0.4f), "직접 타격 원본 5번 프레임");
            Require(Mathf.Approximately(direct.Advance(0f, 10f), direct.HitTime), "느린 화면에서도 타격 시점 보존");
            Require(SkillTimeline.FrameIndex(skill.bodyMotion, direct.HitTime) == 4, "타격 프레임 표시");
            Require(Mathf.Approximately(direct.Advance(direct.HitTime, 0f), direct.HitTime), "히트스톱 시간 정지");

            skill.impactEffect = new SpriteMotion { frames = new Sprite[6], secondsPerFrame = 0.08f };
            skill.effectStartFrame = 3;
            skill.impactEffectHitFrame = 4;
            var effect = new SkillTimeline(skill, 0.15f, true, true);
            Require(Mathf.Approximately(effect.EffectStartTime, 0.2f) &&
                Mathf.Approximately(effect.HitTime, 0.44f), "대상 이펙트 완성 프레임에 타격");
            Require(Mathf.Approximately(effect.Advance(0f, 5f), effect.EffectStartTime) &&
                Mathf.Approximately(effect.Advance(effect.EffectStartTime, 5f), effect.HitTime), "이펙트 시작과 타격 시점 생략 방지");
            Require(SkillTimeline.FrameIndex(skill.impactEffect, effect.HitTime - effect.EffectStartTime) == 3,
                "실제 타격과 대상 이펙트의 동일 프레임");

            skill.bodyMotion.frames = new Sprite[31];
            skill.teleportOnFrames = true;
            var portal = new SkillTimeline(skill, 0.15f, true, true);
            Require(Mathf.Approximately(portal.HitTime, 2.3f) && Mathf.Approximately(portal.PortalDepartureTime, 1.3f)
                && Mathf.Approximately(portal.PortalReturnTime, 2.7f), "포탈 이동/참격/복귀 프레임");
            Require(Mathf.Approximately(portal.Advance(0f, 10f), portal.PortalDepartureTime) &&
                Mathf.Approximately(portal.Advance(portal.PortalDepartureTime, 10f), portal.HitTime), "포탈 프레임 생략 방지");

            var texture = new Texture2D(2, 2);
            Sprite sprite = null;
            try
            {
                sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                skill.teleportOnFrames = false;
                skill.projectileSprite = sprite;
                skill.projectileLaunchFrame = 6;
                skill.projectileSeconds = 0.35f;
                var projectile = new SkillTimeline(skill, 0.15f, true, true);
                Require(Mathf.Approximately(projectile.LaunchTime, 0.5f) &&
                    Mathf.Approximately(projectile.HitTime, 0.85f) &&
                    Mathf.Approximately(projectile.EffectStartTime, projectile.HitTime), "투사체가 도착하는 순간 타격");
                Require(Mathf.Approximately(projectile.Advance(0f, 10f), projectile.LaunchTime) &&
                    Mathf.Approximately(projectile.Advance(projectile.LaunchTime, 10f), projectile.HitTime), "발사/도착 시점 생략 방지");
            }
            finally
            {
                skill.projectileSprite = null;
                if (sprite != null) UnityEngine.Object.DestroyImmediate(sprite);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static CharacterData MakeCharacter(List<ScriptableObject> assets)
        {
            var data = ScriptableObject.CreateInstance<CharacterData>();
            assets.Add(data);
            data.maxHealth = 100;
            data.skill1 = MakeSkill(assets, SkillTarget.SingleEnemy, EffectType.Damage, 10);
            data.skill2 = MakeSkill(assets, SkillTarget.SingleEnemy, EffectType.Damage, 20);
            data.skill3 = MakeSkill(assets, SkillTarget.SingleEnemy, EffectType.Damage, 40);
            data.ultimateSkill = MakeSkill(assets, SkillTarget.AllEnemies, EffectType.Damage, 80);
            return data;
        }

        private static SkillData MakeSkill(List<ScriptableObject> assets,
            SkillTarget target, EffectType kind, int amount, int turns = 1)
        {
            var skill = ScriptableObject.CreateInstance<SkillData>();
            assets.Add(skill);
            skill.target = target;
            skill.effects.Add(new EffectData(kind, amount, EffectTarget.SkillTargets, turns));
            return skill;
        }

        private static void Require(bool condition, string check)
        {
            if (!condition)
                throw new InvalidOperationException("[Battle] 전투 규칙 검사 실패: " + check);
        }
    }
}
