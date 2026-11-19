using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// TitleScene の進行（Docs/EndingPlan.md §5）。
///   フェードイン → PRESS ANY KEY → メニュー
///   メニュー：検査を始める（周回の途中なら「検査を再開する」と「最初から検査する」）／観測記録
///   観測記録：5 検査の自己ベスト・評価・前任者の記録、開いた観測ログ、到達した結末。「記録をすべて消す」（確認つき）
/// 本来の結末（観測者）に到達していれば、タイトルの下に 5 色の点が灯る（色が戻ったしるし）。
/// 操作：↑↓ / W S で選ぶ、Enter / Space / クリックで決める、Esc で戻る。
/// </summary>
public class TitleController : MonoBehaviour
{
    [Header("タイトル")]
    [SerializeField] private CanvasGroup     titleGroup;
    [SerializeField] private TextMeshProUGUI pressAnyKeyText;
    [SerializeField] private TextMeshProUGUI examinerText;
    [SerializeField] private Image[]         domainDots;      // 本来の結末に到達したら、ゲームの色で灯る

    [Header("メニュー")]
    [SerializeField] private CanvasGroup       menuGroup;
    [SerializeField] private Button[]          menuButtons;   // 最大 3 つ（上から）
    [SerializeField] private TextMeshProUGUI   menuHint;

    [Header("観測記録")]
    [SerializeField] private GameObject      archivePanel;
    [SerializeField] private TextMeshProUGUI archiveTable;
    [SerializeField] private TextMeshProUGUI archiveLogs;
    [SerializeField] private TextMeshProUGUI archiveEndings;
    [SerializeField] private Button          clearButton;
    [SerializeField] private Button          backButton;
    [SerializeField] private GameObject      confirmPanel;
    [SerializeField] private Button          confirmYes;
    [SerializeField] private Button          confirmNo;

    [Header("Timing")]
    [SerializeField] private float fadeInDuration   = 2f;
    [SerializeField] private float blinkInterval    = 0.6f;
    [SerializeField] private float examinerDuration = 2f;

    private enum State { Intro, PressKey, Menu, Archive, Confirm, Starting, Settings }
    private State state = State.Intro;

    private enum Item { Start, Resume, Restart, Archive, Settings }
    private Item[] items;
    private int selected;
    private Coroutine blink;

    private static readonly Color Selected   = new Color32(0xE8, 0xE8, 0xE4, 0xFF);
    private static readonly Color Unselected = new Color32(0x6E, 0x70, 0x72, 0xFF);
    private static readonly Color[] DomainColors =
    {
        new Color32(0xE0, 0x45, 0x3A, 0xFF), new Color32(0xF0, 0xA0, 0x30, 0xFF), new Color32(0x4C, 0xC3, 0x8A, 0xFF),
        new Color32(0x8A, 0x5C, 0xF5, 0xFF), new Color32(0x3D, 0x7F, 0xF0, 0xFF),
    };

    private GameManager Gm => GameManager.GetOrCreate();

    IEnumerator Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        GameManager.GetOrCreate();

        if (titleGroup != null)      titleGroup.alpha = 0f;
        if (examinerText != null)    examinerText.gameObject.SetActive(false);
        if (pressAnyKeyText != null) pressAnyKeyText.gameObject.SetActive(false);
        if (menuGroup != null)       { menuGroup.alpha = 0f; menuGroup.gameObject.SetActive(false); }
        if (archivePanel != null)    archivePanel.SetActive(false);
        if (confirmPanel != null)    confirmPanel.SetActive(false);
        RefreshDots();
        EnsureFourButtons();
        WireButtons();

