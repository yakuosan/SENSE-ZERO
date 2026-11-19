using UnityEngine;

/// <summary>
/// 5 つの検査の共通の進行。**段階制**（Docs/ImprovementPlan.md §1、2026-10-19）。
///   ・段階をクリアするたびに、次の段階へ自動で進む（結果の画面は出さず、短い表示だけ）。段階は全 5 段階。
///   ・段階を 1 回でも落としたら、検査は終了（2026-10-27：1 プレイを短くするため。前は「ミス 3 回で終了・上限なし」）。
///   ・段階 3 に届いたら PASS（段階 1・2 をクリアした時点で確定）。届かずに終われば FAIL。段階 5 をクリアしたら完了。
///   ・スコアは、クリアした段階ごとに、ゲームが currentScore に入れた得点を足していく。
/// 各ゲームは、段階ごとの条件を OnPhaseStart(段階) で用意し、クリアしたら OnPass()、落としたら OnFail() を呼ぶ。
/// 段階ごとの表は Idx(段階) で引く（段階 5 より先は段階 5 の値）。段階 5 を超えた分は Over(段階) で厳しくする。
/// ※ 変数名の currentPhase / OnPhaseStart は、各ゲームのコードとの互換のため残している（中身は「段階」）。
/// </summary>
public abstract class BaseGameController : MonoBehaviour
{
    // ─── Identifiers ───────────────────────────────────────────────────────
    [Header("Game Info")]
    public int gameIndex;          // 0〜4 matching GameManager arrays
    public string gameName;        // Display name (e.g. "SUIKAWARI")

    // ─── 段階 ───────────────────────────────────────────────────────────────
    protected int currentPhase  = 1;   // 今の段階（1〜5）
    protected int currentScore  = 0;   // この段階の得点（ゲームがクリア時に入れる）
    protected int prevPhaseScore = 0;  // 互換のため（前の段階の得点）

    public const int MaxMisses = 1;    // ミスがこの回数たまったら終了（1 回で終了）
    public const int PassStage = 3;    // この段階に届いたら PASS
    public const int MaxStages = 5;    // 段階の上限。段階 5 をクリアしたら検査は完了
    protected const int TableStages = 5;   // 段階ごとの表の長さ
    protected const int MaxPhases = TableStages;   // 互換のため

    protected int misses        = 0;
    protected int totalScore    = 0;
    protected int stagesCleared = 0;
    private bool  finished;

    /// <summary>段階ごとの表を引く位置（段階 5 より先は、段階 5 の値）。</summary>
    protected static int Idx(int stage) => Mathf.Clamp(stage, 1, TableStages) - 1;
    /// <summary>段階 5 を超えた数（段階 6 なら 1）。これに応じて条件を厳しくする。</summary>
    protected static int Over(int stage) => Mathf.Max(0, stage - TableStages);

    // ─── UI Reference ────────────────────────────────────────────────────────
    [Header("UI")]
    [SerializeField] protected ResultReportUI resultReportUI;
    [SerializeField] protected HUDController  hudController;
    [SerializeField] protected ExaminerTextUI examinerTextUI;  // 検査官のテキスト（任意）

    // ─── Lifecycle ───────────────────────────────────────────────────────────
    protected virtual void Start()
    {
        // 単体 Play でも GameManager / ExaminerManager が存在するよう保証する
        GameManager.GetOrCreate();

        // UI の参照が未設定なら、シーン内から探す（Prefab 化した部屋をそのまま置けるようにするため）
        if (resultReportUI == null) resultReportUI = FindObjectOfType<ResultReportUI>(true);
        if (hudController  == null) hudController  = FindObjectOfType<HUDController>(true);
        if (examinerTextUI == null) examinerTextUI = FindObjectOfType<ExaminerTextUI>(true);
        StartPhase(1);
    }

    // ─── 段階の進行 ─────────────────────────────────────────────────────────
    public void StartPhase(int stage)
    {
        currentPhase   = stage;
        prevPhaseScore = currentScore;
        currentScore   = 0;
        if (hudController != null)
            hudController.UpdateStage(currentPhase, MaxStages);
        OnPhaseStart(stage);
    }

    /// <summary>段階の条件を用意する（物の配置、時間、投数など）。同じ段階のやり直しでも呼ばれる。</summary>
    protected abstract void OnPhaseStart(int stage);

