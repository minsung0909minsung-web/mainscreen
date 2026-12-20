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
    private static List<FloorLayout> glitchOrder = new List<FloorLayout>();
    private static List<ItemData> fusionKeep = new List<ItemData>();
    private static ItemData fusionTarget;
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
            ItemUnlocks.UseMemoryStore(true);
            FloorMapScreen.SkipBattles = true; // 배치도 검증은 전투 없이. 전투 연결은 따로 한 번만 확인한다
            MapDiscovery.UseMemoryStore(true); // 층 발견 기록도 저장하지 않는다 // 검증 중 아이템 발견 기록은 저장하지 않는다(플레이어 기록 보호)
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
            Require(m.floors.Length >= 25 && m.RunFloors.Count == 5 && m.RunFloors.Select(f => f.floor).Distinct().Count() == 5 && m.CurrentFloor == 1 && m.CurrentRoom == m.Layout.StartRoom, "Run must start at the floor 1 entrance");
            Require(MapDiscovery.IsRoomFound(m.Layout, m.CurrentRoom), "Entering a floor must record it for the map");
            // 해킹당함 방은 길목이 아니어야 한다: 그 방을 빼고도 입구에서 나머지 모든 방(계단 포함)에 갈 수 있어야 한다
            foreach (var f in m.floors)
            {
                int hk = System.Array.FindIndex(f.rooms, r => r.name == "해킹당함");
                if (hk < 0) continue;
                var seen = new HashSet<int> { f.StartRoom }; var q = new Queue<int>(); q.Enqueue(f.StartRoom);
                while (q.Count > 0) { int u = q.Dequeue(); for (int v = 0; v < f.rooms.Length; v++) if (v != hk && !seen.Contains(v) && f.Connected(u, v)) { seen.Add(v); q.Enqueue(v); } }
                Require(seen.Count == f.rooms.Length - 1, $"{f.id}: 해킹당함 방이 길목에 있습니다(그 방을 거치지 않으면 갈 수 없는 방이 있음)");
            }
            Require(m.mapArt.ShapeCount == m.RunFloors[0].artColors.Length && m.mapArt.ShapeCount > 1000 && m.FocusRoom < 0 && !m.PopupVisible && !m.IsPaused, "Floor 1 overview not shown");
            Require(m.FogAt(m.Neighbors()[0]) > .9f && m.FogAt(m.CurrentRoom) == 0f && m.fogImage.texture != null, "Unvisited rooms must be hidden in the dark");
            foreach (var layout in m.floors)
            {
                // 모든 방이 입구에서 문을 따라 갈 수 있어야 하고, 계단 방과 열쇠를 둘 전투방이 있어야 한다
                var seen = new HashSet<int> { layout.StartRoom }; var stack = new Stack<int>(seen);
                while (stack.Count > 0) { int u = stack.Pop(); for (int i = 0; i < layout.rooms.Length; i++) if (!seen.Contains(i) && layout.Connected(u, i)) { seen.Add(i); stack.Push(i); } }
                Require(seen.Count == layout.rooms.Length, layout.id + "F has rooms that cannot be reached");
                Require(layout.crates.Length > 0, layout.id + "F has no crates");
                Require(layout.StairsRoom >= 0 && layout.StairsRoom != layout.StartRoom, layout.id + "F has no stairs");
                Require(layout.doorPoints.Length == layout.doors.Length, layout.id + "F door positions missing");
                Require(System.Array.Exists(layout.rooms, r => r.kind == FloorRoomKind.Combat && !r.hasStairs), layout.id + "F has no room for the key");
            }
            var all = new System.Text.StringBuilder("나무상자를열었다책상서랍에서찾았다선반위는비어있다서류뿐이먼지만쌓여이미뒤져본곳입니다0123456789어둠에가려길을알수없습니다이어진먼저다녀오세요을지나이로들어갑니다빈상자열어본상자가비어있습니다상자를열었다아이템개()커먼레어에픽레전더리미탐색구역문너머는아직어둡습니다이미다녀온방입니다지금방에서바로가는문이없습니다방문하기전투는준비중이라통과했습니다정리한입구로돌아왔습니다열쇠를찾았습니다!계단층으로탈출잠겨있습니다이어딘가에서야합니다로문을열수위는마지막일시정지계속하기설정메인으로있음없음대원·");
            foreach (var layout in m.floors) foreach (var r in layout.rooms) all.Append(r.name);
            foreach (var layout in m.floors) foreach (var s in layout.spots) all.Append(s.name).Append(s.found).Append(s.empty);
            all.Append("도감에새로기록되었다조합성공!누르면계속·#");
            all.Append("같은등급의아이템두개를골라넣으면한등급위만든다성공확률레어70%에픽30%레전더리10%실패하면다른합성나가기라벨이지워진앰풀줄지어있누구에게놓을까능력치하나가오르거나내린약물을놓았다공격력방어력최대체력+-낡은침상과식수배급기잠깐쉬어갈수것같다잃은회복쉬기잠시눈붙였다무전기에서잡음만흘러나온교대할대원없다단말기살아한명다른과내보낼대신부를물러나고합류했판돈테이블위카드두장엎어져모든올려주고빈사로만든어느쪽인지는모른다그냥번이되었다이대로전투에들어가면2턴동안아무것도못한벽의타이머10:00을가리키고이곳에서10분버티면대가없이무언가얻는다고한다버티는동안에는할없다시작중처음부터다시야포기하고보상배출기떨어졌하지만비어해킹당함SYSTEMCOMPROMISED외부제어권빼앗겼연결끊어집니다체력공격방어이미들른방입니다()·/→!?.,#$&@<>01ERROR");
            foreach (var c in RunSetup.Party) all.Append(c.displayName);
            Require(m.popupBody.font.HasCharacters(all.ToString(), out var missing, false, true), "Floor map font missing: " + (missing != null ? string.Join(" ", System.Array.ConvertAll(missing, u => char.ConvertFromUtf32((int)u))) : "?"));
        });
        // 층 구성: 25개 층(원본 5 + 변형 20)이 모두 다르고, 출격할 때마다 5개가 무작위 순서로 바뀐다.
        // 특수방은 그려진 배치도마다 같은 종류들을 자리만 섞는다(해킹당함은 4번 배치도에만 → 한 판에 꼭 하나).
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.floors.Select(f => f.id).Distinct().Count() == m.floors.Length, "Floor ids must be unique");
            Require(m.floors.Select(f => string.Join(",", f.rooms.Select(r => r.name)) + "|" + f.StairsRoom + "|" + f.spots.Length + "|" + f.art.Length).Distinct().Count() == m.floors.Length, "Floor variants must differ");
            foreach (var f in m.floors)
            {
                var basis = m.floors.First(x => x.floor == f.floor && x.variant == 0);
                Require(f.rooms.Where(r => r.kind == FloorRoomKind.Special).Select(r => r.name).OrderBy(x => x).SequenceEqual(basis.rooms.Where(r => r.kind == FloorRoomKind.Special).Select(r => r.name).OrderBy(x => x)), f.id + "F special rooms must match its map");
            }
            var orders = new HashSet<string>();
            for (int k = 0; k < 12; k++)
            {
                m.PickRunFloors();
                Require(m.RunFloors.Select(f => f.floor).Distinct().Count() == 5, "A run must use five different maps");
                Require(m.RunFloors.Sum(f => f.rooms.Count(r => SpecialRoomPanel.KindOf(r.name) == "해킹당함")) == 1, "A run must have exactly one hacked room");
                orders.Add(string.Join(",", m.RunFloors.Select(f => f.id)));
            }
            Require(orders.Count >= 8, "Run floors must be random each time");
            // 해킹당함 방이 있는 층을 1층으로 두고 다시 시작해서, 그 방으로 가는 방문하기 버튼에만 글리치가 있는지 본다
            glitchOrder = m.RunFloors.OrderByDescending(f => f.rooms.Any(r => SpecialRoomPanel.KindOf(r.name) == "해킹당함")).ToList();
            m.Begin(glitchOrder);
            int hacked = System.Array.FindIndex(m.Layout.rooms, r => SpecialRoomPanel.KindOf(r.name) == "해킹당함");
            var path = m.PathTo(hacked);
            Require(path.Count > 0, "No path to the hacked room");
            for (int i = 0; i < path.Count - 1; i++) Require(VisitClosing(m, path[i]), "Walking next to the hacked room failed");
            m.Choose(hacked);
            Require(m.VisitTarget == hacked, "Visit button must point at the hacked room");
        });
        steps.Add(() => { var g = menu.floorMap.VisitGlitchEffect; Require(g != null && g.On, "The hacked room visit button must glitch"); g.TriggerNow(); });
        steps.Add(() => { if (!menu.floorMap.VisitGlitchEffect.Showing) stepIndex--; });
        Screenshot("Logs/FloorMap-HackedVisit.png", 1920, 1080);
        steps.Add(() =>
        {
            var m = menu.floorMap;
            int other = -1;
            for (int i = 0; i < m.Layout.rooms.Length; i++) if (i != m.CurrentRoom && !m.IsHackedRoom(i) && m.IsSelectable(i) && !m.IsCleared(i)) { other = i; break; }
            Require(other >= 0, "No other room to compare");
            m.Choose(other);
        });
        steps.Add(() =>
        {
            Require(!menu.floorMap.VisitGlitchEffect.On && !menu.floorMap.VisitGlitchEffect.Showing, "Other rooms must not glitch");
            menu.floorMap.Begin(glitchOrder.Skip(1).Concat(glitchOrder.Take(1)).ToList()); // 해킹당함 층은 맨 뒤로 두고 처음부터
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
            // 도박장: 모두 +30% 또는 한 명 빈사
            var bonus = RunParty.Members.Select(x => (x.attackBonus, x.defenseBonus, x.hpBonus)).ToArray();
            sp.Open(m, -1, "도박장", null); Require(sp.options[0].gameObject.activeSelf && sp.options[1].gameObject.activeSelf && !sp.options[2].gameObject.activeSelf, "Gamble must offer cards 1 and 2");
            sp.Gamble(0);
            bool allUp = RunParty.Members.Select((x, i) => Mathf.Approximately(x.attackBonus, bonus[i].attackBonus + .3f) &&
                Mathf.Approximately(x.defenseBonus, bonus[i].defenseBonus + .3f) && Mathf.Approximately(x.hpBonus, bonus[i].hpBonus + .3f)).All(b => b);
            bool down = RunParty.Members.Any(x => x.nearDeath && x.hp == 1 && x.stunTurns == 2);
            Require(allUp ^ down, "Gamble must give +30% to all or make one ally near death");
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
            // 버티면 서로 다른 세 개 중 하나를 고른다(고르기 전에는 나갈 수 없다)
            Require(sp.Choosing && sp.RewardChoices.Count == 3 && sp.RewardChoices.Distinct().Count() == 3, "Surviving the time room must offer three different items");
            Require(RunInventory.Items.Count == 0 && sp.Locked && sp.options[2].gameObject.activeSelf && !sp.options[3].gameObject.activeSelf, "The reward must wait for a pick");
            var chosen = sp.RewardChoices[1];
            sp.options[1].onClick.Invoke();
            Require(RunInventory.Items.Count == 1 && RunInventory.Has(chosen) && !sp.Choosing, "Picking must give exactly the chosen item");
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
        // 자동 조합: 재료를 다 모으면 저절로 합쳐지고, 화면 가운데에서 합체 연출이 나온다
        steps.Add(() =>
        {
            var m = menu.floorMap;
            fusionKeep = new List<ItemData>(RunInventory.Items);
            fusionTarget = m.recipes.FirstOrDefault(r => r.id == "emperor_penguin");
            Require(m.recipes.Length >= 3 && fusionTarget != null, "Recipes must be installed");
            RunInventory.Clear();
            for (int i = 0; i < fusionTarget.recipe.Length - 1; i++) RunInventory.Add(fusionTarget.recipe[i]);
            m.RefreshItems();
            Require(m.ReadyRecipe() == null && !m.TryFuse(), "Missing ingredients must not fuse");
            RunInventory.Add(fusionTarget.recipe[fusionTarget.recipe.Length - 1]); m.RefreshItems();
            Require(m.ReadyRecipe() == fusionTarget && m.TryFuse(), "All ingredients must fuse");
            Require(m.Fusing && m.IsBusy && RunInventory.Has(fusionTarget) && fusionTarget.recipe.All(x => !RunInventory.Has(x)) && ItemUnlocks.IsUnlocked(fusionTarget), "Fusion must swap the ingredients for the result");
            for (int k = 0; k < 200; k++) { var roll = m.RollItem(); Require(roll == null || !fusionTarget.recipe.Contains(roll), "Used ingredients must not drop again"); }
        });
        steps.Add(() => { if (menu.floorMap.Cinematic.Elapsed < 1.7f) stepIndex--; });
        Screenshot("Logs/FloorMap-Fusion-Charge.png", 1920, 1080);
        steps.Add(() => { if (menu.floorMap.Cinematic.Elapsed < FusionCinematic.BurstTime + 1.1f) stepIndex--; });
        Screenshot("Logs/FloorMap-Fusion-Result.png", 1920, 1080);
        steps.Add(() => { if (menu.floorMap.Fusing) stepIndex--; });
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(!m.Fusing && !m.Cinematic.gameObject.activeSelf && !m.IsBusy, "The fusion cinematic must end");
            RunInventory.Clear(); foreach (var i in fusionKeep) RunInventory.Add(i);
            m.RefreshItems();
        });
        // 뒤질 곳(상자/책상/선반): 아이템이 숨은 곳을 누르면 하나 나오고 아래 칸에 그림이 뜬다. 두 번째는 이미 뒤져 본 곳.
        int crate = -1;
        steps.Add(() =>
        {
            var m = menu.floorMap; var layout = m.Layout;
            foreach (var f in m.floors)
            {
                Require(f.spots.Length == f.crates.Length && f.spots.Length >= 8, f.id + "F needs search spots");
                Require(f.spots.Select(s => s.name).Distinct().Count() >= 4, f.id + "F search spots must be varied: " + string.Join(",", f.spots.Select(s => s.name).Distinct()));
                Require(System.Array.TrueForAll(f.spots, s => s.art.Length > 0 && s.openedArt.Length > 0 && !string.IsNullOrEmpty(s.found)), f.id + "F spot art missing");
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
            var last = pool.Last(i => i.rarity == ItemRarity.Epic); // 방에서는 레전더리가 나오지 않는다(커먼 70·레어 20·에픽 10)
            Require(m.rarityWeights.Length == 4 && m.rarityWeights[0] == 70 && m.rarityWeights[1] == 20 && m.rarityWeights[2] == 10 && m.rarityWeights[3] == 0, "Loot rarity must be 70/20/10");
            RunInventory.Clear(); foreach (var i in pool) if (i != last) RunInventory.Add(i);
            for (int k = 0; k < 60; k++) Require(m.RollItem() == last, "An item already found must not drop again");
            RunInventory.Add(last);
            Require(m.RollItem() == null, "Nothing must drop once every item is found");
            RunInventory.Clear();
            for (int k = 0; k < 300; k++) { var r = m.RollItem(); Require(r != null && r.rarity != ItemRarity.Legendary, "Rooms must never drop legendary items"); }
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
            if (m.CurrentRoom == stairs && m.popupTitle.text != "계단") VisitClosing(m, stairs);
            if (!m.HasKey)
            {
                Require(!m.CanClimb && !m.popupButton.interactable && m.popupBody.text.Contains("잠겨"), "Stairs must stay locked without the key");
                m.Climb();
                Require(m.CurrentFloor == 1, "Climbed without the key");
                foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
                Require(m.HasKey, "Key not found in the key room");
                foreach (int room in m.PathTo(stairs)) VisitClosing(m, room);
            }
            if (m.CurrentRoom == stairs && m.popupTitle.text != "계단") VisitClosing(m, stairs); // 열쇠 방 가는 길이 계단 방에서 끝난 경우
            Require(m.CanClimb && m.popupButton.interactable && m.popupButtonLabel.text == "2층으로", $"Stairs popup must offer the next floor with the key (climb={m.CanClimb} key={m.HasKey} room={m.CurrentRoom} stairs={stairs} btn={m.popupButton.interactable} label={m.popupButtonLabel.text} body={m.popupBody.text} title={m.popupTitle.text})");
        });
        steps.Add(() => { if (!menu.floorMap.IsZoomSettled) stepIndex--; });
        Screenshot("Logs/FloorMap-Stairs.png", 1920, 1080);
        Click(() => menu.floorMap.popupButton);
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(m.CurrentFloor == 2 && m.mapArt.ShapeCount == m.RunFloors[1].artColors.Length && m.CurrentRoom == m.Layout.StartRoom && !m.HasKey, "Stairs did not lead to floor 2");
            for (int f = 2; f < FloorMapScreen.LastPlayableFloor; f++)
            {
                foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
                foreach (int room in m.PathTo(m.Layout.StairsRoom)) VisitClosing(m, room);
                m.Climb();
            }
            Require(m.CurrentFloor == 3 && m.RunLength == 5, "Could not reach floor 3 or planned floor count changed");
        });
        // Esc: 가운데 일시 정지 창
        Escape();
        steps.Add(() => { if (menu.floorMap.pauseTransition != null && menu.floorMap.pauseTransition.IsAnimating) stepIndex--; });
        steps.Add(() => Require(menu.floorMap.IsPaused && menu.floorMap.pauseInfo.text.Contains("3층") && menu.floorMap.pauseInfo.text.Contains("아이템 1개"), "Esc must open the pause window"));
        Screenshot("Logs/FloorMap-Pause.png", 1920, 1080);
        // 일시 정지 창 → 도감: 배치도 위에 도감이 뜨고, 닫으면(Esc) 일시 정지 창으로 돌아온다
        Click(() => menu.floorMap.codexButton);
        steps.Add(() => { if (menu.codex.IsAnimating) stepIndex--; });
        steps.Add(() =>
        {
            Require(menu.CodexOverMap && menu.codex.gameObject.activeSelf && menu.Current == MainMenuScreen.MenuPage.Map && menu.floorMap.gameObject.activeSelf, "도감 must open over the floor map");
            Require(menu.codex.transform.GetSiblingIndex() > menu.floorMap.transform.GetSiblingIndex(), "도감 must be drawn above the floor map");
            Require(TopHit(Center(menu.codex.closeButton)) == menu.codex.closeButton.gameObject, "도감 must take clicks over the map");
        });
        Screenshot("Logs/FloorMap-Codex.png", 1920, 1080);
        // 갓 모드: 인게임 도감에서 고른 아이템을 바로 얻는다(꺼져 있으면 버튼이 없다)
        steps.Add(() =>
        {
            var cx = menu.codex;
            GodMode.Set(false); cx.Select(0);
            Require(cx.GodGrantButton == null || !cx.GodGrantButton.gameObject.activeSelf, "갓 모드가 꺼져 있으면 도감에서 아이템을 얻을 수 없어야 합니다");
            GodMode.Set(true);
            var order = cx.DisplayOrder;
            int pick = Array.FindIndex(order, it => !RunInventory.Has(it) && it.rarity == ItemRarity.Legendary);
            Require(pick >= 0, "얻어 볼 아이템이 없습니다");
            var keep = new List<ItemData>(RunInventory.Items);
            cx.SetSort(false);
            int slot = Array.IndexOf(cx.DisplayOrder, order[pick]);
            cx.Select(slot);
            Require(cx.GodGrantButton != null && cx.GodGrantButton.gameObject.activeSelf && cx.GodGrantButton.interactable, "갓 모드에서 도감에 '아이템 얻기' 버튼이 없습니다");
            cx.GodGrantButton.onClick.Invoke();
            Require(RunInventory.Has(order[pick]) && ItemUnlocks.IsUnlocked(order[pick]) && !cx.GodGrantButton.interactable, "갓 모드: 도감에서 아이템을 얻지 못했습니다");
            godKeep = keep; godSlot = slot;
        });
        Screenshot("Logs/FloorMap-CodexGod.png", 1920, 1080);
        steps.Add(() =>
        {
            RunInventory.Clear(); foreach (var it in godKeep) RunInventory.Add(it);
            menu.floorMap.RefreshItems();
            GodMode.Set(false); menu.codex.Select(0); // 다음 도감 검증은 첫 아이템이 골라진 채로 열린다고 본다
        });
        Escape();
        steps.Add(() => { if (menu.CodexOverMap) stepIndex--; });
        steps.Add(() => Require(!menu.codex.gameObject.activeSelf && menu.Current == MainMenuScreen.MenuPage.Map && menu.floorMap.IsPaused, "Closing 도감 must return to the pause window"));
        steps.Add(() => { if (menu.floorMap.pauseTransition != null && menu.floorMap.pauseTransition.IsAnimating) stepIndex--; });
        Click(() => menu.floorMap.resumeButton);
        steps.Add(() => Require(!menu.floorMap.IsPaused && menu.Current == MainMenuScreen.MenuPage.Map, "계속하기 must close the pause window"));
        steps.Add(() =>
        {
            var m = menu.floorMap;
            foreach (int room in m.PathTo(m.KeyRoom)) VisitClosing(m, room);
            foreach (int room in m.PathTo(m.Layout.StairsRoom)) VisitClosing(m, room);
            m.Choose(m.CurrentRoom);
            Require(m.CanClimb && m.popupButtonLabel.text == "4층으로", "The floor 3 stairs must lead to floor 4");
            m.Climb();
            Require(m.CurrentFloor == 4 && m.DevelopmentReached && m.Layout == null && !m.CreditsVisible, "Floor 4 must show development notice without exploration");
        });
        Screenshot("Logs/FloorMap-Development.png", 1920, 1080);
        steps.Add(() => { if (!menu.floorMap.CreditsVisible) stepIndex--; });
        Screenshot("Logs/FloorMap-Credits.png", 1920, 1080);
        Click(() => menu.floorMap.transform.Find("DevelopmentAndCredits/CreditsExitButton").GetComponent<Button>());
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        // 전투 보정치(아이템 효과) 계산: 전투 씬 없이 전투 코드만으로 확인
        steps.Add(CheckBattleLoadout);
        steps.Add(CheckBattleTuning);
        // 전투 연결: 전투방에 처음 들어가면 전투 씬이 겹쳐 열리고, 이기면 맵으로 돌아와 결과가 뜬다
        steps.Add(() =>
        {
            FloorMapScreen.SkipBattles = false;
            FloorMapScreen.ForceBoss = menu.floorMap.battleSettings.floor2Boss; // 첫 전투는 거대 꽈리
            menu.Show(MainMenuScreen.MenuPage.Map, null);
            var m = menu.floorMap;
            Require(m.battleSettings != null && BattleBridge.MatchParty(m.battleSettings) != null, "편성 대원이 전투 캐릭터와 맞지 않습니다: " + string.Join(",", RunParty.Members.Select(x => x.Name)));
            battleRoom = Enumerable.Range(0, m.Layout.rooms.Length).First(r => m.Layout.rooms[r].kind == FloorRoomKind.Combat && m.Layout.Connected(m.CurrentRoom, r) && !m.Layout.rooms[r].hasStairs);
            hpBefore = RunParty.Members.Select(x => x.hp).ToArray();
            // 아이템(쓴 뿌리: 최대 체력 -20%, 공격력 +40%, 파란구슬)과 빈사(첫 대원 2턴 행동 불가)를 들고 들어간다
            RunInventory.Clear();
            foreach (var id in new[] { "bitter_root", "blue_orb" }) RunInventory.Add(menu.codex.items.First(i => i.id == id));
            RunParty.Members[0].nearDeath = true; RunParty.Members[0].stunTurns = 2;
            FloorMapScreen.BlueOrbChance = 1f;
            Require(m.Visit(battleRoom), "Could not enter a combat room");
            waitFrames = 0;
        });
        // 전투 개시 CRT 창이 뜬다
        steps.Add(() =>
        {
            var m = menu.floorMap;
            bool shown = m.battleIntro != null && m.battleIntro.activeSelf && !m.battleIntroTransition.IsAnimating;
            if (!shown && !BattleBridge.InBattle && waitFrames++ < 30000) { stepIndex--; return; }
            Require(shown && m.EnteringBattle, "전투 개시 창이 뜨지 않았습니다");
            waitFrames = 0;
        });
        Screenshot("Logs/FloorMap-BattleIntro.png", 1920, 1080);
        steps.Add(() =>
        {
            var bm = UnityEngine.Object.FindFirstObjectByType<BattleSystem.BattleManager>();
            if ((bm == null || bm.Phase != BattleSystem.BattlePhase.Player) && waitFrames++ < 30000) { stepIndex--; return; }
            Require(bm != null && bm.Phase == BattleSystem.BattlePhase.Player, "Battle scene did not start (phase " + (bm != null ? bm.Phase.ToString() : "none") + ")");
            Require(BattleBridge.InBattle && !menu.GetComponentInParent<Canvas>().rootCanvas.enabled, "Main menu must hide during battle");
            Require(bm.gameObject.scene.path == BattleSystem.BattleLauncher.ScenePath, "Battle must run in BattleScene");
            var al = bm.Allies;
            Require(BattleSystem.BattleLoadout.Current != null && al[0].IsStunned && !al[1].IsStunned, "빈사 대원은 전투 시작부터 행동 불가여야 합니다");
            Require(al.All(u => u.MaxHealth == Mathf.RoundToInt(u.Data.maxHealth * .8f)), "쓴 뿌리: 최대 체력 -20%가 전투에 반영되지 않았습니다");
            Require(al[1].CalculateAttackDamage(100) == 140, "쓴 뿌리: 공격력 +40%가 전투에 반영되지 않았습니다 (" + al[1].CalculateAttackDamage(100) + ")");
            // 카드 설명에 보정 수치가 붙는다
            var attackSkill = new[] { al[1].Data.skill1, al[1].Data.skill2, al[1].Data.skill3 }.First(k => k.effects.Any(e => e.type == BattleSystem.EffectType.Damage));
            string card = BattleSystem.BattleLoadout.Current.DescribeCard(al[1], attackSkill);
            Require(card.Contains("기본 피해") && card.Contains("쓴 뿌리 +40%") && card.Contains("치명타"), "카드 설명에 피해 계산(아이템 중첩·치명타) 과정이 없습니다: " + card);
            Require(BattleSystem.BattleLoadout.Current.DescribeUnit(al[1]).Contains("받는 피해"), "캐릭터 정보에 아이템·능력치 중첩이 없습니다");
            // 전투 BGM과 가방 버튼
            var ov = BattleOverlay.Instance;
            Require(ov != null && ov.MusicPlaying, "전투 BGM이 나오지 않습니다");
            ov.OpenBag();
            Require(ov.BagOpen && ov.ListedItems == RunInventory.Items.Count, $"가방 창 아이템 수가 다릅니다 ({ov.ListedItems}/{RunInventory.Items.Count})");
            SaveCamera(bm.gameObject.scene, "Logs/Battle-Bag.png");
            BattleOverlay.Instance.CloseBag();
            SaveCamera(bm.gameObject.scene, "Logs/Battle-FromMap.png");
            Require(bm.Enemies.Count == 1 && bm.Enemies[0].Data == menu.floorMap.battleSettings.floor2Boss, "거대 꽈리 보스전이 아닙니다");
            FloorMapScreen.ForceBoss = null;
            typeof(BattleSystem.BattleManager).GetMethod("FinishBattle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(bm, new object[] { BattleSystem.BattleOutcome.Victory });
            waitFrames = 0;
        });
        steps.Add(() => { if (BattleBridge.InBattle && waitFrames++ < 1200) stepIndex--; });
        steps.Add(() =>
        {
            var m = menu.floorMap;
            Require(!BattleBridge.InBattle && menu.GetComponentInParent<Canvas>().rootCanvas.enabled, "Map must come back after the battle");
            Require(BattleOverlay.Instance == null, "전투가 끝나면 가방 버튼·BGM이 사라져야 합니다");
            Require(!UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BattleSystem.BattleLauncher.ScenePath).isLoaded, "Battle scene must unload");
            Require(m.CurrentRoom == battleRoom && m.IsCleared(battleRoom) && m.popupBody.text.Contains("승리"), "Victory must show on the map: " + m.popupBody.text);
            Require(RunParty.Members.All(x => x.hp > 0), "Party hp must come back from the battle");
            Require(!RunParty.Members[0].nearDeath && RunParty.Members[0].stunTurns == 0 && BattleSystem.BattleLoadout.Current == null, "빈사는 전투 한 번으로 풀려야 합니다");
            Require(BattleBridge.LastLog.Any(x => x.Contains("빈사")), "전투 기록에 빈사가 없습니다");
            Require(m.popupBody.text.Contains("파란구슬") && RunInventory.Items.Count == 3, "파란구슬 보상이 없습니다: " + m.popupBody.text);
            FloorMapScreen.BlueOrbChance = .1f;
        });
        Screenshot("Logs/FloorMap-AfterBattle.png", 1920, 1080);
        // 전투 포기: Esc로 전투 일시정지 → 포기하고 나가기 → 맵에 '탐사 포기' → 메인 화면
        steps.Add(() =>
        {
            var m = menu.floorMap;
            var sk = m.battleSettings.availableParty.SelectMany(c => new[] { c.skill1, c.skill2, c.skill3, c.ultimateSkill }).ToArray();
            Require(sk.All(x => x != null && x.sound != null), "효과음이 없는 아군 스킬: " + string.Join(", ", sk.Where(x => x != null && x.sound == null).Select(x => x.displayName)));
            Require(m.pauseTransition != null, "일시 정지 창에 CRT 효과가 없습니다");
            battleRoom = Enumerable.Range(0, m.Layout.rooms.Length).First(r => m.Layout.rooms[r].kind == FloorRoomKind.Combat && !m.IsCleared(r) && m.CanTravel(r) && m.IsSelectable(r));
            FloorMapScreen.ForceBoss = m.battleSettings.floor3Boss; // 두 번째 전투는 용
            Require(m.Visit(battleRoom), "Could not enter a second combat room");
            waitFrames = 0;
        });
        steps.Add(() =>
        {
            var bm = UnityEngine.Object.FindFirstObjectByType<BattleSystem.BattleManager>();
            if ((bm == null || bm.Phase != BattleSystem.BattlePhase.Player) && waitFrames++ < 30000) { stepIndex--; return; }
            Require(bm != null && bm.Phase == BattleSystem.BattlePhase.Player, "Second battle did not start");
            Require(bm.Enemies.Count == 1 && bm.Enemies[0].Data == menu.floorMap.battleSettings.floor3Boss, "용 보스전이 아닙니다");
            FloorMapScreen.ForceBoss = null;
            SaveCamera(bm.gameObject.scene, "Logs/Battle-Dragon.png");
        });
        Escape();
        steps.Add(() =>
        {
            var bm = UnityEngine.Object.FindFirstObjectByType<BattleSystem.BattleManager>();
            Require(bm.IsPaused && !menu.floorMap.IsPaused, "전투 중 Esc는 전투 일시정지 창을 열어야 합니다");
            var forfeit = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Forfeit" && b.gameObject.scene == bm.gameObject.scene);
            Require(forfeit != null && forfeit.gameObject.activeInHierarchy, "전투 일시정지 창에 '포기하고 나가기' 버튼이 없습니다");
            forfeit.onClick.Invoke();
            waitFrames = 0;
        });
        steps.Add(() => { if (BattleBridge.InBattle && waitFrames++ < 1200) stepIndex--; });
        steps.Add(() =>
        {
            Require(!BattleBridge.InBattle && BattleBridge.Forfeited && Time.timeScale == 1f, "포기하면 맵으로 돌아와야 합니다");
            Require(menu.floorMap.popupTitle.text == "탐사 포기", "포기 안내가 없습니다: " + menu.floorMap.popupTitle.text);
            waitFrames = 0;
        });
        steps.Add(() => { if (menu.Current == MainMenuScreen.MenuPage.Map && waitFrames++ < 20000) stepIndex--; });
        steps.Add(() => ExpectPage(MainMenuScreen.MenuPage.Main));
        steps.Add(() => { FloorMapScreen.SkipBattles = true; menu.Show(MainMenuScreen.MenuPage.Main, null); });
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
        // 고유 카드 4장에 스킬 설명, 이름을 누르면 설정 기록
        steps.Add(() =>
        {
            foreach (var c in menu.archive.roster)
            {
                Require(!string.IsNullOrEmpty(c.profile), c.displayName + ": 설정 기록이 없습니다");
                Require(c.uniqueCards.Length == 4 && c.uniqueCards.All(u => !u.IsEmpty && !string.IsNullOrEmpty(u.description)), c.displayName + ": 고유 카드 설명이 비었습니다");
            }
        });
        Click(() => menu.archive.NameButton);
        steps.Add(() =>
        {
            var a = menu.archive;
            Require(a.ProfileOpen && a.ProfileText == a.DetailCharacter.profile, "이름을 눌러도 설정 기록이 뜨지 않습니다");
            Require(a.ProfileScroll.content.rect.height > a.ProfileScroll.viewport.rect.height * .5f, "설정 기록 글이 배치되지 않았습니다");
        });
        Screenshot("Logs/MainMenu-CrewProfile.png", 1920, 1080);
        steps.Add(() => { menu.archive.ProfileScroll.verticalNormalizedPosition = 0; });
        Screenshot("Logs/MainMenu-CrewProfile-End.png", 1920, 1080);
        Escape();
        steps.Add(() => Require(!menu.archive.ProfileOpen && menu.archive.DetailOpen, "Esc는 설정 기록만 닫아야 합니다"));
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
        // 맵: 지금까지 발견한 층 구조. 들어가 본 층만 보이고, 그 층에서도 가 본 방만 보인다.
        steps.Add(() =>
        {
            var a = menu.atlas;
            Require(menu.mapButton != null && a != null && a.floors.Length >= 25, "Map button / atlas missing");
            MapDiscovery.ResetAll(a.floors);
            var f = a.floors[0];
            MapDiscovery.MarkRoom(f, f.StartRoom);
            MapDiscovery.MarkRoom(f, System.Array.FindIndex(f.rooms, r => r.kind == FloorRoomKind.Special));
        });
        Click(() => menu.mapButton);
        steps.Add(() => { if (menu.atlas.IsAnimating) stepIndex--; });
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.Atlas);
            var a = menu.atlas; var f = a.floors[0];
            Require(a.countText.text == $"발견한 층 1 / {a.floors.Length}" && a.floorLabels[0].text == f.id && a.floorLabels[1].text == "???", "Atlas must list found floors only");
            Require(a.Selected == 0 && a.mapBox.gameObject.activeSelf && a.mapArt.ShapeCount == f.artColors.Length, "Atlas must show the found floor");
            int hidden = System.Array.FindIndex(f.rooms, r => r.kind == FloorRoomKind.Combat);
            Require(a.IsRoomVisible(f.StartRoom) && !a.IsRoomVisible(hidden) && a.labelLayer.childCount == 1, "Atlas must hide rooms not visited");
            Require(a.floorTitle.font.HasCharacters("맵발견한층방모두탐색배치도아직들어가보지못한이다가본만기록됩니다않은은어둠에가려집니다닫기?/·FLOORARCHIVE" + string.Concat(a.floors.Select(x => x.id)), out var miss, false, true), "Atlas font missing: " + (miss != null ? string.Join(" ", System.Array.ConvertAll(miss, u => char.ConvertFromUtf32((int)u))) : "?"));
        });
        Screenshot("Logs/MainMenu-Atlas.png", 1920, 1080);
        steps.Add(() => { menu.atlas.Select(1); Require(menu.atlas.emptyText.gameObject.activeSelf && !menu.atlas.mapBox.gameObject.activeSelf && menu.atlas.floorTitle.text == "???", "Unfound floors must stay hidden"); });
        Escape();
        steps.Add(() => { if (menu.Current == MainMenuScreen.MenuPage.Atlas) stepIndex--; });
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
    private static int battleRoom, waitFrames;

    // 전투 보정치: 흡혈·충격파·공격력 배율·받는 피해·미스·불사+섬광·환원씨·치명
    // 전투 수치·도발·층별 적·보스
    private static void CheckBattleTuning()
    {
        var bs = menu.floorMap.battleSettings;
        BattleSystem.CharacterData Find(string n) => bs.availableParty.First(c => c.displayName == n);
        var yeon = Find("연지화"); var turtle = bs.availableParty.First(c => c.name == "Turtle");
        Require(yeon.maxHealth == 80, "연지화 체력이 80이 아닙니다 (" + yeon.maxHealth + ")");
        Require(yeon.skill1.effects.Any(e => e.type == BattleSystem.EffectType.Heal && e.amount == 18), "연지화 회복량이 18이 아닙니다");
        Require(turtle.skill2.effects.Any(e => e.type == BattleSystem.EffectType.Shield && e.amount == 30), "토드 보호막이 30이 아닙니다");
        Require(turtle.skill2.effects.Any(e => e.type == BattleSystem.EffectType.Taunt && e.target == BattleSystem.EffectTarget.Caster && e.durationTurns == 1), "토드 2스킬에 도발 1턴이 없습니다");
        foreach (var gazeSkill in new[] { "Kkwari_1", "Kkwari_2", "Kkwari_3", "Kkwari_4", "GiantKkwari_1" })
        {
            var gs = AssetDatabase.LoadAssetAtPath<BattleSystem.SkillData>("Assets/Battle/Data/Skills/" + gazeSkill + ".asset");
            Require(gs != null && gs.effects.Count(e => e.type == BattleSystem.EffectType.AttackDown && e.amount == 20 && e.durationTurns == 1) == 1, "꽈리 시선(공격력 20% 감소 1턴)이 없습니다: " + gazeSkill);
        }
        var roarSkill = AssetDatabase.LoadAssetAtPath<BattleSystem.SkillData>("Assets/Battle/Data/Skills/Dragon_2.asset");
        Require(roarSkill != null && roarSkill.sound != null && roarSkill.sound.name == "Dragon_Roar", "용 로어 효과음이 연결되지 않았습니다");
        // 층별 적
        bool f1Kkwari = false, f2Rat = false, f3Kkwari = false, f3Rat = false;
        for (int i = 0; i < 200; i++)
        {
            bs.TryRollEncounter(1, out var e1, out _); f1Kkwari |= e1.Contains(bs.kkwari);
            bs.TryRollEncounter(2, out var e2, out _); f2Rat |= e2.Any(c => c != bs.kkwari);
            bs.TryRollEncounter(3, out var e3, out _); f3Kkwari |= e3.Contains(bs.kkwari); f3Rat |= e3.Any(c => c != bs.kkwari);
        }
        Require(!f1Kkwari && !f2Rat && f3Kkwari && f3Rat, $"층별 적 구성이 틀렸습니다 (1층 꽈리 {f1Kkwari}, 2층 쥐 {f2Rat}, 3층 꽈리 {f3Kkwari}/쥐 {f3Rat})");
        Require(bs.floor2Boss != null && bs.floor2Boss.displayName == "거대 꽈리" && bs.floor2Boss.maxHealth > bs.kkwari.maxHealth && bs.floor2Boss.displayBodyScale > bs.kkwari.displayBodyScale, "2층 보스(거대 꽈리)가 없습니다");
        Require(bs.floor3Boss != null && bs.floor3Boss.displayName == "용" && bs.floor3Boss.idleMotion.HasFrames, "3층 보스(용)가 없습니다");
        // 이번 조정: 꽈리 기본 20, 거대 꽈리 더 크게, 보스 표시·딜 증가, 용 위치, 일반 몬스터 층 성장
        Require(bs.kkwari.skill1.effects.First(e => e.type == BattleSystem.EffectType.Damage).amount == 20, "꽈리 기본 데미지가 20이 아닙니다");
        Require(bs.floor2Boss.displayBodyScale >= 1.7f && bs.floor2Boss.isBoss && bs.floor3Boss.isBoss && !bs.kkwari.isBoss, "보스 설정(크기·보스 표시)이 틀렸습니다");
        Require(bs.floor3Boss.battlePositionOffset.y < -35f, "용 위치가 내려가지 않았습니다");
        Require(bs.floor3Boss.maxHealth == 1000, "용 체력이 1000이 아닙니다: " + bs.floor3Boss.maxHealth);
        Require(bs.bossDamageMultiplier > 1f && bs.NormalEnemyMultiplier(5) >= 2f && bs.NormalEnemyMultiplier(2) > bs.EnemyStatMultiplier(1), "층 성장·보스 딜 증가가 틀렸습니다");
        {
            // 보스는 아이템 상태이상(제압복 기절·상처) 무효, 독은 5%
            var hitter = new BattleSystem.CharacterUnit(bs.availableParty[0], true, 0, 100);
            var boss = new BattleSystem.CharacterUnit(bs.floor3Boss, false, 0, bs.floor3Boss.maxHealth);
            var rat = new BattleSystem.CharacterUnit(bs.mutantRat, false, 1, 999);
            var bx = new BattleSystem.EffectExecutor(new List<BattleSystem.CharacterUnit> { hitter }, new List<BattleSystem.CharacterUnit> { boss, rat }, new BattleSystem.UltimateGauge(100, .5f), null);
            var poke = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
            poke.target = BattleSystem.SkillTarget.SingleEnemy; poke.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, 10) };
            var prev = BattleSystem.BattleLoadout.Current;
            BattleSystem.BattleLoadout.Current = new BattleSystem.BattleLoadout { suppression = true, kamusariChance = 1f, poisonChance = 1f, roll = () => 0f };
            bx.Execute(hitter, poke, boss, true);
            Require(!boss.IsStunned && boss.Statuses.Count(st => st.Type == BattleSystem.EffectType.DamageOverTime) == 1, "보스는 아이템 기절·상처가 무효이고 독만 걸려야 합니다");
            Require(boss.Statuses.First(st => st.Type == BattleSystem.EffectType.DamageOverTime).Amount == Mathf.RoundToInt(boss.MaxHealth * .05f), "보스 독은 최대 체력 5%여야 합니다");
            BattleSystem.BattleLoadout.Current = new BattleSystem.BattleLoadout { poisonChance = 1f, roll = () => 0f };
            bx.Execute(hitter, poke, rat, true);
            Require(rat.Statuses.Any(st => st.Type == BattleSystem.EffectType.DamageOverTime && st.Amount == Mathf.RoundToInt(rat.MaxHealth * .1f)), "일반 몬스터 독은 최대 체력 10%여야 합니다");
            BattleSystem.BattleLoadout.Current = prev;
            UnityEngine.Object.DestroyImmediate(poke);
        }
        {
            // 독초꽃 20%
            RunInventory.Clear(); RunInventory.Add(menu.codex.items.First(i => i.id == "poison_flower"));
            Require(Mathf.Approximately(BattleBridge.BuildLoadout().poisonChance, .2f), "독초꽃 확률이 20%가 아닙니다");
            RunInventory.Clear();
        }
        // 도발: 도발한 대원을 훨씬 자주 노린다
        var allies = new List<BattleSystem.CharacterUnit>();
        for (int i = 0; i < 3; i++) allies.Add(new BattleSystem.CharacterUnit(bs.availableParty[i], true, i, bs.availableParty[i].maxHealth));
        var foes = new List<BattleSystem.CharacterUnit> { new BattleSystem.CharacterUnit(bs.mutantRat, false, 0, 80) };
        var ex = new BattleSystem.EffectExecutor(allies, foes, new BattleSystem.UltimateGauge(100, .5f), null);
        var tauntSkill = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        tauntSkill.target = BattleSystem.SkillTarget.Self; tauntSkill.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Taunt, 1, BattleSystem.EffectTarget.Caster, 1) };
        ex.Execute(allies[2], tauntSkill, allies[2], true);
        int hits = 0;
        for (int i = 0; i < 400; i++) if (BattleSystem.EnemyAI.ChooseTarget(foes[0], bs.mutantRat.skill1, allies, foes) == allies[2]) hits++;
        Require(hits > 280, "도발한 대원을 노리는 비율이 낮습니다 (" + hits + "/400)");
        ex.TickEndOfTurn(allies);
        Require(allies[2].Statuses.Any(st => st.Type == BattleSystem.EffectType.Taunt), "도발이 적 턴 전에 사라졌습니다");
        ex.TickEndOfTurn(foes);
        Require(!allies[2].Statuses.Any(st => st.Type == BattleSystem.EffectType.Taunt), "도발이 1턴 뒤에 풀리지 않았습니다");
        UnityEngine.Object.DestroyImmediate(tauntSkill);
        // 보스 방: 마지막 전투층의 계단 방
        var m = menu.floorMap;
        Require(m.lootChance > .08f, "아이템 확률이 올라가지 않았습니다");
        // 갓 모드: 설정 > 화면의 코드 칸에 prompt
        var settingsMenu = UnityEngine.Object.FindFirstObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        Require(settingsMenu != null && settingsMenu.codeInput != null, "설정에 코드 칸이 없습니다");
        GodMode.Set(false);
        settingsMenu.SubmitCode("hello");
        Require(!GodMode.Enabled, "틀린 코드로 갓 모드가 켜졌습니다");
        settingsMenu.SubmitCode("prompt");
        Require(GodMode.Enabled && settingsMenu.status.text.Contains("갓 모드"), "prompt로 갓 모드가 켜지지 않았습니다");
        settingsMenu.SubmitCode("prompt");
        Require(!GodMode.Enabled, "prompt를 다시 치면 갓 모드가 꺼져야 합니다");
        settingsMenu.status.text = "";
    }

    private static void CheckBattleLoadout()
    {
        var bs = menu.floorMap.battleSettings;
        var party = bs.availableParty;
        var allies = new List<BattleSystem.CharacterUnit>();
        for (int i = 0; i < 3; i++) allies.Add(new BattleSystem.CharacterUnit(party[i], true, i, i == 0 ? party[i].maxHealth / 2 : party[i].maxHealth));
        var enemies = new List<BattleSystem.CharacterUnit> { new BattleSystem.CharacterUnit(bs.mutantRat, false, 0, 500), new BattleSystem.CharacterUnit(bs.mutantRat, false, 1, 500) };
        var hit = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        hit.target = BattleSystem.SkillTarget.SingleEnemy; hit.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, 20) };
        var bite = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        bite.target = BattleSystem.SkillTarget.SingleEnemy; bite.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, 20) };
        var nuke = ScriptableObject.CreateInstance<BattleSystem.SkillData>();
        nuke.target = BattleSystem.SkillTarget.SingleEnemy; nuke.effects = new List<BattleSystem.EffectData> { new BattleSystem.EffectData(BattleSystem.EffectType.Damage, 99999) };
        var ex = new BattleSystem.EffectExecutor(allies, enemies, new BattleSystem.UltimateGauge(100, .5f), null);
        var l = new BattleSystem.BattleLoadout { lifeStealPct = .3f, shockwavePct = .1f, roll = () => .99f };
        BattleSystem.BattleLoadout.Current = l;
        try
        {
            int e0 = enemies[0].CurrentHealth, e1 = enemies[1].CurrentHealth, a0 = allies[0].CurrentHealth;
            ex.Execute(allies[0], hit, enemies[0], true);
            Require(enemies[0].CurrentHealth == e0 - 20 && enemies[1].CurrentHealth == e1 - 2 && allies[0].CurrentHealth == a0 + 6,
                $"흡혈·충격파 계산이 틀렸습니다 (적 {e0 - enemies[0].CurrentHealth}/{e1 - enemies[1].CurrentHealth}, 회복 {allies[0].CurrentHealth - a0})");
            l.attackMul[0] = 1.5f; e0 = enemies[0].CurrentHealth;
            ex.Execute(allies[0], hit, enemies[0], true);
            Require(enemies[0].CurrentHealth == e0 - 30, "공격력 배율이 피해에 반영되지 않았습니다");
            l.damageTakenMul[1] = .5f; int a1 = allies[1].CurrentHealth;
            ex.Execute(enemies[0], bite, allies[1], false);
            Require(allies[1].CurrentHealth == a1 - 10, "받는 피해 감소가 반영되지 않았습니다");
            l.enemyMissChance = 1f; l.roll = () => 0f; a1 = allies[1].CurrentHealth;
            ex.Execute(enemies[0], bite, allies[1], false);
            Require(allies[1].CurrentHealth == a1, "장난감 왕관: 빗나가야 합니다");
            l.enemyMissChance = 0; l.emperorPenguin = true;
            ex.Execute(enemies[0], nuke, allies[2], false);
            Require(allies[2].CurrentHealth == 1 && enemies.All(e => e.IsStunned), "황제펭귄: 체력 1로 버티고 적 전원이 기절해야 합니다");
            l.rebirthSeed = true;
            ex.Execute(enemies[0], nuke, allies[2], false);
            Require(allies[2].IsAlive && allies[2].CurrentHealth == allies[2].MaxHealth && l.log.Any(x => x.Contains("환원씨")), "환원씨: 처음 쓰러진 아군이 부활해야 합니다");
            // 환원씨 각성: 그 대원의 카드는 행동 횟수를 쓰지 않는다(다른 대원은 그대로)
            Require(l.IsAwakened(allies[2]) && l.AnyAwakened && !l.IsAwakened(allies[1]), "환원씨: 부활한 대원이 각성 상태여야 합니다");
            var turns = new BattleSystem.TurnManager(3); turns.BeginPlayerTurn();
            var freeCard = new BattleSystem.QueuedAction(new BattleSystem.CardInstance(allies[2], 1), enemies[0]);
            Require(turns.TryQueue(freeCard) && turns.ActionsRemaining == 3 && freeCard.Free, "환원씨: 각성 대원 카드가 행동 횟수를 쓰면 안 됩니다");
            var paidCard = new BattleSystem.QueuedAction(new BattleSystem.CardInstance(allies[1], 1), enemies[0]);
            Require(turns.TryQueue(paidCard) && turns.ActionsRemaining == 2 && !paidCard.Free, "다른 대원 카드는 행동 횟수를 써야 합니다");
            Require(turns.CancelRecordedAction(freeCard) && turns.ActionsRemaining == 2, "각성 카드를 취소해도 행동 횟수를 돌려주면 안 됩니다");
            // 고죠펭귄 허식: 체력 30%(보스 20%) 이하 적에게 1~5 스택, 20 초과 시 처형
            {
                var hl = new BattleSystem.BattleLoadout { hollowPurple = true, roll = () => .99f }; // 매번 5 스택
                BattleSystem.BattleLoadout.Current = hl;
                var weak = new BattleSystem.CharacterUnit(bs.mutantRat, false, 0, Mathf.FloorToInt(bs.mutantRat.maxHealth * .25f));
                var healthy = new BattleSystem.CharacterUnit(bs.mutantRat, false, 1, bs.mutantRat.maxHealth);
                var boss = new BattleSystem.CharacterUnit(bs.floor3Boss, false, 2, Mathf.FloorToInt(bs.floor3Boss.maxHealth * .25f));
                var hx = new BattleSystem.EffectExecutor(allies, new List<BattleSystem.CharacterUnit> { weak, healthy, boss }, new BattleSystem.UltimateGauge(100, .5f), null);
                hx.TickEndOfTurn(allies);
                Require(hl.HollowStacks(weak) == 5 && hl.HollowStacks(healthy) == 0 && hl.HollowStacks(boss) == 0, "허식: 일반 30%·보스 20% 이하에서만 스택이 쌓여야 합니다");
                for (int i = 0; i < 4; i++) hx.TickEndOfTurn(allies);
                Require(hl.HollowStacks(weak) == 25 && !weak.IsAlive && healthy.IsAlive && boss.IsAlive, "허식: 20을 넘으면 처형되어야 합니다");
                RunInventory.Clear(); RunInventory.Add(menu.codex.items.First(i => i.id == "sorcerer_penguin"));
                var gl = BattleBridge.BuildLoadout();
                Require(gl.hollowPurple && Mathf.Approximately(gl.itemAttackBonus, .3f) && Mathf.Approximately(gl.maxHpMul[0], Mathf.Max(.05f, (1 + RunParty.Members[0].hpBonus) * 1.3f)), "고죠펭귄: 공격·체력 30% 증가가 들어가지 않았습니다");
                Require(!menu.codex.items.First(i => i.id == "sorcerer_penguin").effect.Contains("미정"), "고죠펭귄 설명이 아직 미정입니다");
                RunInventory.Clear();
                BattleSystem.BattleLoadout.Current = l;
            }
            var crit = new BattleSystem.BattleLoadout { critChance = 1f, roll = () => 0f };
            BattleSystem.BattleLoadout.Current = crit; e1 = enemies[1].CurrentHealth;
            ex.Execute(allies[1], hit, enemies[1], true);
            Require(enemies[1].CurrentHealth == e1 - 30, "찢어진 안대: 치명타는 1.5배여야 합니다");
            // 맵 → 보정치: 약물방·도박장 능력치와 아이템 합산
            RunInventory.Clear();
            foreach (var id in new[] { "toy_sword", "red_blanket", "penguin_doll" }) RunInventory.Add(menu.codex.items.First(i => i.id == id));
            float atkBefore = RunParty.Members[0].attackBonus, defBefore = RunParty.Members[0].defenseBonus;
            RunParty.Members[0].attackBonus = .5f; RunParty.Members[0].defenseBonus = .5f;
            var built = BattleBridge.BuildLoadout();
            RunParty.Members[0].attackBonus = atkBefore; RunParty.Members[0].defenseBonus = defBefore;
            Require(Mathf.Approximately(built.attackMul[0], 1.5f * 1.07f),
                "아이템·능력치 공격 배율 합산이 틀렸습니다: " + built.attackMul[0]);
            float baseDef = CharacterDefense.DamageFactor(RunParty.Members[0].data.defense);
            Require(baseDef < 1f && Mathf.Approximately(built.damageTakenMul[0], baseDef * (1f / 1.5f) * .8f), "방어력·방어 보정·받는 피해 감소 합산이 틀렸습니다: " + built.damageTakenMul[0]);
            RunInventory.Clear();
        }
        finally
        {
            BattleSystem.BattleLoadout.Current = null;
            UnityEngine.Object.DestroyImmediate(hit); UnityEngine.Object.DestroyImmediate(bite); UnityEngine.Object.DestroyImmediate(nuke);
        }
    }
    private static int[] hpBefore;
    private static List<ItemData> godKeep = new List<ItemData>();
    private static int godSlot;
    // 전투 씬의 카메라 화면을 그대로 저장
    internal static void SaveCamera(UnityEngine.SceneManagement.Scene scene, string path)
    {
        Camera cam = null;
        foreach (var root in scene.GetRootGameObjects()) { cam = root.GetComponentInChildren<Camera>(); if (cam != null) break; }
        if (cam == null) { Debug.LogWarning("battle camera not found"); return; }
        var rt = new RenderTexture(1920, 1080, 24); var old = cam.targetTexture;
        var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => (c.gameObject.scene == scene || c.GetComponent<BattleOverlay>() != null) && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).OrderBy(c => c.sortingOrder).ToArray();
        int plane = canvases.Length;
        foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = Mathf.Max(.3f, plane-- * .3f); }
        Canvas.ForceUpdateCanvases();
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
        foreach (var c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
        RenderTexture.active = prev; File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
    }
    private static void Screenshot(string path, int width, int height)
    {
        steps.Add(() => PreparePreview(width, height));
        steps.Add(() => SavePreview(path));
    }
    private static void ExpectPage(MainMenuScreen.MenuPage page)
    {
        Require(menu.Current == page, "Expected " + page + " but was " + menu.Current);
        Require(menu.mainScreen.activeSelf == (page == MainMenuScreen.MenuPage.Main || page == MainMenuScreen.MenuPage.QuitConfirm || page == MainMenuScreen.MenuPage.Codex || page == MainMenuScreen.MenuPage.Atlas), "Main screen visibility wrong on " + page);
        Require(menu.atlas == null || menu.atlas.gameObject.activeSelf == (page == MainMenuScreen.MenuPage.Atlas), "Atlas visibility wrong on " + page);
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
        FloorMapScreen.SkipBattles = false;
        MapDiscovery.UseMemoryStore(false);
        if (settings != null && settings.IsOpen) settings.Close();
        if (SessionState.GetBool("MainMenuVerification.HadPrefs", false)) PlayerPrefs.SetString(GameSettings.PreferenceKey, SessionState.GetString("MainMenuVerification.Prefs", ""));
        else PlayerPrefs.DeleteKey(GameSettings.PreferenceKey);
        PlayerPrefs.Save();
        if (error != null) Debug.LogException(error);
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}
