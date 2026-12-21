using System;
using System.Collections.Generic;
using UnityEngine;
using BattleSystem;

// 배치도(FloorMapScreen)와 전투(Assets/Battle, BattleSystem)를 잇는다.
//  - 전투방에 처음 들어가면 BattleLauncher로 전투 씬을 겹쳐(Additive) 연다.
//  - 지금 편성(RunParty)의 대원을 이름으로 전투 캐릭터에 맞추고, 남은 체력 비율을 넘긴다.
//  - 전투가 끝나 맵으로 돌아오면 전투 후 체력 비율을 RunParty에 돌려준다.
// 전투 중에는 메인 메뉴 캔버스와 메인 카메라를 꺼서 전투 화면만 보이게 한다.
public static class BattleBridge
{
    public static bool InBattle { get; private set; }
    /// <summary>전투 BGM과 가방 창 글꼴(배치도가 전투를 열기 전에 넣어 준다)</summary>
    public static AudioClip Music;
    public static TMPro.TMP_FontAsset Font;
    /// <summary>전투 씬이 떠서 전투가 시작됐는지(페이드 인을 이때까지 미룬다)</summary>
    public static bool BattleReady
    {
        get { var bm = UnityEngine.Object.FindFirstObjectByType<BattleManager>(); return bm != null && bm.Phase != BattlePhase.Waiting; }
    }
    /// <summary>지난 전투를 포기하고 나왔는지</summary>
    public static bool Forfeited { get; private set; }

    // 전투 중 Esc: 전투 쪽 일시정지 창을 열고 닫는다
    public static void TogglePause()
    {
        var bm = UnityEngine.Object.FindFirstObjectByType<BattleManager>();
        if (bm == null || bm.HasEnded || bm.Phase == BattlePhase.Waiting) return;
        bm.SetPaused(!bm.IsPaused);
    }

    // 전투 포기(검증·버튼 공용)
    public static bool Forfeit()
    {
        var bm = UnityEngine.Object.FindFirstObjectByType<BattleManager>();
        return bm != null && bm.Forfeit();
    }
    /// <summary>지난 전투에서 발동한 아이템 효과 기록</summary>
    public static string[] LastLog { get; private set; } = new string[0];
    private static Action<BattleResult> pending;
    private static Canvas hiddenCanvas;
    private static Camera hiddenCamera;
    private static bool musicWasPlaying;
    private static AudioSource music;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { InBattle = false; pending = null; hiddenCanvas = null; hiddenCamera = null; music = null; }

    // 지금 편성에 맞는 전투 캐릭터들(이름이 같은 것). 하나라도 없으면 null.
    public static BattleSystem.CharacterData[] MatchParty(BattleSettings settings)
    {
        if (settings == null || settings.availableParty == null) return null;
        var members = RunParty.Members;
        if (members.Count != BattleSettings.PartySize) return null;
        var result = new BattleSystem.CharacterData[members.Count];
        for (int i = 0; i < members.Count; i++)
        {
            result[i] = Array.Find(settings.availableParty, c => c != null && c.displayName == members[i].Name);
            if (result[i] == null) return null;
        }
        return result;
    }

