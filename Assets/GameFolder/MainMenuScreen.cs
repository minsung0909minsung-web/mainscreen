using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 메인 화면과 하위 화면(게임 시작/불러오기/캐릭터 관리/도감/나가기 확인)을 전환한다.
// 설정 창은 SettingsMenu가 직접 열고 닫는다(SettingsMenu.openButton = settingsButton).
public class MainMenuScreen : MonoBehaviour
{
    public enum MenuPage { Main, StartGame, LoadGame, QuitConfirm, Characters, Codex, Map, Atlas }

    [Header("Main screen")]
    public GameObject mainScreen; // SketchLayout
    public Button startButton, loadButton, settingsButton, quitButton;
    [Tooltip("철문 옆 조작판")]
    public Button doorButton;
    public bool doorOpensExit;
    [Tooltip("캐릭터 관리 창(SUBJECT ARCHIVE)을 여는 버튼. 예전 '추가 메뉴' 자리.")]
    public Button charactersButton;
    [Tooltip("도감 버튼(예전 '캐릭터' 버튼 자리). codex가 비어 있으면 누를 때 잠깐 '준비 중'으로 바뀐다.")]
    public Button codexButton;
    [Tooltip("모니터 화면의 맵 칸. 누르면 지금까지 발견한 층 구조(MapAtlasScreen).")]
    public Button mapButton;
    public MapAtlasScreen atlas;
    [Tooltip("더 이상 쓰지 않음(예전 '추가 메뉴' 글자).")]
    public Text additionalMenuText;

    [Header("Start game screen")]
    public GameObject startScreen;
    public Button newGameButton, startBackButton; // newGameButton = 캐릭터 선택창의 출격 버튼
    public Text startStatusText;
    [Tooltip("게임 시작 화면의 대원 편성. 비어 있으면 예전처럼 바로 새 게임을 시작한다.")]
    public CharacterSelectScreen characterSelect;

    [Header("Load game screen")]
    public GameObject loadScreen;
    public Button[] loadSlotButtons = new Button[0];
    public Button loadBackButton;
    public Text loadStatusText;

    [Header("Character archive")]
    public CharacterArchiveScreen archive;

    [Header("Floor map")]
    [Tooltip("출격 후 보이는 층 배치도(FloorMapInstaller가 만듦). 비어 있으면 예전처럼 gameplayScene을 불러온다.")]
    public FloorMapScreen floorMap;

    [Header("Item codex")]
    [Tooltip("도감 창. 메인 화면 위에 겹쳐서 열린다(ItemCodexInstaller가 만듦).")]
    public ItemCodexScreen codex;

    [Header("Quit confirm")]
    public GameObject quitScreen;
    public Button quitConfirmButton, quitCancelButton;

    [Header("Connect gameplay when ready")]
    [Tooltip("새 게임에서 불러올 씬 이름. Build Settings에 등록되어 있어야 한다. 비워 두면 On Start Game 이벤트만 실행한다.")]
    public string gameplayScene = "";
    public UnityEvent onStartGame = new UnityEvent();
    [Tooltip("불러오기 슬롯을 눌렀을 때 슬롯 번호(1부터)를 전달한다.")]
    public UnityEvent<int> onLoadSlot = new UnityEvent<int>();

    public MenuPage Current { get; private set; } = MenuPage.Main;
    private bool codexOverMap;
    private int codexSibling = -1;
    /// <summary>인게임(배치도) 일시 정지 창에서 연 도감이 떠 있는지</summary>
    public bool CodexOverMap => codexOverMap;

    // 인게임 일시 정지 창 → 도감: 배치도는 그대로 두고 그 위에 도감을 띄운다. 닫으면 일시 정지 창으로 돌아간다.
    private bool godGrantedInCodex;
    public void OpenCodexOverMap()
    {
        if (codex == null || Current != MenuPage.Map || codexOverMap) return;
        codexOverMap = true;
        codex.InRun = true; // 갓 모드면 도감에서 아이템을 얻을 수 있다
        codexSibling = codex.transform.GetSiblingIndex();
        codex.gameObject.SetActive(true);
        codex.transform.SetAsLastSibling();
        codex.Open();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(codex.DefaultFocus != null ? codex.DefaultFocus.gameObject : null);
    }

    private void CloseCodexOverMap()
    {
        codexOverMap = false;
        codex.InRun = false;
        if (godGrantedInCodex && floorMap != null) { godGrantedInCodex = false; floorMap.RefreshItems(); floorMap.OnSpecialClosed(); } // 아이템 칸 갱신 + 재료가 모였으면 자동 조합
        codex.gameObject.SetActive(false);
        if (codexSibling >= 0) codex.transform.SetSiblingIndex(codexSibling);
        if (floorMap != null && EventSystem.current != null && floorMap.resumeButton != null) EventSystem.current.SetSelectedGameObject(floorMap.resumeButton.gameObject);
    }
    private SettingsMenu settings;
    private Button returnFocus;
    private bool loadingScene;

