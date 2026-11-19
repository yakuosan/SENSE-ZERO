using System.Collections;
using UnityEngine;

/// <summary>
/// Game_Takkyu – Time sense deprivation via delayed vision.
/// 自動サーブ機の球を、マウスで動かすラケットで返し、連続ラリーを数える。
/// 目に見える球は、実際より少し遅れた位置に表示される（DelayedBallView）。被験者は「今あるはずの球」を予測して打つ。
/// 紫の残像は本物の今の位置の手がかりで、後半のフェーズでは消える。
/// ※以前はストロボのコマ送りだったが、画面全体の点滅が目に負担なのでやめた（StrobeController は使わない）。
///   ・サーブ：ネットを越えて、こちら側の台で弾み、ラケットの高さに来るように速度を計算する
///   ・打ち返し：球がラケットの面を通り抜けたかを幾何的に判定し（物理の衝突の取りこぼし対策）、相手側の台に返す
///   ・返した球が相手側に届いたら、サーブ機が次の球を出す（ラリーが続く）
///   ・床に落ちる / ラケットの後ろへ抜けると、ミスでラリーが 0 に戻る
/// </summary>
public class TakkyuController : BaseGameController
{
    // ─── Phase Parameters ────────────────────────────────────────────────────
    // 段階ごとの表（段階制、2026-10-19）。段階 5 より先は、必要な回数を 1 回ずつ増やし、遅れを 0.03 秒ずつ、球を 4% ずつ速くする
    private static readonly float[] PhaseDelay        = { 0.08f, 0.14f, 0.20f, 0.26f, 0.32f };   // 球が遅れて見える時間（秒）
    private static readonly bool[]  PhaseShowGhost    = { true,  true,  true,  false, false };   // 本物の位置の手がかり（紫の残像）
    private static readonly float[] PhaseBallSpeed    = { 2.4f,  2.8f,  3.2f,  3.6f,  4.0f  };   // サーブの水平の速さ（m/s）
    private static readonly int[]   PhasePassTarget   = { 3,    4,    5,    6,    8    };      // 続けて打ち返す回数
    private static readonly float[] PhaseTimeLimits   = { 45f,  50f,  60f,  70f,  85f  };

    private static float Delay(int stage)  => PhaseDelay[Idx(stage)] + 0.03f * Over(stage);
    private static int   Target(int stage) => PhasePassTarget[Idx(stage)] + Over(stage);
    private static float Speed(int stage)  => PhaseBallSpeed[Idx(stage)] * Mathf.Pow(1.04f, Over(stage));
    private static float TimeLimit(int stage) => PhaseTimeLimits[Idx(stage)] + 8f * Over(stage);

    private enum BallState { Waiting, Incoming, Returning }

    [Header("Takkyu References")]
    [SerializeField] private StrobeController  strobe;          // 旧方式（使っていない。部屋の Prefab に残っている）
    [SerializeField] private RacketController  racket;
    [SerializeField] private Rigidbody         ballRb;
    [SerializeField] private Transform         ballGhost;      // 本物の今の位置を示す紫の半透明の球
    [SerializeField] private Transform         ballSpawnPoint;
    [SerializeField] private ExamGuideUI       guideUI;
    [SerializeField] private AudioSource       audioSource;
    [SerializeField] private AudioClip         clipHit;
    [SerializeField] private AudioClip         clipMiss;
    [SerializeField] private GameObject        missText;        // 旧 UI（使っていない）

    [Header("Table（台の寸法。TestTable と合わせる）")]
    [SerializeField] private Transform tableRoot;
    [SerializeField] private float tableLength   = 2.74f;
    [SerializeField] private float tableHeight   = 0.76f;
    [SerializeField] private float netHeight     = 0.1525f;
    [SerializeField] private float ballRadius    = 0.02f;

    [Header("Rally")]
    [SerializeField] private float returnSpeed   = 5f;     // 打ち返しの水平の速さ（m/s）
    [SerializeField] private float netClearance  = 0.12f;  // ネットの上をどれだけ越えるか（2026-10-19：0.08 → 0.12）

