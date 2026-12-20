using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MainMenuVerification
{
    private const string Active = "MainMenuVerification.Active";
    private static int ticks;
    private static double deadline;
    private static Camera previewCamera;
    private static RenderTexture target;
    private static Mouse mouse;
    private static SettingsMenu settings;
    private static MainMenuScreen menu;
    private static Vector2 clickPoint;
    static MainMenuVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            ticks = stepIndex = 0; steps = null; deadline = EditorApplication.timeSinceStartup + 180;
            mouse = InputSystem.AddDevice<Mouse>(); keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        };
    }
    public static void InstallAndRun() { MainMenuLayoutBuilder.Install(); Run(); }
    public static void Run()
    {
        SessionState.SetBool("MainMenuVerification.HadPrefs", PlayerPrefs.HasKey(GameSettings.PreferenceKey));
        SessionState.SetString("MainMenuVerification.Prefs", PlayerPrefs.GetString(GameSettings.PreferenceKey, ""));
        EditorSceneManager.OpenScene("Assets/Scenes/MainGameScene.unity");
        SessionState.SetBool(Active, true); EditorApplication.EnterPlaymode();
    }
    private static List<Action> steps;
    private static int stepIndex;
    private static int soundsBefore, gameSoundsBefore;
    private static bool quitCalled;
    private static List<CharacterData> keepParty = new List<CharacterData>();
    private static List<ItemData> keepItems = new List<ItemData>();
    private static Keyboard keyboard;
    private static void Tick()
    {
        if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying || mouse == null) return;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Timed out at step " + stepIndex);
            if (++ticks < 10) return;
            ticks = 0;
            if (steps == null) BuildSteps();
            if (stepIndex < steps.Count) steps[stepIndex++]();
        }
        catch (Exception error) { Finish(error); }
    }
    private static void BuildSteps()
    {
        steps = new List<Action>();
        steps.Add(() =>
        {
            ItemUnlocks.UseMemoryStore(true); // 검증 중 아이템 발견 기록은 저장하지 않는다(플레이어 기록 보호)
            menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
            settings = UnityEngine.Object.FindFirstObjectByType<SettingsMenu>();
            Require(menu != null && settings != null && settings.openButton == menu.settingsButton, "Settings button not connected");
            Require(!settings.transform.Find("OpenSettingsButton").gameObject.activeSelf, "Duplicate settings shortcut");
            foreach (var node in menu.GetComponentsInChildren<Transform>(true)) Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0, "Missing script: " + node.name);
            foreach (var text in menu.GetComponentsInChildren<Text>(true)) Require(text.font != null && text.font.HasCharacter('맵'), "Korean font unavailable: " + text.name);
            Require(menu.GetComponentsInChildren<MenuImageSlot>().Length == 1, "Map image slot required");
            var wallLogo = (menu.mainScreen.transform.Find("TerminalRoom/WallLogo") ?? menu.mainScreen.transform.Find("WallLogo"))?.GetComponent<PerspectiveImage>();
            Require(wallLogo != null && wallLogo.Texture != null, "Game logo must be on the door sign");
            Require(menu.startScreen && menu.loadScreen && menu.quitScreen && menu.archive && menu.codex && menu.floorMap && menu.doorButton && menu.charactersButton && menu.codexButton && menu.loadButton == null && menu.newGameButton && menu.startBackButton && menu.loadBackButton
                && menu.quitConfirmButton && menu.quitCancelButton && menu.loadSlotButtons.Length == 3, "Sub screen references missing");
            ExpectPage(MainMenuScreen.MenuPage.Main);
        });
        // 모든 버튼에 효과음: 캐릭터 버튼을 누르면 소리 한 번(UiSounds가 붙인 UiSoundHook)
        steps.Add(() => { UiSounds.ScanNow(); Require(menu.charactersButton.GetComponent<UiSoundHook>() && menu.startButton.GetComponent<NoUiSound>(), "UI sound hooks missing"); soundsBefore = MenuSfx.Played; });
        Click(() => menu.charactersButton);
        steps.Add(() => { Require(MenuSfx.Played == soundsBefore + 1, $"A button click must play one click sound ({MenuSfx.Played - soundsBefore})"); ExpectPage(MainMenuScreen.MenuPage.Characters); });
        Escape();
        steps.Add(() => { ExpectPage(MainMenuScreen.MenuPage.Main); soundsBefore = MenuSfx.Played; });
        // 설정 버튼은 누르는 순간 스스로 비활성이 되지만 소리는 나야 한다
        Click(() => menu.settingsButton);
        steps.Add(() => Require(settings.IsOpen && MenuSfx.Played == soundsBefore + 1, $"The settings button must click too ({MenuSfx.Played - soundsBefore})"));
        steps.Add(() => settings.Close());
        steps.Add(() => { if (settings.IsOpen) stepIndex--; });
        // 문에 마우스를 올리면 살짝 열린 그림이 겹친다
        steps.Add(() =>
        {
            var door = menu.startButton.GetComponent<DoorHoverOpen>();
            Require(door != null && door.openArt != null && door.Openness == 0f, "The start door needs its hover-open art");
            clickPoint = Center(menu.startButton);
            Require(TopHit(clickPoint) == menu.startButton.gameObject, "Door hit does not match its visible location");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint });
        });
        steps.Add(() => { if (menu.startButton.GetComponent<DoorHoverOpen>().Openness < 1f) stepIndex--; });
        steps.Add(() => Require(menu.startButton.GetComponent<DoorHoverOpen>().openArt.color.a > .99f, "Hovering the door must open it"));
        // 미리보기 카메라로 바꾸면 마우스가 문에서 벗어난 것으로 처리되므로, 찍는 동안만 열린 채로 둔다
        steps.Add(() => { menu.startButton.GetComponent<DoorHoverOpen>().forceOpen = true; PreparePreview(1920, 1080); });
        steps.Add(() =>
        {
            var d = menu.startButton.GetComponent<DoorHoverOpen>(); var img = (RawImage)d.openArt;
            SavePreview("Logs/MainMenu-DoorHover.png");
            d.forceOpen = false;
        });
        Click(() => menu.startButton);
        steps.Add(() => Require(ScreenFade.IsRunning && menu.Current == MainMenuScreen.MenuPage.Main && menu.startButton.GetComponent<DoorHoverOpen>().forceOpen, "The start door must fade out with the door held open"));
        steps.Add(() => { if (ScreenFade.IsRunning) stepIndex--; });
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.StartGame);
            Require(menu.characterSelect != null && menu.characterSelect.roster.Length >= 3, "Character roster missing");
            Require(!menu.newGameButton.interactable, "Deploy must stay locked until the party is full");
        });
        Screenshot("Logs/MainMenu-EmptyParty.png", 1920, 1080);
        SectorData firstSector = null;
        steps.Add(() => firstSector = menu.characterSelect.CurrentSector);
        Click(() => menu.characterSelect.nextSectorButton);
        steps.Add(() => Require(menu.characterSelect.CurrentSector != firstSector, "Sector navigation failed"));
        Click(() => menu.characterSelect.prevSectorButton);
        steps.Add(() => Require(menu.characterSelect.CurrentSector == firstSector, "Sector return failed"));
        // 잠긴 대원이 있을 때만: 눌러도 편성되지 않아야 한다
        steps.Add(() =>
        {
            var select = menu.characterSelect;
            int lockedIndex = System.Array.FindIndex(select.roster, c => !CharacterUnlocks.IsUnlocked(c));
            if (lockedIndex < 0) return;
            select.rosterSlots[lockedIndex].button.onClick.Invoke();
            Require(select.SelectedIndices.Count == 0, "Locked character must not join the party");
        });
        for (int i = 0; i < 3; i++) { int slot = i; Click(() => menu.characterSelect.rosterSlots[slot].button); }
        steps.Add(() => Require(menu.characterSelect.IsPartyFull && menu.newGameButton.interactable, "Party selection failed"));
        Screenshot("Logs/MainMenu-StartGame.png", 1920, 1080);
        // 출격 → 1층 배치도(화면 전체). 가 보지 않은 방은 그림자, 방을 누르면 확대 + 문 쪽에 방문하기 창.
        Click(() => menu.newGameButton);
        // 출격하면 시작 화면과 같은 철문이 닫히고, 닫혀 있는 동안 배치도로 바뀐 뒤 열린다
        steps.Add(() => Require(SceneDoorTransition.IsRunning && menu.Current == MainMenuScreen.MenuPage.StartGame, "Deploy must start the blast door transition"));
        steps.Add(() => { if (SceneDoorTransition.IsRunning) stepIndex--; });
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.Map);
            var m = menu.floorMap;
            Require(RunSetup.Party.Count == 3, "Party handoff missing");
            Require(m.floors.Length == 5 && m.CurrentFloor == 1 && m.CurrentRoom == m.Layout.StartRoom, "Run must start at the floor 1 entrance");
            Require(m.mapArt.ShapeCount == m.floors[0].artColors.Length && m.mapArt.ShapeCount > 1000 && m.FocusRoom < 0 && !m.PopupVisible && !m.IsPaused, "Floor 1 overview not shown");
            Require(m.FogAt(m.Neighbors()[0]) > .9f && m.FogAt(m.CurrentRoom) == 0f && m.fogImage.texture != null, "Unvisited rooms must be hidden in the dark");
            foreach (var layout in m.floors)
            {
                // 모든 방이 입구에서 문을 따라 갈 수 있어야 하고, 계단 방과 열쇠를 둘 전투방이 있어야 한다
                var seen = new HashSet<int> { layout.StartRoom }; var stack = new Stack<int>(seen);
                while (stack.Count > 0) { int u = stack.Pop(); for (int i = 0; i < layout.rooms.Length; i++) if (!seen.Contains(i) && layout.Connected(u, i)) { seen.Add(i); stack.Push(i); } }
                Require(seen.Count == layout.rooms.Length, layout.floor + "F has rooms that cannot be reached");
                Require(layout.crates.Length > 0, layout.floor + "F has no crates");
                Require(layout.StairsRoom >= 0 && layout.StairsRoom != layout.StartRoom, layout.floor + "F has no stairs");
                Require(layout.doorPoints.Length == layout.doors.Length, layout.floor + "F door positions missing");
                Require(System.Array.Exists(layout.rooms, r => r.kind == FloorRoomKind.Combat && !r.hasStairs), layout.floor + "F has no room for the key");
            }
            var all = new System.Text.StringBuilder("나무상자를열었다책상서랍에서찾았다선반위는비어있다서류뿐이먼지만쌓여이미뒤져본곳입니다0123456789어둠에가려길을알수없습니다이어진먼저다녀오세요을지나이로들어갑니다빈상자열어본상자가비어있습니다상자를열었다아이템개()커먼레어에픽레전더리미탐색구역문너머는아직어둡습니다이미다녀온방입니다지금방에서바로가는문이없습니다방문하기전투는준비중이라통과했습니다정리한입구로돌아왔습니다열쇠를찾았습니다!계단층으로탈출잠겨있습니다이어딘가에서야합니다로문을열수위는마지막일시정지계속하기설정메인으로있음없음대원·");
            foreach (var layout in m.floors) foreach (var r in layout.rooms) all.Append(r.name);
            foreach (var layout in m.floors) foreach (var s in layout.spots) all.Append(s.name).Append(s.found).Append(s.empty);
            all.Append("도감에새로기록되었다");
            all.Append("같은등급의아이템두개를골라넣으면한등급위만든다성공확률레어70%에픽30%레전더리10%실패하면다른합성나가기라벨이지워진앰풀줄지어있누구에게놓을까능력치하나가오르거나내린약물을놓았다공격력방어력최대체력+-낡은침상과식수배급기잠깐쉬어갈수것같다잃은회복쉬기잠시눈붙였다무전기에서잡음만흘러나온교대할대원없다단말기살아한명다른과내보낼대신부를물러나고합류했판돈테이블위카드두장엎어져모든올려주고빈사로만든어느쪽인지는모른다그냥번이되었다이대로전투에들어가면2턴동안아무것도못한벽의타이머10:00을가리키고이곳에서10분버티면대가없이무언가얻는다고한다버티는동안에는할없다시작중처음부터다시야포기하고보상배출기떨어졌하지만비어해킹당함SYSTEMCOMPROMISED외부제어권빼앗겼연결끊어집니다체력공격방어이미들른방입니다()·/→!?.,#$&@<>01ERROR");
            foreach (var c in RunSetup.Party) all.Append(c.displayName);
            Require(m.popupBody.font.HasCharacters(all.ToString(), out var missing, false, true), "Floor map font missing: " + (missing != null ? string.Join(" ", System.Array.ConvertAll(missing, u => char.ConvertFromUtf32((int)u))) : "?"));
        });
        Screenshot("Logs/FloorMap-1F.png", 1920, 1080);
        int target = -1;
        steps.Add(() => target = menu.floorMap.Neighbors()[0]);
        Click(() => menu.floorMap.AnchorCell(target).button);
        steps.Add(() => { if (!menu.floorMap.IsZoomSettled) stepIndex--; }); // 확대가 끝날 때까지
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.FocusRoom == target && m.VisitVisible && m.VisitTarget == target && !m.PopupVisible, "Clicking a room must zoom in and show only the 방문하기 button at the door");
            Require(m.CurrentRoom == m.Layout.StartRoom, "Clicking a room must not move before 방문하기");
            Require(m.viewport.localScale.x > 1.3f, "Room did not zoom in");
        });
        Screenshot("Logs/FloorMap-Zoom.png", 1920, 1080);
        steps.Add(() => { UiSounds.ScanNow(); soundsBefore = MenuSfx.Played; gameSoundsBefore = GameSfx.Played; });
        Click(() => menu.floorMap.visitButton);
        // 인게임 버튼은 메뉴 '딸깍' 대신 인게임 소리(문 열림)
        steps.Add(() => Require(MenuSfx.Played == soundsBefore && GameSfx.Played > gameSoundsBefore, $"In-game buttons must use in-game sounds (menu {MenuSfx.Played - soundsBefore}, game {GameSfx.Played - gameSoundsBefore})"));
        steps.Add(() => Require(menu.floorMap.CurrentRoom == target && menu.floorMap.IsCleared(target) && menu.floorMap.FogAt(target) == 0f, "방문하기 must move into the room and lift the darkness"));
        // 다녀온 방을 거치면 지금 방과 문이 없는 방에도 들어갈 수 있고, 어둠 너머의 방은 아직 못 간다
        steps.Add(() =>
        {
            var m = menu.floorMap; var layout = m.Layout;
            for (int i = 0; i < layout.rooms.Length; i++)
            {
                bool frontier = m.IsCleared(i) || layout.Connected(m.CurrentRoom, i);
                Require(i == m.CurrentRoom || m.CanTravel(i) == frontier, "Travel rule wrong for room " + i);
                Require(m.IsSelectable(i) == (i == m.CurrentRoom || frontier), "Selectable rule wrong for room " + i);
            }
            // 어둠 속의 이어지지 않은 방은 눌러도 아무 일도 없다
            int dark = System.Array.FindIndex(layout.rooms, r => true);
            for (int i = 0; i < layout.rooms.Length; i++) if (!m.IsSelectable(i)) { dark = i; break; }
            if (!m.IsSelectable(dark))
            {
                m.ZoomOut();
                m.Choose(dark);
                Require(m.FocusRoom == -1 && !m.PopupVisible && !m.VisitVisible, "A dark room that is not next to the current room must not be selectable");
            }
        });
        // 특수방 이름은 들어가 보기 전에는 보이지 않는다
        steps.Add(() =>
        {
            var m = menu.floorMap;
            SpecialRoomPanel.QuitOverride = () => quitCalled = true; // 해킹당함 방이 검증 중에 에디터를 끄지 않게
            Require(m.LabelCount > 0, "Special room labels missing");
            for (int i = 0; i < m.LabelCount; i++) Require(m.IsLabelShown(i) == m.IsCleared(m.LabelRoom(i)), "A special room name must stay hidden until visited (label " + i + ")");
            keepParty = new List<CharacterData>(RunSetup.Party); keepItems = new List<ItemData>(RunInventory.Items);
        });
        // 실제로 특수방에 들어가면 이름이 보이고 창이 뜬다. 나가기로 닫는다.
        steps.Add(() =>
        {
            var m = menu.floorMap; var layout = m.Layout;
            int room = System.Array.FindIndex(layout.rooms, r => r.kind == FloorRoomKind.Special && SpecialRoomPanel.KindOf(r.name) != "해킹당함");
            Require(room >= 0, "No special room on the floor");
            foreach (int step in m.PathTo(room)) Require(m.Visit(step), "Walking to a special room failed");
            Require(m.CurrentRoom == room && m.SpecialOpen && m.special.title.text == layout.rooms[room].name, "Entering a special room must open its window with the name");
            for (int i = 0; i < m.LabelCount; i++) if (m.LabelRoom(i) == room) Require(m.IsLabelShown(i), "The name must appear after entering");
        });
        Screenshot("Logs/FloorMap-Special.png", 1920, 1080);
        Click(() => menu.floorMap.special.closeButton);
        steps.Add(() => Require(!menu.floorMap.SpecialOpen && !menu.floorMap.IsBusy, "나가기 must close the special room window"));
        // 특수방 7종의 규칙
        steps.Add(() =>
        {
            var m = menu.floorMap; var sp = m.special;
            // 휴게실: 잃은 체력의 30/50/70%
            var mem = RunParty.Members[0]; mem.hp = 10; int lost = mem.MaxHp - 10;
            sp.Open(m, -1, "휴게실", null); Require(sp.IsOpen && sp.options[0].gameObject.activeSelf, "Rest room window");
            sp.Rest(); int healed = mem.hp - 10;
            Require(healed == Mathf.CeilToInt(lost * .3f) || healed == Mathf.CeilToInt(lost * .5f) || healed == Mathf.CeilToInt(lost * .7f), "Rest must heal 30/50/70% of lost HP, healed " + healed + " of " + lost);
            // 약물방: 능력치 하나가 오르거나 내린다
            float before = mem.attackBonus + mem.defenseBonus + mem.hpBonus;
            sp.Open(m, -1, "약물방", null); sp.Inject(0);
            Require(!Mathf.Approximately(before, mem.attackBonus + mem.defenseBonus + mem.hpBonus), "The drug must change a stat");
            // 도박장: 모두 +50% 또는 한 명 빈사
            var bonus = RunParty.Members.Select(x => x.attackBonus).ToArray();
            sp.Open(m, -1, "도박장", null); Require(sp.options[0].gameObject.activeSelf && sp.options[1].gameObject.activeSelf && !sp.options[2].gameObject.activeSelf, "Gamble must offer cards 1 and 2");
            sp.Gamble(0);
            bool allUp = RunParty.Members.Select((x, i) => Mathf.Approximately(x.attackBonus, bonus[i] + .5f)).All(b => b);
            bool down = RunParty.Members.Any(x => x.nearDeath && x.hp == 1 && x.stunTurns == 2);
            Require(allUp ^ down, "Gamble must give +50% to all or make one ally near death");
            // 통신실: 편성에 없는 해금 대원과 교대
            var spare = m.roster.FirstOrDefault(c => c != null && !RunParty.Has(c) && CharacterUnlocks.IsUnlocked(c));
            sp.Open(m, -1, "통신실", null);
            if (spare != null)
            {
                Require(sp.options[0].gameObject.activeSelf, "Comms must list the party");
                sp.Swap(0, spare);
                Require(RunParty.Members[0].data == spare && RunSetup.Party[0] == spare && RunParty.Members[0].hp == RunParty.Members[0].MaxHp, "Comms must swap the ally");
            }
            // 템 합성방: 같은 등급 2개 → 1개
            var commons = m.itemPool.Where(x => x.rarity == ItemRarity.Common).Take(2).ToArray();
            Require(commons.Length == 2, "Need two common items");
            RunInventory.Clear(); RunInventory.Add(commons[0]); RunInventory.Add(commons[1]);
            sp.Open(m, -1, "템 합성방", null);
            Require(sp.itemGrid.activeSelf && sp.itemButtons[0].gameObject.activeSelf && sp.itemButtons[1].gameObject.activeSelf && !sp.itemButtons[2].gameObject.activeSelf, "Fusion must show the items");
            sp.itemButtons[0].onClick.Invoke(); sp.itemButtons[1].onClick.Invoke();
            Require(sp.options[0].interactable && sp.itemSelected[0].enabled && sp.itemSelected[1].enabled, "Two same-rarity items must enable 합성");
        });
        Screenshot("Logs/FloorMap-Fusion.png", 1920, 1080);
        steps.Add(() =>
        {
            var m = menu.floorMap; var sp = m.special;
            var a = RunInventory.Items[0]; var b = RunInventory.Items[1];
            sp.Fuse();
            Require(RunInventory.Items.Count == 1 && !RunInventory.Has(a) && !RunInventory.Has(b) && RunInventory.Items[0].rarity <= ItemRarity.Rare, "Fusion must turn two items into one");
            // 시간과 공간의 방: 버티면 아이템(검증에서는 0.6초로 줄인다)
            RunInventory.Clear();
            m.timeRoomSeconds = .6f;
            sp.Open(m, -1, "시간과 공간의 방", null);
            Require(sp.timer.gameObject.activeSelf, "Time room must show its timer");
            sp.options[0].onClick.Invoke();
            Require(sp.Waiting && sp.closeLabel.text == "포기하고 나가기", "Waiting must start");
        });
        steps.Add(() => { if (menu.floorMap.special.Waiting) stepIndex--; });
        steps.Add(() =>
        {
            var m = menu.floorMap; var sp = m.special;
            Require(RunInventory.Items.Count == 1, "Surviving the time room must give an item");
            m.timeRoomSeconds = 600;
            sp.Close();
            // 해킹당함: 창을 닫을 수 없고, 잠시 뒤 게임이 꺼진다
            quitCalled = false;
            sp.Open(m, -1, "해킹당함", null);
            sp.Close();
            Require(sp.IsOpen && sp.Locked, "The hacked room must not be closable");
        });
        Screenshot("Logs/FloorMap-Hacked.png", 1920, 1080);
        steps.Add(() => { if (!quitCalled) stepIndex--; });
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(quitCalled, "The hacked room must close the game");
            m.special.root.SetActive(false);
            RunSetup.Set(keepParty, RunSetup.Sector); RunParty.Begin(keepParty);
            RunInventory.Clear(); foreach (var i in keepItems) RunInventory.Add(i);
            m.RefreshItems();
        });
        // 뒤질 곳(상자/책상/선반): 아이템이 숨은 곳을 누르면 하나 나오고 아래 칸에 그림이 뜬다. 두 번째는 이미 뒤져 본 곳.
        int crate = -1;
        steps.Add(() =>
        {
            var m = menu.floorMap; var layout = m.Layout;
            foreach (var f in m.floors)
            {
                Require(f.spots.Length == f.crates.Length && f.spots.Length >= 8, f.floor + "F needs search spots");
                Require(f.spots.Select(s => s.name).Distinct().Count() >= 4, f.floor + "F search spots must be varied: " + string.Join(",", f.spots.Select(s => s.name).Distinct()));
                Require(System.Array.TrueForAll(f.spots, s => s.art.Length > 0 && s.openedArt.Length > 0 && !string.IsNullOrEmpty(s.found)), f.floor + "F spot art missing");
            }
            int best = int.MaxValue;
            for (int i = 0; i < layout.crates.Length; i++) { if (!m.HasLoot(i)) continue; int len = m.PathTo(layout.CrateRoom(i)).Count; if (len < best) { best = len; crate = i; } }
            Require(crate >= 0, "No loot on the floor");
            foreach (int room in m.PathTo(layout.CrateRoom(crate))) Require(VisitClosing(m, room), "Walking to a crate failed");
            Require(m.CurrentRoom == layout.CrateRoom(crate) && RunInventory.Items.Count == 0, "Not in the crate room");
            m.ZoomOut();
        });
        steps.Add(() => { if (!menu.floorMap.IsZoomSettled) stepIndex--; }); // 판이 움직이는 중에 누르면 누름과 뗌이 다른 곳에 닿는다
        Click(() => menu.floorMap.CrateButton(crate));
        steps.Add(() => { if (!menu.floorMap.IsZoomSettled) stepIndex--; });
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.IsCrateOpened(crate) && RunInventory.Items.Count == 1 && m.PopupVisible && (m.popupTitle.text.Contains("찾았다") || m.popupTitle.text == "나무 상자를 열었다"), $"Crate must give an item (opened={m.IsCrateOpened(crate)} items={RunInventory.Items.Count} popup={m.PopupVisible} title={m.popupTitle.text} room={m.CurrentRoom} crateRoom={m.Layout.CrateRoom(crate)})");
            Require(RunInventory.Items[0].recipe == null || RunInventory.Items[0].recipe.Length == 0, "Crates must not give combination-only items");
            Require(m.popupBody.text.Contains(RunInventory.Items[0].displayName), "Crate popup must name the item");
            var got = RunInventory.Items[0];
            bool shown = got.icon != null ? m.slotIcons[0].enabled && m.slotIcons[0].sprite == got.icon && !m.slotMissing[0].enabled : !m.slotIcons[0].enabled && m.slotMissing[0].enabled;
            Require(shown && !m.slotIcons[1].enabled && !m.slotMissing[1].enabled && m.itemCountLabel.text == "1", "The item must appear in the first slot");
        });
        Screenshot("Logs/FloorMap-Crate.png", 1920, 1080);
        Click(() => menu.floorMap.CrateButton(crate));
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(RunInventory.Items.Count == 1 && m.popupBody.text == "이미 뒤져 본 곳입니다.", "A spot must be searched only once");
            Require(m.SpotShapeCount(crate) * 5 == m.Layout.spots[crate].openedArt.Length, "A searched spot must show its opened art");
            // 아이템은 한 판에 한 번씩만: 하나만 남기고 다 가진 상태에서 뽑으면 늘 그 하나, 다 가지면 빈손
            var keep = new List<ItemData>(RunInventory.Items);
            var pool = m.itemPool.Where(i => i != null).ToList();
            Require(pool.Count >= 2, "Item pool too small");
            var last = pool[pool.Count - 1];
            RunInventory.Clear(); foreach (var i in pool) if (i != last) RunInventory.Add(i);
            for (int k = 0; k < 60; k++) Require(m.RollItem() == last, "An item already found must not drop again");
            RunInventory.Add(last);
            Require(m.RollItem() == null, "Nothing must drop once every item is found");
            RunInventory.Clear(); foreach (var i in keep) RunInventory.Add(i);
            m.RefreshItems();
        });
        // 아이템 칸에 마우스를 올리면 설명 창
        steps.Add(() =>
        {
            var slot = (RectTransform)menu.floorMap.slotIcons[0].transform.parent;
            clickPoint = RectTransformUtility.WorldToScreenPoint(null, slot.TransformPoint(slot.rect.center));
            Require(TopHit(clickPoint) == slot.gameObject, "Item slot hit does not match its visible location");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint });
        });
        steps.Add(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }));
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.ItemTipVisible && m.itemTipTitle.text.Contains(RunInventory.Items[0].displayName) && m.itemTipBody.text.Contains(RunInventory.Items[0].effect), "Hovering an item slot must show its description");
        });
        // 미리보기 카메라로 바꾸는 순간 마우스가 칸에서 벗어난 것으로 처리되므로 찍기 직전에 다시 띄운다
        steps.Add(() => PreparePreview(1920, 1080));
        // 설명이 가장 긴 아이템으로 설명 창을 띄워 글자가 창 밖으로 넘치지 않는지 본다
        steps.Add(() =>
        {
            var m = menu.floorMap;
            keepItems = new List<ItemData>(RunInventory.Items);
            var longest = m.itemPool.OrderByDescending(x => (x.effect ?? "").Length).First();
            RunInventory.Clear(); RunInventory.Add(longest); m.RefreshItems();
            m.ShowItemTip(0);
            Require(m.ItemTipFits, "The item tooltip must fit its text: " + longest.displayName);
            SavePreview("Logs/FloorMap-ItemTip.png");
            RunInventory.Clear(); foreach (var i in keepItems) RunInventory.Add(i); m.RefreshItems();
        });
        steps.Add(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(5, 5) }));
        steps.Add(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(5, 5) }));
        steps.Add(() => Require(!menu.floorMap.ItemTipVisible, "Leaving the slot must hide the description"));
        steps.Add(() => { menu.floorMap.ZoomOut(); Require(menu.floorMap.FocusRoom < 0 && !menu.floorMap.PopupVisible, "Zoom out failed"); });
        // 계단: 열쇠가 없으면 못 올라가고, 열쇠를 찾으면 올라간다
        steps.Add(() =>
        {
            var m = menu.floorMap; int stairs = m.Layout.StairsRoom;
            foreach (int room in m.PathTo(stairs)) Require(VisitClosing(m, room), "Walking to the stairs failed");
            if (!m.HasKey)
            {
                Require(!m.CanClimb && !m.popupButton.interactable && m.popupBody.text.Contains("잠겨"), "Stairs must stay locked without the key");
                m.Climb();
                Require(m.CurrentFloor == 1, "Climbed without the key");
                foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
                Require(m.HasKey, "Key not found in the key room");
                foreach (int room in m.PathTo(stairs)) VisitClosing(m, room);
            }
            Require(m.CanClimb && m.popupButton.interactable && m.popupButtonLabel.text == "2층으로", "Stairs popup must offer the next floor with the key");
        });
        steps.Add(() => { if (!menu.floorMap.IsZoomSettled) stepIndex--; });
        Screenshot("Logs/FloorMap-Stairs.png", 1920, 1080);
        Click(() => menu.floorMap.popupButton);
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.CurrentFloor == 2 && m.mapArt.ShapeCount == m.floors[1].artColors.Length && m.CurrentRoom == m.Layout.StartRoom && !m.HasKey, "Stairs did not lead to floor 2");
            for (int f = 2; f < 5; f++)
            {
                foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
                foreach (int room in m.PathTo(m.Layout.StairsRoom)) VisitClosing(m, room);
                m.Climb();
            }
            Require(m.CurrentFloor == 5, "Could not reach floor 5");
            foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
            foreach (int room in m.PathTo(m.Layout.StairsRoom)) VisitClosing(m, room);
            m.Climb();
            Require(m.CurrentFloor == 5 && m.popupBody.text.Contains("마지막 층"), "Floor 5 must be the last floor");
        });
        // Esc: 가운데 일시 정지 창
        Escape();
        steps.Add(() => Require(menu.floorMap.IsPaused && menu.floorMap.pauseInfo.text.Contains("5층") && menu.floorMap.pauseInfo.text.Contains("아이템 1개"), "Esc must open the pause window"));
        Screenshot("Logs/FloorMap-Pause.png", 1920, 1080);
        Click(() => menu.floorMap.resumeButton);
        steps.Add(() => Require(!menu.floorMap.IsPaused && menu.Current == MainMenuScreen.MenuPage.Map, "계속하기 must close the pause window"));
        Escape();
        steps.Add(() => Require(menu.floorMap.IsPaused, "Esc must reopen the pause window"));
        Click(() => menu.floorMap.mainMenuButton);
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        // 철문의 나가기 조작판과 모니터 전원 버튼을 따로 테스트한다.
        Click(() => menu.doorButton);
        steps.Add(() => { if (ScreenFade.IsRunning) stepIndex--; });
        steps.Add(() => ExpectPage(menu.doorOpensExit ? MainMenuScreen.MenuPage.QuitConfirm : MainMenuScreen.MenuPage.StartGame));
        Click(() => menu.doorOpensExit ? menu.quitCancelButton : menu.startBackButton);
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        Click(() => menu.charactersButton);
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.Characters);
            var a = menu.archive;
            Require(a.roster.Length >= 3 && a.VisibleCount == a.roster.Length, "Archive must list every character");
            Require(a.UnlockedCount > 0, "Archive needs at least one unlocked character");
            Require(a.Selected != null && CharacterUnlocks.IsUnlocked(a.Selected), "An unlocked character must be selected on open");
        });
        Screenshot("Logs/MainMenu-Characters.png", 1920, 1080);
        steps.Add(() => menu.archive.OpenDetail(menu.archive.Selected));
        steps.Add(() => { if (menu.archive.DetailCloseButton.GetComponentInParent<CanvasGroup>().alpha < .99f) stepIndex--; });
        Screenshot("Logs/MainMenu-CrewDetail.png", 1920, 1080);
        Click(() => menu.archive.DetailCloseButton);
        steps.Add(() => Require(!menu.archive.DetailOpen, "Character details still visible"));
        steps.Add(() => { menu.archive.SetUnlockedOnly(true); Require(menu.archive.VisibleCount == menu.archive.UnlockedCount, "UNLOCKED filter failed"); });
        steps.Add(() =>
        {
            var locked = System.Array.Find(menu.archive.roster, c => !CharacterUnlocks.IsUnlocked(c));
            menu.archive.SetUnlockedOnly(false);
            if (locked == null) return; // 잠긴 대원이 없으면 검색 숨김 확인은 건너뛴다
            menu.archive.SetSearch(locked.displayName);
            Require(!menu.archive.IsCardVisible(locked), "Search must not reveal locked names");
            menu.archive.SetSearch(locked.code);
            Require(menu.archive.IsCardVisible(locked) && menu.archive.VisibleCount == 1, "Search by code failed");
            menu.archive.SetSearch("");
        });
        Click(() => menu.archive.BackButton);
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        // 도감: 처음엔 모두 잠김, 얻은 아이템만 열린다. 여기서는 4번째 하나만 잠가 두고 확인한다.
        steps.Add(() =>
        {
            ItemUnlocks.ResetAll(menu.codex.items);
            Require(!ItemUnlocks.IsUnlocked(menu.codex.items[0]), "Items must start locked");
            for (int i = 0; i < menu.codex.items.Length; i++) if (i != 3) ItemUnlocks.Unlock(menu.codex.items[i]);
        });
        Click(() => menu.codexButton);
        steps.Add(() => { if (menu.codex.IsAnimating) stepIndex--; }); // 열리는 애니메이션이 끝날 때까지
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.Codex);
            var c = menu.codex;
            Require(c.items.Length >= 25 && c.SlotCount == c.items.Length, "Codex must list every item");
            Require(c.IsSlotLocked(3) && !c.IsSlotLocked(0) && c.countText.text == $"발견 {c.items.Length - 1} / {c.items.Length}", "Codex must show locked items and the found count");
            Require(c.items.All(x => x.icon != null), "Every item needs a picture");
            Require(c.Selected == c.items[0] && c.nameText.text == c.items[0].displayName, "First item must be shown on open");
            c.Select(3);
            Require(c.nameText.text == "???" && !c.bodyText.text.Contains(c.items[3].effect), "A locked item must hide its name and effect");
            Require(TopHit(Center(menu.startButton)) != menu.startButton.gameObject, "Main buttons must be blocked behind the codex");
            Require(c.IsSlotVisible(0) && !c.IsSlotVisible(c.SlotCount - 1), "Codex grid should need scrolling");
            var all = new System.Text.StringBuilder();
            foreach (var item in c.items) all.Append(item.displayName).Append(item.flavor).Append(item.effect).Append(item.note).Append(string.Join("", item.tags));
            Require(c.bodyText.font.HasCharacters(all.ToString() + "조합재료하면아이템종???미발견아직발견하지못한이다출격해서찾으면이곳에기록된다/", out var missing, false, true), "Codex font missing: " + (missing != null ? string.Join(" ", System.Array.ConvertAll(missing, u => char.ConvertFromUtf32((int)u))) : "?"));
        });
        Screenshot("Logs/MainMenu-Codex.png", 1920, 1080);
        Click(() => menu.codex.SlotButton(6));
        steps.Add(() =>
        {
            var c = menu.codex;
            Require(c.Selected == c.items[6] && c.nameText.text == c.items[6].displayName, "Clicking an item must show its description");
            for (int i = 0; i < c.SlotCount; i++) { c.Select(i); Require(c.BodyFits, "Codex description is cut off: " + c.items[i].displayName); }
            c.Select(6);
            // 얻으면 열린다
            RunInventory.Add(c.items[3]); RunInventory.Remove(c.items[3]);
            c.RefreshLocks();
            Require(!c.IsSlotLocked(3) && c.countText.text == $"발견 {c.items.Length} / {c.items.Length}", "Getting an item must unlock it in the codex");
            c.Select(16); // 조합 아이템(황제펭귄)
            Require(c.bodyText.text.Contains("조합 재료"), "Combined item must list its recipe");
            c.gridScroll.verticalNormalizedPosition = 0f;
        });
        steps.Add(() => Require(menu.codex.IsSlotVisible(menu.codex.SlotCount - 1) && !menu.codex.IsSlotVisible(0), "Codex grid scroll failed"));
        Screenshot("Logs/MainMenu-Codex-Scrolled.png", 1920, 1080);
        // 정렬: 희귀도 순(레전더리 → 커먼, 같은 등급은 기본 순) ↔ 기본 순
        Click(() => menu.codex.sortRarityButton);
        steps.Add(() =>
        {
            var c = menu.codex; var order = c.DisplayOrder;
            Require(c.SortByRarity && order.Length == c.items.Length && order[0].rarity == ItemRarity.Legendary, "Rarity sort failed");
            for (int i = 1; i < order.Length; i++)
            {
                Require(order[i - 1].rarity >= order[i].rarity, "Rarity order broken at " + order[i].displayName);
                if (order[i - 1].rarity == order[i].rarity)
                    Require(System.Array.IndexOf(c.items, order[i - 1]) < System.Array.IndexOf(c.items, order[i]), "Same-rarity items must keep default order");
            }
            Require(c.IsSlotVisible(System.Array.IndexOf(c.items, order[0])), "Rarity sort must scroll to top");
        });
        Screenshot("Logs/MainMenu-Codex-Rarity.png", 1920, 1080);
        Click(() => menu.codex.sortDefaultButton);
        steps.Add(() =>
        {
            var c = menu.codex;
            Require(!c.SortByRarity && System.Linq.Enumerable.SequenceEqual(c.DisplayOrder, c.items), "Default sort must restore the original order");
        });
        Click(() => menu.codex.closeButton);
        steps.Add(() => { if (menu.Current == MainMenuScreen.MenuPage.Codex) stepIndex--; }); // 닫히는 애니메이션 뒤 메인으로
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        Click(() => menu.codexButton);
        steps.Add(() => { if (menu.codex.IsAnimating) stepIndex--; });
        Escape();
        steps.Add(() => { if (menu.Current == MainMenuScreen.MenuPage.Codex) stepIndex--; });
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        Click(() => menu.charactersButton);
        Escape();
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        Click(() => menu.settingsButton);
        steps.Add(() => Require(settings.IsOpen, "Settings click failed"));
        Screenshot("Logs/MainMenu-Settings-Opening.png", 1920, 1080);
        steps.Add(() => { if (settings.transition != null) settings.transition.Complete(); });
        Screenshot("Logs/MainMenu-Settings.png", 1920, 1080);
        Click(() => settings.tabButtons[1]);
        steps.Add(() => Require(settings.tabPages[1].activeSelf, "Audio tab click failed"));
        Screenshot("Logs/MainMenu-Settings-Audio.png", 1920, 1080);
        Escape();
        steps.Add(() => { Require(!settings.IsOpen, "Esc did not close settings"); ExpectPage(MainMenuScreen.MenuPage.Main); });
        steps.Add(() => { if (settings.transition && settings.transition.IsAnimating) stepIndex--; });
        Click(() => menu.quitButton);
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.QuitConfirm);
            Require(TopHit(Center(menu.startButton)) != menu.startButton.gameObject, "Main buttons must be blocked behind quit dialog");
        });
        Screenshot("Logs/MainMenu-QuitConfirm.png", 1920, 1080);
        Click(() => menu.quitCancelButton);
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        Screenshot("Logs/MainMenu-1920x1080.png", 1920, 1080);
        Screenshot("Logs/MainMenu-1024x768.png", 1024, 768);
        steps.Add(() => EventSystem.current.SetSelectedGameObject(menu.startButton.gameObject));
        steps.Add(() => { if (menu.startButton.targetGraphic.canvasRenderer.GetAlpha() < .98f) stepIndex--; });
        Screenshot("Logs/MainMenu-Focus.png", 1280, 720);
        steps.Add(() =>
        {
            Debug.Log("MAIN_MENU_ALL_PASS: start/characters/codex/settings/quit screens, back buttons, Esc, overlay blocking, 16:9 and 4:3 previews");
            Finish(null);
        });
    }
    private static void Click(Func<Button> target)
    {
        steps.Add(() =>
        {
            Canvas.ForceUpdateCanvases();
            clickPoint = Center(target());
            InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint });
        });
        steps.Add(() =>
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }); InputSystem.Update();
            Require(TopHit(clickPoint) == target().gameObject, target().name + " hit does not match its visible location");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }.WithButton(MouseButton.Left));
        });
        steps.Add(() => InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }));
    }
    private static void Escape()
    {
        steps.Add(() => InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)));
        steps.Add(() => InputSystem.QueueStateEvent(keyboard, new KeyboardState()));
    }
    private static void Screenshot(string path, int width, int height)
    {
        steps.Add(() => PreparePreview(width, height));
        steps.Add(() => SavePreview(path));
    }
    private static void ExpectPage(MainMenuScreen.MenuPage page)
    {
        Require(menu.Current == page, "Expected " + page + " but was " + menu.Current);
        Require(menu.mainScreen.activeSelf == (page == MainMenuScreen.MenuPage.Main || page == MainMenuScreen.MenuPage.QuitConfirm || page == MainMenuScreen.MenuPage.Codex), "Main screen visibility wrong on " + page);
        Require(menu.startScreen.activeSelf == (page == MainMenuScreen.MenuPage.StartGame), "Start screen visibility wrong on " + page);
        Require(menu.loadScreen.activeSelf == (page == MainMenuScreen.MenuPage.LoadGame), "Load screen visibility wrong on " + page);
        Require(menu.quitScreen.activeSelf == (page == MainMenuScreen.MenuPage.QuitConfirm), "Quit screen visibility wrong on " + page);
        Require(menu.archive.gameObject.activeSelf == (page == MainMenuScreen.MenuPage.Characters), "Archive visibility wrong on " + page);
        Require(menu.codex.gameObject.activeSelf == (page == MainMenuScreen.MenuPage.Codex), "Codex visibility wrong on " + page);
        Require(menu.floorMap.gameObject.activeSelf == (page == MainMenuScreen.MenuPage.Map), "Floor map visibility wrong on " + page);
    }
    private static Vector2 Center(Button button) =>
        RectTransformUtility.WorldToScreenPoint(null, button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
    private static GameObject TopHit(Vector2 point)
    {
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
        return hits.Count > 0 ? hits[0].gameObject : null;
    }
    private static void PreparePreview(int width, int height)
    {
        previewCamera = new GameObject("PreviewCamera", typeof(Camera)).GetComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor; previewCamera.backgroundColor = Color.black;
        target = new RenderTexture(width, height, 24); previewCamera.targetTexture = target;
        foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = previewCamera; canvas.planeDistance = 1; }
        Canvas.ForceUpdateCanvases();
    }
    private static void SavePreview(string path)
    {
        // Rebuild dynamic font glyphs after the preview target changes scale.
        foreach (var text in menu.GetComponentsInChildren<Text>()) text.SetAllDirty();
        Canvas.ForceUpdateCanvases();
        previewCamera.Render(); var previous = RenderTexture.active; RenderTexture.active = target;
        var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG()); RenderTexture.active = previous;
        foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) { canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; }
        previewCamera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(previewCamera.gameObject);
    }
    // 길을 따라 걷다 특수방에 들어가면 창이 뜨므로 닫고 계속 간다(해킹당함은 닫을 수 없어 숨긴다)
    private static bool VisitClosing(FloorMapScreen m, int room)
    {
        bool ok = m.Visit(room);
        if (m.SpecialOpen) { if (m.special.Locked) m.special.root.SetActive(false); else m.special.Close(); }
        return ok;
    }
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Finish(Exception error)
    {
        SessionState.SetBool(Active, false);
        ItemUnlocks.UseMemoryStore(false);
        if (settings != null && settings.IsOpen) settings.Close();
        if (SessionState.GetBool("MainMenuVerification.HadPrefs", false)) PlayerPrefs.SetString(GameSettings.PreferenceKey, SessionState.GetString("MainMenuVerification.Prefs", ""));
        else PlayerPrefs.DeleteKey(GameSettings.PreferenceKey);
        PlayerPrefs.Save();
        if (error != null) Debug.LogException(error);
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}
