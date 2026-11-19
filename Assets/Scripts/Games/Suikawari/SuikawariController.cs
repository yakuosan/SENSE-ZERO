using System.Collections;
using UnityEngine;

/// <summary>
/// Game_Suikawari – Visual deprivation（Docs/GameplayRedesign.md §2、2026-10-27 に作り直し）。
/// 一瞬だけ見た部屋を、暗闇で組み立てる：
///   - 段階の始めに、部屋全体が一瞬だけ見える（段階が上がるほど短い）。スイカと障害物の位置を覚える
///   - 暗闇を歩く。一歩ごとに足元からソナーが広がり、自分の位置を確かめられる
///   - 打撃棒を 1 回だけ振る。振ったあと部屋が見え、歩いた跡と、スイカまでのずれが出る
/// </summary>
public class SuikawariController : BaseGameController
{
    // ─── Phase Parameters ────────────────────────────────────────────────────
    // 段階ごとの表（段階制、2026-10-19）。段階 5 より先は、歩数を 1 歩ずつ減らし（下限 6）、ソナーを 1 割ずつ狭める
    private static readonly int[]   PhaseStepLimits   = { 25, 22, 18, 15, 13 };   // 2026-11-07：段階 5 は最短 10 歩（距離 11.2m − 届く 2.2m）に対して余裕 2 歩しかなかったので 13 に
    private static readonly float[] PhaseSonarRadius  = { 5f, 5f, 3f, 3f, 3f };
    private static readonly float[] PhaseSonarDuration= { 1.5f, 1.5f, 1.5f, 1.5f, 0.3f };
    private static readonly bool[]  PhaseHasObstacles = { false, false, false, true, true };
    private static readonly float[] PhaseFlashTime    = { 2.0f, 1.6f, 1.3f, 1.0f, 0.8f };   // 一瞬の光（秒）。段階 6〜は 1 割ずつ短く（下限 0.4）

    // Fixed watermelon positions per phase (relative to spawn)
    private static readonly Vector3[] WatermelonPositions = {
        new Vector3(3f, 0.5f, 8f),
        new Vector3(-2f, 0.5f, 10f),
        new Vector3(4f, 0.5f, 7f),
        new Vector3(-3f, 0.5f, 9f),
        new Vector3(2f, 0.5f, 11f)
    };

    [Header("Suikawari References")]
    [SerializeField] private Transform        playerStartPos;
    [SerializeField] private Transform        watermelonPivot; // parent that gets repositioned
    [SerializeField] private SonarRevealController sonarReveal;
    [SerializeField] private StrikeRodSwing   rodSwing;        // 手元の打撃棒（カメラの子）
    [SerializeField] private ExamGuideUI      guideUI;
    [SerializeField] private ParticleSystem   hitParticle;
    [SerializeField] private AudioSource      audioSource;
    [SerializeField] private AudioClip        clipFootstep;
    [SerializeField] private AudioClip        clipSonar;
    [SerializeField] private AudioClip        clipHit;
    [SerializeField] private AudioClip        clipForceSwing;
    [SerializeField] private GameObject[]     obstacleObjects; // phase 4/5 obstacles
    [SerializeField] private Material         trailMaterial;   // 歩いた跡の線（SZSuikawariSceneSetup が作る）

    [Header("Steps / Swing")]
    [SerializeField] private float stepLength = 0.9f;   // この距離を歩くごとに 1 歩（足元からソナーが出る）
    [SerializeField] private float swingReach = 2.2f;   // 打撃棒が届く距離（カメラから）
    [SerializeField] private float swingRadius = 0.12f; // 当たり判定の太さ（棒の太さと振りのぶれ）

    // Runtime state
    private int   stepsRemaining;
    private bool  phaseActive   = false;
    private bool  hasSwung      = false;
    private bool  introDone     = false;
    private float walked        = 0f;
    private Vector3 lastPos;

    private FPSController fpsController;
    private LineRenderer trail;
    private readonly System.Collections.Generic.List<Vector3> path = new System.Collections.Generic.List<Vector3>();

    // 未設定の SerializeField は Unity の偽 null なので、?. の前に本物の null にそろえる
    private HUDController Hud => hudController != null ? hudController : null;

    private const string GuideTitle = "検査 00　視覚";
    private static readonly string GuideBody = GuideText.Build(
        "視覚センサーを無効化します。歩行によりソナーが起動します。",
        "段階の始めに部屋が一瞬だけ見える。位置を覚え、暗闇を歩いてスイカを 1 回で打つ。",
        new[] { ("W / A / S / D", "歩く（1 歩ごとに足元からソナーが広がる）"),
                ("マウス", "向きを変える（下を向いて狙う）"),
                ("左クリック", "打撃棒を振る（届くのは約 2 m）") },
        "一瞬の光でスイカ（赤い線）と自分の位置関係を覚える。歩数で距離を数える。");