        yield return Fade(titleGroup, 0f, 1f, fadeInDuration);
        if (state != State.Intro) yield break;   // フェード中にメニューが開かれていたら、点滅は始めない
        if (pressAnyKeyText != null) blink = StartCoroutine(BlinkLoop());
        state = State.PressKey;
    }

    void Update()
    {
        switch (state)
        {
            case State.PressKey:
                if (Input.anyKeyDown) { SZAudio.Play(SZAudio.Sfx.UiSelect); OpenMenu(); }
                break;
            case State.Menu:
                if (SZSettingsUI.JustClosed) break;   // 設定を閉じた Enter / Esc で、メニューが反応しないように
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Select(selected - 1);
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Select(selected + 1);
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Choose(selected);
                break;
            case State.Archive:
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) CloseArchive();
                break;
            case State.Confirm:
                if (Input.GetKeyDown(KeyCode.Escape)) CloseConfirm();
                break;
        }
    }

    // ─── メニュー ───────────────────────────────────────────────────────────
    private bool RunInProgress
    {
        get
        {
            if (Gm.RunFinished) return false;
            for (int i = 0; i < 5; i++) if (Gm.gameResults[i] != 0) return true;
            return false;
        }
    }

    private void OpenMenu()
    {
        if (blink != null) StopCoroutine(blink);
        if (pressAnyKeyText != null) pressAnyKeyText.gameObject.SetActive(false);
        items = RunInProgress ? new[] { Item.Resume, Item.Restart, Item.Archive, Item.Settings } : new[] { Item.Start, Item.Archive, Item.Settings };
        for (int i = 0; i < menuButtons.Length; i++)
        {
            bool on = i < items.Length;
            menuButtons[i].gameObject.SetActive(on);
            if (on) Label(menuButtons[i]).text = ItemText(items[i]);
        }
        if (menuHint != null) menuHint.text = "↑↓ で選ぶ　Enter で決める";
        menuGroup.gameObject.SetActive(true);
        StartCoroutine(Fade(menuGroup, 0f, 1f, 0.4f));
        Select(0);
        state = State.Menu;
    }

    private static string ItemText(Item it) => it switch
    {
        Item.Start   => "検査を始める",
        Item.Resume  => "検査を再開する",
        Item.Restart => "最初から検査する",
        Item.Settings => "設定・クレジット",
        _            => "観測記録",
    };

    private void Select(int i)
    {
        if (items == null || items.Length == 0) return;
        int before = selected;
        selected = (i + items.Length) % items.Length;
        if (selected != before && state == State.Menu) SZAudio.Play(SZAudio.Sfx.UiMove);
        for (int k = 0; k < items.Length; k++)
        {
            var t = Label(menuButtons[k]);
            t.color = k == selected ? Selected : Unselected;
            t.text = (k == selected ? "＞　" : "　　") + ItemText(items[k]);
        }
    }

    private void Choose(int i)
    {
        if (state != State.Menu || items == null || i >= items.Length) return;
        SZAudio.Play(SZAudio.Sfx.UiSelect);
        switch (items[i])
        {
            case Item.Start:
                if (Gm.RunFinished) Gm.StartNewRun();   // 本来の結末のあとは、新しい周回（観測記録は残す）
                StartCoroutine(StartExam());
                break;
            case Item.Resume:
                StartCoroutine(StartExam());
                break;
            case Item.Restart:
                Gm.StartNewRun();
                StartCoroutine(StartExam());
                break;
            case Item.Archive:
                OpenArchive();
                break;
            case Item.Settings:
                state = State.Settings;
                SZSettingsUI.Open(Label(menuButtons[i]), () => state = State.Menu);
                break;
        }
    }

    private IEnumerator StartExam()
    {
        state = State.Starting;
        yield return Fade(menuGroup, 1f, 0f, 0.4f);
        menuGroup.gameObject.SetActive(false);
        if (ExaminerManager.Instance != null && examinerText != null)
        {
            examinerText.text = ExaminerManager.Instance.GetTitleWelcomeComment();
            examinerText.gameObject.SetActive(true);
        }
        yield return new WaitForSeconds(examinerDuration);
        Cursor.visible = false;
        Gm.TransitionTo(GameManager.SceneHub);
    }

    // ─── 観測記録 ───────────────────────────────────────────────────────────
    private void OpenArchive()
    {
        FillArchive();
        archivePanel.SetActive(true);
        state = State.Archive;
    }

    private void CloseArchive()
    {
        SZAudio.Play(SZAudio.Sfx.UiBack);
        archivePanel.SetActive(false);
        OpenMenu();
    }

    private void OpenConfirm()
    {
        confirmPanel.SetActive(true);
        state = State.Confirm;
    }

    private void CloseConfirm()
    {
        confirmPanel.SetActive(false);
        state = State.Archive;
    }

    private void ClearAll()
    {
        Gm.ClearArchive();
        confirmPanel.SetActive(false);
        FillArchive();
        RefreshDots();
        state = State.Archive;
    }

    private void FillArchive()
    {
        var gm = Gm;
        var t = new StringBuilder();
        t.Append("<size=70%><color=#9A9D9B>検査<pos=34%>自己ベスト<pos=56%>評価<pos=68%>前任者の記録</color></size>\n");
        for (int i = 0; i < 5; i++)
        {
            int best = gm.bestScores[i];
            int pred = GameManager.PredecessorScores[i];
            string bestStr = best > 0 ? best.ToString() : "<color=#6E7072>――</color>";
            string mark = best >= pred ? "<color=#E8E8E4>超えた</color>" : "";
            t.Append($"0{i + 1}　{GameManager.SenseNames[i]}<pos=34%>{bestStr}<pos=56%>{GameManager.Grade(i, best)}" +
                     $"<pos=68%><color=#9A9D9B>{pred}</color>　<size=75%>{mark}</size>\n");
        }
        archiveTable.text = t.ToString();

        var l = new StringBuilder();
        var ex = ExaminerManager.Instance;
        for (int i = 0; i < 5; i++)
        {
            l.Append($"<size=75%><color=#9A9D9B>観測ログ 0{i + 1}　{GameManager.SenseNames[i]}</color></size>\n");
            if (gm.logUnlocked[i] && ex != null)
                l.Append(ex.GetObservationLog(i).Replace("\n", "　")).Append("\n\n");
            else
                l.Append($"<color=#6E7072>封印されています（前任者の記録 {GameManager.PredecessorScores[i]} を超えると開示）</color>\n\n");
        }
        archiveLogs.text = l.ToString();

        var e = new StringBuilder("<size=75%><color=#9A9D9B>到達した結末</color></size>\n");
        for (int k = 0; k < 3; k++)
            e.Append(gm.endingReached[k] ? $"{GameManager.EndingNames[k]}　　" : "<color=#6E7072>――――</color>　　");
        archiveEndings.text = e.ToString();
    }

    // ─── 部品 ───────────────────────────────────────────────────────────────
    /// <summary>
    /// メニューのボタンは、シーンでは 3 つ。「設定・クレジット」を足すと最大 4 つになるので、
    /// 足りなければ最後のボタンを複製し、同じ間隔で下に並べる（2026-11-08）。
    /// </summary>
    private void EnsureFourButtons()
    {
        if (menuButtons == null || menuButtons.Length == 0 || menuButtons.Length >= 4) return;
        var list = new System.Collections.Generic.List<Button>(menuButtons);
        var last = (RectTransform)list[list.Count - 1].transform;
        float gap = list.Count >= 2
            ? ((RectTransform)list[list.Count - 2].transform).anchoredPosition.y - last.anchoredPosition.y
            : last.rect.height + 16f;
        while (list.Count < 4)
        {
            var prev = (RectTransform)list[list.Count - 1].transform;
            var copy = Instantiate(prev.gameObject, prev.parent);
            copy.name = "MenuButton" + list.Count;
            var rt = (RectTransform)copy.transform;
            rt.anchoredPosition = prev.anchoredPosition - new Vector2(0f, gap);
            var b = copy.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            list.Add(b);
        }
        menuButtons = list.ToArray();
    }

    private void WireButtons()
    {
        for (int i = 0; i < menuButtons.Length; i++)
        {
            int k = i;
            menuButtons[i].onClick.RemoveAllListeners();
            menuButtons[i].onClick.AddListener(() => Choose(k));
            var trig = menuButtons[i].GetComponent<HoverSelect>();
            if (trig == null) trig = menuButtons[i].gameObject.AddComponent<HoverSelect>();
            trig.onHover = () => { if (state == State.Menu) Select(k); };
        }
        if (clearButton != null) { clearButton.onClick.RemoveAllListeners(); clearButton.onClick.AddListener(OpenConfirm); }
        if (backButton != null)  { backButton.onClick.RemoveAllListeners();  backButton.onClick.AddListener(CloseArchive); }
        if (confirmYes != null)  { confirmYes.onClick.RemoveAllListeners();  confirmYes.onClick.AddListener(ClearAll); }
        if (confirmNo != null)   { confirmNo.onClick.RemoveAllListeners();   confirmNo.onClick.AddListener(CloseConfirm); }
    }

    private void RefreshDots()
    {
        if (domainDots == null) return;
        bool restored = Gm.endingReached[GameManager.EndingObserver];
        for (int i = 0; i < domainDots.Length; i++)
            if (domainDots[i] != null)
                domainDots[i].color = restored ? DomainColors[i] : new Color32(0x3A, 0x3C, 0x3E, 0xFF);
    }

    private static TextMeshProUGUI Label(Button b) => b.GetComponentInChildren<TextMeshProUGUI>(true);

    private IEnumerator BlinkLoop()
    {
        while (true)
        {
            pressAnyKeyText.gameObject.SetActive(true);
            yield return new WaitForSeconds(blinkInterval);
            pressAnyKeyText.gameObject.SetActive(false);
            yield return new WaitForSeconds(blinkInterval);
        }
    }

    private static IEnumerator Fade(CanvasGroup g, float from, float to, float duration)
    {
        if (g == null) yield break;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        g.alpha = to;
    }
}
