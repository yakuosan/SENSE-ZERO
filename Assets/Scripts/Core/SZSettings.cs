using UnityEngine;

/// <summary>
/// 遊ぶ人が変えられる設定（2026-11-08、Roadmap 段階 4）。PlayerPrefs に保存し、起動時に読み込む。
///   ・BGM の音量／効果音の音量：0〜10 の 11 段階。7 が今までの標準の大きさ。
///   ・マウス感度：×0.4〜×2.0（0.1 刻み）。視点（FPSController）と卓球のラケット（RacketController）に掛ける。
/// 画面は SZSettingsUI。
/// </summary>
public static class SZSettings
{
    public const int   LevelMax      = 10;
    public const int   DefaultLevel  = 7;
    public const float SensMin       = 0.4f;
    public const float SensMax       = 2.0f;

    // 標準（段階 7）のときの大きさ。2026-11-07 に測ってそろえた値
    private const float BaseBgm = 0.45f;
    private const float BaseSfx = 0.8f;

    public static int   BgmLevel    { get; private set; } = DefaultLevel;
    public static int   SfxLevel    { get; private set; } = DefaultLevel;
    public static float Sensitivity { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        BgmLevel    = Mathf.Clamp(PlayerPrefs.GetInt("set_bgm", DefaultLevel), 0, LevelMax);
        SfxLevel    = Mathf.Clamp(PlayerPrefs.GetInt("set_sfx", DefaultLevel), 0, LevelMax);
        Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("set_sens", 1f), SensMin, SensMax);
        Apply();
    }

    public static void SetBgm(int level)  { BgmLevel = Mathf.Clamp(level, 0, LevelMax); Save(); }
    public static void SetSfx(int level)  { SfxLevel = Mathf.Clamp(level, 0, LevelMax); Save(); }
    public static void SetSensitivity(float s)
    {
        Sensitivity = Mathf.Clamp(Mathf.Round(s * 10f) / 10f, SensMin, SensMax);
        Save();
    }

    private static void Save()
    {
        PlayerPrefs.SetInt("set_bgm", BgmLevel);
        PlayerPrefs.SetInt("set_sfx", SfxLevel);
        PlayerPrefs.SetFloat("set_sens", Sensitivity);
        PlayerPrefs.Save();
        Apply();
    }

    private static void Apply()
    {
        SZAudio.BgmVolume = BaseBgm * BgmLevel / DefaultLevel;
        SZAudio.SfxVolume = BaseSfx * SfxLevel / DefaultLevel;
        SZAudio.RefreshBgmVolume();
    }
}
