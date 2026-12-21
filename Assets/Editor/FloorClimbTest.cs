using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 전투를 켠 채로 1층부터 3층까지 탐사하고 4층 개발 중 안내와 크레딧을 확인한다.
// 전투는 바로 승리 처리. 각 단계 상태를 로그에 남긴다.
[InitializeOnLoad]
public static class FloorClimbTest
{
    const string Active = "FloorClimbTest.Active";
    const string CaptureScreenshots = "FloorClimbTest.CaptureScreenshots";
    const string CaptureDragonOnly = "FloorClimbTest.CaptureDragonOnly";
    const string RecordDragonVideo = "FloorClimbTest.RecordDragonVideo";
    const string DragonVideoPath = "FloorClimbTest.DragonVideoPath";
    static MainMenuScreen menu;
    static int state, wait, ticks, lastFloor;
    static double deadline;
    static readonly List<string> log = new List<string>();
    static readonly HashSet<int> capturedFloors = new HashSet<int>();
    static bool presentationDone, presentationPassed;

    static FloorClimbTest() { EditorApplication.update += Tick; }

    [MenuItem("Tools/Main Menu/Run Floor Climb Test")]
    public static void Run() => Run(false);

    [MenuItem("Tools/Main Menu/Capture Floor Battles")]
    public static void RunWithScreenshots() => Run(true);

    [MenuItem("Tools/Main Menu/Install And Capture Dragon")]
    public static void InstallAndCaptureDragon()
    {
        BattleBossInstaller.InstallDragonSkills();
        BattleSoundInstaller.InstallKkwariSounds();
        Run(false, true);
    }

    [MenuItem("Tools/Main Menu/Record Dragon Battle")]
    public static void RecordDragonBattle() => Run(false, true, true);

    public static void InstallDragonSoundsAndRecord()
    {
        BattleSoundInstaller.InstallDragonSounds();
        Run(false, true, true, "Logs/Dragon-Battle-With-SFX.mp4");
    }

