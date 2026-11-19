using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Game_Gomibako（距離感の検査）。Docs/GameplayRedesign.md §3（2026-10-27 に作り直し）。
/// ピントで測り、自分の誤差を直す：
///   - ホイールでピントを回す。計器は数字の無い針だけ（目盛りは等間隔だが、距離とは比例しない）
///   - W/S で角度（2.5° 刻み）、A/D で強さ（POWER 1〜10）、クリックで投げる
///   - 同じ角度・強さなら、必ず同じ所に飛ぶ（乱数を入れない）
///   - 外れたら着地点に印を残し、「1.2 m 手前　0.4 m 右」のようにずれを出す。左に投げの記録を並べる
///   - ゴミ箱の距離は 1 投ごとに少し変わる（記録の数字をそのまま入れるだけの作業にしない）
/// 被験者は投てき台から動けない（視点だけ動かせる）。
/// </summary>
public class GomibakoController : BaseGameController
{
    // ─── 段階の表 ──────────────────────────────────────────────────────────
    private static readonly float[] PhaseFocalLength  = { 35f,  35f,  70f,  70f,  140f };
    private static readonly float[] PhaseTrashDist    = { 5f,   8f,   10f,  10f,  14f  };
    private static readonly bool[]  PhaseTrashMoves   = { false, false, false, true, true };
    private static readonly float[] PhaseTrashSpeed   = { 0f,   0f,   0f,   0.8f, 1.1f };
    private static readonly int     ThrowTotal        = 3;
    // 段階 5 より先は、ゴミ箱を 1m ずつ遠ざけ（上限 16.8m。角度と強さで届く範囲）、動く速さを 1 割ずつ上げる

    [Header("Gomibako References")]
    [SerializeField] private Volume          ppVolume;
    [SerializeField] private Transform       trashcanTransform;
    [SerializeField] private Transform       trashcanMoveRange; // 互換のため（使わない）
    [SerializeField] private GameObject      paperBallPrefab;
    [SerializeField] private Transform       throwOrigin;       // カメラが無いときだけ使う出現位置
    [SerializeField] private ExamGuideUI     guideUI;
    [SerializeField] private AudioSource     audioSource;
    [SerializeField] private AudioClip       clipFocusHit;
    [SerializeField] private AudioClip       clipInBin;
    [SerializeField] private AudioClip       clipMiss;
    [SerializeField] private Material        landingMarkMaterial;   // 着地点の印（SZGomibakoSceneSetup が作る）

    [Header("Focus（数字の無い針）")]
    [SerializeField] private float minFocus   = 0.5f;
    [SerializeField] private float maxFocus   = 20f;
    [SerializeField] private int   focusTicks = 40;     // ホイール 1 目盛りで 1 つ動く
    [SerializeField] private float focusCurve = 1.6f;   // 針の位置と距離を比例させない（針の読みを「覚える」技術にする）

    [Header("Angle（W/S）")]
    [SerializeField] private float launchAngle = 30f;
    [SerializeField] private float minAngle    = 10f;
    [SerializeField] private float maxAngle    = 60f;
    [SerializeField] private float angleStep   = 2.5f;