    private void Awake()
    {
        settings = FindFirstObjectByType<SettingsMenu>();
        if (mainScreen == null || startScreen == null || loadScreen == null || quitScreen == null)
        {
            Debug.LogError("메인 메뉴 하위 화면이 연결되지 않았습니다. Tools > Main Menu > Add or Rebuild Sub Screens 를 실행하세요.", this);
            enabled = false;
            return;
        }
        startButton.onClick.AddListener(EnterStart);
        // 버튼 '딸깍' 소리는 UiSounds가 모든 버튼에 붙인다. 철문은 문 소리를 따로 내므로 뺀다.
        if (!startButton.GetComponent<NoUiSound>()) startButton.gameObject.AddComponent<NoUiSound>();
        if (doorButton != null && doorButton != startButton) doorButton.onClick.AddListener(() => Show(doorOpensExit ? MenuPage.QuitConfirm : MenuPage.StartGame, doorButton));
        if (loadButton != null) loadButton.onClick.AddListener(() => Show(MenuPage.LoadGame, loadButton));
        if (charactersButton != null && archive != null) charactersButton.onClick.AddListener(() => Show(MenuPage.Characters, charactersButton));
        if (archive != null) archive.BackRequested += Back;
        if (codexButton != null && codex != null) codexButton.onClick.AddListener(() => Show(MenuPage.Codex, codexButton));
        else if (codexButton != null) codexButton.onClick.AddListener(() => StartCoroutine(FlashLabel(codexButton, "준비 중")));
        if (codex != null) codex.BackRequested += () => { if (codexOverMap) CloseCodexOverMap(); else Back(); };
        if (mapButton != null && atlas != null) mapButton.onClick.AddListener(() => Show(MenuPage.Atlas, mapButton));
        if (atlas != null) atlas.BackRequested += Back;
        if (floorMap != null) floorMap.CodexRequested += OpenCodexOverMap;
        if (codex != null) codex.GodGranted += _ => { godGrantedInCodex = true; if (floorMap != null) floorMap.RefreshItems(); };
        if (floorMap != null) floorMap.BackRequested += Back;
        quitButton.onClick.AddListener(() => Show(MenuPage.QuitConfirm, quitButton));

        newGameButton.onClick.AddListener(StartNewGame);
        startBackButton.onClick.AddListener(Back);
        for (int i = 0; i < loadSlotButtons.Length; i++)
        {
            int slot = i + 1;
            loadSlotButtons[i].onClick.AddListener(() => LoadSlot(slot));
        }
        loadBackButton.onClick.AddListener(Back);
        quitConfirmButton.onClick.AddListener(Quit);
        quitCancelButton.onClick.AddListener(Back);

        Show(MenuPage.Main, null);
    }

