using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Esc の一時停止メニュー。検査に戻る／設定／ハブに戻る（ハブではタイトルに戻る）。
/// 「設定」のボタンは、シーンを作り直さずに足せるよう、開始時に「検査に戻る」を複製して作る（2026-11-08）。
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [SerializeField] private GameObject menuPanel;

    private bool isPaused = false;
    private TMP_Text fontSource;

    void Start()
    {
        AddSettingsButton();
    }

    void Update()
    {
        // 設定の画面が開いている間と、その Esc で閉じたフレームは反応しない
        if (SZSettingsUI.IsOpen || SZSettingsUI.JustClosed) return;
        if (Input.GetKeyDown(KeyCode.Escape))
            TogglePause();
    }

    public void TogglePause()
    {
        isPaused = !isPaused;
        menuPanel.SetActive(isPaused);
        Time.timeScale = isPaused ? 0f : 1f;
        Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;
    }

    public void Resume()
    {
        isPaused = false;
        menuPanel.SetActive(false);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public void OpenSettings()
    {
        SZAudio.Play(SZAudio.Sfx.UiSelect);
        SZSettingsUI.Open(fontSource);
    }

    public void ReturnToHub()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        GameManager.GetOrCreate().TransitionTo(GameManager.SceneHub);
    }

    /// <summary>ハブの一時停止メニュー用（ハブからはタイトルへ戻る）。</summary>
    public void ReturnToTitle()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        GameManager.GetOrCreate().TransitionTo(GameManager.SceneTitle);
    }

    // ─── 「設定」のボタンを足す ─────────────────────────────────────────────
    private void AddSettingsButton()
    {
        if (menuPanel == null) return;
        Button resume = null, back = null;
        foreach (var b in menuPanel.GetComponentsInChildren<Button>(true))
        {
            if (b.name == "Resume") resume = b;
            else if (b.name == "ReturnToHub" || b.name == "ReturnToTitle") back = b;
            else if (b.name == "Settings") return;   // もうある
        }
        if (resume == null || back == null) return;

        var rr = (RectTransform)resume.transform;
        var br = (RectTransform)back.transform;
        var card = rr.parent as RectTransform;
        float gap = rr.anchoredPosition.y - br.anchoredPosition.y;   // ボタンの間隔（110）

        // カードを 1 段ぶん高くし、ボタンを 上から 戻る／設定／ハブ に並べ直す
        if (card != null) card.sizeDelta += new Vector2(0f, gap);
        rr.anchoredPosition += new Vector2(0f, gap / 2f);
        var sr = Instantiate(rr.gameObject, rr.parent).GetComponent<RectTransform>();
        sr.name = "Settings";
        sr.anchoredPosition = rr.anchoredPosition - new Vector2(0f, gap);
        br.anchoredPosition = sr.anchoredPosition - new Vector2(0f, gap);

        var label = sr.GetComponentInChildren<TMP_Text>(true);
        if (label != null) { label.text = "設定"; fontSource = label; }
        var btn = sr.GetComponent<Button>();
        btn.onClick = new Button.ButtonClickedEvent();   // 複製元の「検査に戻る」を外す
        btn.onClick.AddListener(OpenSettings);
    }
}
