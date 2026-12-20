using System;
using System.Collections.Generic;
using UnityEngine;

namespace BattleSystem
{
    // Project Error 배치도에서 넘겨주는 전투 보정치(아이템 효과 + 약물방·도박장 능력치 + 빈사).
    // 맵이 전투 직전에 Current를 채우고, 전투가 끝나면 비운다. 비어 있으면 전투는 원래대로 돌아간다.
    // 수치는 모두 비율(0.2 = 20%)이고, 대원별 값은 파티 순서(CharacterUnit.Position)를 따른다.
    public sealed class BattleLoadout
    {
        public static BattleLoadout Current;
        // 화면에 보일 층(맵의 층). 0이면 전투 층을 그대로 보인다
        public int displayFloor;
        public static int ShownFloor(int battleFloor) => Current != null && Current.displayFloor > 0 ? Current.displayFloor : battleFloor;
        /// <summary>스킬 효과음 음량(맵의 효과음 설정을 따른다. 전투만 따로 실행하면 1)</summary>
        public static float SfxVolume = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        // ---------- 대원별 ----------
        public float[] attackMul = { 1, 1, 1 };       // 공격력 배율
        public float[] damageTakenMul = { 1, 1, 1 };  // 받는 피해 배율
        public float[] maxHpMul = { 1, 1, 1 };        // 최대 체력 배율
        public int[] startStunTurns = new int[3];     // 빈사: 전투 시작부터 행동 불가 턴
        public int[] baseAttack = new int[3];         // 맵 쪽 공격력(활력제 대상 고르기, 생명전이 부활 대상)

        // ---------- 아이템(파티 전체) ----------
        public float lifeStealPct;      // 피를 마시는 마검
        public float bonusDamagePct;    // 비상대응용 자동권총
        public float critChance;        // 찢어진 안대 (치명 1.5배)
        public float enemyMissChance;   // 장난감 왕관
        public float turnEndHealPct;    // 보석 스템프 (남은 체력 비례)
        public float healBonusPct;      // 검은 안대
        public float poisonChance;      // 독초꽃
        public float doomBirdChance;    // 종말새
        public float shockwavePct;      // 빨간구슬
        public float kamusariChance;    // 사황펭귄
        public float repeatChance;      // 적응성 회로
        public bool suppression, purifier, rebirthSeed, lifeTransfer, emperorPenguin, stimulant, ampoule;
        public bool hollowPurple;       // 고죠펭귄: 허식 「紫」
        public const int HollowExecute = 20;           // 허식 스택이 이보다 많으면 처형
        public const float HollowThreshold = .3f, HollowBossThreshold = .2f; // 남은 체력 비율

        // ---------- 설명용(중첩 과정 보여 주기) ----------
        public float[] memberAttackBonus = new float[3];   // 약물방·도박장 공격 보정
        public float[] memberDefenseBonus = new float[3];  // 약물방·도박장 방어 보정
        public int[] memberDefensePct = new int[3];        // 대원 방어력(받는 피해 감소 %)
        public float itemAttackBonus;                      // 아이템 공격력 합(더하기)
        public float itemGuard;                            // 아이템 피해 감소 합(더하기, 최대 80%)
        public readonly List<string> itemAttackParts = new List<string>();
        public readonly List<string> itemGuardParts = new List<string>();

        public const float CritMultiplier = 1.5f;
        // 독초꽃 독: 일반 몬스터 매 턴 최대 체력 10%, 보스 5%
        public static float PoisonPct(CharacterUnit target) => target != null && target.IsBoss ? .05f : .1f;
        public Func<float> roll; // 검증용 고정 난수(비우면 무작위)
        public readonly List<string> log = new List<string>();

        // ---------- 전투 중 상태 ----------
        private readonly System.Random rng = new System.Random();
        private int turn, suppressionReadyTurn;
        private bool repeatedThisTurn, purifierUsed, seedUsed, emperorUsed, lastStandUsed, transferUsed;
        private int stimulantIndex = -1;
        private float stimulantBonus, ampouleAttack, ampouleHp;
        private readonly Dictionary<CharacterUnit, int> awakened = new Dictionary<CharacterUnit, int>();
        private readonly HashSet<CharacterUnit> halfDamage = new HashSet<CharacterUnit>();
        private readonly Dictionary<CharacterUnit, int> hollow = new Dictionary<CharacterUnit, int>();

        // 환원씨 각성 중인 대원(코스트 제한 없음)
        public bool IsAwakened(CharacterUnit unit) => unit != null && unit.IsAlive && awakened.TryGetValue(unit, out int left) && left > 0;
        public bool AnyAwakened { get { foreach (var kv in awakened) if (kv.Value > 0 && kv.Key.IsAlive) return true; return false; } }

