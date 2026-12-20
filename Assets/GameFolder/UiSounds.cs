using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 게임 안의 모든 UI 조작에 효과음을 한 번에 붙인다(화면마다 따로 연결하지 않아도 된다).
//  - 버튼·토글·드롭다운을 누르면(마우스 클릭 또는 Enter) MenuSfx.Click
//  - 슬라이더를 끌거나 방향키로 움직이면 MenuSfx.Tick(가볍고 짧게, 연달아 울리지 않게)
// 씬이 열린 뒤 0.4초마다 새로 생긴 조작 요소를 찾아 UiSoundHook을 달아 준다(꺼져 있는 화면 포함).
// 소리를 따로 내는 버튼(예: 게임 시작 철문)에는 NoUiSound를 붙이고, 조건부로 울려야 하면 IUiSoundGate를 구현한다.
public class UiSounds : MonoBehaviour
{
    private static UiSounds instance;
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("UiSounds");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UiSounds>();
    }

    /// <summary>지금 있는 조작 요소에 바로 소리를 단다(검증·화면을 막 만든 직후용).</summary>
    public static void ScanNow()
    {
        foreach (var s in FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s is not Scrollbar && !s.GetComponent<UiSoundHook>() && !s.GetComponent<NoUiSound>()) s.gameObject.AddComponent<UiSoundHook>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + .4f;
        ScanNow();
    }
}

public class NoUiSound : MonoBehaviour { }

public interface IUiSoundGate { bool PlaysSound { get; } }

public class UiSoundHook : MonoBehaviour, IPointerClickHandler, ISubmitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Selectable selectable;
    private bool dragging;
    // 직전 프레임에 누를 수 있었는지. 설정 버튼처럼 누르는 순간(onClick 안에서) 스스로 비활성이 되는 버튼도 소리가 나게.
    private bool wasInteractable;

    private void OnEnable() => wasInteractable = selectable != null && selectable.IsInteractable();
    private void LateUpdate() => wasInteractable = selectable != null && selectable.IsInteractable();

    private bool inGame;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        inGame = GetComponentInParent<FloorMapScreen>(true) != null;
        if (selectable is Slider slider) slider.onValueChanged.AddListener(_ => { if (dragging || IsSelected) MenuSfx.Tick(); });
    }

    private bool IsSelected => EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;

    private bool Allowed
    {
        get
        {
            if (selectable == null || !(wasInteractable || selectable.IsInteractable()) || selectable is Slider || GetComponent<NoUiSound>()) return false;
            if (inGame) return false; // 출격 후 화면(배치도)은 GameSfx로 따로 소리를 낸다
            var gate = GetComponent<IUiSoundGate>();
            return gate == null || gate.PlaysSound;
        }
    }

    public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && Allowed) MenuSfx.Click(); }
    public void OnSubmit(BaseEventData e) { if (Allowed) MenuSfx.Click(); }
    public void OnPointerDown(PointerEventData e) => dragging = true;
    public void OnPointerUp(PointerEventData e) => dragging = false;
}
