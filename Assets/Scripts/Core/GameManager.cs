using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// DontDestroyOnLoad singleton managing global game state, save/load, and scene transitions.
///
/// 記録は 2 種類（Docs/EndingPlan.md §5）。
///   今回の検査（周回ごとに消す）：gameResults / gameScores / gameClearedFlags / totalClearedCount
///   観測記録（周回をまたいで残す）：bestScores / logUnlocked / endingReached
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // ─── 今回の検査 ─────────────────────────────────────────────────────────
    // 0=未完了 / 1=PASS / 2=FAIL / 3=SKIP
    public int[] gameResults   = new int[5];
    public int[] gameScores    = new int[5];     // 今回のスコア（受け直したら上書き）
    public bool[] gameClearedFlags = new bool[5];
    public int totalClearedCount = 0;

    // ─── 観測記録（残す）───────────────────────────────────────────────────
    public int[]  bestScores    = new int[5];
    public bool[] logUnlocked   = new bool[5];
    public bool[] endingReached = new bool[3];   // EndingObserver / EndingAssistant / EndingSubject

    // ─── シーンをまたぐ一時的な合図（保存しない）─────────────────────────────
    [System.NonSerialized] public int  lastUnlockedLog = -1;   // 直前の検査で開いた観測ログ（ハブで知らせる）
    [System.NonSerialized] public int  retakeCount     = 0;    // 受け直しになった検査の数（ハブで知らせる）
    [System.NonSerialized] public bool observerView    = false; // 本来の結末の最後：ハブを観測ユニットの視点で映す

    public const int EndingObserver  = 0;
    public const int EndingAssistant = 1;
    public const int EndingSubject   = 2;
    public static readonly string[] EndingNames = { "観測者", "観測補助", "被験者（継続）" };

    // ─── 評価と前任者の記録（2026-11-07：5 検査で得点の形をそろえた）───────────────────────
    // どの検査も、クリアした段階ごとに「段階 ×（100 ＋ 腕前 0〜100）」を足す。腕前の中身だけが検査ごとに違う。
    //   ・段階 3 まで（PASS）：600〜1,200　・段階 4 まで：1,000〜2,000　・段階 5 まで：1,500〜3,000
    // 区切り：B ＝ PASS（600）、A ＝ 段階 4 を上手に／段階 5 に届く（1,500）、S ＝ 段階 5 まで腕前 6 割（2,400）。
    // 前任者の記録は A と S の間（段階 5 まで届き、腕前 3〜5 割）。初めての人に遊んでもらったあと、見直す。
    // 並び：{ B, A, S } の下限。
    private static readonly int[,] GradeThresholds =
    {
        { 600, 1500, 2400 },   // 0 視覚（スイカ割り）：腕前 ＝ 当てた位置 60 ＋ 残りの歩数の割合 40
        { 600, 1500, 2400 },   // 1 聴覚（ダルマ）：腕前 ＝ 残り時間の割合
        { 600, 1500, 2400 },   // 2 距離感（ゴミ箱）：腕前 ＝ 2 投目以降に入った数 × 40 ＋ 1 投目で入れたら 20
        { 600, 1500, 2400 },   // 3 時間感覚（卓球）：腕前 ＝ 残り時間の割合
        { 600, 1500, 2400 },   // 4 奥行き（クレーン）：腕前 ＝ つかめる幅の真ん中に近いほど高い
    };
    public static readonly int[] PredecessorScores = { 2100, 2000, 2200, 1900, 2100 };

    public static string Grade(int game, int score)
    {
        if (score <= 0) return "-";
        if (score >= GradeThresholds[game, 2]) return "S";
        if (score >= GradeThresholds[game, 1]) return "A";
        if (score >= GradeThresholds[game, 0]) return "B";
        return "C";
    }

    // Scene name constants
    public const string SceneTitle   = "TitleScene";
    public const string SceneHub     = "HubScene";
    public const string SceneEnding  = "EndingScene";
    public static readonly string[] GameSceneNames = {
        "Game_Suikawari",
        "Game_Daruma",
        "Game_Gomibako",
        "Game_Takkyu",
        "Game_Wanage"
    };

    // Game display names (for result report)
    public static readonly string[] GameDisplayNames = {
        "SUIKAWARI",
        "DARUMA",
        "GOMIBAKO",
        "TAKKYU",
        "CRANE"
    };
    public static readonly string[] SenseNames = { "視覚", "聴覚", "距離感", "時間感覚", "奥行き" };
    // 観測者の 5 つの技術（計測項目）。検査中は事務的な項目名として出し、意味はエンディングで分かる（EndingPlan.md §6.5）
    public static readonly string[] SkillNames = { "記憶", "予兆", "較正", "予測", "推定" };

    [Header("Fade")]
    [SerializeField] private FadeController fadeController;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        // シーンにフェードが無ければ作る（どのシーンから始めても、切り替えがフェードになるように）
        if (fadeController == null) fadeController = FadeController.CreateRuntime();
        LoadAll();
    }

    /// <summary>
    /// GameManager が存在しない状態でシーンを単体 Play した際に自動生成する。
    /// 開発中に任意のシーンから直接テストできるようにするためのフォールバック。
    /// </summary>
    public static GameManager GetOrCreate()
    {
        if (Instance != null) return Instance;

        var go = new GameObject("GameManager [Auto]");
        var gm = go.AddComponent<GameManager>();
        // ExaminerManager も同時生成
        if (ExaminerManager.Instance == null)
            go.AddComponent<ExaminerManager>();
        return gm;
    }

    // ─────────────────────────────────────────────
    // Save / Load
    // ─────────────────────────────────────────────
    public void SaveAll()
    {
        for (int i = 0; i < 5; i++)
        {
            PlayerPrefs.SetInt($"game_result_{i}", gameResults[i]);
            PlayerPrefs.SetInt($"game_score_{i}",  gameScores[i]);
            PlayerPrefs.SetInt($"best_score_{i}",  bestScores[i]);
            PlayerPrefs.SetInt($"log_unlocked_{i}", logUnlocked[i] ? 1 : 0);
        }
        for (int e = 0; e < 3; e++)
            PlayerPrefs.SetInt($"ending_reached_{e}", endingReached[e] ? 1 : 0);
        PlayerPrefs.SetInt("total_cleared", totalClearedCount);
        PlayerPrefs.Save();
    }

    public void LoadAll()
    {
        for (int i = 0; i < 5; i++)
        {
            gameResults[i]      = PlayerPrefs.GetInt($"game_result_{i}", 0);
            gameScores[i]       = PlayerPrefs.GetInt($"game_score_{i}",  0);
            gameClearedFlags[i] = (gameResults[i] != 0);
            // 以前の保存では game_score が自己ベストだったので、best_score が無ければそれを引き継ぐ
            bestScores[i]       = PlayerPrefs.GetInt($"best_score_{i}", gameScores[i]);
            logUnlocked[i]      = PlayerPrefs.GetInt($"log_unlocked_{i}", 0) == 1;
        }
        for (int e = 0; e < 3; e++)
            endingReached[e] = PlayerPrefs.GetInt($"ending_reached_{e}", 0) == 1;
        RecountCleared();
    }

    private void RecountCleared()
    {
        totalClearedCount = 0;
        for (int i = 0; i < 5; i++)
            if (gameClearedFlags[i]) totalClearedCount++;
    }

    /// <summary>新しく検査を始める：今回の結果とハブの初回フラグを消す（観測記録は残す）。</summary>
    public void StartNewRun()
    {
        for (int i = 0; i < 5; i++)
        {
            gameResults[i]      = 0;
            gameScores[i]       = 0;
            gameClearedFlags[i] = false;
        }
        totalClearedCount = 0;
        lastUnlockedLog = -1;
        retakeCount = 0;
        observerView = false;
        PlayerPrefs.SetInt("hub_visited", 0);
        PlayerPrefs.SetInt("run_finished", 0);
        SaveAll();
    }

    /// <summary>観測補助・被験者（継続）のあと：FAIL と SKIP の検査だけを未受検に戻す。戻した数を返す。</summary>
    public int ReopenFailed()
    {
        int n = 0;
        for (int i = 0; i < 5; i++)
        {
            if (gameResults[i] == 2 || gameResults[i] == 3)
            {
                gameResults[i]      = 0;
                gameScores[i]       = 0;
                gameClearedFlags[i] = false;
                n++;
            }
        }
        RecountCleared();
        retakeCount = n;
        SaveAll();
        return n;
    }

    /// <summary>観測記録を、すべて消す（タイトルの観測記録から、確認つきで呼ぶ）。</summary>
    public void ClearArchive()
    {
        for (int i = 0; i < 5; i++) { bestScores[i] = 0; logUnlocked[i] = false; }
        for (int e = 0; e < 3; e++) endingReached[e] = false;
        StartNewRun();
    }

    public void ResetAll() => ClearArchive();

    public int PassCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < 5; i++) if (gameResults[i] == 1) n++;
            return n;
        }
    }

    /// <summary>PASS の数で決まる結末（5 = 観測者、3〜4 = 観測補助、0〜2 = 被験者（継続））。</summary>
    public int EndingTier => PassCount >= 5 ? EndingObserver : PassCount >= 3 ? EndingAssistant : EndingSubject;

    public void RecordEnding(int tier)
    {
        endingReached[tier] = true;
        if (tier == EndingObserver) PlayerPrefs.SetInt("run_finished", 1);
        SaveAll();
    }

    /// <summary>本来の結末まで到達した周回か（タイトルで、次は新しく検査を始める）。</summary>
    public bool RunFinished => PlayerPrefs.GetInt("run_finished", 0) == 1;

    // ─────────────────────────────────────────────
    // Result Recording
    // ─────────────────────────────────────────────
    /// <summary>Call when a game (all 5 phases) is fully completed.</summary>
    public void RecordGameResult(int gameIndex, int result, int score)
    {
        if (gameIndex < 0 || gameIndex >= 5) return;

        gameResults[gameIndex]      = result;
        gameClearedFlags[gameIndex] = true;
        gameScores[gameIndex]       = score;

        // 自己ベストと、前任者の記録を超えたときの観測ログ
        if (score > bestScores[gameIndex]) bestScores[gameIndex] = score;
        lastUnlockedLog = -1;
        if (!logUnlocked[gameIndex] && bestScores[gameIndex] >= PredecessorScores[gameIndex])
        {
            logUnlocked[gameIndex] = true;
            lastUnlockedLog = gameIndex;
        }

        RecountCleared();
        SaveAll();
    }

    // ─────────────────────────────────────────────
    // Scene Transition
    // ─────────────────────────────────────────────
    public void TransitionTo(string sceneName)
    {
        StartCoroutine(TransitionCoroutine(sceneName));
    }

    private System.Collections.IEnumerator TransitionCoroutine(string sceneName)
    {
        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeOut());

        SceneManager.LoadScene(sceneName);

        yield return null; // wait one frame for scene load

        if (fadeController != null)
            yield return StartCoroutine(fadeController.FadeIn());
    }

    // ─────────────────────────────────────────────
    // Ending Check (called from HubController on return)
    // ─────────────────────────────────────────────
    public bool CheckEndingCondition()
    {
        return totalClearedCount >= 5;
    }
}