    // 전투 시작. 실패하면 false(그때는 맵에서 그냥 통과시킨다).
    public static bool Start(BattleSettings settings, int mapFloor, Canvas menuCanvas, Action<BattleResult> onEnd, BattleSystem.CharacterData[] enemies = null)
    {
        if (InBattle || BattleSession.IsBattleInProgress || !BattleSettings.IsValidFloor(mapFloor)) return false;
        var party = MatchParty(settings);
        if (party == null) { Debug.LogWarning("[BattleBridge] 편성 대원에 맞는 전투 캐릭터가 없습니다."); return false; }
        if (!BattleSession.ResetParty(party)) return false;
        var members = RunParty.Members;
        for (int i = 0; i < members.Count; i++)
        {
            float ratio = members[i].MaxHp > 0 ? (float)members[i].hp / members[i].MaxHp : 1f;
            BattleSession.SetPartyHealth(i, Mathf.Max(1, Mathf.RoundToInt(ratio * party[i].maxHealth)));
        }

        BattleLoadout.Current = BuildLoadout();
        BattleLoadout.Current.displayFloor = mapFloor; // 전투 화면 왼쪽 위에 맵의 층이 보이게
        BattleLoadout.SfxVolume = GameSettings.Current.sfx;
        pending = onEnd;
        BattleLauncher.OnBattleEnded += Finished;
        // 전투 씬이 뜨기 전에 메인 카메라를 꺼야 전투 씬이 자기 카메라를 쓴다.
        hiddenCamera = Camera.main;
        if (hiddenCamera != null) hiddenCamera.enabled = false;
        hiddenCanvas = menuCanvas;
        if (hiddenCanvas != null) hiddenCanvas.enabled = false;
        var menuMusic = UnityEngine.Object.FindFirstObjectByType<MenuMusic>();
        music = menuMusic != null ? menuMusic.GetComponent<AudioSource>() : null;
        musicWasPlaying = music != null && music.isPlaying;
        if (musicWasPlaying) music.Pause();
        InBattle = true;
        BattleOverlay.Create(Music, Font); // 전투 BGM + 가방 버튼
        if (BattleLauncher.StartBattle(new BattleRequest { Floor = mapFloor, Enemies = enemies })) return true;
        Restore();
        BattleLauncher.OnBattleEnded -= Finished;
        pending = null;
        BattleLoadout.Current = null;
        return false;
    }

    // 지금 가진 아이템과 대원 능력치(약물방·도박장), 빈사를 전투 보정치로
    public static BattleLoadout BuildLoadout()
    {
        var l = new BattleLoadout();
        var have = new HashSet<string>();
        foreach (var item in RunInventory.Items) if (item != null && !string.IsNullOrEmpty(item.id)) have.Add(item.id);
        bool Has(string id) => have.Contains(id);

        float attack = (Has("bitter_root") ? .4f : 0) + (Has("toy_sword") ? .07f : 0) + (Has("yonko_penguin") ? .5f : 0) + (Has("sorcerer_penguin") ? .3f : 0);
        // 설명용: 어떤 아이템이 얼마나 더해졌는지
        void Part(List<string> list, string id, string name, float pct) { if (Has(id)) list.Add($"{name} {(pct >= 0 ? "+" : "")}{Mathf.RoundToInt(pct * 100)}%"); }
        Part(l.itemAttackParts, "bitter_root", "쓴 뿌리", .4f);
        Part(l.itemAttackParts, "toy_sword", "장난감 칼", .07f);
        Part(l.itemAttackParts, "yonko_penguin", "사황펭귄", .5f);
        Part(l.itemAttackParts, "sorcerer_penguin", "고죠펭귄", .3f);
        Part(l.itemGuardParts, "blood_sword", "마검", .2f);
        Part(l.itemGuardParts, "penguin_doll", "펭귄인형", .05f);
        Part(l.itemGuardParts, "red_blanket", "빨간 담요", .15f);
        Part(l.itemGuardParts, "emperor_penguin", "황제펭귄", .4f);
        l.itemAttackBonus = attack;
        float hp = (Has("bitter_root") ? -.2f : 0) + (Has("dragon_breath") ? .1f : 0) + (Has("sorcerer_penguin") ? .3f : 0);
        float guard = Mathf.Min(.8f, (Has("blood_sword") ? .2f : 0) + (Has("penguin_doll") ? .05f : 0) + (Has("red_blanket") ? .15f : 0) + (Has("emperor_penguin") ? .4f : 0));
        l.itemGuard = guard;
        l.lifeStealPct = Has("blood_sword") ? .3f : 0;
        l.bonusDamagePct = Has("auto_pistol") ? .02f : 0;
        l.critChance = Has("torn_eyepatch") ? .1f : 0;
        l.enemyMissChance = Has("toy_crown") ? .05f : 0;
        l.turnEndHealPct = Has("gem_stamp") ? .3f : 0;
        l.healBonusPct = Has("black_blindfold") ? .05f : 0;
        l.poisonChance = Has("poison_flower") ? .2f : 0;
        l.doomBirdChance = Has("doom_bird") ? .1f : 0;
        l.shockwavePct = Has("red_orb") ? .1f : 0;
        l.kamusariChance = Has("yonko_penguin") ? .3f : 0;
        l.repeatChance = Has("adaptive_circuit") ? .07f : 0;
        l.suppression = Has("suppression_suit");
        l.purifier = Has("purifier");
        l.rebirthSeed = Has("rebirth_seed");
        l.lifeTransfer = Has("life_transfer");
        l.emperorPenguin = Has("emperor_penguin");
        l.stimulant = Has("stimulant");
        l.ampoule = Has("ampoule");
        l.hollowPurple = Has("sorcerer_penguin");

        var members = RunParty.Members;
        for (int i = 0; i < members.Count && i < 3; i++)
        {
            var m = members[i];
            l.attackMul[i] = Mathf.Max(0f, (1 + m.attackBonus) * (1 + attack));
            // 방어력: 받는 피해 감소 %. 약물방·도박장 방어 보정은 그 위에 나눈다(예: 도박장 +30% → ÷1.3)
            l.damageTakenMul[i] = Mathf.Max(0f, CharacterDefense.DamageFactor(m.data.defense) / Mathf.Max(.2f, 1 + m.defenseBonus) * (1 - guard));
            l.maxHpMul[i] = Mathf.Max(.05f, (1 + m.hpBonus) * (1 + hp));
            l.startStunTurns[i] = m.nearDeath ? Mathf.Max(0, m.stunTurns) : 0;
            l.baseAttack[i] = m.Attack;
            l.memberAttackBonus[i] = m.attackBonus;
            l.memberDefenseBonus[i] = m.defenseBonus;
            l.memberDefensePct[i] = m.data != null ? m.data.defense : 0;
        }
        return l;
    }

