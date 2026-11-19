using System.Collections;
using UnityEngine;

/// <summary>
/// Game_Daruma – Auditory deprivation (no sound cues, only visual hints).
/// 制限時間内に、奥のステージの鬼にタッチする。鬼が振り返っている間に動くと、スタート位置に戻される。
/// </summary>
public class DarumaController : BaseGameController
{
    // ─── Phase Parameters ────────────────────────────────────────────────────
    // 段階ごとの表（段階制・光の唱え声、2026-10-19、Docs/GameplayRedesign.md §1）。
    // 段階 5 より先は、時間を 1.5 秒ずつ短く（下限 14 秒）、唱え声を 5% ずつ速く、フェイントを増やす
    private static readonly float[] PhaseTimeLimits   = { 40f,  36f,  32f,  28f,  25f  };
    private static readonly float[] PhaseChantMin     = { 3.0f, 2.7f, 2.4f, 2.2f, 2.0f };   // 10 文字を唱え終えるまで（秒）。2026-10-19 に約 3 割速くした
    private static readonly float[] PhaseChantMax     = { 3.6f, 3.4f, 3.2f, 3.0f, 2.8f };
    private static readonly float[] PhaseVariance     = { 0.0f, 0.35f, 0.6f, 0.75f, 0.9f }; // 進み方の変化（0 = 一定）
    private static readonly float[] PhasePauseChance  = { 0f,   0f,   0f,   0.4f, 0.5f };  // 唱え声が途中で止まるフェイント
    private static readonly float[] PhaseWindupFake   = { 0f,   0f,   0f,   0f,   0f   };  // 予備動作のフェイント（段階 6〜）
    private static readonly float[] PhaseWindupTime   = { 0.6f, 0.55f, 0.5f, 0.45f, 0.4f };

    [Header("Daruma References")]
    [SerializeField] private DarumaEnemy    enemy;
    [SerializeField] private Transform      playerStart;
    [SerializeField] private FPSController  fpsController;
    [SerializeField] private ExamGuideUI    guideUI;
    [SerializeField] private AudioSource    audioSource;
    [SerializeField] private AudioClip      clipCaught;
    [SerializeField] private AudioClip      clipTagSuccess;
    [SerializeField] private AudioClip      clipTimeUp;
    [SerializeField] private PostProcessController ppController;

    private float timeRemaining;
    private bool  phaseActive = false;
    private int   caughtCount = 0;
    private bool  introDone   = false;   // 説明パネルを閉じるまでは、フェーズの条件を出さない

    // 未設定の SerializeField は Unity の偽 null なので、?. の前に本物の null にそろえる
    private HUDController Hud => hudController != null ? hudController : null;

    private const string GuideTitle = "検査 01　聴覚";
    private static readonly string GuideBody = GuideText.Build(
        "聴覚センサーを無効化します。視覚的手がかりのみで判断してください。",
        "奥のステージの鬼に、制限時間内にタッチする。振り返っている間に動くと、スタートに戻される。",
        new[] { ("W / A / S / D", "移動"),
                ("マウス", "向きを変える") },
        "奥の壁のランプが「だるまさんがころんだ」を光で唱える。10 個目のあと、鬼が体をひねってから振り返る。頭の帯が赤い間は止まる。");

    protected override void Start()
    {
        gameIndex = 1;
        gameName  = "DARUMA";
        if (fpsController == null)
            fpsController = FindObjectOfType<FPSController>();
        if (fpsController != null)
            fpsController.SetMovementEnabled(true);
        if (enemy == null)
            enemy = FindObjectOfType<DarumaEnemy>();
        if (guideUI == null)
            guideUI = FindObjectOfType<ExamGuideUI>(true);
        if (ppController == null)
            ppController = FindObjectOfType<PostProcessController>();

        base.Start();   // UI の参照を探し、フェーズ 1 を開始する（説明を閉じるまで時間は止める）

        if (Hud != null)
            Hud.ActivateMode(GameMode.Daruma);

        if (guideUI != null)
            OpenGuide(true);
        else
            AfterGuideFirstTime();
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
            : "視覚的手がかりのみで判断してください。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
        AnnouncePhase(currentPhase);
    }

