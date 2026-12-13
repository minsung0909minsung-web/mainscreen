using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class MainMenuScreen : MonoBehaviour
{
    public Button startButton, loadButton, settingsButton, quitButton;
    public Text additionalMenuText;
    [Header("Connect gameplay when ready")]
    public UnityEvent onStartGame = new UnityEvent();
    public UnityEvent onLoadGame = new UnityEvent();

    private void Awake()
    {
        startButton.onClick.AddListener(() =>
        {
            if (onStartGame.GetPersistentEventCount() == 0) additionalMenuText.text = "게임을 준비 중입니다";
            onStartGame.Invoke();
        });
        loadButton.onClick.AddListener(() =>
        {
            if (onLoadGame.GetPersistentEventCount() == 0) additionalMenuText.text = "불러오기는 준비 중입니다";
            onLoadGame.Invoke();
        });
        quitButton.onClick.AddListener(Quit);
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