    private static void Finished(BattleResult result)
    {
        BattleLauncher.OnBattleEnded -= Finished;
        Restore();
        ScreenFade.FadeIn(.7f); // 전투 화면이 닫히고 배치도가 서서히 보인다
        Forfeited = !result.IsVictory && result.Party.Count > 0 && System.Linq.Enumerable.Any(result.Party, p => p.IsAlive);
        LastLog = BattleLoadout.Current != null ? BattleLoadout.Current.log.ToArray() : new string[0];
        BattleLoadout.Current = null;
        // 전투 후 체력 → 맵의 대원 체력(비율)
        var members = RunParty.Members;
        for (int i = 0; i < members.Count && i < result.Party.Count; i++)
        {
            var b = result.Party[i];
            float ratio = b.Data != null && b.Data.maxHealth > 0 ? (float)b.CurrentHealth / b.Data.maxHealth : 0f;
            members[i].hp = b.CurrentHealth <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(ratio * members[i].MaxHp), 1, members[i].MaxHp);
        }
        // 빈사는 한 번의 전투로 끝난다(그 전투에서 행동 불가 턴을 치렀다)
        foreach (var m in members) { m.nearDeath = false; m.stunTurns = 0; }
        var done = pending; pending = null;
        done?.Invoke(result);
    }

    private static void Restore()
    {
        InBattle = false;
        if (BattleOverlay.Instance != null) BattleOverlay.Instance.Close();
        if (hiddenCamera != null) hiddenCamera.enabled = true;
        if (hiddenCanvas != null) hiddenCanvas.enabled = true;
        if (musicWasPlaying && music != null) music.UnPause();
        hiddenCamera = null; hiddenCanvas = null; music = null; musicWasPlaying = false;
    }
}