    /// <summary>
    /// 物理の刻み（0.02 秒）で生じる、高さのずれを打ち消す初速の補正。
    /// Unity の物理は速度を先に更新してから位置を進めるので、t 秒後の高さは式より 0.5·g·Δt·t だけ低くなる。
    /// これを初速に 0.5·g·Δt を足して打ち消す（2026-10-19：遅い球でネットの上端に当たり、手前に飛んでこなかった）。
    /// </summary>
    private float StepCorrection => 0.5f * G * Time.fixedDeltaTime;
    private float Clearance => Mathf.Max(netClearance, 0.12f);   // Prefab に古い値（0.08）が残っていても余裕を確保
    [SerializeField] private float hitHalfX      = 0.11f;  // ラケットに当たったとみなす範囲（左右）
    [SerializeField] private float hitHalfY      = 0.12f;  // 同（上下）
    [SerializeField] private float serveDelay    = 0.7f;

    private int   rallyCount   = 0;
    private int   passTarget   = 0;
    private float timeLeft     = 0f;
    private bool  phaseActive  = false;
    private bool  introDone    = false;
    private BallState state    = BallState.Waiting;
    private Vector3 prevBallPos;
    private DelayedBallView delayedView;
    private float lastHitTime  = -10f;
    // 2026-10-27：音は遅れない／取りこぼしのずれ（GameplayRedesign.md §5）
    private readonly System.Collections.Generic.List<(float t, Vector3 p)> incoming = new System.Collections.Generic.List<(float, Vector3)>();
    private float prevVelY;
    private string missInfo;
    private Coroutine serveRoutine;

    private const float G = 9.81f;

    // 未設定の SerializeField は Unity の偽 null なので、?. の前に本物の null にそろえる
    private HUDController Hud => hudController != null ? hudController : null;

    private float NetZ => tableRoot != null ? tableRoot.position.z : 5f;
    private float NearEndZ => NetZ - tableLength / 2f;
    private float FarEndZ => NetZ + tableLength / 2f;
    private float RacketZ => racket != null ? racket.transform.position.z : NearEndZ - 0.4f;

    private const string GuideTitle = "検査 03　時間感覚";
    private static readonly string GuideBody = GuideText.Build(
        "時間認識センサーを無効化します。遅れた映像に適応してください。",
        "サーブ機が出す球を、制限時間内に決められた回数だけ続けて打ち返す（RALLY）。",
        new[] { ("マウス", "ラケットを上下左右に動かす（当てるだけで返る）") },
        "白い球は少し遅れて見えている。「今あるはずの位置」に合わせる。紫の球は本物の位置（段階 3 まで）。台で弾む音は遅れずに鳴る。");

    protected override void Start()
    {
        gameIndex = 3;
        gameName  = "TAKKYU";
        if (strobe == null) strobe = FindObjectOfType<StrobeController>();
        if (racket == null) racket = FindObjectOfType<RacketController>();
        if (guideUI == null) guideUI = FindObjectOfType<ExamGuideUI>(true);
        if (tableRoot == null)
        {
            var t = GameObject.Find("Table");
            if (t != null) tableRoot = t.transform;
        }

        SetupPhysics();
        if (strobe != null) strobe.enabled = false;   // 点滅はやめた
        if (ballRb != null) delayedView = DelayedBallView.Create(ballRb, () => state != BallState.Waiting);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        base.Start();   // UI の参照を探し、フェーズ 1 を開始する（説明を閉じるまで時間は止める）

        if (Hud != null) Hud.ActivateMode(GameMode.Takkyu);

        if (guideUI != null) OpenGuide(true);
        else AfterGuideFirstTime();
    }

    /// <summary>卓球らしく弾むよう、球・台・ラケットに物理マテリアルを付ける。</summary>
    private void SetupPhysics()
    {
        var bouncy = new PhysicMaterial("TakkyuBounce")
        {
            bounciness = 0.88f, dynamicFriction = 0.08f, staticFriction = 0.08f,
            bounceCombine = PhysicMaterialCombine.Maximum, frictionCombine = PhysicMaterialCombine.Minimum,
        };
        if (ballRb != null)
        {
            foreach (var c in ballRb.GetComponentsInChildren<Collider>()) c.sharedMaterial = bouncy;
            ballRb.drag = 0f;            // 軌道の計算と合わせるため、空気抵抗は使わない
            ballRb.angularDrag = 0.05f;
        }
        if (tableRoot != null)
            foreach (var c in tableRoot.GetComponentsInChildren<Collider>()) c.sharedMaterial = bouncy;
        if (racket != null)
            foreach (var c in racket.GetComponentsInChildren<Collider>()) c.sharedMaterial = bouncy;
    }

