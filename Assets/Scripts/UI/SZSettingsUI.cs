using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 設定とクレジットの画面（2026-11-08、Roadmap 段階 4）。タイトルと一時停止メニューから開く。
/// シーンに置かず、開くときにコードで組み立てる（全シーンの UI を作り直さずに足せるように）。
///   設定：BGM の音量・効果音の音量・マウス感度（SZSettings に保存）
///   クレジット：制作・使った道具・フォントの著作権表示と SIL Open Font License の全文
/// 操作：↑↓ 選ぶ、←→ 変える、Enter 決める、Esc 閉じる。マウスでも押せる。
/// </summary>
public class SZSettingsUI : MonoBehaviour
{
    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;
    /// <summary>Esc で閉じたフレーム。同じ Esc で一時停止メニューなどが反応しないように使う。</summary>
    public static int LastClosedFrame { get; private set; } = -1;
    private static float lastClosedTime = -10f;
    /// <summary>閉じた直後（0.2 秒）。閉じたキーが続けて届いても、呼び出し元が反応しないように使う。</summary>
    public static bool JustClosed => Time.unscaledTime - lastClosedTime < 0.2f;

    private static SZSettingsUI instance;

    private static readonly Color White = new Color32(0xE8, 0xE8, 0xE4, 0xFF);
    private static readonly Color Grey  = new Color32(0x9A, 0x9D, 0x9B, 0xFF);
    private static readonly Color Dim   = new Color32(0x5D, 0x60, 0x5E, 0xFF);
    private static readonly Color Panel = new Color32(0x1A, 0x1C, 0x1F, 0xFF);
    private static readonly Color Line  = new Color32(0x3A, 0x3C, 0x3E, 0xFF);

    private const string Credits =
        "<size=130%>SENSE / 0</size>\n\n" +
        "<color=#9A9D9B>企画・ゲームデザイン・プログラム・アート・サウンド</color>\n" +
        "やくお\n\n" +
        "<color=#9A9D9B>制作に使ったもの</color>\n" +
        "Unity（ゲームエンジン）\n" +
        "Blender（3D モデル）\n" +
        "Claude / Anthropic（プログラム、3D モデルと音を作るスクリプトなどの制作補助）\n\n" +
        "<color=#9A9D9B>フォント</color>\n" +
        "Noto Sans JP\nCopyright 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source'.\n\n" +
        "IBM Plex Mono\nCopyright © 2017 IBM Corp. with Reserved Font Name \"Plex\".\n\n" +
        "これらのフォントは SIL Open Font License, Version 1.1 のもとで使用しています。\n" +
        "以下にライセンスの全文を掲載します。\n\n";

    private enum Row { Bgm, Sfx, Sens, Credits, Close }
    private static readonly Row[] Rows = { Row.Bgm, Row.Sfx, Row.Sens, Row.Credits, Row.Close };

