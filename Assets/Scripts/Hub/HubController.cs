using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ハブ（施設のアトリウムと 5 本の廊下）の進行。
/// ・初めて来たときは説明パネル（操作と目的）を出し、閉じたら検査官の最初の声
/// ・H キーで説明パネルを開き直す
/// ・左上に、5 つの検査の状態（未受検 / PASS / FAIL / SKIP）、評価、自己ベストと前任者の記録を出す
/// ・戻ってきたときに、受け直しの件数や、開いた観測ログを知らせる
/// ・5 つすべて終えて戻ってきたら、エンディングへ移る
/// ・本来の結末の最後（GameManager.observerView）は、待機室を観測ユニットの視点で映してタイトルへ戻る
/// HubScene を単体で Play しても動くよう、GameManager が無ければ作る。
/// </summary>
public class HubController : MonoBehaviour
{
    [SerializeField] private ExaminerTextUI    examinerTextUI;
    [SerializeField] private ExamGuideUI       guideUI;
    [SerializeField] private TextMeshProUGUI   statusLabel;
    [SerializeField] private CorridorTrigger[] corridorTriggers;

    private const string HubVisitedKey = "hub_visited";

    private const string GuideTitle = "検査施設　SENSE / 0";
    private static readonly string GuideBody = GuideText.Build(
        "検査施設へようこそ。被験者 ∅。",
        "5 本の廊下の先にある 5 つの検査室で、すべての検査を受ける。検査ごとに感覚が 1 つ無効化される。",
        new[] { ("W / A / S / D", "移動"),
                ("マウス", "向きを変える"),
                ("E", "廊下の突き当たりの扉の前で入室する") },
        "床の白い線は、中央の端末から各廊下へ延びている。入口の上のランプが消えた検査室は受検済み。",
        stageRule: false);

    private bool endingStarted;

    void Start()
    {
        // 検査室で説明パネルや一時停止を開いたまま移ってきた場合も、止まった時間を持ち越さない
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        var gm = GameManager.GetOrCreate();
        // デバッグ用（SenseZero → Debug → Ending → 最後の画面だけ再生）：一度だけ読んで消す
        if (PlayerPrefs.GetInt("debug_observer_view", 0) == 1)
        {
            PlayerPrefs.DeleteKey("debug_observer_view");
            gm.observerView = true;
        }
        if (gm.observerView)
        {
            endingStarted = true;
            StartCoroutine(ObserverView(gm));
            return;
        }
        if (corridorTriggers == null || corridorTriggers.Length == 0)
            corridorTriggers = FindObjectsOfType<CorridorTrigger>();
        if (examinerTextUI == null)
            examinerTextUI = FindObjectOfType<ExaminerTextUI>(true);
        if (guideUI == null)
            guideUI = FindObjectOfType<ExamGuideUI>(true);

        // クリア状態をトリガーに反映（封鎖・ランプの消灯）
        foreach (var ct in corridorTriggers)
            if (ct != null) ct.ApplyClearedState();
        UpdateStatus(gm);

        // エンディング条件チェック
        if (gm.CheckEndingCondition())
        {
            endingStarted = true;
            StartCoroutine(TriggerEnding());
            return;
        }

        bool first = PlayerPrefs.GetInt(HubVisitedKey, 0) == 0;
        if (first)
        {
            PlayerPrefs.SetInt(HubVisitedKey, 1);
            OpenGuide(true);
        }
        else
        {
            ShowExaminer(ReturnComment(gm));
        }
    }

    void Update()
    {
        if (endingStarted || Time.timeScale == 0f || guideUI == null || guideUI.IsOpen) return;
        if (Input.GetKeyDown(KeyCode.H))
            OpenGuide(false);
    }

