using UnityEngine;

/// <summary>
/// Provides all examiner dialogue strings.
/// Personality gradually deviates as games are cleared (tracked by GameManager).
/// </summary>
public class ExaminerManager : MonoBehaviour
{
    // 被験者の記号は ∅（U+2205）。2026-10-19 まで使っていた BIZ UDGothic には無く Ø で代用していたが、
    // フォントを Noto Sans JP に入れ替えたので、∅ に戻した。
    public static ExaminerManager Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ─── Phase Comments ───────────────────────────────────────────────────────
    public string GetPhasePassComment(int gameIndex, bool isBetterThanPrev)
    {
        if (isBetterThanPrev)
            return "前回比で効率が向上しています。";
        else
            return "前回比で数値が低下しています。記録します。";
    }

    // First pass (no previous phase)
    public string GetFirstPhasePassComment()
    {
        return "検査通過。次のフェーズに移行します。";
    }

    public string GetPhaseFailComment(int misses)
    {
        return misses switch
        {
            1 => "誤差を記録しました。同じ条件で再検査します。",
            2 => "再検査します。残りの許容回数は 1 回です。",
            _ => "再検査を開始します。",
        };
    }

    /// <summary>段階 2 をクリアし、PASS の基準（段階 3）に到達したとき。</summary>
    public string GetPassReachedComment()
    {
        return "基準に到達しました。検査を継続します。";
    }

    public string GetForcedSkipComment()
    {
        return "規定回数を超過しました。次のフェーズに移行します。";
    }

    // ─── Game-Specific Clear Comments ────────────────────────────────────────
    // Deviation increases with each game cleared, reflecting the examiner's
    // subtle loss of clinical detachment.
    public string GetGameClearComment(int gameIndex)
    {
        return gameIndex switch
        {
            0 => "視覚代替の学習速度が記録されました。予想より速い。",           // Suikawari  – low deviation
            1 => "聴覚不在時の視覚補完能力、十分なデータが取れました。",         // Daruma     – low
            2 => "空間認識の代替手段として焦点調整を活用している。記録します。", // Gomibako   – medium
            3 => "時間認識の歪み、適応が…興味深いですね。",                     // Takkyu     – medium ("…" and "ですね" signal emotion)
            4 => "立体空間の脳内補完が確認されました。",                         // Wanage     – high (long silence implied)
            _ => "検査が完了しました。"
        };
    }

    // ─── Hub / Intro Comments ─────────────────────────────────────────────────
    public string GetHubIntroComment()
    {
        return "検査を開始します。各検査室に順次入室してください。";
    }

    public string GetGameIntroComment(int gameIndex)
    {
        return gameIndex switch
        {
            0 => "視覚センサーを無効化します。歩行によりソナーが起動します。",
            1 => "聴覚センサーを無効化します。視覚的手がかりのみで判断してください。",
            2 => "空間認識センサーを無効化します。焦点距離を手動で調整してください。",
            3 => "時間認識センサーを無効化します。コマ更新に適応してください。",
            4 => "空間認識センサーを無効化します。真上視点から高さを推定してください。",
            _ => "検査を開始します。"
        } + (gameIndex >= 0 && gameIndex < 5 ? $"\n計測項目：{GameManager.SkillNames[gameIndex]}。" : "");
    }

    // ─── Title / Ending ───────────────────────────────────────────────────────
    public string GetTitleWelcomeComment()
    {
        return "ようこそ。あなたが被験者 ∅ です。";
    }

    public string GetEndingFinalComment()
    {
        return "…お疲れ様でした。";
    }

    public string GetEndingFinalText()
    {
        return "被験者ID：∅　　種別：観測者";
    }

    // ─── Ending（Docs/EndingPlan.md §3）──────────────────────────────────────
    /// <summary>観測室に入ったときの一言。</summary>
    public string GetObservationRoomComment()
    {
        return "あなたの記録は、卓の上にあります。席に着いてください。";
    }