    private TMP_FontAsset font;
    private GameObject settingsPage, creditsPage;
    private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] values = new TextMeshProUGUI[5];
    private TextMeshProUGUI hint;
    private RectTransform creditsContent, creditsViewport;
    private TextMeshProUGUI creditsText;
    private int selected;
    private bool showingCredits;
    private Action onClosed;
    private float inputReadyAt;   // 開いた・切り替えた直後は、同じキーが続けて届いても反応しない（WebGL で Enter が 2 回届くことがある）
    private CursorLockMode prevLock;
    private bool prevVisible;

    // ─── 開く ───────────────────────────────────────────────────────────────
    /// <param name="fontSource">文字の書体を借りる TMP の文字（無ければシーンから探す）</param>
    public static void Open(TMP_Text fontSource = null, Action closed = null)
    {
        if (instance == null)
        {
            var go = new GameObject("SZSettingsUI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SZSettingsUI>();
            var f = fontSource != null ? fontSource.font : null;
            if (f == null) { var any = FindObjectOfType<TMP_Text>(true); if (any != null) f = any.font; }
            instance.font = f != null ? f : TMP_Settings.defaultFontAsset;
            instance.Build();
        }
        instance.onClosed = closed;
        instance.prevLock = Cursor.lockState;
        instance.prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        instance.gameObject.SetActive(true);
        instance.ShowCredits(false);
        instance.Select(0, false);
        instance.Refresh();
    }

    private void Close()
    {
        SZAudio.Play(SZAudio.Sfx.UiBack);
        LastClosedFrame = Time.frameCount;
        lastClosedTime = Time.unscaledTime;
        gameObject.SetActive(false);
        Cursor.lockState = prevLock;
        Cursor.visible = prevVisible;
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    // ─── 操作 ───────────────────────────────────────────────────────────────
    void Update()
    {
        if (Time.unscaledTime < inputReadyAt) return;
        if (showingCredits)
        {
            float wheel = Input.mouseScrollDelta.y;
            float step = 0f;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) step += 900f * Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) step -= 900f * Time.unscaledDeltaTime;
            if (wheel != 0f) step -= wheel * 60f;
            if (step != 0f) Scroll(step);
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Return))
            {
                SZAudio.Play(SZAudio.Sfx.UiBack);
                ShowCredits(false);
                if (Input.GetKeyDown(KeyCode.Escape)) LastClosedFrame = Time.frameCount;
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Select(selected - 1, true);
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Select(selected + 1, true);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Change(Rows[selected], -1);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Change(Rows[selected], +1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Choose(Rows[selected]);
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) Close();
    }

    private void Select(int i, bool sound)
    {
        int before = selected;
        selected = (i + Rows.Length) % Rows.Length;
        if (sound && before != selected) SZAudio.Play(SZAudio.Sfx.UiMove);
        Refresh();
    }

    private void Change(Row r, int dir)
    {
        switch (r)
        {
            case Row.Bgm:  SZSettings.SetBgm(SZSettings.BgmLevel + dir); break;
            case Row.Sfx:  SZSettings.SetSfx(SZSettings.SfxLevel + dir); break;
            case Row.Sens: SZSettings.SetSensitivity(SZSettings.Sensitivity + 0.1f * dir); break;
            default: return;
        }
        SZAudio.Play(SZAudio.Sfx.UiMove);   // 効果音の大きさを変えたとき、その大きさで鳴る
        Refresh();
    }

    private void Choose(Row r)
    {
        if (r == Row.Credits) { SZAudio.Play(SZAudio.Sfx.UiSelect); ShowCredits(true); }
        else if (r == Row.Close) Close();
    }

    private void ShowCredits(bool on)
    {
        showingCredits = on;
        inputReadyAt = Time.unscaledTime + 0.2f;
        settingsPage.SetActive(!on);
        creditsPage.SetActive(on);
        hint.text = on ? "↑↓ / ホイール　読み進める　　　Esc　戻る"
                       : "↑↓　選ぶ　　←→　変える　　Enter　決める　　Esc　閉じる";
        if (on) { creditsContent.anchoredPosition = Vector2.zero; creditsText.ForceMeshUpdate(); }
    }

    private void Scroll(float dy)
    {
        float max = Mathf.Max(0f, creditsText.preferredHeight - creditsViewport.rect.height + 40f);
        var p = creditsContent.anchoredPosition;
        p.y = Mathf.Clamp(p.y + dy, 0f, max);
        creditsContent.anchoredPosition = p;
    }

    private void Refresh()
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            bool on = i == selected;
            labels[i].color = on ? White : Grey;
            labels[i].text = (on ? "＞　" : "　　") + RowName(Rows[i]);
            if (values[i] != null) { values[i].text = RowValue(Rows[i]); values[i].color = on ? White : Grey; }
        }
    }

    private static string RowName(Row r) => r switch
    {
        Row.Bgm     => "BGM の音量",
        Row.Sfx     => "効果音の音量",
        Row.Sens    => "マウス感度",
        Row.Credits => "クレジット・ライセンス",
        _           => "閉じる",
    };

    private static string RowValue(Row r) => r switch
    {
        Row.Bgm  => Bar(SZSettings.BgmLevel),
        Row.Sfx  => Bar(SZSettings.SfxLevel),
        Row.Sens => $"×{SZSettings.Sensitivity:0.0}",
        _        => "",
    };

    private static string Bar(int level)
    {
        var s = new System.Text.StringBuilder("<cspace=-0.12em>");
        for (int i = 1; i <= SZSettings.LevelMax; i++) s.Append(i <= level ? "■" : "<color=#3A3C3E>■</color>");
        return s.Append($"</cspace>　{level,2}").ToString();
    }

    // ─── 組み立て ───────────────────────────────────────────────────────────
    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var shade = Rect("Shade", transform, Vector2.zero, Vector2.zero, true);
        shade.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.78f);

        var card = Rect("Card", transform, Vector2.zero, new Vector2(1080, 760));
        card.gameObject.AddComponent<Image>().color = Panel;
        var top = Rect("Top", card, new Vector2(0, 379), new Vector2(1080, 2));
        top.gameObject.AddComponent<Image>().color = White;

        hint = Text("Hint", card, new Vector2(0, -330), new Vector2(980, 40), 22, Dim, TextAlignmentOptions.Center, "");
        var foot = Rect("FootRule", card, new Vector2(0, -290), new Vector2(980, 1));
        foot.gameObject.AddComponent<Image>().color = Line;

        // 設定
        settingsPage = Rect("Settings", card, Vector2.zero, new Vector2(1080, 760)).gameObject;
        Text("Title", settingsPage.transform, new Vector2(0, 300), new Vector2(980, 60), 40, White, TextAlignmentOptions.Center, "設定");
        for (int i = 0; i < Rows.Length; i++)
        {
            int k = i;
            Row r = Rows[i];
            float y = 170f - i * 96f + (i >= 3 ? -24f : 0f);
            var row = Rect("Row" + i, settingsPage.transform, new Vector2(0, y), new Vector2(960, 76));
            var img = row.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors; c.normalColor = new Color(1, 1, 1, 0f); c.highlightedColor = new Color(1, 1, 1, 0.03f);
            c.selectedColor = new Color(1, 1, 1, 0f); c.pressedColor = new Color(1, 1, 1, 0.1f); b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { Select(k, true); Choose(r); });
            labels[i] = Text("Label", row, new Vector2(-230, 0), new Vector2(500, 76), 32, Grey, TextAlignmentOptions.MidlineLeft, "");
            if (r == Row.Bgm || r == Row.Sfx || r == Row.Sens)
            {
                values[i] = Text("Value", row, new Vector2(250, 0), new Vector2(340, 76), 28, Grey, TextAlignmentOptions.Center, "");
                values[i].enableWordWrapping = false;
                SmallButton(row, new Vector2(40, 0), "◀", () => { Select(k, false); Change(r, -1); });
                SmallButton(row, new Vector2(460, 0), "▶", () => { Select(k, false); Change(r, +1); });
            }
        }

        // クレジット
        creditsPage = Rect("Credits", card, Vector2.zero, new Vector2(1080, 760)).gameObject;
        Text("Title", creditsPage.transform, new Vector2(0, 300), new Vector2(980, 60), 40, White, TextAlignmentOptions.Center, "クレジット・ライセンス");
        creditsViewport = Rect("Viewport", creditsPage.transform, new Vector2(0, -25), new Vector2(940, 490));
        creditsViewport.gameObject.AddComponent<RectMask2D>();
        creditsContent = Rect("Content", creditsViewport, Vector2.zero, Vector2.zero);
        creditsContent.anchorMin = new Vector2(0, 1); creditsContent.anchorMax = new Vector2(1, 1);
        creditsContent.pivot = new Vector2(0.5f, 1); creditsContent.sizeDelta = new Vector2(0, 490); creditsContent.anchoredPosition = Vector2.zero;
        var license = Resources.Load<TextAsset>("Licenses/OFL");
        creditsText = Text("Text", creditsContent, Vector2.zero, Vector2.zero, 24, White, TextAlignmentOptions.TopLeft,
            Credits + "<size=85%><color=#9A9D9B><noparse>" + (license != null ? license.text : "") + "</noparse></color></size>");
        var ct = creditsText.rectTransform;
        ct.anchorMin = new Vector2(0, 1); ct.anchorMax = new Vector2(1, 1); ct.pivot = new Vector2(0.5f, 1);
        ct.sizeDelta = new Vector2(0, 8000); ct.anchoredPosition = Vector2.zero;
        creditsText.enableWordWrapping = true;
        creditsText.overflowMode = TextOverflowModes.Overflow;
        creditsText.lineSpacing = 8f;
        SmallButton(creditsPage.transform, new Vector2(470, 300), "×", () => { SZAudio.Play(SZAudio.Sfx.UiBack); ShowCredits(false); });
    }

    private Button SmallButton(Transform parent, Vector2 pos, string label, Action onClick)
    {
        var rt = Rect("Btn" + label, parent, pos, new Vector2(56, 56));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var c = b.colors; c.normalColor = new Color(1, 1, 1, 0.06f); c.highlightedColor = new Color(1, 1, 1, 0.16f);
        c.selectedColor = new Color(1, 1, 1, 0.06f); c.pressedColor = new Color(1, 1, 1, 0.3f); b.colors = c;
        b.onClick.AddListener(() => onClick());
        Text("Label", rt, Vector2.zero, Vector2.zero, 24, White, TextAlignmentOptions.Center, label, true);
        return b;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size, bool stretch = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        if (stretch) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero; }
        else { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = size; }
        rt.anchoredPosition = pos;
        return rt;
    }

    private TextMeshProUGUI Text(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color,
                                 TextAlignmentOptions align, string text, bool stretch = false)
    {
        var rt = Rect(name, parent, pos, size, stretch || size == Vector2.zero);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.raycastTarget = false;
        return t;
    }
}
