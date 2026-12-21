using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class SettingsMenu : MonoBehaviour
{
    [Header("Editable UI references")]
    public Button openButton, closeButton, applyDisplayButton, resetButton;
    public GameObject modal;
    public Slider master, bgm, sfx;
    public TMP_Text masterValue, bgmValue, sfxValue, status, resolutionLabel, fullscreenLabel;
    public Button previousResolution, nextResolution, fullscreenButton;
    [Tooltip("창 모드 선택기의 '<' 버튼(선택). fullscreenButton은 '>' 버튼이다. 둘 다 전체화면/창 모드를 바꾼다.")]
    public Button previousFullscreen;
    [Tooltip("CANCEL: 연 뒤에 바꾼 음량을 되돌리고, 적용하지 않은 화면 변경을 버린 채 닫는다(선택).")]
    public Button cancelButton;
    [Tooltip("열기/닫기 CRT 애니메이션(선택). 비워 두면 즉시 열고 닫는다.")]
    public SettingsCrtTransition transition;
    // 화면 탭의 '코드' 칸: prompt → 갓 모드
    public TMP_InputField codeInput;
    [HideInInspector] public int layoutVersion; // SettingsUIBuilder.LayoutVersion

    [Header("Category tabs (왼쪽 카테고리 버튼 → 오른쪽 페이지)")]
    [Tooltip("같은 순서로 tabPages / tabMarkers와 짝을 이룬다. 비워 두면 탭 없이 모든 항목이 한 화면에 보인다.")]
    public Button[] tabButtons = new Button[0];
    public GameObject[] tabPages = new GameObject[0];
    [Tooltip("선택된 탭 버튼에 켜지는 표시(빨간 막대 등). 비워도 된다.")]
    public GameObject[] tabMarkers = new GameObject[0];
    public int CurrentTab { get; private set; }
    private static readonly Color SelectedText = new Color(.97f, .98f, 1f), IdleText = new Color(.62f, .7f, .96f);

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private readonly List<InputAction> suspendedActions = new List<InputAction>();
    private int resolutionIndex;
    private bool fullscreen;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float openMaster, openBgm, openSfx;
    private bool isOpen;
    private CanvasGroup modalGroup;
    public bool IsOpen => isOpen;

    private void Awake()
    {
        modal.SetActive(false);
        // 닫히는 애니메이션 동안에도 뒤쪽 메뉴를 바로 누를 수 있도록 입력 차단을 끄는 데 쓴다.
        modalGroup = modal.GetComponent<CanvasGroup>();
        if (modalGroup == null) modalGroup = modal.AddComponent<CanvasGroup>();
        GameSettings.Initialize();
        BuildResolutions();
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);
        master.onValueChanged.AddListener(v => { GameSettings.Current.master = v; LiveChanged(masterValue, v); });
        bgm.onValueChanged.AddListener(v => { GameSettings.Current.bgm = v; LiveChanged(bgmValue, v); });
        sfx.onValueChanged.AddListener(v => { GameSettings.Current.sfx = v; LiveChanged(sfxValue, v); });
        previousResolution.onClick.AddListener(() => CycleResolution(-1));
        nextResolution.onClick.AddListener(() => CycleResolution(1));
        fullscreenButton.onClick.AddListener(ToggleFullscreen);
        if (previousFullscreen != null) previousFullscreen.onClick.AddListener(ToggleFullscreen);
        if (cancelButton != null) cancelButton.onClick.AddListener(Cancel);
        applyDisplayButton.onClick.AddListener(ApplyDisplay);
        resetButton.onClick.AddListener(() => { GameSettings.ResetAudio(); Refresh(); status.text = "소리 설정을 초기화했습니다."; });
        if (codeInput != null) codeInput.onSubmit.AddListener(SubmitCode);
        for (int i = 0; i < tabButtons.Length; i++)
        {
            int tab = i;
            if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => ShowTab(tab));
        }
        Refresh();
    }

    // 왼쪽 패널에 index번째 카테고리 페이지만 보이게 하고, 해당 버튼에 선택 표시를 켠다.
    public void ShowTab(int index)
    {
        if (tabPages.Length == 0) return;
        CurrentTab = Mathf.Clamp(index, 0, tabPages.Length - 1);
        for (int i = 0; i < tabPages.Length; i++)
            if (tabPages[i] != null) tabPages[i].SetActive(i == CurrentTab);
        for (int i = 0; i < tabMarkers.Length; i++)
            if (tabMarkers[i] != null) tabMarkers[i].SetActive(i == CurrentTab);
        // 선택된 탭 글자는 밝게, 나머지는 어둡게
        for (int i = 0; i < tabButtons.Length; i++)
        {
            var label = tabButtons[i] != null ? tabButtons[i].GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null) label.color = i == CurrentTab ? SelectedText : IdleText;
        }
    }

    public void Open()
    {
        if (IsOpen) return;
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        suspendedActions.Clear();
        var map = InputSystem.actions?.FindActionMap("Player");
        if (map != null) foreach (var action in map.actions) if (action.enabled) { suspendedActions.Add(action); action.Disable(); }
        isOpen = true;
        modalGroup.blocksRaycasts = true;
        modal.SetActive(true);
        openButton.interactable = false;
        Refresh();
        openMaster = GameSettings.Current.master; openBgm = GameSettings.Current.bgm; openSfx = GameSettings.Current.sfx;
        if (transition != null) transition.PlayOpen();
        ShowTab(0);
        status.text = "";
        var focus = tabButtons.Length > 0 && tabButtons[0] != null ? tabButtons[0] : closeButton;
        EventSystem.current?.SetSelectedGameObject(focus.gameObject);
    }

    public void SubmitCode(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        bool ok = GodMode.TryCode(text);
        status.text = !ok ? "알 수 없는 코드입니다." : GodMode.Enabled ? "갓 모드가 켜졌습니다. 층과 전투를 넘길 수 있습니다." : "갓 모드가 꺼졌습니다.";
        if (codeInput != null) codeInput.text = "";
        MenuSfx.Click();
    }

    public void Close()
    {
        if (!IsOpen) return;
        GameSettings.Save();
        isOpen = false;
        modalGroup.blocksRaycasts = false;
        RestoreGame();
        openButton.interactable = true;
        EventSystem.current?.SetSelectedGameObject(null);
        // 게임 상태는 즉시 복구하고, 창은 애니메이션이 끝난 뒤 끈다.
        if (transition != null) transition.PlayClose(() => { if (!isOpen) modal.SetActive(false); });
        else modal.SetActive(false);
    }

    public void Cancel()
    {
        if (!IsOpen) return;
        GameSettings.Current.master = openMaster; GameSettings.Current.bgm = openBgm; GameSettings.Current.sfx = openSfx;
        GameSettings.ApplyLive();
        Refresh();
        Close();
    }

    private void ToggleFullscreen() { fullscreen = !fullscreen; RefreshDisplay(); }

    private void RestoreGame()
    {
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        foreach (var action in suspendedActions) action.Enable();
        suspendedActions.Clear();
    }

    private void OnDestroy()
    {
        if (IsOpen) { GameSettings.Save(); RestoreGame(); }
    }

    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    private void BuildResolutions()
    {
        foreach (var r in Screen.resolutions) AddResolution(r.width, r.height);
        AddResolution(1280, 720); AddResolution(1600, 900); AddResolution(1920, 1080);
        AddResolution(Screen.width, Screen.height);
        AddResolution(GameSettings.Current.width, GameSettings.Current.height);
        resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
    }
    private void AddResolution(int w, int h) { var size = new Vector2Int(w, h); if (w >= 640 && h >= 480 && !resolutions.Contains(size)) resolutions.Add(size); }
    private void CycleResolution(int step) { resolutionIndex = (resolutionIndex + step + resolutions.Count) % resolutions.Count; RefreshDisplay(); }
    public void ApplyDisplay()
    {
        var size = resolutions[resolutionIndex];
        GameSettings.Current.width = size.x; GameSettings.Current.height = size.y; GameSettings.Current.fullscreen = fullscreen;
        GameSettings.ApplyDisplay(); GameSettings.Save();
        status.text = Application.isEditor ? "화면 설정 저장됨. 전체 화면은 빌드에서 확인하세요." : "화면 설정을 적용했습니다.";
    }
    private void RefreshDisplay()
    {
        var size = resolutions[resolutionIndex];
        resolutionLabel.text = size.x + " x " + size.y;
        fullscreenLabel.text = fullscreen ? "전체 화면" : "창";
    }
    // 슬라이더를 드래그하는 동안 매 틱 디스크에 쓰지 않도록 저장은 Close/OnDestroy에서 한 번만 한다.
    private void LiveChanged(TMP_Text label, float value) { GameSettings.ApplyLive(); SetPercent(label, value); }
    private static void SetPercent(TMP_Text label, float value) => label.text = Mathf.RoundToInt(value * 100) + "%";
    private void RefreshValues()
    {
        SetPercent(masterValue, master.value);
        SetPercent(bgmValue, bgm.value);
        SetPercent(sfxValue, sfx.value);
    }
    private void Refresh()
    {
        var data = GameSettings.Current;
        master.SetValueWithoutNotify(data.master); bgm.SetValueWithoutNotify(data.bgm); sfx.SetValueWithoutNotify(data.sfx);
        resolutionIndex = Mathf.Max(0, resolutions.IndexOf(new Vector2Int(data.width, data.height)));
        fullscreen = data.fullscreen;
        RefreshDisplay(); RefreshValues();
    }
}
