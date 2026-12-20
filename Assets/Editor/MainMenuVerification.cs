using System;
using System.Collections.Generic;
using System.IO;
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
            menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
            settings = UnityEngine.Object.FindFirstObjectByType<SettingsMenu>();
            Require(menu != null && settings != null && settings.openButton == menu.settingsButton, "Settings button not connected");
            Require(!settings.transform.Find("OpenSettingsButton").gameObject.activeSelf, "Duplicate settings shortcut");
            foreach (var node in menu.GetComponentsInChildren<Transform>(true)) Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0, "Missing script: " + node.name);
            foreach (var text in menu.GetComponentsInChildren<Text>(true)) Require(text.font != null && text.font.HasCharacter('맵'), "Korean font unavailable: " + text.name);
            Require(menu.GetComponentsInChildren<MenuImageSlot>().Length == 1, "Map image slot required");
            var wallLogo = menu.mainScreen.transform.Find("WallLogo")?.GetComponent<PerspectiveImage>();
            Require(wallLogo != null && wallLogo.Texture != null, "Game logo must be on the wall");
            Require(menu.startScreen && menu.loadScreen && menu.quitScreen && menu.archive && menu.charactersButton && menu.codexButton && menu.loadButton == null && menu.newGameButton && menu.startBackButton && menu.loadBackButton
                && menu.quitConfirmButton && menu.quitCancelButton && menu.loadSlotButtons.Length == 3, "Sub screen references missing");
            ExpectPage(MainMenuScreen.MenuPage.Main);
        });
        Click(() => menu.startButton);
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.StartGame);
            Require(menu.characterSelect != null && menu.characterSelect.roster.Length >= 3, "Character roster missing");
            Require(!menu.newGameButton.interactable, "Deploy must stay locked until the party is full");
        });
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
        Click(() => menu.newGameButton);
        steps.Add(() => Require(menu.startStatusText.text.Contains("준비 중") && RunSetup.Party.Count == 3, "New game feedback or party handoff missing"));
        Click(() => menu.startBackButton);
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
        // 도감: 화면이 아직 없으므로 잠깐 '준비 중'으로 바뀌었다가 원래 글자로 돌아와야 한다
        Click(() => menu.codexButton);
        steps.Add(() =>
        {
            ExpectPage(MainMenuScreen.MenuPage.Main);
            Require(menu.codexButton.GetComponentInChildren<Text>(true).text == "준비 중", "Codex button feedback missing");
        });
        steps.Add(() => { if (menu.codexButton.GetComponentInChildren<Text>(true).text != "도감") stepIndex--; }); // 되돌아올 때까지 기다림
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
        Require(menu.mainScreen.activeSelf == (page == MainMenuScreen.MenuPage.Main || page == MainMenuScreen.MenuPage.QuitConfirm), "Main screen visibility wrong on " + page);
        Require(menu.startScreen.activeSelf == (page == MainMenuScreen.MenuPage.StartGame), "Start screen visibility wrong on " + page);
        Require(menu.loadScreen.activeSelf == (page == MainMenuScreen.MenuPage.LoadGame), "Load screen visibility wrong on " + page);
        Require(menu.quitScreen.activeSelf == (page == MainMenuScreen.MenuPage.QuitConfirm), "Quit screen visibility wrong on " + page);
        Require(menu.archive.gameObject.activeSelf == (page == MainMenuScreen.MenuPage.Characters), "Archive visibility wrong on " + page);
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
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Finish(Exception error)
    {
        SessionState.SetBool(Active, false);
        if (settings != null && settings.IsOpen) settings.Close();
        if (SessionState.GetBool("MainMenuVerification.HadPrefs", false)) PlayerPrefs.SetString(GameSettings.PreferenceKey, SessionState.GetString("MainMenuVerification.Prefs", ""));
        else PlayerPrefs.DeleteKey(GameSettings.PreferenceKey);
        PlayerPrefs.Save();
        if (error != null) Debug.LogException(error);
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}