    static void Run(bool captureScreenshots, bool dragonOnly = false, bool recordVideo = false, string videoPath = "Logs/Dragon-Battle.mp4")
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainGameScene.unity");
        SessionState.SetBool(Active, true);
        SessionState.SetBool(CaptureScreenshots, captureScreenshots);
        SessionState.SetBool(CaptureDragonOnly, dragonOnly);
        SessionState.SetBool(RecordDragonVideo, recordVideo);
        SessionState.SetString(DragonVideoPath, videoPath);
        EditorApplication.EnterPlaymode();
    }

    static FloorMapScreen M => menu.floorMap;
    static void Log(string s) { log.Add(s); Debug.Log("CLIMB " + s); }

    static void Tick()
    {
        if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying) return;
        if (++ticks < 6) return;
        ticks = 0;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 400;
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("시간 초과 (state " + state + ")");
            Step();
        }
        catch (Exception e) { Finish(e); }
    }

    static void Step()
    {
        switch (state)
        {
            case 0:
                menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
                if (menu == null) return;
                ItemUnlocks.UseMemoryStore(true); MapDiscovery.UseMemoryStore(true);
                SpecialRoomPanel.QuitOverride = () => { };
                FloorMapScreen.SkipBattles = false;
                var crew = menu.characterSelect.roster.Take(3).ToList();
                RunSetup.Set(crew, null);
                menu.Show(MainMenuScreen.MenuPage.Map, null);
                CheckGamble(crew);
                M.Begin();
                lastFloor = 1;
                Log($"start floor={M.CurrentFloor} layout={M.Layout.id} run={string.Join(",", M.RunFloors.Select(f => f.id))} keyRoom={M.KeyRoom}");
                state = 1; return;
            case 1: // 다음 할 일 고르기
                if (Busy()) return;
                var L = M.Layout;
                int stairs = Array.FindIndex(L.rooms, r => r.hasStairs);
                int target = M.HasKey ? stairs : M.KeyRoom;
                if (M.CurrentRoom == target && M.HasKey)
                {
                    // 계단 방에 있다: 계단 창을 띄우고 버튼 누르기
                    M.Choose(M.CurrentRoom);
                    Log($"stairs popup title='{M.popupTitle.text}' button='{M.popupButtonLabel.text}' interactable={M.popupButton.interactable} active={M.popupButton.gameObject.activeInHierarchy} body='{M.popupBody.text.Replace("\n", " / ")}'");
                    if (!M.popupButton.gameObject.activeInHierarchy || !M.popupButton.interactable) throw new Exception("계단 버튼을 누를 수 없습니다");
                    M.popupButton.onClick.Invoke();
                    state = 3; wait = 0; return;
                }
                int next = NextStep(L, M.CurrentRoom, target);
                if (next < 0) throw new Exception($"문을 따라 갈 길이 없습니다 floor={M.CurrentFloor} layout={L.id} cur={M.CurrentRoom} target={target}");
                if (SessionState.GetBool(CaptureDragonOnly, false))
                    FloorMapScreen.SkipBattles = M.CurrentFloor < 2 || next != stairs;
                bool ok = M.Visit(next);
                Log($"F{M.CurrentFloor} visit {next} ({L.rooms[next].kind}{(L.rooms[next].hasStairs ? ",계단" : "")}{(next == M.KeyRoom ? ",열쇠" : "")}) ok={ok}");
                if (!ok) throw new Exception("방문 실패 " + next);
                state = 2; wait = 0; return;
            case 2: // 방문 후: 전투면 이기고, 끝날 때까지 기다린다
                var bm = UnityEngine.Object.FindFirstObjectByType<BattleSystem.BattleManager>();
                if (bm != null && bm.Phase == BattleSystem.BattlePhase.Player && !bm.HasEnded)
                {
                    if (ScreenFade.IsRunning) return;
                    Log($"  battle vs {string.Join(",", bm.Enemies.Select(e => e.Data.displayName))}");
                    var settings = M.battleSettings;
                    var boss = M.CurrentRoom == M.Layout.StairsRoom ? M.CurrentFloor == 2 ? settings.floor2Boss : M.CurrentFloor == 3 ? settings.floor3Boss : null : null;
                    var enemies = bm.Enemies.Select(e => e.Data).ToArray();
                    bool valid = boss != null ? enemies.Length == 1 && enemies[0] == boss
                        : enemies.All(e => (M.CurrentFloor != 2 && (e == settings.mutantRat || e == settings.enhancedMutantRat)) || (M.CurrentFloor != 1 && e == settings.kkwari));
                    if (bm.Floor != M.CurrentFloor || !valid) throw new Exception("층별 적 또는 보스 구성이 다릅니다: " + M.CurrentFloor);
                    if (boss == settings.floor3Boss && SessionState.GetBool(CaptureDragonOnly, false))
                    {
                        if (boss.idleMotion.frames.Length != 6 || boss.idleMotion.frames.Any(frame => frame == null) || boss.enemyActionsDisabled || boss.dragonPlumArrow == null)
                            throw new Exception("용 스탠딩 또는 스킬 설정이 다릅니다");
                        CheckDragonRules(boss, settings.availableParty[0]);
                        MainMenuVerification.SaveCamera(bm.gameObject.scene, "Logs/Battle-Dragon-Large.png");
                        Log("  captured Logs/Battle-Dragon-Large.png");
                    }
                    if (boss == settings.floor2Boss && SessionState.GetBool(CaptureDragonOnly, false))
                    {
                        var skill = boss.skill1;
                        if (skill.sound == null || skill.sound.name != "Kkwari_Gaze" || skill.effectStartSound == null || skill.effectStartSound.name != "Kkwari_Swing")
                            throw new Exception("꽈리 효과음이 연결되지 않았습니다");
                    }
                    // 일반 몬스터: 층마다 +30%(체력·공격). 보스: 체력은 정해 둔 값, 공격은 층마다 +20% × 보스 딜 배율
                    foreach (var enemy in bm.Enemies)
                    {
                        float hpMul = enemy.IsBoss ? 1f : settings.NormalEnemyMultiplier(M.CurrentFloor);
                        float atkMul = enemy.IsBoss ? settings.EnemyStatMultiplier(M.CurrentFloor) * settings.bossDamageMultiplier : hpMul;
                        int expectedHealth = Mathf.RoundToInt(enemy.Data.maxHealth * hpMul);
                        if (enemy.MaxHealth != expectedHealth || enemy.CurrentHealth != expectedHealth || enemy.CalculateAttackDamage(100) != Mathf.RoundToInt(100 * atkMul))
                            throw new Exception("층별 적 체력·공격력 배율이 다릅니다: " + enemy.DisplayName);
                    }
                    Log($"  enemy stats x{settings.NormalEnemyMultiplier(M.CurrentFloor):0.0}: {string.Join(", ", bm.Enemies.Select(e => e.DisplayName + " HP " + e.MaxHealth))}");
                    var turn = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).FirstOrDefault(t => t.text.Contains("턴 ·") || t.text.Contains("전투 준비"));
                    if (turn == null || !turn.text.StartsWith(M.CurrentFloor + "층")) throw new Exception($"전투 화면 층 표시가 맵 층({M.CurrentFloor})과 다릅니다: {(turn != null ? turn.text : "없음")}");
                    if (SessionState.GetBool(CaptureScreenshots, false) && (M.CurrentFloor == 1 || boss != null) && capturedFloors.Add(M.CurrentFloor))
                    {
                        string path = $"Logs/Battle-Floor{M.CurrentFloor}.png";
                        MainMenuVerification.SaveCamera(bm.gameObject.scene, path);
                        Log("  captured " + path);
                    }
                    if (boss == settings.floor3Boss && SessionState.GetBool(CaptureDragonOnly, false))
                    {
                        state = 5;
                        bm.StartCoroutine(CheckDragonPresentation(bm));
                        return;
                    }
                    typeof(BattleSystem.BattleManager).GetMethod("FinishBattle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .Invoke(bm, new object[] { BattleSystem.BattleOutcome.Victory });
                    return;
                }
                if (Busy() || ScreenFade.IsRunning) { if (++wait > 3000) throw new Exception("방문 후 멈춤: entering=" + M.EnteringBattle + " inBattle=" + BattleBridge.InBattle + " special=" + M.SpecialOpen); return; }
                if (M.SpecialOpen)
                {
                    if (M.special.Locked) M.special.root.SetActive(false);
                    else M.special.Close();
                    return;
                }
                Log($"  after: key={M.HasKey} popup='{M.popupTitle.text}'");
                state = 1; return;
            case 3: // 계단 버튼 뒤
                if (M.CurrentFloor == lastFloor) { if (++wait > 600) throw new Exception($"계단 버튼을 눌렀는데 층이 바뀌지 않았습니다 (F{M.CurrentFloor}, popup='{M.popupTitle.text}' / '{M.popupBody.text}')"); return; }
                lastFloor = M.CurrentFloor;
                if (M.floorBadge == null || !M.floorBadge.text.StartsWith(M.CurrentFloor + "층")) throw new Exception("왼쪽 위 층 표시가 틀렸습니다: " + (M.floorBadge != null ? M.floorBadge.text : "없음"));
                if (M.CurrentFloor == 4)
                {
                    if (!M.DevelopmentReached || M.Layout != null || !M.IsBusy) throw new Exception("4층 개발 중 상태가 아닙니다");
                    Log("4층 개발 중 안내 표시");
                    state = 4; return;
                }
                Log($"== climbed to floor {M.CurrentFloor} layout={M.Layout.id} room={M.CurrentRoom} start={M.Layout.StartRoom} key={M.HasKey} keyRoom={M.KeyRoom} busy={M.IsBusy}");
                state = 1; return;
            case 4:
                if (!M.CreditsVisible) return;
                if (!M.CreditsText.Contains("Team Prompt") || !M.CreditsText.Contains("노도균")) throw new Exception("크레딧 명단이 비어 있습니다");
                if (SessionState.GetBool(CaptureScreenshots, false) && capturedFloors.Count != 3) throw new Exception("층별 전투 사진이 모두 저장되지 않았습니다");
                M.HandleEscape();
                if (menu.Current != MainMenuScreen.MenuPage.Main) throw new Exception("크레딧에서 메인으로 돌아가지 못했습니다");
                Log("크레딧 표시 및 메인 화면 복귀 — 성공");
                Finish(null); return;
            case 5:
                if (!presentationDone) return;
                if (!presentationPassed) throw new Exception("용 전투 연출 확인에 실패했습니다");
                var dragonBattle = UnityEngine.Object.FindFirstObjectByType<BattleSystem.BattleManager>();
                typeof(BattleSystem.BattleManager).GetMethod("FinishBattle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(dragonBattle, new object[] { BattleSystem.BattleOutcome.Victory });
                state = 2; return;
        }
    }

    static System.Collections.IEnumerator CheckDragonPresentation(BattleSystem.BattleManager battle)
    {
        var dragon = battle.Enemies[0];
        var data = dragon.Data;
        var hit = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        var executor = new BattleSystem.EffectExecutor(battle.Allies, battle.Enemies, battle.Gauge, null);
        var perform = typeof(BattleSystem.BattleManager).GetMethod("PerformSkill", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        void HitDragon(int amount) { hit.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, amount) }; executor.Execute(battle.Allies[0], hit, dragon, false); }
        bool recordVideo = SessionState.GetBool(RecordDragonVideo, false);
        BattleVideoRecorder recorder = null;
        Coroutine recording = null;
        var phase = typeof(BattleSystem.BattleManager).GetProperty("Phase");
        var fighter = battle.Allies.First(a => a.Data.name == "ChaIseol");
        var tank = battle.Allies.First(a => a.Data.name == "Turtle");
        System.Collections.IEnumerator UseSkill(BattleSystem.CharacterUnit unit, BattleSystem.SkillData skill, BattleSystem.CharacterUnit target) =>
            (System.Collections.IEnumerator)perform.Invoke(battle, new object[] { unit, skill, target, unit.IsAlly });
        try
        {
            if (recordVideo)
            {
                recorder = new BattleVideoRecorder(battle.gameObject.scene, SessionState.GetString(DragonVideoPath, "Logs/Dragon-Battle.mp4"));
                recording = battle.StartCoroutine(recorder.Capture());
                yield return new WaitForSeconds(1.2f);
            }
            foreach (var skill in new[] { data.skill1, data.skill2, data.skill3, data.dragonPlumArrow, data.ultimateSkill })
            {
                if (skill == data.dragonPlumArrow)
                {
                    if (recordVideo)
                    {
                        battle.Turns.BeginPlayerTurn();
                        phase.SetValue(battle, BattleSystem.BattlePhase.ResolvingPlayer);
                        yield return UseSkill(fighter, fighter.Data.skill3, dragon);
                        yield return UseSkill(fighter, fighter.Data.skill2, dragon);
                        if (!dragon.Dragon.ArrowReady) yield return UseSkill(tank, tank.Data.skill1, dragon);
                        if (!dragon.Dragon.ArrowReady) yield return UseSkill(fighter, fighter.Data.skill1, dragon);
                    }
                    else HitDragon(100);
                    if (BattleSystem.EnemyAI.ChooseSkill(dragon) != skill) throw new Exception("실전에서 역린 반격이 선택되지 않았습니다");
                }
                if (skill == data.ultimateSkill)
                {
                    if (recordVideo)
                    {
                        battle.Turns.BeginPlayerTurn();
                        phase.SetValue(battle, BattleSystem.BattlePhase.ResolvingPlayer);
                        yield return UseSkill(fighter, fighter.Data.ultimateSkill, dragon);
                        yield return UseSkill(tank, tank.Data.skill3, dragon);
                        while (dragon.CurrentHealth > dragon.MaxHealth / 2) yield return UseSkill(fighter, fighter.Data.skill3, dragon);
                    }
                    else HitDragon(dragon.CurrentHealth - dragon.MaxHealth / 2 + 35);
                    if (BattleSystem.EnemyAI.ChooseSkill(dragon) != skill) throw new Exception("실전에서 진화가 선택되지 않았습니다");
                }
                if (recordVideo)
                {
                    if (skill == data.skill2 || skill == data.skill3) battle.Turns.BeginPlayerTurn();
                    phase.SetValue(battle, BattleSystem.BattlePhase.Enemy);
                }
                var target = skill == data.skill1 ? battle.Allies.OrderByDescending(a => a.CurrentHealth).First()
                    : BattleSystem.EnemyAI.ChooseTarget(dragon, skill, battle.Allies, battle.Enemies);
                bool captured = false, impacted = false;
                string suffix = skill == data.skill1 ? "Charge" : skill == data.skill2 ? "Roar" : skill == data.skill3 ? "ReverseScale" : skill == data.dragonPlumArrow ? "PlumArrow" : "Evolution";
                void Capture(BattleSystem.CharacterUnit caster, BattleSystem.SkillData current, BattleSystem.CharacterUnit[] targets, BattleSystem.SkillTimeline timeline, float elapsed)
                {
                    float moment = skill == data.dragonPlumArrow ? timeline.LaunchTime + timeline.FlightDuration * .65f
                        : skill == data.skill2 ? 1.1f : timeline.HitTime;
                    if (!captured && current == skill && elapsed >= moment)
                    {
                        captured = true;
                        if (!recordVideo) MainMenuVerification.SaveCamera(battle.gameObject.scene, $"Logs/Battle-Dragon-{suffix}.png");
                    }
                }
                void Impact(BattleSystem.CharacterUnit caster, BattleSystem.SkillData current, BattleSystem.CharacterUnit[] targets) { if (current == skill) impacted = true; }
                void VerifySound(BattleSystem.CharacterUnit caster, BattleSystem.SkillData current)
                {
                    if (current != skill || (skill != data.skill3 && skill != data.dragonPlumArrow)) return;
                    string expectedSound = skill == data.skill3 ? "Dragon_ReverseScale" : "Dragon_PlumArrow";
                    if (skill.sound == null || skill.sound.name != expectedSound || battle.audioSource == null)
                        throw new Exception("용 효과음 재생 연결 실패: " + skill.displayName);
                    Log("  실제 스킬 효과음 재생: " + skill.sound.name);
                }
                battle.SkillTimelineUpdated += Capture;
                battle.SkillImpact += Impact;
                battle.SkillAnimationStarted += VerifySound;
                yield return (System.Collections.IEnumerator)perform.Invoke(battle, new object[] { dragon, skill, target, false });
                battle.SkillTimelineUpdated -= Capture;
                battle.SkillImpact -= Impact;
                battle.SkillAnimationStarted -= VerifySound;
                if (!captured || !impacted) throw new Exception("실제 스킬 연출 또는 타격 누락: " + skill.displayName);
                Log("  실제 스킬 연출 및 타격: " + skill.displayName);
                if (recordVideo) yield return new WaitForSeconds(.35f);
            }
            if (recordVideo)
            {
                yield return new WaitForSeconds(1.7f);
                if (recorder.Frames < 90) throw new Exception("녹화된 프레임이 너무 적습니다");
                Log($"  전투 영상 녹화: {recorder.Frames}프레임");
            }
            else MainMenuVerification.SaveCamera(battle.gameObject.scene, "Logs/Battle-Dragon-Evolved.png");
            presentationPassed = true;
        }
        finally
        {
            if (recording != null) battle.StopCoroutine(recording);
            recorder?.Dispose();
            UnityEngine.Object.DestroyImmediate(hit);
            presentationDone = true;
        }
    }

    static void CheckDragonRules(BattleSystem.CharacterData data, BattleSystem.CharacterData allyData)
    {
        var oldLoadout = BattleSystem.BattleLoadout.Current;
        var randomState = UnityEngine.Random.state;
        BattleSystem.BattleLoadout.Current = null;
        var hit = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        try
        {
            var dragon = new BattleSystem.CharacterUnit(data, false, 0, data.maxHealth);
            var allies = new List<BattleSystem.CharacterUnit> { new BattleSystem.CharacterUnit(allyData, true, 0, allyData.maxHealth), new BattleSystem.CharacterUnit(allyData, true, 1, allyData.maxHealth) };
            var enemies = new List<BattleSystem.CharacterUnit> { dragon };
            var executor = new BattleSystem.EffectExecutor(allies, enemies, new BattleSystem.UltimateGauge(100, .5f), null);
            void RequireDragon(bool condition, string message) { if (!condition) throw new Exception(message); }
            void ModelTurn(string name) => typeof(BattleSystem.DragonBattleState).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(dragon.Dragon, null);
            void Hit(int amount) { hit.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, amount) }; executor.Execute(allies[0], hit, dragon, false); }
            void Act(BattleSystem.SkillData skill, BattleSystem.CharacterUnit target) { executor.Execute(dragon, skill, target, false); BattleSystem.EnemyAI.RecordSkillUsed(dragon, skill); }

            Hit(20);
            RequireDragon(dragon.Dragon.AccumulatedDamage == 0, "역린 생성 전 피해가 누적되었습니다");
            ModelTurn("BeginTurn"); Act(data.skill3, dragon); ModelTurn("EndTurn");
            RequireDragon(dragon.Dragon.ScaleTurns == 2 && dragon.Dragon.Cooldown == 4, "역린 생성 상태가 잘못되었습니다");
            Hit(60); ModelTurn("BeginTurn");
            RequireDragon(!dragon.Dragon.ArrowReady && dragon.Dragon.Cooldown == 3, "100 미만에서 화살이 발동했습니다");
            ModelTurn("EndTurn"); Hit(40); ModelTurn("BeginTurn");
            RequireDragon(BattleSystem.EnemyAI.ChooseSkill(dragon) == data.dragonPlumArrow, "누적 피해 100에서 화살이 발동하지 않았습니다");
            var target = BattleSystem.EnemyAI.ChooseTarget(dragon, data.dragonPlumArrow, allies, enemies);
            RequireDragon(allies.Contains(target), "화살 대상이 잘못되었습니다");
            int hp = target.CurrentHealth;
            Act(data.dragonPlumArrow, target); ModelTurn("EndTurn");
            RequireDragon(target.CurrentHealth == hp - 30 && target.CalculateAttackDamage(100) == 90 && dragon.Dragon.AccumulatedDamage == 0 && !dragon.Dragon.ArrowReady, "매화 화살 피해, 공격 감소 또는 누적 초기화가 잘못되었습니다");
            ModelTurn("BeginTurn"); RequireDragon(!dragon.Dragon.CanCreateScale, "역린 쿨타임이 너무 일찍 끝났습니다");
            ModelTurn("EndTurn"); ModelTurn("BeginTurn"); RequireDragon(dragon.Dragon.CanCreateScale, "역린 4턴 쿨타임이 잘못되었습니다");
            executor.TickEndOfTurn(allies); RequireDragon(target.CalculateAttackDamage(100) == 90, "화살 감소가 너무 일찍 풀렸습니다");
            executor.TickEndOfTurn(allies); RequireDragon(target.CalculateAttackDamage(100) == 100, "화살 감소가 2턴 후 풀리지 않았습니다");

            var hpBefore = allies.Select(a => a.CurrentHealth).ToArray();
            Act(data.skill2, null);
            RequireDragon(allies.Select((a, i) => a.CurrentHealth == hpBefore[i] - 18).All(x => x), "용 로어가 모든 아군을 공격하지 않았습니다");
            Hit(120);
            RequireDragon(BattleSystem.EnemyAI.ChooseSkill(dragon) == data.ultimateSkill, "체력 절반 이하 진화가 발동하지 않았습니다");
            Act(data.ultimateSkill, dragon);
            executor.TickEndOfTurn(enemies);
            RequireDragon(dragon.Dragon.Evolved && dragon.CalculateAttackDamage(100) == 130, "진화 공격력 +30%가 잘못되었습니다");
            RequireDragon(BattleSystem.EnemyAI.ChooseSkill(dragon) != data.ultimateSkill, "진화가 반복해서 발동했습니다");
            Log("용 스킬 규칙 확인: 역린 2턴·누적 100·쿨타임 4턴, 화살 공격력 -10%, 로어 전체 공격, 진화 +30%");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hit);
            BattleSystem.BattleLoadout.Current = oldLoadout;
            UnityEngine.Random.state = randomState;
        }
    }

    static void CheckGamble(List<CharacterData> crew)
    {
        var previous = UnityEngine.Random.state;
        try
        {
            for (int choice = 0; choice < 2; choice++)
            {
                bool sawWin = false, sawLoss = false;
                for (int seed = 0; seed < 20 && (!sawWin || !sawLoss); seed++)
                {
                    RunParty.Begin(crew);
                    M.special.Open(M, -1, "도박장", null);
                    if (!M.special.body.text.Contains("30%")) throw new Exception("도박장 안내에 30%가 없습니다");
                    UnityEngine.Random.InitState(seed);
                    M.special.Gamble(choice);
                    bool win = RunParty.Members.All(m => Mathf.Approximately(m.attackBonus, .3f) && Mathf.Approximately(m.defenseBonus, .3f) && Mathf.Approximately(m.hpBonus, .3f));
                    bool loss = RunParty.Members.Count(m => m.nearDeath && m.hp == 1 && m.stunTurns == 2) == 1;
                    if (win == loss) throw new Exception("도박장 성공 또는 실패 효과가 다릅니다");
                    sawWin |= win;
                    sawLoss |= loss;
                    M.special.Close();
                }
                if (!sawWin || !sawLoss) throw new Exception($"도박장 {choice + 1}번 카드에서 두 결과를 확인하지 못했습니다");
            }
            Log("도박장 1·2번 카드: 능력치 +30% 및 빈사 효과 확인");
        }
        finally { UnityEngine.Random.state = previous; }
    }

    // 문으로 이어진 방을 따라 target까지 가는 첫 칸
    static int NextStep(FloorLayout L, int from, int target)
    {
        var prev = new Dictionary<int, int> { [from] = -1 };
        var q = new Queue<int>(); q.Enqueue(from);
        while (q.Count > 0)
        {
            int r = q.Dequeue();
            if (r == target) break;
            for (int n = 0; n < L.rooms.Length; n++)
                if (!prev.ContainsKey(n) && L.Connected(r, n)) { prev[n] = r; q.Enqueue(n); }
        }
        if (!prev.ContainsKey(target)) return -1;
        int step = target;
        while (prev[step] != from) step = prev[step];
        return step;
    }

    static bool Busy() => M.IsBusy && !M.SpecialOpen || BattleBridge.InBattle || M.EnteringBattle || M.Fusing;

    static void Finish(Exception e)
    {
        SessionState.SetBool(Active, false);
        SessionState.SetBool(CaptureScreenshots, false);
        SessionState.SetBool(CaptureDragonOnly, false);
        SessionState.SetBool(RecordDragonVideo, false);
        FloorMapScreen.SkipBattles = false;
        ItemUnlocks.UseMemoryStore(false); MapDiscovery.UseMemoryStore(false);
        SpecialRoomPanel.QuitOverride = null;
        System.IO.File.WriteAllLines("Logs/floor-climb.txt", log);
        if (e != null) Debug.LogException(e); else Debug.Log("FLOOR_CLIMB_PASS");
        EditorApplication.Exit(e == null ? 0 : 1);
    }
}