        // 고죠펭귄 허식 스택
        public int HollowStacks(CharacterUnit unit) => unit != null && hollow.TryGetValue(unit, out int n) ? n : 0;
        /// <summary>남은 체력이 일반 30%·보스 20% 이하인 적에게 1~5 스택. 20을 넘으면 true(처형)</summary>
        internal bool AddHollow(CharacterUnit enemy, out int added)
        {
            added = 0;
            if (!hollowPurple || enemy == null || !enemy.IsAlive || enemy.IsAlly) return false;
            float limit = enemy.IsBoss ? HollowBossThreshold : HollowThreshold;
            if (enemy.CurrentHealth > enemy.MaxHealth * limit) return false;
            added = Mathf.Clamp(1 + (int)(Roll() * 5), 1, 5);
            int total = HollowStacks(enemy) + added;
            hollow[enemy] = total;
            Note($"허식: {enemy.DisplayName} +{added} ({total})");
            return total > HollowExecute;
        }

        public int StimulantIndex => stimulantIndex;
        public float StimulantBonus => stimulantBonus;
        public float AmpouleAttack => ampouleAttack;
        public float AmpouleHp => ampouleHp;

        internal float Roll() => roll != null ? roll() : (float)rng.NextDouble();
        private void Note(string text) { log.Add(text); }

        private static float At(float[] values, int index) => values != null && index >= 0 && index < values.Length ? values[index] : 1f;

        // 전투 시작: 최대 체력·빈사·앰플·활력제
        internal void OnBattleStart(IReadOnlyList<CharacterUnit> allies)
        {
            turn = 0; suppressionReadyTurn = 0;
            repeatedThisTurn = purifierUsed = seedUsed = emperorUsed = lastStandUsed = transferUsed = false;
            awakened.Clear(); halfDamage.Clear(); hollow.Clear(); log.Clear();
            ampouleAttack = ampouleHp = 0;
            if (ampoule)
            {
                int pick = Mathf.Clamp((int)(Roll() * 4), 0, 3);
                if (pick == 0) ampouleAttack = .2f; else if (pick == 1) ampouleAttack = -.2f; else if (pick == 2) ampouleHp = .2f; else ampouleHp = -.2f;
                Note("앰플: " + (pick == 0 ? "공격력 +20%" : pick == 1 ? "공격력 -20%" : pick == 2 ? "최대 체력 +20%" : "최대 체력 -20%"));
            }
            foreach (var ally in allies)
            {
                int i = ally.Position;
                float hp = At(maxHpMul, i) * (1 + ampouleHp);
                if (!Mathf.Approximately(hp, 1f)) ally.ScaleMaxHealth(hp);
                int stun = startStunTurns != null && i < startStunTurns.Length ? startStunTurns[i] : 0;
                if (stun > 0 && ally.IsAlive) { ally.AddStatus(new StatusEffect(EffectType.Stun, 1, stun, null, false)); Note(ally.DisplayName + " 빈사: " + stun + "턴 행동 불가"); }
            }
            stimulantIndex = -1;
            if (stimulant)
            {
                int best = -1;
                foreach (var ally in allies)
                    if (ally.IsAlive && (best < 0 || baseAttack[ally.Position] > baseAttack[best])) best = ally.Position;
                stimulantIndex = best; stimulantBonus = -.1f;
            }
        }

        // 전투 끝: 늘리거나 줄인 최대 체력을 원래 단위로 돌려 저장하게 한다
        internal void BeforeSave(IReadOnlyList<CharacterUnit> allies)
        {
            foreach (var ally in allies) ally.RestoreBaseMaxHealth();
        }

        internal float AttackMultiplier(CharacterUnit unit)
        {
            if (unit == null || !unit.IsAlly) return 1f;
            float m = At(attackMul, unit.Position) * (1 + ampouleAttack);
            if (unit.Position == stimulantIndex) m *= 1 + stimulantBonus;
            if (halfDamage.Contains(unit)) m *= .5f;
            return Mathf.Max(0f, m);
        }

        internal float DamageTaken(CharacterUnit unit) => unit != null && unit.IsAlly ? Mathf.Max(0f, At(damageTakenMul, unit.Position)) : 1f;
        internal int HealBonus(int amount) => Mathf.RoundToInt(amount * (1 + healBonusPct));
        internal bool RollCrit() => critChance > 0 && Roll() < critChance;
        internal bool RollMiss() => enemyMissChance > 0 && Roll() < enemyMissChance;

        // 쓰러질 공격: 0 = 그대로, 1 = 황제펭귄 불사(+섬광), 2 = 생명전이장치(마지막 한 명) 불사
        internal int TryUndying(CharacterUnit target, IReadOnlyList<CharacterUnit> allies)
        {
            if (emperorPenguin && !emperorUsed) { emperorUsed = true; Note(target.DisplayName + " 불사 + 섬광"); return 1; }
            if (lifeTransfer && !lastStandUsed)
            {
                int alive = 0;
                foreach (var a in allies) if (a.IsAlive) alive++;
                if (alive == 1) { lastStandUsed = true; Note(target.DisplayName + " 생명전이: 불사"); return 2; }
            }
            return 0;
        }