    [Header("Power（A/D、1〜10）")]
    [SerializeField] private int   powerLevel    = 4;
    [SerializeField] private int   powerLevels   = 10;
    [SerializeField] private float minThrowSpeed = 6f;     // POWER 1
    [SerializeField] private float maxThrowSpeed = 20f;    // POWER 10（角度 2.5° 刻みと合わせ、3〜17.5m のどこにも入る組み合わせがある。SZGomibakoSceneSetup がシーンにも書く）
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, -0.2f, 0.45f);

    [Header("Bin")]
    [SerializeField] private float binJitter = 1.0f;       // 1 投ごとに変わる距離の幅（±m）

    [Header("Evaluation")]
    [SerializeField] private float lastBallTimeout = 6f;

    private struct ThrowRecord { public int focusTick; public float angle; public int power; public string result; }

    private DepthOfField dof;
    private FPSController fps;
    private CharacterController playerCollider;
    private int   focusTick;
    private float scrollAcc;
    private float holdTimer;
    private int   throwsRemaining;
    private int   throwsSucceeded;
    private bool  firstThrowIn;
    private int   ballsInFlight;
    private bool  phaseActive = false;
    private bool  evaluating  = false;
    private bool  introDone   = false;
    private float baseDistance;
    private Coroutine moveCoroutine;
    private Coroutine shiftCoroutine;
    private readonly List<ThrowRecord> log = new List<ThrowRecord>();   // 検査の間、段階をまたいで残す
    private readonly List<GameObject> marks = new List<GameObject>();
    private int pendingRecord = -1;

    private HUDController Hud => hudController != null ? hudController : null;

    private const string GuideTitle = "検査 02　距離感";
    private static readonly string GuideBody = GuideText.Build(
        "空間認識センサーを無効化します。焦点距離を手動で調整してください。",
        "ぼやけた視界の先のゴミ箱へ、紙くずを投げ入れる。3 投のうち 1 投入れれば段階クリア。入った数が多いほど得点が高い。",
        new[] { ("ホイール", "ピントを合わせる（針の位置が距離の手がかり）"),
                ("W / S", "投げる角度（ANGLE）"),
                ("A / D", "強さ（POWER 1〜10）"),
                ("クリック", "投げる") },
        "同じ角度と強さなら、必ず同じ所に飛ぶ。外れたら、ずれと記録を見て直す。");

    private bool InputBlocked => Time.timeScale == 0f || (guideUI != null && guideUI.IsOpen);

    private float FocusFromTick(int t) => minFocus + (maxFocus - minFocus) * Mathf.Pow(t / (float)focusTicks, focusCurve);
    private float SpeedFromPower(int p) => Mathf.Lerp(minThrowSpeed, maxThrowSpeed, (p - 1f) / (powerLevels - 1f));

    protected override void Start()
    {
        gameIndex = 2;
        gameName  = "GOMIBAKO";

        if (ppVolume == null)
            ppVolume = FindObjectOfType<Volume>();
        if (ppVolume != null && ppVolume.profile != null)
            ppVolume.profile.TryGet<DepthOfField>(out dof);
        if (dof == null)
            Debug.LogWarning("[Gomibako] Depth Of Field を持つ Volume が見つかりません。ぼかしは無効です。");

        fps = FindObjectOfType<FPSController>();
        if (fps != null)
        {
            fps.SetMovementEnabled(false);
            playerCollider = fps.GetComponent<CharacterController>();
        }

        if (guideUI == null)
            guideUI = FindObjectOfType<ExamGuideUI>(true);

        base.Start();

        if (hudController != null)
        {
            hudController.ActivateMode(GameMode.Gomibako);
            hudController.UpdateAngle(launchAngle, minAngle, maxAngle);
            hudController.UpdatePowerLevel(powerLevel, powerLevels);
            hudController.UpdateFocusNeedle(focusTick / (float)focusTicks);
            RefreshLog();
        }

        if (guideUI != null)
            guideUI.Show(GuideTitle, GuideBody, true, BeginAfterGuide);
        else
            BeginAfterGuide();
    }

    private void BeginAfterGuide()
    {
        introDone = true;
        ShowIntro();
        AnnouncePhase(currentPhase);
    }

    private void ShowIntro()
    {
        string intro = ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetGameIntroComment(gameIndex)
            : "焦点距離を手動で調整してください。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
    }

    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);

        if (dof != null)
        {
            dof.focalLength.value = PhaseFocalLength[idx];
            SetFocusTick(2);   // 段階の始めは手前にピントを戻す
        }

        foreach (var m in marks) if (m != null) Destroy(m);
        marks.Clear();

        baseDistance = Mathf.Min(16.8f, PhaseTrashDist[idx] + Over(phase));
        if (trashcanTransform != null)
            trashcanTransform.localPosition = new Vector3(0f, 0f, JitteredDistance());

        if (moveCoroutine != null) StopCoroutine(moveCoroutine);
        if (shiftCoroutine != null) StopCoroutine(shiftCoroutine);
        if (trashcanTransform != null && PhaseTrashMoves[idx])
            moveCoroutine = StartCoroutine(MoveTrashcan(PhaseTrashSpeed[idx] * Mathf.Pow(1.1f, Over(phase))));

        throwsRemaining = ThrowTotal;
        throwsSucceeded = 0;
        firstThrowIn    = false;
        ballsInFlight   = 0;
        evaluating      = false;
        pendingRecord   = -1;
        Hud?.UpdateThrows(throwsRemaining, ThrowTotal);

        phaseActive = true;
        if (introDone)
            AnnouncePhase(phase);
    }

    private float JitteredDistance() => Mathf.Round((baseDistance + Random.Range(-binJitter, binJitter)) * 10f) / 10f;

    private void AnnouncePhase(int phase)
    {
        if (hudController == null) return;
        int idx = Idx(phase);
        string move = PhaseTrashMoves[idx] ? "　ゴミ箱が往復する" : "";
        hudController.ShowPhaseInfo(
            $"STAGE {phase:00}\n" +
            $"<size=70%>{ThrowTotal} 投中 1 投で合格{move}</size>");
    }

    void Update()
    {
        if (InputBlocked) return;

        if (Input.GetKeyDown(KeyCode.H) && guideUI != null)
        {
            guideUI.Show(GuideTitle, GuideBody, false);
            return;
        }

        HandleFocusScroll();
        HandleAngleAndPower();
        if (phaseActive && throwsRemaining > 0 && Input.GetMouseButtonDown(0))
            Throw();
    }

    // ─── ピント（数字の無い針）──────────────────────────────────────────────
    private void HandleFocusScroll()
    {
        if (dof == null) return;
        scrollAcc += Input.GetAxis("Mouse ScrollWheel") * 10f;   // 1 目盛り ≒ 0.1
        int step = (int)scrollAcc;
        if (step == 0) return;
        scrollAcc -= step;
        SetFocusTick(focusTick + step);
    }

    private void SetFocusTick(int t)
    {
        focusTick = Mathf.Clamp(t, 0, focusTicks);
        if (dof != null) dof.focusDistance.value = FocusFromTick(focusTick);
        Hud?.UpdateFocusNeedle(focusTick / (float)focusTicks);
    }

    // ─── 角度と強さ（押すと 1 段、長押しで続けて動く）──────────────────────
    private void HandleAngleAndPower()
    {
        int da = 0, dp = 0;
        bool up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        bool dn = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        bool rt = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool lf = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool any = up || dn || rt || lf;
        bool pressed = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)
                    || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);

        if (!any) { holdTimer = 0f; return; }
        bool fire = pressed;
        if (!pressed)
        {
            holdTimer += Time.deltaTime;
            if (holdTimer > 0.35f) { fire = true; holdTimer -= 0.12f; }   // 長押しは 0.35 秒後から 1 秒に約 8 段
        }
        else holdTimer = 0f;
        if (!fire) return;

        if (up) da++;
        if (dn) da--;
        if (rt) dp++;
        if (lf) dp--;
        if (da != 0)
        {
            launchAngle = Mathf.Clamp(launchAngle + da * angleStep, minAngle, maxAngle);
            Hud?.UpdateAngle(launchAngle, minAngle, maxAngle);
        }
        if (dp != 0)
        {
            powerLevel = Mathf.Clamp(powerLevel + dp, 1, powerLevels);
            Hud?.UpdatePowerLevel(powerLevel, powerLevels);
        }
    }

    // ─── 投げる（乱数を入れない）────────────────────────────────────────────
    private void Throw()
    {
        if (paperBallPrefab == null) { Debug.LogWarning("[Gomibako] paperBallPrefab が未アサインです"); return; }

        Camera cam = Camera.main;
        Vector3 forward, right, origin;
        if (cam != null)
        {
            forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = cam.transform.up;
            right  = Vector3.Cross(Vector3.up, forward).normalized;
            origin = cam.transform.position + right * spawnOffset.x + Vector3.up * spawnOffset.y + forward * spawnOffset.z;
        }
        else if (throwOrigin != null)
        {
            forward = throwOrigin.forward;
            right   = throwOrigin.right;
            origin  = throwOrigin.position;
        }
        else { Debug.LogWarning("[Gomibako] カメラも throwOrigin も見つかりません"); return; }

        Vector3 dir = Quaternion.AngleAxis(-launchAngle, right) * forward;

        throwsRemaining--;
        SZAudio.Play(SZAudio.Sfx.Throw);
        ballsInFlight++;
        Hud?.UpdateThrows(throwsRemaining, ThrowTotal);

        log.Insert(0, new ThrowRecord { focusTick = focusTick, angle = launchAngle, power = powerLevel, result = "…" });
        pendingRecord = 0;
        RefreshLog();

        GameObject ball = Instantiate(paperBallPrefab, origin, Quaternion.LookRotation(forward));
        Rigidbody  rb   = ball.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity        = dir * SpeedFromPower(powerLevel);
            rb.angularVelocity = right * 6f;   // 回転も毎回同じ
        }

        if (playerCollider != null)
            foreach (var c in ball.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(c, playerCollider);

        var ballComp = ball.GetComponent<PaperBall>();
        if (ballComp != null)
            ballComp.Init(this);
        else
            ballsInFlight--;

        if (throwsRemaining <= 0)
            StartCoroutine(WaitForLastBall());
    }

    public void OnBallIn()
    {
        if (!phaseActive) return;
        if (throwsSucceeded == 0 && throwsRemaining == ThrowTotal - 1) firstThrowIn = true;
        throwsSucceeded++;
        ballsInFlight = Mathf.Max(0, ballsInFlight - 1);
        PlaySfx(clipInBin);
        SZAudio.Play(SZAudio.Sfx.BinIn);
        Hud?.ShowToast("IN", new Color(0.30f, 0.76f, 0.54f));   // #4CC38A
        SetPendingResult("<color=#4CC38A>IN</color>");
        StartCoroutine(DofClearFlash());
        ShiftBin();
    }

    public void OnBallMiss(Vector3? landing)
    {
        if (!phaseActive) return;
        ballsInFlight = Mathf.Max(0, ballsInFlight - 1);
        PlaySfx(clipMiss);
        SZAudio.Play(SZAudio.Sfx.RingMiss, 0.7f);

        string offset = landing.HasValue ? OffsetText(landing.Value) : "届かず";
        Hud?.ShowToast("MISS", new Color(0.72f, 0.73f, 0.72f));
        Hud?.ShowOffset(offset);
        SetPendingResult(offset);
        if (landing.HasValue) PlaceMark(landing.Value);
        ShiftBin();
    }

    /// <summary>着地点とゴミ箱のずれ。奥行き（手前／奥）と左右を、0.1m 単位で出す。</summary>
    private string OffsetText(Vector3 p)
    {
        if (trashcanTransform == null) return "";
        Vector3 bin = trashcanTransform.position;
        Vector3 from = Camera.main != null ? Camera.main.transform.position : bin - Vector3.forward;
        Vector3 fwd = Vector3.ProjectOnPlane(bin - from, Vector3.up).normalized;
        Vector3 rgt = Vector3.Cross(Vector3.up, fwd);
        Vector3 d = Vector3.ProjectOnPlane(p - bin, Vector3.up);
        float along = Vector3.Dot(d, fwd), side = Vector3.Dot(d, rgt);
        var parts = new List<string>();
        if (Mathf.Abs(along) >= 0.05f) parts.Add($"{Mathf.Abs(along):0.0} m {(along < 0 ? "手前" : "奥")}");
        if (Mathf.Abs(side)  >= 0.05f) parts.Add($"{Mathf.Abs(side):0.0} m {(side < 0 ? "左" : "右")}");
        return parts.Count > 0 ? string.Join("　", parts) : "縁";
    }

    private void PlaceMark(Vector3 p)
    {
        var mark = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(mark.GetComponent<Collider>());
        mark.name = "LandingMark";
        mark.transform.position = new Vector3(p.x, 0.006f, p.z);
        mark.transform.localScale = new Vector3(0.22f, 0.003f, 0.22f);
        var r = mark.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        if (landingMarkMaterial != null) r.sharedMaterial = landingMarkMaterial;
        marks.Add(mark);
    }

    /// <summary>次の 1 投のために、ゴミ箱の距離を少し変える（往復する段階では変えない）。</summary>
    private void ShiftBin()
    {
        if (trashcanTransform == null || PhaseTrashMoves[Idx(currentPhase)] || throwsRemaining <= 0) return;
        if (shiftCoroutine != null) StopCoroutine(shiftCoroutine);
        shiftCoroutine = StartCoroutine(SlideBin(JitteredDistance()));
    }

    private IEnumerator SlideBin(float z)
    {
        yield return new WaitForSeconds(0.8f);
        Vector3 from = trashcanTransform.localPosition, to = new Vector3(0f, 0f, z);
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            trashcanTransform.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.6f));
            yield return null;
        }
        trashcanTransform.localPosition = to;
    }

    private void SetPendingResult(string result)
    {
        if (pendingRecord < 0 || pendingRecord >= log.Count) return;
        var r = log[pendingRecord]; r.result = result; log[pendingRecord] = r;
        pendingRecord = -1;
        RefreshLog();
    }

    /// <summary>左の投げの記録（新しい順に 8 件）。ピントは針の位置（0〜40 の目盛り）で残す。</summary>
    private void RefreshLog()
    {
        if (hudController == null) return;
        var sb = new System.Text.StringBuilder("<size=70%><color=#9A9D9B>THROW LOG　ピント／角度／強さ／結果</color></size>\n");
        int n = Mathf.Min(8, log.Count);
        for (int i = 0; i < n; i++)
        {
            var r = log[i];
            sb.Append($"<color=#B8BAB8>F{r.focusTick:00}</color>　{r.angle:00.0}°　P{r.power:00}　{r.result}\n");
        }
        if (log.Count == 0) sb.Append("<color=#6E7072>―</color>");
        hudController.SetThrowLog(sb.ToString());
    }

    private IEnumerator WaitForLastBall()
    {
        float t = 0f;
        while (ballsInFlight > 0 && t < lastBallTimeout)
        {
            t += Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(0.6f);
        EvaluatePhase();
    }

    private void EvaluatePhase()
    {
        if (evaluating || !phaseActive) return;
        evaluating  = true;
        phaseActive = false;
        if (moveCoroutine != null) StopCoroutine(moveCoroutine);

        // 得点（5 検査で共通の形）：段階 ×（100 ＋ 腕前 0〜100）。腕前は 2 投目以降に入った数 × 40 ＋ 1 投目で入れたら 20
        int skill = Mathf.Clamp((throwsSucceeded - 1) * 40 + (firstThrowIn ? 20 : 0), 0, 100);
        currentScore = throwsSucceeded >= 1 ? (100 + skill) * currentPhase : 0;

        if (throwsSucceeded >= 1) OnPass();
        else                      OnFail();
    }

    // ─── 往復するゴミ箱（一定の速さで、読める動き）─────────────────────────────
    private IEnumerator MoveTrashcan(float speed)
    {
        float dir = 1f;
        float range = 2.5f;
        Vector3 origin = trashcanTransform.localPosition;

        while (true)
        {
            trashcanTransform.localPosition += Vector3.right * dir * speed * Time.deltaTime;
            float offset = trashcanTransform.localPosition.x - origin.x;
            if (Mathf.Abs(offset) >= range) { dir *= -1f; trashcanTransform.localPosition = origin + Vector3.right * Mathf.Sign(offset) * range; }
            yield return null;
        }
    }

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    private IEnumerator DofClearFlash()
    {
        if (dof == null) yield break;
        int phase = currentPhase;
        dof.focalLength.value = 10f;
        yield return new WaitForSeconds(0.3f);
        if (phase == currentPhase)
            dof.focalLength.value = PhaseFocalLength[Idx(phase)];
    }
}