    // ─── 説明パネル（表示中は時間を止める）────────────────────────────────────
    private void OpenGuide(bool firstTime)
    {
        Time.timeScale = 0f;
        guideUI.Show(GuideTitle, GuideBody, firstTime, () =>
        {
            Time.timeScale = 1f;
            if (firstTime) AfterGuideFirstTime();
        });
    }

    private void AfterGuideFirstTime()
    {
        introDone = true;
        string intro = ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetGameIntroComment(gameIndex)
            : "コマ更新に適応してください。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
        AnnouncePhase(currentPhase);
    }

    private void AnnouncePhase(int phase)
    {
        if (Hud == null) return;
        int idx = Idx(phase);
        string ghost = PhaseShowGhost[idx] ? "" : "　紫なし";
        Hud.ShowPhaseInfo($"STAGE {phase:00}\n<size=70%>連続 {Target(phase)} 回　遅れ {Delay(phase):0.00} 秒{ghost}</size>");
    }

    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);

        if (delayedView != null) { delayedView.Delay = Delay(phase); delayedView.ClearHistory(); }
        passTarget = Target(phase);
        timeLeft   = TimeLimit(phase);
        rallyCount = 0;
        Hud?.UpdateRally(rallyCount, passTarget);
        Hud?.UpdateTimerText(timeLeft);
        if (racket != null) { racket.ResetPosition(); racket.InputEnabled = true; }

        ParkBall();
        phaseActive = true;
        QueueServe(serveDelay + 0.5f);

        if (introDone) AnnouncePhase(phase);
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        if (Input.GetKeyDown(KeyCode.H) && guideUI != null && !guideUI.IsOpen)
        {
            OpenGuide(false);
            return;
        }
        if (!phaseActive) return;

        timeLeft -= Time.deltaTime;
        Hud?.UpdateTimerText(timeLeft);
        if (timeLeft <= 0f)
        {
            phaseActive = false;
            ParkBall();
            Hud?.ShowToast("TIME UP", new Color(0.72f, 0.73f, 0.72f), 1.2f);
            currentScore = rallyCount;
            OnFail();
        }
    }

    void FixedUpdate()
    {
        if (!phaseActive || ballRb == null || ballRb.isKinematic) return;
        Vector3 p = ballRb.position;

        // 台で弾んだ瞬間に音を鳴らす（見える球は遅れても、音は「今」）
        float vyNow = ballRb.velocity.y;
        if (prevVelY < -0.3f && vyNow > 0.3f && p.y < tableHeight + 0.15f)
            SZAudio.Play(SZAudio.Sfx.Bounce, 1.5f);   // 2026-11-07：時間の手がかりなので、BGM より小さかったのを約 3.5dB 上げた
        prevVelY = vyNow;
        if (state == BallState.Incoming) incoming.Add((Time.fixedTime, p));

        if (state == BallState.Incoming)
        {
            // ラケットの面を通り抜けたか（手前に向かって z が減る）
            float rz = RacketZ;
            if (prevBallPos.z >= rz && p.z < rz)
            {
                float t = Mathf.InverseLerp(prevBallPos.z, p.z, rz);
                Vector3 cross = Vector3.Lerp(prevBallPos, p, t);
                Vector3 rp = racket.transform.position;
                if (Mathf.Abs(cross.x - rp.x) < hitHalfX && Mathf.Abs(cross.y - rp.y) < hitHalfY)
                    HitBack(cross);
                else
                    missInfo = DiagnoseMiss(cross, rp, Mathf.Lerp(Time.fixedTime - Time.fixedDeltaTime, Time.fixedTime, t), ballRb.velocity);
            }
            else if (p.z < rz - 0.6f)
            {
                Miss();   // ラケットの後ろへ抜けた
            }
        }
        else if (state == BallState.Returning)
        {
            if (p.z > FarEndZ - 0.1f)
            {
                // 相手側に届いた → サーブ機が次の球を出す
                state = BallState.Waiting;
                QueueServe(0.35f);
            }
        }
        prevBallPos = p;
    }

    // ─── Ball Serve ───────────────────────────────────────────────────────────
    private void QueueServe(float delay)
    {
        if (serveRoutine != null) StopCoroutine(serveRoutine);
        serveRoutine = StartCoroutine(ServeAfter(delay));
    }

    private IEnumerator ServeAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        serveRoutine = null;
        if (phaseActive) ServeBall(Speed(currentPhase));
    }

    private void ParkBall()
    {
        if (serveRoutine != null) { StopCoroutine(serveRoutine); serveRoutine = null; }
        state = BallState.Waiting;
        if (ballRb == null) return;
        ballRb.isKinematic = true;
        if (ballSpawnPoint != null) ballRb.transform.position = ballSpawnPoint.position;
        if (ballGhost != null) ballGhost.gameObject.SetActive(false);
    }

    /// <summary>ネットを越えて、こちら側の台で弾み、ラケットの付近に来るサーブ。</summary>
    private void ServeBall(float speed)
    {
        if (ballRb == null || ballSpawnPoint == null) return;
        Vector3 p0 = ballSpawnPoint.position;
        float dir = Mathf.Sign(RacketZ - p0.z);            // ラケットの方向（-Z）
        float netTop = tableHeight + netHeight + Clearance;
        float hb = tableHeight + ballRadius;

        float tNet = Mathf.Abs(p0.z - NetZ) / speed;
        float vy = (netTop - p0.y + 0.5f * G * tNet * tNet) / tNet + StepCorrection;
        float tLand = (vy + Mathf.Sqrt(vy * vy + 2f * G * (p0.y - hb))) / G;
        float zb = p0.z + dir * speed * tLand;
        float tToRacket = tLand + Mathf.Abs(zb - RacketZ) / speed;
        float xTarget = Random.Range(-0.45f, 0.45f);
        float vx = (xTarget - p0.x) / Mathf.Max(0.1f, tToRacket);

        ballRb.isKinematic = false;
        ballRb.position = p0;
        ballRb.transform.position = p0;
        ballRb.velocity = new Vector3(vx, vy, dir * speed);
        ballRb.angularVelocity = Vector3.zero;
        prevBallPos = p0;
        prevVelY = vy;
        incoming.Clear();
        missInfo = null;
        SZAudio.Play(SZAudio.Sfx.PaddleHit, 0.55f);   // サーブ機が打つ音（遅れない）
        if (ballGhost != null)
        {
            ballGhost.position = p0;
            ballGhost.gameObject.SetActive(PhaseShowGhost[Idx(currentPhase)]);
        }
        state = BallState.Incoming;
    }

    // ─── Rally ────────────────────────────────────────────────────────────────
    /// <summary>ラケットの物理の当たり判定から（幾何判定の取りこぼしの保険）。</summary>
    public void OnRacketContact()
    {
        if (state == BallState.Incoming && ballRb != null) HitBack(ballRb.position);
    }

    // 旧 API（互換のため残す）
    public void OnRacketHit() => OnRacketContact();

    private void HitBack(Vector3 at)
    {
        if (!phaseActive || Time.time - lastHitTime < 0.2f) return;
        lastHitTime = Time.time;

        // ラケットのどこに当たったかで、左右に打ち分ける
        Vector3 rp = racket.transform.position;
        float offset = Mathf.Clamp((at.x - rp.x) / hitHalfX, -1f, 1f);
        float dir = Mathf.Sign(FarEndZ - at.z);
        Vector3 start = new Vector3(at.x, Mathf.Max(at.y, tableHeight + 0.05f), RacketZ + dir * 0.05f);
        float netTop = tableHeight + netHeight + Clearance;
        float tNet = Mathf.Abs(NetZ - start.z) / returnSpeed;
        float vy = (netTop - start.y + 0.5f * G * tNet * tNet) / tNet + StepCorrection;
        float xTarget = Mathf.Clamp(start.x * 0.4f + offset * 0.5f, -0.6f, 0.6f);
        float tFar = Mathf.Abs(FarEndZ - start.z) / returnSpeed;
        float vx = (xTarget - start.x) / tFar;

        ballRb.position = start;
        ballRb.transform.position = start;
        ballRb.velocity = new Vector3(vx, vy, dir * returnSpeed);
        prevBallPos = start;
        state = BallState.Returning;

        rallyCount++;
        PlaySfx(clipHit);
        SZAudio.Play(SZAudio.Sfx.PaddleHit);
        Hud?.UpdateRally(rallyCount, passTarget);

        if (rallyCount >= passTarget)
        {
            phaseActive = false;
            if (racket != null) racket.InputEnabled = false;
            StartCoroutine(CelebrateThenPass());
        }
    }

    private IEnumerator CelebrateThenPass()
    {
        Hud?.ShowToast("CLEAR", new Color(0.54f, 0.36f, 0.96f), 1.5f);   // #8A5CF5
        yield return new WaitForSeconds(1.6f);
        ParkBall();
        // 得点（5 検査で共通の形）：段階 ×（100 ＋ 腕前 0〜100）。腕前は 残り時間の割合（取りこぼすほど減る）
        currentScore = Mathf.RoundToInt((100f + 100f * Mathf.Clamp01(timeLeft / TimeLimit(currentPhase))) * currentPhase);
        OnPass();
    }

    // Called when ball goes out of bounds（BallBoundsChecker から）
    public void OnBallMiss()
    {
        if (!phaseActive || state == BallState.Waiting) return;
        Miss();
    }

    private void Miss()
    {
        if (!phaseActive) return;
        state = BallState.Waiting;
        PlaySfx(clipMiss);
        SZAudio.Play(SZAudio.Sfx.RingMiss, 0.6f);
        rallyCount = 0;
        Hud?.UpdateRally(rallyCount, passTarget);
        Hud?.ShowToast("MISS", new Color(0.72f, 0.73f, 0.72f), 0.9f);
        if (!string.IsNullOrEmpty(missInfo)) Hud?.ShowOffset(missInfo, 2.2f);
        missInfo = null;
        QueueServe(1.0f);
    }

    /// <summary>
    /// 取りこぼしたときの「ずれ」。ラケットが、本物の球の何秒前（遅い）／何秒後（早い）の位置に合っていたかを探す。
    /// どの時刻にも合っていなければ、通り抜けた位置の左右・上下のずれを出す。
    /// </summary>
    private string DiagnoseMiss(Vector3 cross, Vector3 rp, float crossTime, Vector3 vel)
    {
        float bestTau = 0f, bestDist = float.MaxValue;
        for (float tau = -0.4f; tau <= 0.4f; tau += 0.01f)
        {
            Vector3 pos;
            if (tau >= 0f)
            {
                if (!PastPosition(crossTime - tau, out pos)) continue;   // 遅い：少し前の球の位置
            }
            else
            {
                float f = -tau;                                         // 早い：少し先の球の位置
                pos = cross + vel * f + 0.5f * Physics.gravity * f * f;
            }
            float d = Vector2.Distance(new Vector2(pos.x, pos.y), new Vector2(rp.x, rp.y)) + Mathf.Abs(pos.z - rp.z) * 0.15f;
            if (d < bestDist) { bestDist = d; bestTau = tau; }
        }
        if (bestDist < 0.16f && Mathf.Abs(bestTau) >= 0.02f)
            return bestTau > 0f ? $"{bestTau:0.00} 秒　遅い" : $"{-bestTau:0.00} 秒　早い";

        float dx = cross.x - rp.x, dy = cross.y - rp.y;
        string sx = Mathf.Abs(dx) >= 0.05f ? $"{Mathf.Abs(dx):0.00} m {(dx > 0 ? "右" : "左")}" : "";
        string sy = Mathf.Abs(dy) >= 0.05f ? $"{Mathf.Abs(dy):0.00} m {(dy > 0 ? "上" : "下")}" : "";
        return ("球はラケットの " + sx + (sx != "" && sy != "" ? "・" : "") + sy).Trim();
    }

    private bool PastPosition(float time, out Vector3 pos)
    {
        pos = Vector3.zero;
        for (int i = incoming.Count - 1; i > 0; i--)
        {
            if (incoming[i - 1].t <= time && time <= incoming[i].t)
            {
                pos = Vector3.Lerp(incoming[i - 1].p, incoming[i].p, Mathf.InverseLerp(incoming[i - 1].t, incoming[i].t, time));
                return true;
            }
        }
        return false;
    }

    // ─── Ghost（本物の今の位置に重ねる）───────────────────────────────────────
    void LateUpdate()
    {
        if (ballGhost != null && ballRb != null && ballGhost.gameObject.activeSelf)
            ballGhost.position = ballRb.transform.position;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

}