        // 처음 쓰러진 아군: 정화제 → 환원씨 / (불사 뒤 마지막 아군이 쓰러지면) 생명전이 부활
        internal void OnAllyDied(CharacterUnit dead, IReadOnlyList<CharacterUnit> allies)
        {
            if (purifier && !purifierUsed)
            {
                purifierUsed = true;
                foreach (var a in allies) a.RemoveNegativeStatuses();
                Note("정화제: 아군 디버프 해제");
            }
            if (rebirthSeed && !seedUsed)
            {
                seedUsed = true;
                dead.Revive(dead.MaxHealth);
                awakened[dead] = 5;
                Note(dead.DisplayName + " 환원씨: 각성 부활");
                return;
            }
            bool anyAlive = false;
            foreach (var a in allies) if (a.IsAlive) anyAlive = true;
            if (lifeTransfer && lastStandUsed && !transferUsed && !anyAlive)
            {
                CharacterUnit best = null;
                foreach (var a in allies) if (best == null || baseAttack[a.Position] > baseAttack[best.Position]) best = a;
                if (best != null)
                {
                    transferUsed = true;
                    best.Revive(best.MaxHealth);
                    halfDamage.Add(best);
                    Note(best.DisplayName + " 생명전이: 부활(피해 50%)");
                }
            }
        }