    private void OpenGuide(bool firstTime)
    {
        if (guideUI == null)
        {
            if (firstTime) ShowExaminer(IntroComment());
            return;
        }
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        guideUI.Show(GuideTitle, GuideBody, firstTime, () =>
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (firstTime) ShowExaminer(IntroComment());
        });
    }

    private void ShowExaminer(string msg)
    {
        if (examinerTextUI != null && !string.IsNullOrEmpty(msg)) examinerTextUI.Show(msg);
    }

    private static string IntroComment()
    {
        return ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetHubIntroComment()
            : "検査を開始します。各検査室に順次入室してください。";
    }

    private static string ReturnComment(GameManager gm)
    {
        var ex = ExaminerManager.Instance;
        if (gm.retakeCount > 0)
        {
            int n = gm.retakeCount;
            gm.retakeCount = 0;
            return ex != null ? ex.GetRetakeComment(n) : $"再検査を開始します。対象は {n} 件です。";
        }
        if (gm.lastUnlockedLog >= 0)
        {
            int k = gm.lastUnlockedLog;
            gm.lastUnlockedLog = -1;
            if (ex != null) return ex.GetLogUnlockedComment(k);
        }
        int left = 5 - gm.totalClearedCount;
        return left > 0 ? $"記録しました。残りの検査は {left} 件です。" : "";
    }

    private void UpdateStatus(GameManager gm)
    {
        if (statusLabel == null) return;
        var sb = new StringBuilder();
        sb.Append("<size=70%><color=#B8BAB8>EXAMINATION<pos=61%>BEST / 前任者<pos=90%>LOG</color></size>\n");
        for (int i = 0; i < 5; i++)
        {
            string state = gm.gameResults[i] switch
            {
                1 => $"<color=#E8E8E4>PASS</color> <size=70%><color=#9A9D9B>{GameManager.SkillNames[i]}</color></size>",
                2 => "<color=#E8E8E4>FAIL</color>",
                3 => "<color=#B8BAB8>SKIP</color>",
                _ => "<color=#6E7072>――</color>",
            };
            int best = gm.bestScores[i];
            int pred = GameManager.PredecessorScores[i];
            string grade = gm.gameResults[i] != 0 ? GameManager.Grade(i, gm.gameScores[i]) : "";
            string mark = gm.logUnlocked[i] ? "<color=#E8E8E4>●</color>" : "<color=#3A3C3E>●</color>";
            sb.Append($"<color=#B8BAB8>0{i + 1}</color>  {GameManager.SenseNames[i]}<pos=38%>{state}<pos=53%>{grade}" +
                      $"<pos=61%><size=75%><color=#B8BAB8>{best}</color><color=#6E7072> / {pred}</color></size><pos=93%>{mark}\n");
        }
        statusLabel.text = sb.ToString();
    }

    /// <summary>
    /// 本来の結末の最後の画面：待機室の天井の隅の観測ユニットから、誰もいない待機室を見下ろす。
    /// 低い解像度（320×180 を点で拡大）と、周辺の暗さで、観測ユニットのカメラの映像に見せる。
    /// </summary>
    /// <summary>最後の画面だけの、浅いピント（手前の床だけがくっきり見え、奥はぼける）。</summary>
    private static void AddShallowFocus(Camera cam)
    {
        var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (data != null) data.renderPostProcessing = true;
        var go = new GameObject("ObserverFocus");
        var vol = go.AddComponent<UnityEngine.Rendering.Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;
        var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        var dof = profile.Add<UnityEngine.Rendering.Universal.DepthOfField>(true);
        dof.mode.Override(UnityEngine.Rendering.Universal.DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(3.5f);
        dof.gaussianEnd.Override(7f);
        dof.gaussianMaxRadius.Override(1.5f);
        vol.sharedProfile = profile;
    }

    private IEnumerator ObserverView(GameManager gm)
    {
        gm.observerView = false;
        var fps = FindObjectOfType<FPSController>();
        if (fps != null) { fps.SetMovementEnabled(false); fps.SetLookEnabled(false); }
        foreach (var c in FindObjectsOfType<Canvas>()) if (c.isRootCanvas) c.enabled = false;

        var cam = Camera.main;
        if (cam == null) yield break;
        cam.transform.SetParent(null, true);
        cam.transform.position = new Vector3(3.2f, 3.55f, -12.9f);   // 待機室の観測ユニットのドームの位置
        // 5 つの検査と同じ条件の視界（EndingPlan.md §6.5）。言葉では説明しない
        //   奥行き：真上寄りに見下ろす／時間感覚：映像が飛び飛びに更新される／距離感：ピントが浅い
        //   聴覚：音が無い／視覚：周辺が暗く、ときどき映像が途切れる
        cam.transform.LookAt(new Vector3(0.2f, 0f, -15.6f));
        cam.fieldOfView = 100f;
        var rt = new RenderTexture(320, 180, 16) { filterMode = FilterMode.Point };
        var shown = new RenderTexture(320, 180, 0) { filterMode = FilterMode.Point };
        cam.targetTexture = rt;
        AddShallowFocus(cam);
        float listenerVolume = AudioListener.volume;
        AudioListener.volume = 0f;

        TMP_FontAsset font = statusLabel != null ? statusLabel.font : null;
        var root = new GameObject("ObserverViewCanvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var bg = Full(root.transform, "Black");
        bg.AddComponent<Image>().color = Color.black;
        var view = Full(root.transform, "View").AddComponent<RawImage>();
        view.texture = shown;
        view.color = new Color(0.82f, 0.84f, 0.86f, 1f);   // 色の抜けた監視映像
        var vig = Full(root.transform, "Vignette").AddComponent<RawImage>();
        vig.texture = VignetteTexture();
        Label(root.transform, font, "OBS-11　ARRIVAL　SZ-001", new Vector2(60, -50), TextAlignmentOptions.TopLeft, 26, new Vector2(0, 1));
        var rec = Label(root.transform, font, "", new Vector2(-60, -50), TextAlignmentOptions.TopRight, 26, new Vector2(1, 1));
        var line1 = Label(root.transform, font, "", new Vector2(0, 150), TextAlignmentOptions.Center, 40, new Vector2(0.5f, 0));
        var line2 = Label(root.transform, font, "", new Vector2(0, 95), TextAlignmentOptions.Center, 30, new Vector2(0.5f, 0));
        var fade = Full(root.transform, "Fade").AddComponent<Image>();
        fade.color = new Color(1, 1, 1, 1);   // 観測室の白から入る

        var ex = ExaminerManager.Instance;
        float nextFrame = 0f, nextDrop = 2.8f;
        for (float t = 0f; t < 13f; t += Time.deltaTime)
        {
            if (t >= nextFrame) { Graphics.Blit(rt, shown); nextFrame = t + 0.22f; }   // 約 4.5 コマ／秒
            if (t >= nextDrop)                                                       // 一瞬だけ映像が途切れる
            {
                view.color = new Color(0f, 0f, 0f, 1f);
                if (t >= nextDrop + 0.09f) { view.color = new Color(0.82f, 0.84f, 0.86f, 1f); nextDrop = t + Random.Range(2.2f, 3.6f); }
            }
            fade.color = new Color(1, 1, 1, Mathf.Clamp01(1f - t / 2.0f));
            rec.text = $"● REC　{System.DateTime.Now:yyyy-MM-dd  HH:mm:ss}";
            if (t > 3.5f && line1.text.Length == 0)
                line1.text = ex != null ? ex.GetEndingCard(GameManager.EndingObserver).Replace("\n", "　　") : "被験者ID：∅　　種別：観測者";
            if (t > 6.5f && line2.text.Length == 0)
                line2.text = ex != null ? ex.GetEndingCardSub(GameManager.EndingObserver) : "次の被験者を待機しています";
            if (t > 11f) fade.color = new Color(0, 0, 0, Mathf.Clamp01((t - 11f) / 2f));
            yield return null;
        }
        cam.targetTexture = null;
        AudioListener.volume = listenerVolume;
        GameManager.GetOrCreate().TransitionTo(GameManager.SceneTitle);
    }

    private static GameObject Full(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go;
    }

    private static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string text, Vector2 pos,
                                         TextAlignmentOptions align, float size, Vector2 anchor)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(1400, 60);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(0.9f, 0.9f, 0.88f, 0.92f);
        t.raycastTarget = false;
        return t;
    }

    /// <summary>周辺が暗くなる円形のグラデーション（観測ユニットの黒いドーム越しの映像）。</summary>
    private static Texture2D VignetteTexture()
    {
        const int w = 256, h = 144;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x - w * 0.5f) / (w * 0.5f), dy = (y - h * 0.5f) / (h * 0.5f);
                float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, r));
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private IEnumerator TriggerEnding()
    {
        ShowExaminer("全検査が終了しました。");
        yield return new WaitForSeconds(2.5f);
        GameManager.GetOrCreate().TransitionTo(GameManager.SceneEnding);
    }
}