    // ─── クリア / ミス ──────────────────────────────────────────────────────
    /// <summary>今の段階をクリアした。得点を足し、少し間をおいて次の段階へ。</summary>
    public void OnPass()
    {
        if (finished) return;
        totalScore   += Mathf.Max(0, currentScore);
        stagesCleared = currentPhase;
        SZAudio.Play(SZAudio.Sfx.StageClear);

        // 段階 5 をクリアしたら、検査は完了
        if (currentPhase >= MaxStages)
        {
            hudController?.ShowToast("ALL STAGES CLEAR", new Color32(0xE8, 0xE8, 0xE4, 0xFF), 1.4f);
            finished = true;
            Invoke(nameof(EndExam), 1.6f);
            return;
        }
        hudController?.ShowToast($"STAGE {currentPhase:00}  CLEAR", new Color32(0xE8, 0xE8, 0xE4, 0xFF), 1.1f);

        // 段階 2 をクリアした時点で PASS が確定する（段階 3 に届く）
        if (currentPhase + 1 == PassStage && examinerTextUI != null)
            examinerTextUI.Show(ExaminerManager.Instance != null
                ? ExaminerManager.Instance.GetPassReachedComment()
                : "基準に到達しました。検査を継続します。");

        Invoke(nameof(NextStage), 1.4f);
    }

    /// <summary>今の段階を落とした。ミスが上限（1 回）に達したら検査は終了。</summary>
    public void OnFail()
    {
        if (finished) return;
        misses++;
        SZAudio.Play(SZAudio.Sfx.Miss);
        if (misses >= MaxMisses)
        {
            hudController?.ShowToast("EXAM END", new Color32(0xB8, 0xBA, 0xB8, 0xFF), 1.4f);
            finished = true;
            Invoke(nameof(EndExam), 1.6f);
            return;
        }
        hudController?.ShowToast($"MISS  {misses} / {MaxMisses}", new Color32(0xB8, 0xBA, 0xB8, 0xFF), 1.1f);
        string comment = ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetPhaseFailComment(misses)
            : "再検査を開始します。";
        ShowRetryMessage(comment);   // 内部で RestartPhase を遅延呼び出し
    }

    private void NextStage() => StartPhase(currentPhase + 1);

    private void RestartPhase()
    {
        currentScore = 0;
        hudController?.UpdateStage(currentPhase, MaxStages);
        OnPhaseStart(currentPhase);
    }

    protected virtual void ShowRetryMessage(string comment)
    {
        if (examinerTextUI != null) examinerTextUI.Show(comment);
        Invoke(nameof(RestartPhase), 1.6f);
    }

    // ─── 検査の終了 ─────────────────────────────────────────────────────────
    private void EndExam()
    {
        bool passed   = stagesCleared + 1 >= PassStage;    // 段階 3 に届いた
        int  reached  = Mathf.Min(stagesCleared + 1, MaxStages);   // 到達した段階（落とした段階。全部クリアなら 5）
        int  resultFlag = passed ? 1 : 2;                   // PASS / FAIL

        var gm = GameManager.GetOrCreate();
        int best = Mathf.Max(totalScore, gm.bestScores[gameIndex]);
        int pred = GameManager.PredecessorScores[gameIndex];
        string comment = ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetGameClearComment(gameIndex, gm.totalClearedCount)
            : "検査が完了しました。";
        SZAudio.Play(SZAudio.Sfx.ExamEnd);

        if (resultReportUI != null)
        {
            resultReportUI.ShowExamResult(
                gameName:  gameName,
                reached:   reached,
                passed:    passed,
                score:     totalScore,
                grade:     GameManager.Grade(gameIndex, totalScore),
                best:      best,
                predecessor: pred,
                beatPredecessor: totalScore >= pred && !gm.logUnlocked[gameIndex],
                comment:   comment,
                onContinue: () => FinishGame(resultFlag, totalScore),
                skill:     GameManager.SkillNames[gameIndex]);
        }
        else
        {
            FinishGame(resultFlag, totalScore);
        }
    }

    private void FinishGame(int resultFlag, int score)
    {
        var gm = GameManager.GetOrCreate();
        gm.RecordGameResult(gameIndex, resultFlag, score);
        gm.TransitionTo(GameManager.SceneHub);
    }
}
