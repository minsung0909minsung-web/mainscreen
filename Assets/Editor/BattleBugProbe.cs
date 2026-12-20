using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using BattleSystem;

// 전투 버그 재현용: 3층 쥐·꽈리 전투를 실제로 열고, 적이 토드 방어막을 연달아 때릴 때와
// 아군이 각 적을 때릴 때의 체력·방어막 변화, 화면 클릭 대상(적 그림 겹침)을 기록한다.
// Tools > Main Menu > Run Battle Bug Probe  → Logs/battle-probe.txt
[InitializeOnLoad]
public static class BattleBugProbe
{
    const string Active = "BattleBugProbe.Active";
    static int state, ticks;
    static double deadline;
    static MainMenuScreen menu;
    static readonly List<string> log = new List<string>();
    static bool done, passed;

    static BattleBugProbe() { EditorApplication.update += Tick; }

    [MenuItem("Tools/Main Menu/Run Battle Bug Probe")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainGameScene.unity");
        SessionState.SetBool(Active, true);
        EditorApplication.EnterPlaymode();
    }

    static void Log(string s) { log.Add(s); Debug.Log("PROBE " + s); }

    static void Tick()
    {
        if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying) return;
        if (++ticks < 6) return;
        ticks = 0;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 240;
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
                var roster = menu.characterSelect.roster;
                var crew = roster.Where(c => c.name.Contains("TODD")).Concat(roster.Where(c => !c.name.Contains("TODD"))).Take(3).ToList();
                RunSetup.Set(crew, null);
                menu.Show(MainMenuScreen.MenuPage.Map, null);
                menu.floorMap.Begin();
                var s = menu.floorMap.battleSettings;
                bool ok = BattleBridge.Start(s, 3, menu.floorMap.GetComponentInParent<Canvas>().rootCanvas, r => { },
                    new[] { s.mutantRat, s.mutantRat, s.kkwari });
                Log("battle start ok=" + ok + " crew=" + string.Join(",", crew.Select(c => c.name)));
                state = 1; return;
            case 1:
                var bm = UnityEngine.Object.FindFirstObjectByType<BattleManager>();
                if (bm == null || bm.Phase != BattlePhase.Player || bm.HasEnded || ScreenFade.IsRunning) return;
                state = 2;
                bm.StartCoroutine(Probe(bm));
                return;
            case 2:
                if (!done) return;
                Finish(passed ? null : new Exception("재현 확인 실패 — 로그 참고"));
                return;
        }
    }

    static IEnumerator Probe(BattleManager bm)
    {
        var perform = typeof(BattleManager).GetMethod("PerformSkill", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var phase = typeof(BattleManager).GetProperty("Phase");
        IEnumerator Use(CharacterUnit u, SkillData sk, CharacterUnit t) => (IEnumerator)perform.Invoke(bm, new object[] { u, sk, t, u.IsAlly });
        var feedbacks = new List<string>();
        bm.FeedbackProduced += f => feedbacks.Add($"{f.Target.DisplayName}:{f.Kind}:{f.Amount}");
        bool ok = true;
        yield return new WaitForSeconds(.5f);

        var toad = bm.Allies.First(a => a.Data.name == "Turtle");
        Log("enemies: " + string.Join(", ", bm.Enemies.Select((e, i) => $"#{i} {e.DisplayName} HP {e.CurrentHealth}/{e.MaxHealth} atk100={e.CalculateAttackDamage(100)}")));

        // 1) 토드 방어막 → 적 3명이 차례로 토드를 때림 (실제 연출 경로)
        phase.SetValue(bm, BattlePhase.ResolvingPlayer);
        yield return Use(toad, toad.Data.skill2, toad);
        Log($"toad after skill2: HP {toad.CurrentHealth} shield {toad.Shield} taunt={toad.Statuses.Any(st => st.Type == EffectType.Taunt)}");
        yield return null;
        var toadView = UnityEngine.Object.FindObjectsByType<CharacterView>(FindObjectsSortMode.None).First(v => v.Unit == toad);
        var tauntIcon = toadView.GetComponentsInChildren<StatusIconView>(true).FirstOrDefault(ic => ic.Type == EffectType.Taunt);
        string tauntState = toadView.GetComponentsInChildren<UnityEngine.UI.Text>(true).FirstOrDefault(t => t.name == "Status")?.text;
        Log($"toad taunt icon={(tauntIcon != null && tauntIcon.gameObject.activeInHierarchy)} state='{tauntState}'");
        if (tauntIcon == null || !tauntIcon.gameObject.activeInHierarchy || tauntState == null || !tauntState.Contains("도발")) { ok = false; Log("  !! 도발 표시가 없음"); }
        phase.SetValue(bm, BattlePhase.Enemy);
        for (int i = 0; i < bm.Enemies.Count; i++)
        {
            var e = bm.Enemies[i];
            int hp = toad.CurrentHealth, sh = toad.Shield;
            feedbacks.Clear();
            var seen = new HashSet<string>();
            bool running = true;
            IEnumerator Wrap() { yield return Use(e, e.Data.skill1, toad); running = false; }
            bm.StartCoroutine(Wrap());
            while (running)
            {
                foreach (var pp in UnityEngine.Object.FindObjectsByType<DamagePopup>(FindObjectsSortMode.None)) seen.Add(pp.GetComponent<UnityEngine.UI.Text>().text);
                yield return null;
            }
            int lost = hp - toad.CurrentHealth + sh - toad.Shield;
            var popups = seen.ToList();
            Log($"enemy #{i} {e.DisplayName} → toad: HP {hp}->{toad.CurrentHealth} shield {sh}->{toad.Shield} lost={lost} fb=[{string.Join(" ", feedbacks)}] popups=[{string.Join(" | ", popups)}]");
            if (sh > 0 && !popups.Any(t => t.StartsWith("방어막 -"))) { ok = false; Log("  !! 방어막 흡수 표시가 없음"); }
            if (lost <= 0) { ok = false; Log("  !! 피해가 들어가지 않음"); }
            if (e.Data.name.Contains("Kkwari"))
            {
                Log($"  toad statuses after kkwari: [{string.Join(", ", toad.Statuses.Select(st => st.Description + " " + st.RemainingTurns + "t"))}]");
                if (!toad.Statuses.Any(st => st.IsGaze)) { ok = false; Log("  !! 꽈리의 시선이 걸리지 않음"); }
                int before = toad.CalculateAttackDamage(100);
                Log($"  toad atk100 with gaze = {before}");
            }
        }

        // 2) 아군이 각 적을 때림
        phase.SetValue(bm, BattlePhase.ResolvingPlayer);
        var fighter = bm.Allies.First(a => a.Data.name == "ChaIseol");
        for (int i = 0; i < bm.Enemies.Count; i++)
        {
            var e = bm.Enemies[i];
            if (!e.IsAlive) continue;
            int hp = e.CurrentHealth;
            feedbacks.Clear();
            yield return Use(fighter, fighter.Data.skill1, e);
            Log($"{fighter.DisplayName} → enemy #{i} {e.DisplayName}: HP {hp}->{e.CurrentHealth} fb=[{string.Join(" ", feedbacks)}]");
            if (e.CurrentHealth >= hp) { ok = false; Log("  !! 아군 피해가 들어가지 않음"); }
        }

        // 3) 화면에서 각 적 그림 가운데를 누르면 어느 적이 잡히는가
        var views = UnityEngine.Object.FindObjectsByType<CharacterView>(FindObjectsSortMode.None).Where(v => v.Unit != null && !v.Unit.IsAlly).ToList();
        var es = EventSystem.current;
        foreach (var v in views.OrderBy(v => v.Unit.Position))
        {
            var cam = v.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, v.VisualCenterWorld);
            var results = new List<RaycastResult>();
            es.RaycastAll(new PointerEventData(es) { position = screen }, results);
            var hitView = results.Select(r => r.gameObject.GetComponentInParent<CharacterView>()).FirstOrDefault(x => x != null);
            string got = hitView != null && hitView.Unit != null ? $"#{hitView.Unit.Position} {hitView.Unit.DisplayName}" : "없음";
            Log($"click center of #{v.Unit.Position} {v.Unit.DisplayName} → {got} (top={string.Join(">", results.Take(3).Select(r => r.gameObject.name))})");
            if (hitView != v) { ok = false; Log("  !! 다른 대상이 클릭됨"); }
        }
        MainMenuVerification.SaveCamera(bm.gameObject.scene, "Logs/Battle-Probe.png");
        passed = ok; done = true;
    }

    static void Finish(Exception e)
    {
        SessionState.SetBool(Active, false);
        ItemUnlocks.UseMemoryStore(false); MapDiscovery.UseMemoryStore(false);
        System.IO.File.WriteAllLines("Logs/battle-probe.txt", log);
        if (e != null) Debug.LogException(e); else Debug.Log("BATTLE_PROBE_PASS");
        EditorApplication.Exit(e == null ? 0 : 1);
    }
}