    private void Update()
    {
        // 설정 창은 자체적으로 Esc를 처리한다(SettingsMenu가 먼저 실행됨).
        if (Current == MenuPage.Main || (settings != null && settings.IsOpen)) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (Current == MenuPage.Characters && archive != null && archive.HandleBack()) return; // 상세창이 열려 있으면 그것만 닫는다
            if (Current == MenuPage.Codex && codex != null) { codex.RequestClose(); return; } // 닫히는 애니메이션 뒤 메인으로
            if (Current == MenuPage.Atlas && atlas != null) { atlas.RequestClose(); return; }
            if (Current == MenuPage.Map && codexOverMap && codex != null) { codex.RequestClose(); return; } // 인게임에서 연 도감: 닫으면 일시 정지 창으로
            if (Current == MenuPage.Map && floorMap != null) { floorMap.HandleEscape(); return; } // 배치도: 가운데 일시 정지 창
            Back();
        }
    }

    // 아직 연결된 화면이 없는 버튼: 잠깐 다른 글자를 보여 주고 되돌린다
    private System.Collections.IEnumerator FlashLabel(Button button, string message)
    {
        var label = button.GetComponentInChildren<Text>(true);
        if (label == null || label.text == message) yield break;
        string original = label.text;
        label.text = message;
        yield return new WaitForSecondsRealtime(1.2f);
        label.text = original;
    }

    public void Show(MenuPage screen, Button from)
    {
        if (settings != null && settings.IsOpen) settings.Close();
        if (screen != MenuPage.Main && from != null) returnFocus = from;
        Current = screen;
        // 나가기 확인과 도감은 메인 화면 위에 겹쳐 보이고, 나머지는 메인 화면을 대체한다.
        if (codexOverMap) CloseCodexOverMap();
        mainScreen.SetActive(screen == MenuPage.Main || screen == MenuPage.QuitConfirm || screen == MenuPage.Codex || screen == MenuPage.Atlas);
        if (atlas != null) atlas.gameObject.SetActive(screen == MenuPage.Atlas);
        if (screen == MenuPage.Atlas && atlas != null) atlas.Open();
        startScreen.SetActive(screen == MenuPage.StartGame);
        loadScreen.SetActive(screen == MenuPage.LoadGame);
        quitScreen.SetActive(screen == MenuPage.QuitConfirm);
        if (archive != null) archive.gameObject.SetActive(screen == MenuPage.Characters);
        if (screen == MenuPage.Characters && archive != null) archive.Open();
        if (codex != null) codex.gameObject.SetActive(screen == MenuPage.Codex);
        if (screen == MenuPage.Codex && codex != null) codex.Open();
        if (floorMap != null) floorMap.gameObject.SetActive(screen == MenuPage.Map);
        if (screen == MenuPage.Map && floorMap != null) floorMap.Begin();

        if (screen == MenuPage.StartGame)
        {
            if (characterSelect != null) characterSelect.Open();
            else startStatusText.text = "새 게임을 시작합니다.";
        }
        if (screen == MenuPage.LoadGame) loadStatusText.text = "불러올 슬롯을 선택하세요.";

        Button focus = screen switch
        {
            MenuPage.StartGame => characterSelect != null ? characterSelect.DefaultFocus : newGameButton,
            MenuPage.LoadGame => loadSlotButtons.Length > 0 ? loadSlotButtons[0] : loadBackButton,
            MenuPage.QuitConfirm => quitCancelButton,
            MenuPage.Characters => archive != null ? archive.DefaultFocus : null,
            MenuPage.Codex => codex != null ? codex.DefaultFocus : null,
            MenuPage.Atlas => atlas != null ? atlas.DefaultFocus : null,
            MenuPage.Map => floorMap != null ? floorMap.DefaultFocus as Button : null,
            _ => returnFocus,
        };
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(focus != null ? focus.gameObject : null);
        if (screen == MenuPage.Main) returnFocus = null;
    }

    // 게임 시작(철문): 문이 열린 채로 걸쇠·삐걱임 소리 → 걸어 들어가는 발소리 → 화면이 검게 바뀌며 대원 편성으로
    public void EnterStart()
    {
        if (ScreenFade.IsRunning || Current != MenuPage.Main) return;
        var door = startButton != null ? startButton.GetComponent<DoorHoverOpen>() : null;
        if (door == null) { Show(MenuPage.StartGame, startButton); return; }
        door.forceOpen = true;
        MenuSfx.DoorOpen();
        StartCoroutine(Footsteps());
        ScreenFade.Play(() => Show(MenuPage.StartGame, startButton), 1.3f, .5f, .6f);
    }

    private System.Collections.IEnumerator Footsteps()
    {
        yield return new WaitForSecondsRealtime(.6f);
        for (int i = 0; i < 4; i++) { MenuSfx.Step(); yield return new WaitForSecondsRealtime(.36f); }
    }

    public void ShowMain() => Show(MenuPage.Main, null);
    public void Back() => ShowMain();

    public void StartNewGame()
    {
        if (loadingScene) return;
        if (characterSelect != null && !characterSelect.TryConfirm()) return; // 편성 결과를 RunSetup에 저장
        onStartGame.Invoke();
        if (floorMap != null) // 1층 배치도부터. 시작 화면처럼 철문이 닫혔다 열리는 사이에 바뀐다.
        {
            if (!SceneDoorTransition.Play(() => Show(MenuPage.Map, newGameButton))) Show(MenuPage.Map, newGameButton);
            return;
        }
        if (!string.IsNullOrWhiteSpace(gameplayScene))
        {
            if (Application.CanStreamedLevelBeLoaded(gameplayScene))
            {
                loadingScene = true;
                startStatusText.text = "불러오는 중...";
                SceneManager.LoadSceneAsync(gameplayScene, LoadSceneMode.Single);
                return;
            }
            Debug.LogError($"Scene '{gameplayScene}' is missing from the enabled Build Settings scenes.", this);
        }
        if (onStartGame.GetPersistentEventCount() == 0)
            startStatusText.text = "게임 플레이 화면은 아직 준비 중입니다.";
    }

    public void LoadSlot(int slot)
    {
        onLoadSlot.Invoke(slot);
        if (onLoadSlot.GetPersistentEventCount() == 0)
            loadStatusText.text = $"슬롯 {slot}: 저장된 데이터가 없습니다.";
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
