using System.Text;

/// <summary>
/// 説明書（ExamGuideUI）の本文を、全ゲーム共通の形で組む（Docs/ImprovementPlan.md §4、2026-10-19）。
///   感覚の一言 → 目的（1〜2 行）→ 操作（キーの図＋説明、1 行に 1 つ）→ 手がかり（1〜2 行）→ 検査の進み方（段階制）
/// 長い文を詰め込まず、見出しは灰色の小さな文字、キーは暗い地の上の白い文字で、ひと目で分かるようにする。
/// </summary>
public static class GuideText
{
    public const string Rule =
        "全 <b>5 段階</b>。クリアするたびに条件が厳しくなり、<b>1 回でも落とすと終了</b>。<b>段階 3</b> に届けば PASS。\n" +
        "先の段階ほど、また少ない手数で正確に決めるほど、得点は高い。";

    /// <summary>
    /// キーの図（白い文字に、うすく明るい地）。TextMeshPro の強調表示は文字の上に重なって塗られるので、
    /// 不透明な地にすると文字が隠れる。半透明の明るい地にする。
    /// </summary>
    public static string Key(string k) => $"<mark=#E8E8E42E><color=#FFFFFF><space=0.3em>{k}<space=0.3em></color></mark>";

    private static string Head(string h) => $"<size=78%><color=#9A9D9B>{h}</color></size>\n";

    /// <param name="sense">感覚の一言（検査官の言葉）</param>
    /// <param name="purpose">目的（1〜2 行）</param>
    /// <param name="controls">操作（キー, 説明）。キーは " / " で複数並べられる</param>
    /// <param name="hint">手がかり（1〜2 行。無ければ null）</param>
    public static string Build(string sense, string purpose, (string keys, string desc)[] controls, string hint, bool stageRule = true)
    {
        var sb = new StringBuilder();
        sb.Append($"<size=80%><color=#9A9D9B>{sense}</color></size>\n<size=50%> </size>\n");
        sb.Append(Head("目的")).Append(purpose).Append("\n<size=50%> </size>\n");
        sb.Append(Head("操作"));
        foreach (var (keys, desc) in controls)
        {
            var parts = keys.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) sb.Append(" ");
                sb.Append(Key(parts[i].Trim()));
            }
            sb.Append("<pos=30%>").Append(desc).Append('\n');
        }
        sb.Append(Key("H")).Append("<pos=30%>この説明を見る　　").Append(Key("Esc")).Append(" 一時停止\n<size=50%> </size>\n");
        if (!string.IsNullOrEmpty(hint)) sb.Append(Head("手がかり")).Append(hint).Append("\n<size=50%> </size>\n");
        if (stageRule) sb.Append(Head("検査の進み方")).Append(Rule);
        return sb.ToString().TrimEnd();
    }
}
