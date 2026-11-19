using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Common HUD controller. Each game controller configures which elements are active.
/// </summary>
public class HUDController : MonoBehaviour
{
    [Header("Common")]
    [SerializeField] private TextMeshProUGUI phaseLabel;    // "PHASE X / 5" (bottom-left)

    [Header("Suikawari")]
    [SerializeField] private TextMeshProUGUI stepsLabel;    // "STEPS: XX"
    [SerializeField] private Slider          timeBar;       // Bottom time bar

    [Header("Daruma")]
    [SerializeField] private Slider          timerBar;      // Red timer bar (top)
    [SerializeField] private TextMeshProUGUI timerLabel;    // "TIME 23.4"
    [SerializeField] private GameObject      crosshair;     // Center crosshair

    [Header("Gomibako / Wanage")]
    [SerializeField] private ThrowIndicatorUI throwIndicator; // インジケーターライト
    [SerializeField] private Slider           chargeBar;      // Vertical charge bar (right)
    [SerializeField] private TextMeshProUGUI  powerLabel;     // 輪投げ："POWER 5.6"

    [Header("Gomibako")]
    [SerializeField] private TextMeshProUGUI focusLabel;    // "FOCUS 4.2 m"
    [SerializeField] private TextMeshProUGUI angleLabel;    // "ANGLE 30°"
    [SerializeField] private Slider          angleBar;      // 投げる角度（最小〜最大）
    [SerializeField] private RectTransform   angleNeedle;   // 弧の目盛りの針（2026-10-19。角度そのものの向きを指す）
    [SerializeField] private TextMeshProUGUI phaseInfoLabel; // フェーズ開始時の条件表示（上中央）
    [SerializeField] private TextMeshProUGUI toastLabel;    // "IN" / "MISS" の短い表示（中央）
    [SerializeField] private GameObject      aimDot;        // 中央の照準点
    // 2026-10-27：再現できる投げ（GameplayRedesign.md §3）
    [SerializeField] private Slider          focusBar;      // 数字の無いピントの針（目盛りだけ）
    [SerializeField] private TextMeshProUGUI throwLogLabel; // 左：投げの記録
    [SerializeField] private TextMeshProUGUI offsetLabel;   // 中央の下：着地のずれ（「1.2 m 手前」）
    private Coroutine offsetRoutine;

    private Coroutine phaseInfoRoutine;
    private Coroutine toastRoutine;

    [Header("Takkyu")]
    [SerializeField] private TextMeshProUGUI rallyLabel;    // "RALLY: XX / XX"

    // ─── Activation Helpers ─────────────────────────────────────────────────
    public void ActivateMode(GameMode mode)
    {
        SetActive(stepsLabel,  mode == GameMode.Suikawari);
        SetActive(timeBar,     mode == GameMode.Suikawari);
        SetActive(timerBar,    mode == GameMode.Daruma);
        SetActive(timerLabel,  mode == GameMode.Daruma || mode == GameMode.Takkyu);
        SetActive(crosshair,   mode == GameMode.Daruma);
        SetActive(throwIndicator, mode == GameMode.Gomibako || mode == GameMode.Wanage || mode == GameMode.Crane);
        SetActive(chargeBar,   mode == GameMode.Gomibako || mode == GameMode.Wanage);
        SetActive(powerLabel,  mode == GameMode.Wanage || mode == GameMode.Gomibako);
        SetActive(rallyLabel,  mode == GameMode.Takkyu);
        SetActive(focusLabel,  mode == GameMode.Gomibako);
        SetActive(angleLabel,  mode == GameMode.Gomibako);
        SetActive(angleBar,    mode == GameMode.Gomibako);
        SetActive(aimDot,      mode == GameMode.Gomibako || mode == GameMode.Suikawari);
        SetActive(focusBar,      mode == GameMode.Gomibako);
        SetActive(throwLogLabel, mode == GameMode.Gomibako);
        SetActive(offsetLabel,   false);
        SetActive(phaseInfoLabel, false);
        SetActive(toastLabel,  false);
    }

    private void SetActive(Component c, bool active)
    {
        if (c != null) c.gameObject.SetActive(active);
    }

    private void SetActive(GameObject go, bool active)
    {
        if (go != null) go.SetActive(active);
    }

    /// <summary>計器の読み取り値：小さな灰色の見出しの下に、大きな等幅の数字（2026-10-19）。</summary>
    private static string Readout(string caption, string value) =>
        $"<size=46%><color=#9A9D9B>{caption}</color></size>\n{value}";

    // ─── Update Methods ──────────────────────────────────────────────────────
    public void UpdatePhase(int phase, int total)
    {
        if (phaseLabel != null)
            phaseLabel.text = $"STAGE {phase:00}";
    }

    /// <summary>段階制（2026-10-19）：左下に「STAGE 03　MISS ●●○」。PASS の基準（段階 3）に届いたら PASS を添える。</summary>
    /// <summary>左下：今の段階と、全 5 段階の進み具合（クリアした段階は白、今の段階は明灰の枠）。</summary>
    public void UpdateStage(int stage, int maxStages)
    {
        if (phaseLabel == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 1; i <= maxStages; i++)
            sb.Append(i < stage ? "<color=#E8E8E4>●</color>" : i == stage ? "<color=#B8BAB8>◉</color>" : "<color=#6E7072>○</color>");
        string pass = stage >= BaseGameController.PassStage ? "　<size=70%><color=#B8BAB8>PASS</color></size>" : "";
        phaseLabel.text = $"STAGE {stage:00}<size=60%><color=#9A9D9B> / {maxStages:00}</color></size>{pass}\n<size=60%>{sb}</size>";
    }

