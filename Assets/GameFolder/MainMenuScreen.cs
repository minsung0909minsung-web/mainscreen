using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 메인 화면과 하위 화면(게임 시작/불러오기/나가기 확인)을 전환한다.
// 설정 창은 SettingsMenu가 직접 열고 닫는다(SettingsMenu.openButton = settingsButton).
public class MainMenuScreen : MonoBehaviour
{
    public enum MenuPage { Main, StartGame, LoadGame, QuitConfirm }

    [Header("Main screen")]
    public GameObject mainScreen; // SketchLayout
    public Button startButton, loadButton, settingsButton, quitButton;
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
        startButton.onClick.AddListener(() => Show(MenuPage.StartGame, startButton));
        loadButton.onClick.AddListener(() => Show(MenuPage.LoadGame, loadButton));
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
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
    }

    public void Show(MenuPage screen, Button from)
    {
        if (settings != null && settings.IsOpen) settings.Close();
        if (screen != MenuPage.Main && from != null) returnFocus = from;
        Current = screen;
        // 나가기 확인은 메인 화면 위에 겹쳐 보이고, 나머지는 메인 화면을 대체한다.
        mainScreen.SetActive(screen == MenuPage.Main || screen == MenuPage.QuitConfirm);
        startScreen.SetActive(screen == MenuPage.StartGame);
        loadScreen.SetActive(screen == MenuPage.LoadGame);
        quitScreen.SetActive(screen == MenuPage.QuitConfirm);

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
            _ => returnFocus,
        };
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(focus != null ? focus.gameObject : null);
        if (screen == MenuPage.Main) returnFocus = null;
    }

    public void ShowMain() => Show(MenuPage.Main, null);
    public void Back() => ShowMain();

    public void StartNewGame()
    {
        if (loadingScene) return;
        if (characterSelect != null && !characterSelect.TryConfirm()) return; // 편성 결과를 RunSetup에 저장
        onStartGame.Invoke();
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
