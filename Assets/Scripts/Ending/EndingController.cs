using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// EndingScene（R5 観測室）の進行。Docs/EndingPlan.md §2〜§4。
/// ・プレイヤーは観測室を歩き、卓のモニターで自分の記録と前任者の観測ログを読む
/// ・席の前で E を押すと、PASS の数で決まる結末が進む
///     5 PASS  ＝ 観測者：中央の席 → 5 色が灯る → 最終扉が開き白く → ハブを観測ユニットの視点で映す
///     3〜4    ＝ 観測補助：端の席だけ → PASS した色だけ灯る → 扉は少しだけ開く → FAIL だけ受け直し
///     0〜2    ＝ 被験者（継続）：どの席にも座れない → 暗転 → FAIL だけ受け直し
/// 部屋の参照（ランプ・ライト・扉・モニター）は、部屋の Prefab（Room_Observation）の生成時に設定される。
/// UI の参照は SZEndingSceneSetup が設定する。
/// </summary>
public class EndingController : MonoBehaviour
{
    [Header("観測口（k = ゲーム番号 0〜4、左から）")]
    [SerializeField] private Renderer[] portLamps;      // PortLamp_k
    [SerializeField] private Light[]    domainLights;   // Sock_DomainLight_k
    [SerializeField] private Renderer[] doorLamps;      // FinalDoor の DomainLamp_k
    [SerializeField] private Color[]    domainColors =
    {
        new Color32(0xE0, 0x45, 0x3A, 0xFF), new Color32(0xF0, 0xA0, 0x30, 0xFF), new Color32(0x4C, 0xC3, 0x8A, 0xFF),
        new Color32(0x8A, 0x5C, 0xF5, 0xFF), new Color32(0x3D, 0x7F, 0xF0, 0xFF),
    };

    [Header("最終扉と席")]
    [SerializeField] private Transform doorPivotL;
    [SerializeField] private Transform doorPivotR;
    [SerializeField] private Light     doorLight;
    [SerializeField] private Light     seatLight;

    [Header("UI（SZEndingSceneSetup が設定する）")]
    [SerializeField] private CorridorPromptUI promptUI;
    [SerializeField] private ExaminerTextUI   examinerTextUI;
    [SerializeField] private CanvasGroup      blackOverlay;
    [SerializeField] private CanvasGroup      whiteOverlay;
    [SerializeField] private CanvasGroup      cardGroup;
    [SerializeField] private TextMeshProUGUI  cardTitle;
    [SerializeField] private TextMeshProUGUI  cardSub;

    [Header("強さ")]
    [SerializeField] private float domainLightIntensity = 28f;
    [SerializeField] private float domainLightRange     = 14f;    // 卓だけでなく、床と壁まで色が届くように
    [SerializeField] private float domainLightAngle     = 110f;
    [SerializeField] private float ambientTintPerLamp   = 0.045f; // ランプが 1 つ灯るたびに、環境光へ足すその色の量
    [SerializeField] private float lampEmission         = 4f;
    [SerializeField] private float doorLightIntensity   = 40f;
    [SerializeField] private float seatLightIntensity   = 5f;

    private static readonly string[] SideSeats = { "0", "1", "3", "4" };

    private FPSController player;
    private Camera        cam;
    private EndingSeat    currentSeat;
    private bool          busy;
    private float         refusedUntil;

    private GameManager Gm => GameManager.GetOrCreate();
    private Color baseAmbient;
    private Color ambientTint = Color.black;