    protected override void Start()
    {
        gameIndex = 0;
        gameName  = "SUIKAWARI";
        fpsController = FindObjectOfType<FPSController>();
        if (fpsController != null) fpsController.SetMovementEnabled(true);
        if (sonarReveal == null) sonarReveal = FindObjectOfType<SonarRevealController>();
        if (rodSwing == null) rodSwing = FindObjectOfType<StrikeRodSwing>(true);
        if (guideUI == null) guideUI = FindObjectOfType<ExamGuideUI>(true);

        base.Start();   // UI の参照を探し、フェーズ 1 を開始する（説明を閉じるまで時間は止める）

        if (Hud != null) Hud.ActivateMode(GameMode.Suikawari);
        CreateTrail();

        if (guideUI != null) OpenGuide(true);
        else AfterGuideFirstTime();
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
            : "歩行によりソナーが起動します。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
        AnnouncePhase(currentPhase);
        FlashRoom();
    }

    private void AnnouncePhase(int phase)
    {
        if (Hud == null) return;
        int idx = Idx(phase);
        string obs = PhaseHasObstacles[idx] ? "　障害物あり" : "";
        Hud.ShowPhaseInfo($"STAGE {phase:00}\n<size=70%>光 {FlashTime(phase):0.0} 秒　歩数 {StepLimit(phase)}{obs}</size>");
    }

    private static int StepLimit(int stage) => Mathf.Max(6, PhaseStepLimits[Idx(stage)] - Over(stage));
    private static float SonarRadius(int stage) => PhaseSonarRadius[Idx(stage)] * Mathf.Pow(0.9f, Over(stage));
    private static float FlashTime(int stage) => Mathf.Max(0.4f, PhaseFlashTime[Idx(stage)] * Mathf.Pow(0.9f, Over(stage)));

    /// <summary>部屋全体を一瞬だけ見せる（段階の始め）。</summary>
    private void FlashRoom()
    {
        if (sonarReveal != null) sonarReveal.Flash(FlashTime(currentPhase), 0.35f);
    }

    // ─── 歩いた跡 ─────────────────────────────────────────────────────────────
    private void CreateTrail()
    {
        var go = new GameObject("WalkTrail");
        trail = go.AddComponent<LineRenderer>();
        trail.useWorldSpace = true;
        trail.widthMultiplier = 0.05f;
        trail.numCornerVertices = 2;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        if (trailMaterial != null) trail.sharedMaterial = trailMaterial;
        trail.enabled = false;
    }

    private void ResetTrail()
    {
        path.Clear();
        if (fpsController != null) path.Add(Ground(fpsController.transform.position));
        if (trail != null) { trail.positionCount = 0; trail.enabled = false; }
    }

