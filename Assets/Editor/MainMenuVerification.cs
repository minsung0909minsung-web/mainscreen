using System;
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
    private static int stage, ticks;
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
            stage = ticks = 0; deadline = EditorApplication.timeSinceStartup + 90;
            mouse = InputSystem.AddDevice<Mouse>();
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
    private static void Tick()
    {
        if (!SessionState.GetBool(Active, false) || !EditorApplication.isPlaying || mouse == null) return;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Timed out at " + stage);
            if (++ticks < 10) return;
            ticks = 0;
            switch (stage++)
            {
                case 0:
                    menu = UnityEngine.Object.FindFirstObjectByType<MainMenuScreen>();
                    settings = UnityEngine.Object.FindFirstObjectByType<SettingsMenu>();
                    Require(menu != null && settings != null && settings.openButton == menu.settingsButton, "Settings button not connected");
                    Require(!settings.transform.Find("OpenSettingsButton").gameObject.activeSelf, "Duplicate settings shortcut");
                    foreach (var node in menu.GetComponentsInChildren<Transform>(true)) Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0, "Missing script: " + node.name);
                    foreach (var text in menu.GetComponentsInChildren<Text>()) Require(text.font != null && text.font.HasCharacter('맵'), "Korean font unavailable");
                    Require(menu.GetComponentsInChildren<MenuImageSlot>().Length == 2, "Map and logo image slots required");
                    Canvas.ForceUpdateCanvases();
                    clickPoint = RectTransformUtility.WorldToScreenPoint(null, menu.settingsButton.transform.TransformPoint(((RectTransform)menu.settingsButton.transform).rect.center));
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint });
                    break;
                case 1:
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }); InputSystem.Update();
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = clickPoint }, hits);
                    Require(hits.Count > 0 && hits[0].gameObject == menu.settingsButton.gameObject, "Polygon button hit does not match its visible location");
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }.WithButton(MouseButton.Left)); break;
                case 2: InputSystem.QueueStateEvent(mouse, new MouseState { position = clickPoint }); break;
                case 3:
                    Require(settings.IsOpen, "Settings click failed");
                    PreparePreview(1920, 1080); break;
                case 4:
                    SavePreview("Logs/MainMenu-Settings.png"); settings.Close();
                    PreparePreview(1920, 1080); break;
                case 5:
                    SavePreview("Logs/MainMenu-1920x1080.png"); PreparePreview(1024, 768); break;
                case 6:
                    SavePreview("Logs/MainMenu-1024x768.png");
                    Debug.Log("MAIN_MENU_ALL_PASS: editable primitives, Korean labels, map/logo slots, settings raycast and click, 16:9 and 4:3 previews");
                    Finish(null); break;
            }
        }
        catch (Exception error) { Finish(error); }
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