    IEnumerator Start()
    {
        Time.timeScale = 1f;
        player = FindObjectOfType<FPSController>();
        cam = Camera.main;
        if (promptUI == null) promptUI = FindObjectOfType<CorridorPromptUI>(true);
        if (examinerTextUI == null) examinerTextUI = FindObjectOfType<ExaminerTextUI>(true);

        // 初期状態：ランプは消え、色のライトは 0、扉は閉じている
        foreach (var l in domainLights)
        {
            if (l == null) continue;
            l.intensity = 0f;
            l.range = domainLightRange;
            l.spotAngle = domainLightAngle;
        }
        baseAmbient = RenderSettings.ambientLight;
        if (doorLight != null) doorLight.intensity = 0f;
        if (seatLight != null) seatLight.intensity = 0f;
        SetAlpha(whiteOverlay, 0f);
        SetAlpha(cardGroup, 0f);
        SetAlpha(blackOverlay, 1f);
        FillScreens();

        yield return Fade(blackOverlay, 1f, 0f, 1.8f);
        yield return new WaitForSeconds(0.6f);
        Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetObservationRoomComment() : "席に着いてください。");
    }

    void Update()
    {
        FallGuard();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DebugKeys();
#endif
        if (busy || currentSeat == null || Time.timeScale == 0f) return;
        if (Input.GetKeyDown(KeyCode.E)) TrySit(currentSeat);
    }

    /// <summary>
    /// 万一の落下の安全策：床より下（−1.5m）に落ちたら、開始位置（Sock_PlayerStart）に戻す。
    /// 当たり判定は Room_Observation でふさいであるが、念のため。
    /// </summary>
    private void FallGuard()
    {
        if (player == null || player.transform.position.y > -1.5f) return;
        Transform start = null;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == "Sock_PlayerStart") { start = t; break; }
        Vector3 pos = start != null ? start.position : new Vector3(0f, 0f, 1.5f);
        Vector3 f = start != null ? Vector3.ProjectOnPlane(start.forward, Vector3.up).normalized : Vector3.forward;
        player.Teleport(pos + Vector3.up * 0.05f, Quaternion.LookRotation(f));
        Debug.LogWarning("[EndingController] プレイヤーが床の下に落ちたため、開始位置に戻しました");
    }

    // ─── 席 ─────────────────────────────────────────────────────────────────
    public void OnSeatEnter(EndingSeat seat)
    {
        currentSeat = seat;
        if (!busy && promptUI != null) promptUI.Show("<b>[E]</b>　着席する");
    }

    public void OnSeatExit(EndingSeat seat)
    {
        if (currentSeat == seat) currentSeat = null;
        if (!busy && promptUI != null) promptUI.Hide();
    }

    private void TrySit(EndingSeat seat)
    {
        int tier = Gm.EndingTier;
        bool ok = tier == GameManager.EndingObserver ? seat.IsCenter
                : tier == GameManager.EndingAssistant ? !seat.IsCenter
                : false;
        if (tier == GameManager.EndingSubject)
        {
            StartCoroutine(SubjectEnding());
            return;
        }
        if (!ok)
        {
            if (Time.time < refusedUntil) return;
            refusedUntil = Time.time + 2f;
            Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetSeatRefusedComment(tier, seat.IsCenter) : "適性：不足。");
            return;
        }
        StartCoroutine(tier == GameManager.EndingObserver ? ObserverEnding(seat) : AssistantEnding(seat));
    }

    // ─── 結末 ───────────────────────────────────────────────────────────────
    /// <summary>5 PASS：観測者（本来の結末）。</summary>
    private IEnumerator ObserverEnding(EndingSeat seat)
    {
        yield return SitDown(seat);
        yield return RampLight(seatLight, 0f, seatLightIntensity, 1.2f);
        Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetEndingFinalComment() : "…お疲れ様でした。");
        yield return new WaitForSeconds(2.6f);

        for (int k = 0; k < 5; k++)
        {
            LightPort(k);
            Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetSenseReturnComment(k) : "");
            yield return new WaitForSeconds(1.5f);
        }
        Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetSkillsRevealComment() : "");
        yield return new WaitForSeconds(3.0f);

        // 最終扉が開き、白い光に包まれる
        SZAudio.Play(SZAudio.Sfx.FinalDoor);
        StartCoroutine(OpenDoor(70f, 3.5f, doorLightIntensity));
        yield return new WaitForSeconds(1.6f);
        yield return Fade(whiteOverlay, 0f, 1f, 3.0f);

        Gm.RecordEnding(GameManager.EndingObserver);
        yield return ShowCard(GameManager.EndingObserver, new Color32(0x0E, 0x0F, 0x10, 0xFF), new Color32(0x3A, 0x3C, 0x3E, 0xFF));
        yield return new WaitForSeconds(4.5f);

        // 最後の画面：ハブの待機室を、観測ユニットの視点で映す（HubController が observerView を見る）
        Gm.observerView = true;
        Gm.TransitionTo(GameManager.SceneHub);
    }

    /// <summary>3〜4 PASS：観測補助。</summary>
    private IEnumerator AssistantEnding(EndingSeat seat)
    {
        yield return SitDown(seat);
        Say("……記録を照合します。");
        yield return new WaitForSeconds(2.2f);
        for (int k = 0; k < 5; k++)
        {
            if (Gm.gameResults[k] != 1) continue;   // PASS した検査の色だけ
            LightPort(k);
            yield return new WaitForSeconds(1.1f);
        }
        yield return new WaitForSeconds(1.0f);

        // 扉は合わせ目が少し開き、光が漏れるだけで止まる
        yield return OpenDoor(5f, 2.0f, doorLightIntensity * 0.15f);
        yield return new WaitForSeconds(1.5f);
        yield return Fade(blackOverlay, 0f, 0.88f, 2.0f);

        Gm.RecordEnding(GameManager.EndingAssistant);
        yield return ShowCard(GameManager.EndingAssistant, new Color32(0xE8, 0xE8, 0xE4, 0xFF), new Color32(0xB8, 0xBA, 0xB8, 0xFF));
        yield return new WaitForSeconds(4.5f);
        yield return Fade(blackOverlay, 0.88f, 1f, 0.8f);
        Gm.ReopenFailed();
        Gm.TransitionTo(GameManager.SceneHub);
    }

    /// <summary>0〜2 PASS：被験者（継続）。席には座れず、暗転して待機室で目を覚ます。</summary>
    private IEnumerator SubjectEnding()
    {
        busy = true;
        if (promptUI != null) promptUI.Hide();
        Lock(true);
        Say(ExaminerManager.Instance != null ? ExaminerManager.Instance.GetSeatRefusedComment(GameManager.EndingSubject, true) : "適性：不足。");
        yield return new WaitForSeconds(2.0f);
        yield return Fade(blackOverlay, 0f, 1f, 3.0f);

        Gm.RecordEnding(GameManager.EndingSubject);
        yield return ShowCard(GameManager.EndingSubject, new Color32(0xE8, 0xE8, 0xE4, 0xFF), new Color32(0xB8, 0xBA, 0xB8, 0xFF));
        yield return new WaitForSeconds(4.0f);
        Gm.ReopenFailed();
        Gm.TransitionTo(GameManager.SceneHub);
    }

    // ─── 演出の部品 ─────────────────────────────────────────────────────────
    private void Lock(bool locked)
    {
        if (player == null) return;
        player.SetMovementEnabled(!locked);
        player.SetLookEnabled(!locked);
    }

    /// <summary>席に座る：プレイヤーを席の位置へ運び、目の高さを座った高さ（1.15m）に下げる。</summary>
    private IEnumerator SitDown(EndingSeat seat)
    {
        busy = true;
        if (promptUI != null) promptUI.Hide();
        Lock(true);
        if (player == null) yield break;

        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Transform p = player.transform;
        Transform eye = cam != null ? cam.transform : null;
        Vector3 p0 = p.position;
        Quaternion r0 = p.rotation;
        Vector3 fwd = Vector3.ProjectOnPlane(seat.SeatPoint.forward, Vector3.up).normalized;
        Vector3 p1 = new Vector3(seat.SeatPoint.position.x, p0.y, seat.SeatPoint.position.z);
        Quaternion r1 = Quaternion.LookRotation(fwd);
        Vector3 e0 = eye != null ? eye.localPosition : Vector3.zero;
        Quaternion q0 = eye != null ? eye.localRotation : Quaternion.identity;
        Vector3 e1 = new Vector3(e0.x, 1.15f, e0.z);
        Quaternion q1 = Quaternion.Euler(4f, 0f, 0f);
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 1.4f);
            p.SetPositionAndRotation(Vector3.Lerp(p0, p1, k), Quaternion.Slerp(r0, r1, k));
            if (eye != null) { eye.localPosition = Vector3.Lerp(e0, e1, k); eye.localRotation = Quaternion.Slerp(q0, q1, k); }
            yield return null;
        }
        p.SetPositionAndRotation(p1, r1);
        if (eye != null) { eye.localPosition = e1; eye.localRotation = q1; }
    }

    private void LightPort(int k)
    {
        SZAudio.Play(SZAudio.Sfx.LampOn, 0.7f);
        Color c = domainColors[k];
        if (k < portLamps.Length) SetEmission(portLamps[k], c, lampEmission);
        if (k < doorLamps.Length) SetEmission(doorLamps[k], c, lampEmission);
        if (k < domainLights.Length && domainLights[k] != null)
        {
            domainLights[k].color = c;
            StartCoroutine(RampLight(domainLights[k], 0f, domainLightIntensity, 0.8f));
        }
        // 部屋全体に、その色が少しずつ戻っていく（環境光にその色を足す）
        Color from = baseAmbient + ambientTint;
        ambientTint += new Color(c.r, c.g, c.b, 0f) * ambientTintPerLamp;   // アルファは足さない
        StartCoroutine(RampAmbient(from, baseAmbient + ambientTint, 1.2f));
    }

    /// <summary>SZ_EmitOff は材質の発光がオフなので、インスタンスで発光を有効にしてから色を入れる。</summary>
    private static void SetEmission(Renderer r, Color c, float intensity)
    {
        if (r == null) return;
        var m = r.material;
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", c * intensity);
    }

    private IEnumerator OpenDoor(float angle, float duration, float lightTo)
    {
        if (doorPivotL == null || doorPivotR == null) yield break;
        float l0 = doorLight != null ? doorLight.intensity : 0f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            doorPivotL.localRotation = Quaternion.Euler(0f, angle * k, 0f);
            doorPivotR.localRotation = Quaternion.Euler(0f, -angle * k, 0f);
            if (doorLight != null) doorLight.intensity = Mathf.Lerp(l0, lightTo, k);
            yield return null;
        }
        doorPivotL.localRotation = Quaternion.Euler(0f, angle, 0f);
        doorPivotR.localRotation = Quaternion.Euler(0f, -angle, 0f);
    }

    private static IEnumerator RampAmbient(Color from, Color to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            RenderSettings.ambientLight = Color.Lerp(from, to, t / duration);
            yield return null;
        }
        RenderSettings.ambientLight = to;
    }

    void OnDestroy()
    {
        // 環境光は、シーンを出るときに元へ戻す（エディターで再生を止めたときに、色が残らないように）
        if (baseAmbient != default) RenderSettings.ambientLight = baseAmbient;
    }

    private static IEnumerator RampLight(Light l, float from, float to, float duration)
    {
        if (l == null) yield break;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            l.intensity = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        l.intensity = to;
    }

    private IEnumerator ShowCard(int tier, Color titleColor, Color subColor)
    {
        if (cardTitle != null)
        {
            cardTitle.text = ExaminerManager.Instance != null ? ExaminerManager.Instance.GetEndingCard(tier) : "";
            cardTitle.color = titleColor;
        }
        if (cardSub != null)
        {
            cardSub.text = ExaminerManager.Instance != null ? ExaminerManager.Instance.GetEndingCardSub(tier) : "";
            cardSub.color = subColor;
        }
        if (examinerTextUI != null) examinerTextUI.Hide();
        yield return Fade(cardGroup, 0f, 1f, 1.2f);
    }

    private void Say(string msg)
    {
        if (examinerTextUI != null && !string.IsNullOrEmpty(msg)) examinerTextUI.Show(msg);
    }

    private static void SetAlpha(CanvasGroup g, float a)
    {
        if (g == null) return;
        g.alpha = a;
        g.gameObject.SetActive(true);
        g.blocksRaycasts = false;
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // ─── デバッグ（エディターと開発ビルドだけ）────────────────────────────────
    //   F5 早送り ×3 の切り替え / F6 中央の席の前へ / F7 端の席（0）の前へ
    //   F8 結末（PASS の数）を切り替え：5 → 3 → 2 → 5 … / F9 最初からやり直し
    private static readonly int[][] DebugPatterns =
    {
        new[] { 1, 1, 1, 1, 1 },   // PASS 5：観測者
        new[] { 1, 1, 2, 1, 3 },   // PASS 3：観測補助
        new[] { 1, 2, 3, 2, 1 },   // PASS 2：被験者（継続）
    };
    private bool debugFast;

    private void DebugKeys()
    {
        if (Input.GetKeyDown(KeyCode.F5))
        {
            debugFast = !debugFast;
            Time.timeScale = debugFast ? 3f : 1f;
        }
        if (busy) return;
        if (Input.GetKeyDown(KeyCode.F6)) DebugGoToSeat("C");
        if (Input.GetKeyDown(KeyCode.F7)) DebugGoToSeat("0");
        if (Input.GetKeyDown(KeyCode.F8))
        {
            int next = (Gm.EndingTier + 1) % 3;
            var pat = DebugPatterns[next];
            for (int i = 0; i < 5; i++) { Gm.gameResults[i] = pat[i]; Gm.gameClearedFlags[i] = true; }
            Gm.totalClearedCount = 5;
            FillScreens();
            Say($"［デバッグ］結末を {GameManager.EndingNames[Gm.EndingTier]}（PASS {Gm.PassCount}）に切り替えました");
        }
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
    }

    private void DebugGoToSeat(string id)
    {
        foreach (var s in FindObjectsOfType<EndingSeat>())
        {
            if (s.SeatId != id || player == null) continue;
            Vector3 f = Vector3.ProjectOnPlane(s.SeatPoint.forward, Vector3.up).normalized;
            player.Teleport(s.SeatPoint.position - f * 0.35f + Vector3.up * 0.05f, Quaternion.LookRotation(f));
        }
    }

    public static bool HideDebugGUI;   // 企画書の撮影中は、左上のデバッグ表示を消す

    void OnGUI()
    {
        var gm = GameManager.Instance;
        if (gm == null || HideDebugGUI) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        style.normal.textColor = new Color(0.75f, 0.78f, 0.78f, 0.85f);
        GUI.Label(new Rect(12, 8, 900, 22),
            $"[DEBUG] 結末 {GameManager.EndingNames[gm.EndingTier]}（PASS {gm.PassCount}）  早送り {(debugFast ? "×3" : "×1")}  " +
            "F5 早送り  F6 中央の席  F7 端の席  F8 結末を切り替え  F9 やり直し", style);
    }
#endif

    // ─── 卓のモニター ───────────────────────────────────────────────────────
    // 卓 k の前の観測口は、ゲーム k の検査室。中央の卓（C）は、ゲーム 2（距離感）の観測口の前。
    //   C_0：自分の記録（5 検査の結果・評価・スコアと前任者の記録、到達した結末）
    //   C_1 と k_0：ゲーム（C は 2、端は k）の観測ログ（開いていなければ、開く条件）
    //   k_1：ゲーム k の記録（今回・自己ベスト・前任者）
    private void FillScreens()
    {
        // 画面をほのかに光らせる（暗い部屋で、モニターだけが灯っている状態）
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.name.StartsWith("Screens_")) SetEmission(r, new Color(0.55f, 0.62f, 0.66f), 0.07f);
        SetScreen("C_0", RecordText());
        SetScreen("C_1", LogText(2));
        foreach (var id in SideSeats)
        {
            int k = int.Parse(id);
            SetScreen($"{id}_0", LogText(k));
            SetScreen($"{id}_1", ExamText(k));
        }
    }

    private void SetScreen(string id, string text)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Sock_Screen_" + id) continue;
            var tmp = t.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = text;
            return;
        }
    }

    private static string ResultWord(int r) => r switch { 1 => "PASS", 2 => "FAIL", 3 => "SKIP", _ => "----" };

    private string RecordText()
    {
        var gm = Gm;
        var sb = new StringBuilder();
        sb.Append("<size=75%><color=#9A9D9B>SUBJECT ∅　検査記録</color></size>\n");
        for (int i = 0; i < 5; i++)
        {
            int s = gm.gameScores[i];
            sb.Append($"0{i + 1} {GameManager.SenseNames[i]}<pos=42%>{ResultWord(gm.gameResults[i])}<pos=62%>{GameManager.Grade(i, s)}<pos=72%>{s}\n");
        }
        sb.Append($"<size=75%><color=#9A9D9B>PASS {gm.PassCount} / 5</color></size>");
        return sb.ToString();
    }

    private string ExamText(int k)
    {
        var gm = Gm;
        int pred = GameManager.PredecessorScores[k];
        return $"<size=75%><color=#9A9D9B>EXAM 0{k + 1}</color></size>\n{GameManager.SenseNames[k]}\n" +
               $"今回<pos=45%>{ResultWord(gm.gameResults[k])}　{gm.gameScores[k]}\n" +
               $"自己ベスト<pos=45%>{gm.bestScores[k]}（{GameManager.Grade(k, gm.bestScores[k])}）\n" +
               $"前任者<pos=45%>{pred}";
    }

    private string LogText(int k)
    {
        var gm = Gm;
        string head = $"<size=75%><color=#9A9D9B>観測ログ 0{k + 1}　{GameManager.SenseNames[k]}</color></size>\n";
        if (gm.logUnlocked[k] && ExaminerManager.Instance != null)
            return head + ExaminerManager.Instance.GetObservationLog(k);
        return head + $"<color=#6E7072>封印されています。\n前任者の記録 {GameManager.PredecessorScores[k]} を\n超えると開示されます。</color>";
    }
}