    private static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0.03f, p.z);

    private void RecordPath(Vector3 p)
    {
        Vector3 g = Ground(p);
        if (path.Count == 0 || Vector3.Distance(path[path.Count - 1], g) >= 0.25f) path.Add(g);
    }

    /// <summary>振ったあと：部屋を見せ、歩いた跡と、スイカまでのずれを出す。</summary>
    private void RevealResult(bool hit)
    {
        if (sonarReveal != null) sonarReveal.Flash(1.6f, 0.4f);
        if (fpsController != null) RecordPath(fpsController.transform.position);
        if (trail != null && path.Count > 1)
        {
            trail.positionCount = path.Count;
            trail.SetPositions(path.ToArray());
            trail.enabled = true;
        }
        if (hit || watermelonPivot == null || Camera.main == null) return;

        // 打撃棒の届く先（足元に落とした点）から見て、スイカがどちらにどれだけ離れていたか
        Transform cam = Camera.main.transform;
        Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(cam.up, Vector3.up).normalized;
        Vector3 rgt = Vector3.Cross(Vector3.up, fwd);
        Vector3 reach = cam.position + fwd * 1.4f;
        Vector3 d = Vector3.ProjectOnPlane(watermelonPivot.position - reach, Vector3.up);
        float along = Vector3.Dot(d, fwd), side = Vector3.Dot(d, rgt);
        var parts = new System.Collections.Generic.List<string>();
        if (Mathf.Abs(along) >= 0.1f) parts.Add($"{Mathf.Abs(along):0.0} m {(along > 0 ? "先" : "手前")}");
        if (Mathf.Abs(side)  >= 0.1f) parts.Add($"{Mathf.Abs(side):0.0} m {(side > 0 ? "右" : "左")}");
        if (parts.Count > 0) Hud?.ShowOffset("スイカは " + string.Join("・", parts), 2.6f);
    }

    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);

        // スイカの位置は 5 か所を順に回す（段階 6 は段階 1 の位置、…）
        if (watermelonPivot != null) watermelonPivot.localPosition = WatermelonPositions[(phase - 1) % WatermelonPositions.Length];
        if (sonarReveal != null) sonarReveal.SetParams(SonarRadius(phase), PhaseSonarDuration[idx]);

        stepsRemaining = StepLimit(phase);
        Hud?.UpdateSteps(stepsRemaining);
        Hud?.UpdateStepBar(1f);

        bool showObstacles = PhaseHasObstacles[idx];
        if (obstacleObjects != null)
            foreach (var obs in obstacleObjects)
                if (obs != null) obs.SetActive(showObstacles);

        if (playerStartPos != null && fpsController != null)
            fpsController.Teleport(playerStartPos.position + Vector3.up * 0.02f, playerStartPos.rotation);
        lastPos = fpsController != null ? fpsController.transform.position : Vector3.zero;
        walked = 0f;
        ResetTrail();

        phaseActive = true;
        hasSwung    = false;

        if (introDone)
        {
            AnnouncePhase(phase);
            FlashRoom();
        }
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

        HandleStepCount();
        if (phaseActive && Input.GetMouseButtonDown(0) && !hasSwung)
            Swing();
    }

    // ─── Step Counting（歩いた距離で数える）──────────────────────────────────
    private void HandleStepCount()
    {
        if (fpsController == null) return;
        Vector3 p = fpsController.transform.position;
        Vector3 delta = p - lastPos;
        delta.y = 0f;
        lastPos = p;
        if (delta.magnitude > 1.5f) return;   // テレポートは歩数に数えない

        walked += delta.magnitude;
        RecordPath(p);
        while (walked >= stepLength && phaseActive)
        {
            walked -= stepLength;
            CountStep();
        }
    }

    private void CountStep()
    {
        stepsRemaining--;
        Hud?.UpdateSteps(stepsRemaining);
        Hud?.UpdateStepBar(Mathf.Clamp01((float)stepsRemaining / StepLimit(currentPhase)));

        PlayClip(clipFootstep);
        SZAudio.Play(SZAudio.Sfx.Step, 1.0f);   // 2026-11-07：BGM に埋もれていたので 0.6 → 1.0（約 4.4dB）
        PulseAtPlayer();
        PlayClip(clipSonar);
        SZAudio.Play(SZAudio.Sfx.Sonar, 0.5f);

        if (stepsRemaining <= 0)
            ForceSwing();
    }

    private void PulseAtPlayer()
    {
        if (sonarReveal != null && fpsController != null)
            sonarReveal.TriggerSonar(fpsController.transform.position);
    }

    // ─── Swing ────────────────────────────────────────────────────────────────
    private void Swing()
    {
        hasSwung = true;
        if (rodSwing != null) rodSwing.Swing();
        SZAudio.Play(SZAudio.Sfx.Swing);
        PlayClip(clipForceSwing);
        CheckHit();
    }

    private void ForceSwing()
    {
        phaseActive = false;
        hasSwung = true;
        if (rodSwing != null) rodSwing.Swing();
        SZAudio.Play(SZAudio.Sfx.Swing);
        PlayClip(clipForceSwing);
        Hud?.ShowToast("STEPS OUT", new Color(0.72f, 0.73f, 0.72f), 1.0f);
        RevealResult(false);
        Invoke(nameof(EvaluateMiss), 2.2f);
    }

    // ─── Hit Detection ────────────────────────────────────────────────────────
    private void CheckHit()
    {
        phaseActive = false;

        Camera cam = Camera.main;
        if (cam != null)
        {
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.SphereCast(ray, swingRadius, out RaycastHit hit, swingReach, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.CompareTag("Watermelon"))
            {
                Vector3 c = hit.collider.bounds.center;
                // 当てた位置：振った線がスイカの中心からどれだけ外れたか（2026-11-07 修正）。
                // 前は「当たった表面の点と中心の距離 ÷ 外接箱の対角」で、真ん中に当てても 0.42 にしかならず、精度 1.0 が出なかった
                float offAxis = Vector3.Cross(ray.direction, c - ray.origin).magnitude;
                Vector3 ext = hit.collider.bounds.extents;
                float radius = Mathf.Max(0.01f, Mathf.Max(ext.x, ext.z));
                float precision = Mathf.Clamp01(1f - offAxis / radius);

                float accuracy;
                if (precision > 0.8f)      accuracy = 1.0f;
                else if (precision > 0.4f) accuracy = 0.5f;
                else                       accuracy = 0.2f;

                // 得点（5 検査で共通の形）：段階 ×（100 ＋ 腕前 0〜100）。腕前は 当てた位置 60 ＋ 残りの歩数の割合 40
                float skill = 60f * accuracy + 40f * Mathf.Clamp01((float)stepsRemaining / StepLimit(currentPhase));
                currentScore = Mathf.RoundToInt((100f + skill) * currentPhase);

                if (hitParticle != null) hitParticle.Play();
                PlayClip(clipHit);
                SZAudio.Play(SZAudio.Sfx.Hit);
                Hud?.ShowToast("HIT", new Color(0.88f, 0.27f, 0.23f), 1.2f);   // #E0453A
                // 当たった瞬間、球体から大きなソナーを出して、打った物を見せる
                if (sonarReveal != null) sonarReveal.TriggerSonar(c, 6f, 1.2f);
                RevealResult(true);

                Invoke(nameof(PassAfterHit), 1.8f);
                return;
            }
        }

        Hud?.ShowToast("MISS", new Color(0.72f, 0.73f, 0.72f), 1.0f);
        RevealResult(false);
        Invoke(nameof(EvaluateMiss), 2.6f);
    }

    private void PassAfterHit()
    {
        OnPass();
    }

    private void EvaluateMiss()
    {
        currentScore = 0;
        OnFail();
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────
    private void PlayClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }
}