    private void AnnouncePhase(int phase)
    {
        if (Hud == null) return;
        int idx = Idx(phase);
        string hint = PhaseVariance[idx] <= 0f ? "唱え声は一定" : "唱え声の速さが変わる";
        if (PhasePauseChance[idx] > 0f) hint += "　途中で止まる";
        if (phase >= 6) hint += "　ひねりのフェイント";
        Hud.ShowPhaseInfo($"STAGE {phase:00}\n<size=70%>制限 {TimeLimit(phase):0} 秒　{hint}</size>");
    }

    private static float TimeLimit(int stage) => Mathf.Max(14f, PhaseTimeLimits[Idx(stage)] - 1.5f * Over(stage));
    private static float ChantScale(int stage) => Mathf.Pow(0.95f, Over(stage));

    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);

        timeRemaining = TimeLimit(phase);
        caughtCount = 0;
        Hud?.UpdateTimer(1f);
        Hud?.UpdateTimerText(timeRemaining);

        if (enemy != null)
        {
            enemy.Configure(new DarumaEnemy.ChantSettings
            {
                durationMin      = PhaseChantMin[idx] * ChantScale(phase),
                durationMax      = PhaseChantMax[idx] * ChantScale(phase),
                variance         = PhaseVariance[idx],
                pauseChance      = PhasePauseChance[idx],
                windupFakeChance = phase >= 6 ? Mathf.Min(0.5f, 0.25f + 0.05f * Over(phase)) : PhaseWindupFake[idx],
                windupTime       = Mathf.Max(0.3f, PhaseWindupTime[idx] - 0.02f * Over(phase)),
            });
            enemy.StartPattern();
        }
        else Debug.LogError("[Daruma] DarumaEnemy が見つかりません");

        ResetPlayer();
        phaseActive = true;

        // 説明パネルを閉じた後（フェーズ 2 以降・再検査）は、ここで条件を出す
        if (introDone)
            AnnouncePhase(phase);
    }

    private void ResetPlayer()
    {
        if (playerStart != null && fpsController != null)
            fpsController.Teleport(playerStart.position + Vector3.up * 0.02f, playerStart.rotation);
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

        timeRemaining -= Time.deltaTime;
        if (Hud != null)
        {
            Hud.UpdateTimer(Mathf.Clamp01(timeRemaining / TimeLimit(currentPhase)));
            Hud.UpdateTimerText(timeRemaining);
            if (fpsController != null)
                Hud.SetCrosshairStable(!fpsController.IsMoving());
        }

        if (timeRemaining <= 0f)
        {
            phaseActive = false;
            enemy?.StopPattern();
            PlaySfx(clipTimeUp);
            Hud?.ShowToast("TIME UP", new Color(0.72f, 0.73f, 0.72f), 1.2f);
            currentScore = 0;
            OnFail();
        }
    }

    // Called by DarumaEnemy when it turns and catches a moving player
    public void OnCaught()
    {
        if (!phaseActive) return;
        caughtCount++;
        PlaySfx(clipCaught);
        Hud?.ShowToast("CAUGHT", new Color(0.88f, 0.27f, 0.23f), 1.0f);   // #E0453A
        if (examinerTextUI != null) examinerTextUI.Show("動きを検知しました。開始位置に戻ります。");
        StartCoroutine(CaughtFlash());
        ResetPlayer();   // 時間は止めない
    }

    // Called by DarumaEnemy trigger on tag
    public void OnTagSuccess()
    {
        if (!phaseActive) return;
        phaseActive = false;

        enemy?.StopPattern();
        PlaySfx(clipTagSuccess);
        Hud?.ShowToast("TOUCH", new Color(0.94f, 0.63f, 0.19f), 1.2f);     // #F0A030

        // 得点（5 検査で共通の形）：段階 ×（100 ＋ 腕前 0〜100）。腕前は 残り時間の割合
        currentScore = Mathf.RoundToInt((100f + 100f * Mathf.Clamp01(timeRemaining / TimeLimit(currentPhase))) * currentPhase);
        OnPass();
    }

    private IEnumerator CaughtFlash()
    {
        if (ppController == null) yield break;
        ppController.SetVignetteIntensity(0.55f);
        yield return new WaitForSeconds(0.4f);
        ppController.SetVignetteIntensity(0.25f);
    }

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