        // 아군 턴 끝: 보석 스템프 회복, 활력제 상승, 환원씨 각성 소모
        internal void OnAllyTurnEnd(IReadOnlyList<CharacterUnit> allies, Action<CharacterUnit, FeedbackKind, int> report)
        {
            turn++;
            repeatedThisTurn = false;
            if (stimulantIndex >= 0) stimulantBonus = Mathf.Min(.3f, stimulantBonus + .03f);
            foreach (var a in allies)
            {
                if (!a.IsAlive) continue;
                if (turnEndHealPct > 0) report(a, FeedbackKind.Heal, a.Heal(Mathf.RoundToInt(a.CurrentHealth * turnEndHealPct)));
                if (awakened.TryGetValue(a, out int left) && left > 0)
                {
                    awakened[a] = left - 1;
                    var r = a.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(a.MaxHealth * .2f)));
                    report(a, FeedbackKind.DamageOverTime, r.HealthLost);
                }
            }
        }

        // 카드 설명(길게 누르기)에 붙이는 아이템·능력치 보정. 바뀌는 것이 없으면 빈 글
        public string DescribeCard(CharacterUnit owner, SkillData skill)
        {
            if (owner == null || skill == null || skill.effects == null) return "";
            var lines = new List<string>();
            bool attacks = false, heals = false;
            foreach (var effect in skill.effects)
            {
                if (effect == null) continue;
                if (effect.type == EffectType.Damage)
                {
                    attacks = true;
                    int raw = Mathf.Max(0, effect.amount), now = owner.CalculateAttackDamage(raw);
                    lines.AddRange(DamageSteps(owner, raw, now));
                }
                if (effect.type == EffectType.Heal || effect.type == EffectType.LifeSteal) heals = true;
            }
            if (attacks)
            {
                if (lifeStealPct > 0) lines.Add($"흡혈 {lifeStealPct * 100:0}%");
                if (bonusDamagePct > 0) lines.Add($"추가 피해 {bonusDamagePct * 100:0}%");
                if (poisonChance > 0) lines.Add($"{poisonChance * 100:0}% 확률 추가타 30% + 독(매 턴 최대 체력 10%, 보스 5%)");
                if (doomBirdChance > 0) lines.Add($"{doomBirdChance * 100:0}% 확률 추가타 10%");
                if (kamusariChance > 0) lines.Add($"{kamusariChance * 100:0}% 확률 카무살이 50% + 상처");
                if (shockwavePct > 0) lines.Add($"충격파: 다른 적에게 {shockwavePct * 100:0}%");
                if (repeatChance > 0) lines.Add($"{repeatChance * 100:0}% 확률 한 번 더 발동(턴당 1회)");
                if (suppression) lines.Add("제압복: 맞은 적 1턴 기절(5턴마다)");
                if (hollowPurple) lines.Add($"허식: 체력 30%(보스 20%) 이하 적에게 턴마다 1~5 스택, {HollowExecute} 초과 시 처형");
            }
            if (heals && healBonusPct > 0) lines.Add($"치유 +{healBonusPct * 100:0}%");
            if (lines.Count == 0) return "";
            return "\n<color=#9fc3ff>[아이템·능력치]</color>\n<color=#cfe0ff>" + string.Join("\n", lines) + "</color>";
        }

        // 피해가 어떻게 쌓이는지: 기본 → 곱하는 순서대로 → 최종 → 치명타
        public List<string> DamageSteps(CharacterUnit owner, int raw, int final)
        {
            var steps = new List<string> { $"기본 피해 {raw}" };
            int i = owner.Position;
            float member = i >= 0 && i < memberAttackBonus.Length ? memberAttackBonus[i] : 0;
            if (!Mathf.Approximately(member, 0)) steps.Add($"× {1 + member:0.##}  약물방·도박장 (공격 {Signed(member)})");
            if (!Mathf.Approximately(itemAttackBonus, 0))
                steps.Add($"× {1 + itemAttackBonus:0.##}  아이템 합산 ({string.Join(" + ", itemAttackParts)})");
            if (!Mathf.Approximately(ampouleAttack, 0)) steps.Add($"× {1 + ampouleAttack:0.##}  앰플");
            if (i == stimulantIndex) steps.Add($"× {1 + stimulantBonus:0.##}  활력제 ({Signed(stimulantBonus)})");
            if (halfDamage.Contains(owner)) steps.Add("× 0.5  생명전이 부활");
            float buff = 0;
            foreach (var s in owner.Statuses)
            {
                if (s.Type == EffectType.AttackUp) buff += s.Amount / 100f;
                else if (s.Type == EffectType.AttackDown) buff -= s.Amount / 100f;
            }
            if (!Mathf.Approximately(buff, 0)) steps.Add($"× {1 + buff:0.##}  전투 버프·디버프 ({Signed(buff)})");
            steps.Add($"= <color=#ffd27a>{final}</color>");
            if (critChance > 0)
                steps.Add($"치명타 {critChance * 100:0}% 확률: × {CritMultiplier} → <color=#ff9a7a>{Mathf.RoundToInt(final * CritMultiplier)}</color>");
            else
                steps.Add($"치명타: 0% (찢어진 안대가 있으면 10% 확률로 × {CritMultiplier})");
            return steps;
        }

        // 대원 정보창: 공격·방어가 어떻게 쌓였는지 한눈에
        public string DescribeUnit(CharacterUnit unit)
        {
            if (unit == null) return "";
            int i = unit.Position;
            var lines = new List<string> { "<color=#9fc3ff>[아이템·능력치 중첩]</color>" };
            float member = i >= 0 && i < memberAttackBonus.Length ? memberAttackBonus[i] : 0;
            string atk = $"공격 ×{AttackMultiplier(unit):0.##}";
            var parts = new List<string>();
            if (!Mathf.Approximately(member, 0)) parts.Add($"약물·도박 ×{1 + member:0.##}");
            if (!Mathf.Approximately(itemAttackBonus, 0)) parts.Add($"아이템 ×{1 + itemAttackBonus:0.##}");
            if (!Mathf.Approximately(ampouleAttack, 0)) parts.Add($"앰플 ×{1 + ampouleAttack:0.##}");
            if (i == stimulantIndex) parts.Add($"활력제 ×{1 + stimulantBonus:0.##}");
            if (halfDamage.Contains(unit)) parts.Add("부활 ×0.5");
            lines.Add(parts.Count > 0 ? atk + " = " + string.Join(" × ", parts) : atk);
            int def = i >= 0 && i < memberDefensePct.Length ? memberDefensePct[i] : 0;
            float dBonus = i >= 0 && i < memberDefenseBonus.Length ? memberDefenseBonus[i] : 0;
            var guard = new List<string> { $"방어력 {def}% → ×{1 - def / 100f:0.##}" };
            if (!Mathf.Approximately(dBonus, 0)) guard.Add($"약물·도박 ÷{1 + dBonus:0.##}");
            if (itemGuard > 0) guard.Add($"아이템 ×{1 - itemGuard:0.##} ({string.Join(" + ", itemGuardParts)})");
            lines.Add($"받는 피해 ×{DamageTaken(unit):0.##} = " + string.Join(", ", guard));
            lines.Add(critChance > 0 ? $"치명타 {critChance * 100:0}% · 피해 ×{CritMultiplier}" : $"치명타 0% (치명타는 피해 ×{CritMultiplier})");
            return string.Join("\n", lines);
        }

        private static string Signed(float v) => (v >= 0 ? "+" : "") + Mathf.RoundToInt(v * 100) + "%";

        internal bool UseSuppression()
        {
            if (!suppression || turn < suppressionReadyTurn) return false;
            suppressionReadyTurn = turn + 5;
            Note("제압복: 적 기절");
            return true;
        }

        internal bool UseRepeat()
        {
            if (repeatChance <= 0 || repeatedThisTurn || Roll() >= repeatChance) return false;
            repeatedThisTurn = true;
            Note("적응성 회로: 마지막 공격 재사용");
            return true;
        }
    }
}
