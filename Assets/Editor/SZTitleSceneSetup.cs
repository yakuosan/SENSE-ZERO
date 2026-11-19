using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// TitleScene の UI を組み立てる（何度実行しても同じ状態になる）。Docs/EndingPlan.md §5。
    ///   タイトル（SENSE / 0、施設名、5 つの点）、PRESS ANY KEY、メニュー（最大 3 項目）、検査官のテキスト、
    ///   観測記録の画面（記録の表・観測ログ・到達した結末・記録をすべて消す）と確認の画面。TitleController に割り当てる。
    /// 3D のものは置かない（無彩色の静かな画面。色は本来の結末のあと、5 つの点にだけ戻る）。
    /// </summary>
    public static class SZTitleSceneSetup
    {
        const string ScenePath = "Assets/Scenes/TitleScene.unity";

        [MenuItem("SenseZero/Scenes/Setup TitleScene")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;
            RemoveRoots("Directional Light");

            var cam = Object.FindObjectsOfType<Camera>(true).FirstOrDefault();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Black;
            }
            RenderSettings.skybox = null;

            var ctrl = Object.FindObjectOfType<TitleController>(true);
            if (ctrl == null) ctrl = new GameObject("TitleManager").AddComponent<TitleController>();

            var root = EnsureCanvas();
            root.name = "GameCanvas";
            var so = new SerializedObject(ctrl);

            // ─── タイトル ───────────────────────────────────────────────────
            var tg = Rect("Title", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            var titleGroup = tg.gameObject.AddComponent<CanvasGroup>();
            Text("Logo", tg, Anchor.Center, new Vector2(0, 170), new Vector2(1400, 180), 150, TextAlignmentOptions.Center, White, "SENSE / 0");
            Img("Rule", tg, Anchor.Center, new Vector2(0, 75), new Vector2(560, 2), Dark);
            Text("Facility", tg, Anchor.Center, new Vector2(0, 40), new Vector2(1400, 40), 26, TextAlignmentOptions.Center, LightGrey,
                 "感覚検査施設　SENSORY EXAMINATION FACILITY");
            var dots = new Image[5];
            for (int i = 0; i < 5; i++)
                dots[i] = Img($"Dot_{i}", tg, Anchor.Center, new Vector2(-60 + 30 * i, -10), new Vector2(10, 10), Dark);
            Text("Version", tg, Anchor.BottomRight, new Vector2(-40, 30), new Vector2(400, 30), 20, TextAlignmentOptions.Right,
                 Hex("#6E7072"), "SZ-001");
            var press = Text("PressAnyKey", root, Anchor.Center, new Vector2(0, -230), new Vector2(900, 50), 30, TextAlignmentOptions.Center,
                             LightGrey, "PRESS ANY KEY");
            var exam = Text("ExaminerText", root, Anchor.Center, new Vector2(0, -230), new Vector2(1400, 60), 34, TextAlignmentOptions.Center,
                            LightGrey, "");

            // ─── メニュー ───────────────────────────────────────────────────
            var mg = Rect("Menu", root, Anchor.Center, new Vector2(0, -260), new Vector2(600, 300));
            var menuGroup = mg.gameObject.AddComponent<CanvasGroup>();
            var buttons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                var b = Button($"Item_{i}", mg, new Vector2(0, 70 - 70 * i), "", White);
                b.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);   // 見えないが、クリックとマウスの重なりは受ける
                ((RectTransform)b.transform).sizeDelta = new Vector2(560, 60);
                var label = b.GetComponentInChildren<TextMeshProUGUI>(true);
                label.fontSize = 34;
                label.alignment = TextAlignmentOptions.Left;
                label.margin = new Vector4(150, 0, 0, 0);
                buttons[i] = b;
            }
            var hint = Text("Hint", mg, Anchor.Bottom, new Vector2(0, -60), new Vector2(900, 34), 22, TextAlignmentOptions.Center,
                            Hex("#6E7072"), "");   // メニューの項目の下

            // ─── 観測記録 ───────────────────────────────────────────────────
            var ap = Rect("Archive", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            ap.gameObject.AddComponent<Image>().color = Black;   // 不透明（後ろのタイトルとメニューが透けないように）
            var card = Card(ap, new Vector2(1600, 900), White);
            Text("Heading", card, Anchor.Top, new Vector2(0, -60), new Vector2(1460, 60), 46, TextAlignmentOptions.Left, White, "観測記録");
            Text("Sub", card, Anchor.Top, new Vector2(0, -108), new Vector2(1460, 34), 22, TextAlignmentOptions.Left, Hex("#9A9D9B"),
                 "自己ベストが前任者の記録を超えると、その検査の観測ログが開示されます。");
            var table = Text("Table", card, Anchor.TopLeft, new Vector2(70, -170), new Vector2(720, 420), 30, TextAlignmentOptions.TopLeft, White, "");
            table.rectTransform.pivot = new Vector2(0, 1);
            table.rectTransform.anchoredPosition = new Vector2(70, -170);
            table.lineSpacing = 22f;
            var logs = Text("Logs", card, Anchor.TopRight, new Vector2(-70, -170), new Vector2(700, 560), 22, TextAlignmentOptions.TopLeft, LightGrey, "");
            logs.rectTransform.pivot = new Vector2(1, 1);
            logs.rectTransform.anchoredPosition = new Vector2(-70, -170);
            var endings = Text("Endings", card, Anchor.TopLeft, new Vector2(70, -620), new Vector2(720, 90), 28, TextAlignmentOptions.TopLeft, White, "");
            endings.rectTransform.pivot = new Vector2(0, 1);
            endings.rectTransform.anchoredPosition = new Vector2(70, -620);
            var clear = Button("ClearAll", card, new Vector2(-260, -370), "記録をすべて消す", White);
            var back = Button("Back", card, new Vector2(260, -370), "戻る（Esc）", White);

            // 確認の画面
            var cp = Rect("Confirm", ap, Anchor.Stretch, Vector2.zero, Vector2.zero);
            cp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.9f);
            var ccard = Card(cp, new Vector2(900, 400), White);
            Text("Message", ccard, Anchor.Top, new Vector2(0, -110), new Vector2(800, 140), 30, TextAlignmentOptions.Center, White,
                 "観測記録をすべて消します。\n<size=80%><color=#B8BAB8>自己ベスト・評価・観測ログ・到達した結末が消え、元に戻せません。</color></size>");
            var yes = Button("Yes", ccard, new Vector2(-220, -110), "消す", White);
            var no = Button("No", ccard, new Vector2(220, -110), "やめる", White);

            // ─── TitleController に割り当てる ───────────────────────────────
            Set(so, "titleGroup", titleGroup);
            Set(so, "pressAnyKeyText", press);
            Set(so, "examinerText", exam);
            Set(so, "menuGroup", menuGroup);
            Set(so, "menuHint", hint);
            Set(so, "archivePanel", ap.gameObject);
            Set(so, "archiveTable", table);
            Set(so, "archiveLogs", logs);
            Set(so, "archiveEndings", endings);
            Set(so, "clearButton", clear);
            Set(so, "backButton", back);
            Set(so, "confirmPanel", cp.gameObject);
            Set(so, "confirmYes", yes);
            Set(so, "confirmNo", no);
            var dp = so.FindProperty("domainDots");
            dp.arraySize = 5;
            for (int i = 0; i < 5; i++) dp.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];
            var bp = so.FindProperty("menuButtons");
            bp.arraySize = 3;
            for (int i = 0; i < 3; i++) bp.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            ap.SetAsLastSibling();
            End("TitleScene");
        }
    }
}
