using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the phase result report and game complete report overlays.
/// 罫線の文字は使わず、リッチテキストで組む（日本語フォントの SDF に罫線が無いため）。
/// </summary>
public class ResultReportUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject  reportPanel;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float       fadeInDuration = 0.5f;

    [Header("Phase Report Fields")]
    [SerializeField] private TextMeshProUGUI phaseReportText;

    [Header("Game Complete Report Fields")]
    [SerializeField] private TextMeshProUGUI gameCompleteText;

    // Callback invoked when the player presses Any Key
    private Action onContinueCallback;

    void Awake()
    {
        reportPanel.SetActive(false);
    }

    void Update()
    {
        // 表示した直後の入力（投げ終わりのクリックなど）で閉じないよう、フェードが終わるまで待つ
        if (reportPanel.activeSelf && canvasGroup.alpha >= 1f && Input.anyKeyDown)
        {
            HideAndContinue();
        }
    }

    // ─── Phase Report ──────────────────────────────────────────────────────
    public void ShowPhaseReport(
        int phase, int totalPhases, bool isPass,
        int score, int prevScore, int delta,
        string comment, Action onContinue)
    {
        onContinueCallback = onContinue;

        string resultStr = isPass ? "<color=#4CC38A>PASS</color>" : "<color=#E0453A>FAIL</color>";
        string prevStr   = prevScore > 0 ? prevScore.ToString() : "----";
        string deltaStr  = delta >= 0 ? $"+{delta}" : $"{delta}";

        // 罫線の文字（╔═║）はフォントに無く □ になるため、リッチテキストだけで組む
        string text =
            "<size=80%><color=#9A9D9B>PHASE REPORT</color></size>\n" +
           $"<size=140%>PHASE {phase} / {totalPhases}　{resultStr}</size>\n" +
            Rule() +
           $"SCORE　<b>{score}</b>　<color=#9A9D9B>(PREV {prevStr} / {deltaStr})</color>\n" +
            Rule() +
           $"<size=80%><color=#B8BAB8>{comment}</color></size>\n" +   // 検査官の一言は 2 行になることがあるので、少し小さく
            "<size=80%><color=#9A9D9B>[ press any key ]</color></size>";

        ShowPanel(phaseReportText, gameCompleteText, text);
    }

    // ─── Game Complete Report ──────────────────────────────────────────────
    public void ShowGameCompleteReport(
        string gameName, int totalScore, int passCount, int totalPhases,
        string comment, Action onContinue)
    {
        onContinueCallback = onContinue;

        string text =
            "<size=80%><color=#9A9D9B>EXAM COMPLETE</color></size>\n" +
           $"<size=140%>{gameName}</size>\n" +
            Rule() +
           $"TOTAL SCORE　<b>{totalScore}</b>\n" +
           $"PASS　<b>{passCount} / {totalPhases}</b>\n" +
            Rule() +
           $"<size=80%><color=#B8BAB8>{comment}</color></size>\n" +   // 検査官の一言は 2 行になることがあるので、少し小さく
            "<size=80%><color=#9A9D9B>[ press any key ]</color></size>";

        ShowPanel(gameCompleteText, phaseReportText, text);
    }

    // ─── 段階制の検査結果（2026-10-19）────────────────────────────────────
    public void ShowExamResult(
        string gameName, int reached, bool passed, int score, string grade, int best, int predecessor,
        bool beatPredecessor, string comment, Action onContinue, string skill = null)
    {
        onContinueCallback = onContinue;
        string result = passed ? "<color=#E8E8E4>PASS</color>" : "<color=#9A9D9B>FAIL</color>";
        string beat = beatPredecessor ? "\n<color=#E8E8E4>前任者の記録を超えました。</color>" : "";
        string text =
            "<size=80%><color=#9A9D9B>EXAM COMPLETE</color></size>\n" +
           $"<size=140%>{gameName}</size>　{result}\n" +
            Rule() +
           $"<color=#9A9D9B>到達</color>　<b>STAGE {reached:00}</b>\n" +
           $"<color=#9A9D9B>スコア</color>　<b>{score}</b>　<color=#9A9D9B>評価</color> <b>{grade}</b>\n" +
           $"<size=85%><color=#9A9D9B>自己ベスト {best}　前任者の記録 {predecessor}</color></size>{beat}\n" +
            (string.IsNullOrEmpty(skill) ? "" :
             $"<color=#9A9D9B>計測項目</color>　<b>{skill}</b>　{(passed ? "取得を確認" : "<color=#9A9D9B>取得できず</color>")}\n") +
            Rule() +
           $"<size=80%><color=#B8BAB8>{comment}</color></size>\n" +   // 検査官の一言は 2 行になることがあるので、少し小さく
            "<size=80%><color=#9A9D9B>[ press any key ]</color></size>";
        ShowPanel(gameCompleteText, phaseReportText, text);
    }

    // カードの幅（38px の文字で約 30 字）に収まる長さ。長いと 2 行に折り返す
    private static string Rule() => "<color=#3A3C3E>- - - - - - - - - - - - - - -</color>\n";

    // ─── Helpers ───────────────────────────────────────────────────────────
    private void ShowPanel(TextMeshProUGUI active, TextMeshProUGUI inactive, string text)
    {
        active.text   = text;
        active.gameObject.SetActive(true);
        inactive.gameObject.SetActive(false);

        reportPanel.SetActive(true);
        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        canvasGroup.alpha = 0f;
        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
            yield return null;
        }
        canvasGroup.alpha = 1f;
    }

    private void HideAndContinue()
    {
        reportPanel.SetActive(false);
        var cb = onContinueCallback;
        onContinueCallback = null;
        cb?.Invoke();
    }

}