    /// <summary>感覚を返すときの一言（本来の結末で、ランプが 1 つずつ灯るたびに）。</summary>
    public string GetSenseReturnComment(int gameIndex)
    {
        return $"{GameManager.SenseNames[gameIndex]}を、返却します。　計測項目：{GameManager.SkillNames[gameIndex]}。";
    }

    /// <summary>5 つのランプが灯り終えたときの一言。項目名が、観測者の技術だったと明かす。</summary>
    public string GetSkillsRevealComment()
    {
        return string.Join("、", GameManager.SkillNames) + "。\n……それが、観測者の目です。";
    }

    /// <summary>結末ごとの最後の文字（2 行目まで）。</summary>
    public string GetEndingCard(int tier)
    {
        return tier switch
        {
            GameManager.EndingObserver  => "被験者ID：∅\n種別：観測者",
            GameManager.EndingAssistant => "被験者ID：∅\n種別：観測補助",
            _                           => "被験者ID：∅\n種別：被験者",
        };
    }

    public string GetEndingCardSub(int tier)
    {
        return tier switch
        {
            GameManager.EndingObserver  => "次の被験者を待機しています",
            GameManager.EndingAssistant => "適性：不完全。再検査を推奨します",
            _                           => "再検査を開始します",
        };
    }

    /// <summary>座れない席に着こうとしたとき。</summary>
    public string GetSeatRefusedComment(int tier, bool centerSeat)
    {
        if (tier == GameManager.EndingObserver) return "あなたの席は、中央です。";
        if (tier == GameManager.EndingAssistant && centerSeat) return "適性：不足。その席は、まだあなたのものではありません。";
        return "適性：不足。";
    }

    /// <summary>ハブに戻ったときの一言（受け直し・観測ログ）。</summary>
    public string GetRetakeComment(int count)
    {
        return $"再検査を開始します。対象は {count} 件です。";
    }

    /// <summary>
    /// 検査の終わりの一言。受けた順（この周回で何件目か）が後になるほど、検査官が同じ検査を受けたことがにじむ。
    /// 1 件目は事務的なまま（ThemeRework.md §4-4）。
    /// </summary>
    public string GetGameClearComment(int gameIndex, int examsDoneBefore)
    {
        string baseLine = GetGameClearComment(gameIndex);
        if (examsDoneBefore <= 0 || gameIndex < 0 || gameIndex > 4) return baseLine;
        string[] leak =
        {
            "……私も、あの暗闇で部屋を覚えました。",
            "……私も、同じ部屋で止まりました。",
            "……私の誤差も、こうして記録されていました。",
            "……遅れて見える球は、今も見えています。",
            "……影から高さを測るのは、今の私の仕事です。",
        };
        return examsDoneBefore >= 2 ? $"{baseLine}\n{leak[gameIndex]}" : $"{baseLine}\n{leak[gameIndex].Substring(0, leak[gameIndex].IndexOf('、') + 1)}……いえ。";
    }

    public string GetLogUnlockedComment(int gameIndex)
    {
        return $"前任者の記録を更新しました。観測ログ 0{gameIndex + 1} を開示します。";
    }

    // ─── 前任の観測者の観測ログ（前任者の記録を超えると開く。5 件目で正体が分かる）──────────
    // 文面は EndingPlan.md §4 のたたき台。口調は事務的な調子から、少しずつ崩れていく。
    private static readonly string[] Logs =
    {
        "被験者 ∅-1。計測項目：記憶。\n光った 2 秒で、部屋を覚えた。\n覚えたものだけが、暗闇の中に残った。",
        "被験者 ∅-1。計測項目：予兆。\n無音の中で、肩が動く前に止まれるようになった。\n振り返る者の癖は、もう覚えた。",
        "被験者 ∅-1。計測項目：較正。\n外れた距離を、毎回書き留めた。\n私の誤差は、私にしか直せない。",
        "被験者 ∅-1。計測項目：予測。\n遅れて見える球の、今を当てる。\n……私は、いつから遅れているのだろう。",
        "観測者 ∅-1。種別の変更を受理。\n影から、あなたの背の高さを測った。\nあなたの記録が、私の記録を超えた。",
    };

    public string GetObservationLog(int gameIndex) => Logs[gameIndex];
}
