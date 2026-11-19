using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 音の一括の管理（Docs/ImprovementPlan.md §5）。シーンをまたいで残り、BGM をつなぐ。
///   効果音：SZAudio.Play(SZAudio.Sfx.StageClear)
///   BGM   ：シーンが読み込まれるたびに、シーン名から自動で選ぶ（SceneBgm）。聴覚の検査（ダルマ）は無音。
/// 音のファイルは Resources/Audio/Sfx/&lt;名前&gt;.wav と Resources/Audio/Bgm/&lt;名前&gt;.wav（Tools/Audio/synth.py が合成して書き出す）。
/// ファイルが無い音は、鳴らさずに何もしない（作りかけでも止まらないように）。
/// </summary>
public class SZAudio : MonoBehaviour
{
    public enum Sfx
    {
        UiMove, UiSelect, UiBack,
        StageClear, Miss, ExamEnd, PassReached,
        DoorOpen, Enter, Examiner,
        Throw, BinIn, RingIn, RingMiss, Swing, Hit, Sonar, Step, PaddleHit, Bounce, Caught,
        LampOn, FinalDoor,
    }

    public static float SfxVolume = 0.8f;
    public static float BgmVolume = 0.45f;

    private static SZAudio instance;
    private readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    private AudioSource bgmA, bgmB, sfx;
    private string currentBgm;

    // シーン名 → BGM の名前（無いシーンは無音）
    private static readonly Dictionary<string, string> SceneBgm = new Dictionary<string, string>
    {
        { "TitleScene",     "Title" },
        { "HubScene",       "Hub" },
        { "Game_Suikawari", "Suikawari" },
        { "Game_Daruma",    "" },            // 聴覚を奪う検査：BGM も効果音も鳴らさない
        { "Game_Gomibako",  "Gomibako" },
        { "Game_Takkyu",    "Takkyu" },
        { "Game_Wanage",    "Wanage" },
        { "EndingScene",    "Ending" },
    };

    private static bool Muted => SceneManager.GetActiveScene().name == "Game_Daruma";

    private static SZAudio Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("SZAudio [Auto]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SZAudio>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var a = Instance;
        a.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        bgmA = gameObject.AddComponent<AudioSource>();
        bgmB = gameObject.AddComponent<AudioSource>();
        foreach (var b in new[] { bgmA, bgmB }) { b.loop = true; b.playOnAwake = false; b.volume = 0f; b.spatialBlend = 0f; }
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneBgm.TryGetValue(scene.name, out var name);
        PlayBgm(name ?? "");
    }

    // ─── 効果音 ─────────────────────────────────────────────────────────────
    public static void Play(Sfx s, float volume = 1f)
    {
        if (Muted) return;
        var a = Instance;
        var clip = a.Load("Sfx", s.ToString());
        if (clip != null) a.sfx.PlayOneShot(clip, volume * SfxVolume);
    }

    private bool fading;

    /// <summary>設定で BGM の音量を変えたとき、鳴っている BGM にすぐ反映する（切り替えの途中は、終わりに反映される）。</summary>
    public static void RefreshBgmVolume()
    {
        if (instance == null || instance.fading) return;
        foreach (var b in new[] { instance.bgmA, instance.bgmB })
            if (b != null && b.isPlaying) b.volume = BgmVolume;
    }

    // ─── BGM（1.5 秒で切り替える）────────────────────────────────────────────
    public static void PlayBgm(string name)
    {
        var a = Instance;
        if (a.currentBgm == name) return;
        a.currentBgm = name;
        a.StopAllCoroutines();
        a.StartCoroutine(a.CrossFade(string.IsNullOrEmpty(name) ? null : a.Load("Bgm", name)));
    }

    private IEnumerator CrossFade(AudioClip next)
    {
        var from = bgmA.isPlaying ? bgmA : bgmB;
        var to = from == bgmA ? bgmB : bgmA;
        float v0 = from.volume;
        fading = true;
        if (next != null) { to.clip = next; to.volume = 0f; to.Play(); }
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            float k = t / 1.5f;
            from.volume = Mathf.Lerp(v0, 0f, k);
            if (next != null) to.volume = Mathf.Lerp(0f, BgmVolume, k);
            yield return null;
        }
        from.Stop();
        from.volume = 0f;
        if (next != null) to.volume = BgmVolume;
        fading = false;
    }

    private AudioClip Load(string kind, string name)
    {
        string key = kind + "/" + name;
        if (cache.TryGetValue(key, out var c)) return c;
        c = Resources.Load<AudioClip>("Audio/" + key);
        cache[key] = c;
        return c;
    }
}