    // Suikawari
    public void UpdateSteps(int steps)
    {
        if (stepsLabel != null) stepsLabel.text = Readout("STEPS", $"{Mathf.Max(0, steps):00}");
    }

    /// <summary>残りの歩数の割合（0..1）。スイカ割りでは timeBar を歩数のバーとして使う。</summary>
    public void UpdateStepBar(float normalised)
    {
        if (timeBar != null) timeBar.value = normalised;
    }

    // Daruma
    public void UpdateTimer(float normalised)
    {
        if (timerBar != null) timerBar.value = normalised;
    }

    public void UpdateTimerText(float seconds)
    {
        if (timerLabel != null) timerLabel.text = Readout("TIME", $"{Mathf.Max(0f, seconds):00.0}");
    }

    public void SetCrosshairStable(bool stable)
    {
        if (crosshair == null) return;
        // Animate via Animator or directly; placeholder: scale tweak
        crosshair.transform.localScale = stable
            ? Vector3.one
            : Vector3.one * (1f + Mathf.Sin(Time.time * 10f) * 0.05f);
    }

    // Gomibako / Wanage
    public void UpdateThrows(int remaining, int total)
    {
        if (throwIndicator != null)
            throwIndicator.UpdateThrows(remaining, total);
    }

    public ThrowIndicatorUI GetThrowIndicator() => throwIndicator;

    public void UpdateCharge(float normalised)
    {
        if (chargeBar != null) chargeBar.value = normalised;
    }

    // Wanage：投げる力（数値とバー）
    public void UpdatePower(float value, float min, float max)
    {
        if (powerLabel != null) powerLabel.text = Readout("POWER", $"{value:0.0}");
        if (chargeBar != null) chargeBar.value = Mathf.InverseLerp(min, max, value);
    }

    // Gomibako
    public void UpdateFocus(float distance)
    {
        if (focusLabel != null) focusLabel.text = Readout("FOCUS", $"{distance:00.0}<size=55%> m</size>");
    }

    /// <summary>ピントの針（0〜1）。数字は出さない。</summary>
    public void UpdateFocusNeedle(float normalised)
    {
        if (focusBar != null) focusBar.value = normalised;
    }

    /// <summary>ゴミ箱：強さの目盛り（1〜max の整数）。</summary>
    public void UpdatePowerLevel(int level, int max)
    {
        if (powerLabel != null) powerLabel.text = Readout("POWER", $"{level:00}");
        if (chargeBar != null) chargeBar.value = max > 1 ? (level - 1f) / (max - 1f) : 1f;
    }

    public void SetThrowLog(string text)
    {
        if (throwLogLabel != null) throwLogLabel.text = text;
    }

    /// <summary>着地のずれを、中央の下にしばらく出す。</summary>
    public void ShowOffset(string text, float seconds = 3f)
    {
        if (offsetLabel == null) return;
        if (offsetRoutine != null) StopCoroutine(offsetRoutine);
        offsetRoutine = StartCoroutine(ShowFor(offsetLabel, text, seconds));
    }

    public void UpdateAngle(float degrees, float min, float max)
    {
        if (angleLabel != null) angleLabel.text = Readout("ANGLE", $"{degrees:00}°");
        if (angleBar != null) angleBar.value = Mathf.InverseLerp(min, max, degrees);
        if (angleNeedle != null) angleNeedle.localEulerAngles = new Vector3(0f, 0f, degrees);
    }

    /// <summary>上中央に条件を表示し、seconds 秒後にフェードで消す。</summary>
    public void ShowPhaseInfo(string text, float seconds = 4f)
    {
        if (phaseInfoLabel == null) return;
        if (phaseInfoRoutine != null) StopCoroutine(phaseInfoRoutine);
        phaseInfoRoutine = StartCoroutine(ShowFor(phaseInfoLabel, text, seconds));
    }

    /// <summary>中央に短い結果（IN / MISS など）を表示する。</summary>
    public void ShowToast(string text, Color color, float seconds = 1.2f)
    {
        if (toastLabel == null) return;
        toastLabel.color = color;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ShowFor(toastLabel, text, seconds));
    }

    private System.Collections.IEnumerator ShowFor(TextMeshProUGUI label, string text, float seconds)
    {
        label.text = text;
        label.gameObject.SetActive(true);
        label.alpha = 1f;
        yield return new WaitForSeconds(seconds);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            label.alpha = 1f - t / 0.4f;
            yield return null;
        }
        label.gameObject.SetActive(false);
    }

    // Takkyu
    public void UpdateRally(int current, int target)
    {
        if (rallyLabel != null) rallyLabel.text = Readout("RALLY", $"{current:D2}<size=55%><color=#9A9D9B> / {target:D2}</color></size>");
    }
}

public enum GameMode { None, Suikawari, Daruma, Gomibako, Takkyu, Wanage, Crane }   // Crane は末尾に足す（保存済みの値を変えない）
