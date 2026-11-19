using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// EndingScene を、生成した観測室（Room_Observation：最終扉・卓・席・EndingController を含む）と UI で組み立てる。
    /// 何度実行しても同じ状態になる。Docs/EndingPlan.md。
    ///   1. 仮の Directional Light を外し、Room_Observation を (0,0,0) に置き、Player を Sock_PlayerStart に合わせる
    ///   2. 卓のモニターの位置（Sock_Screen_*）に、文字を出すワールド空間の TextMeshPro を置く
    ///   3. Global Volume（扉の白い光のにじみ）と、とても暗い環境光、ライトプローブ
    ///   4. Canvas：検査官のテキスト、着席の表示、白と黒の全面、結末の文字。EndingController に割り当てる
    /// </summary>
    public static class SZEndingSceneSetup
    {
        const string ScenePath   = "Assets/Scenes/EndingScene.unity";
        const string RoomPrefab  = "Assets/Prefabs/Generated/Ending/Room_Observation.prefab";
        const string ProfilePath = "Assets/Settings/Ending_PostProcess.asset";

        [MenuItem("SenseZero/Scenes/Setup EndingScene")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Observation");
            if (room == null) return;
            RemoveRoots("Directional Light");
            RemoveOutside<EndingController>(room);

            SetupPlayer(room);
            BuildScreens(room);

            SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.9f);
                bloom.scatter.Override(0.75f);
                Get<Vignette>(p).intensity.Override(0.32f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            });
            SetupIndoorLighting(new Color(0.17f, 0.175f, 0.185f));   // 暗いが、卓と床と壁の形は読める（2026-10-19 に 0.07 から上げた）
            BuildLightProbes();

            var root = EnsureCanvas();
            root.name = "GameCanvas";
            BuildUI(root, room.GetComponent<EndingController>());

            End("EndingScene");
        }

        /// <summary>
        /// 卓のモニターに文字を出す。ワールド空間の Canvas を 0.001 倍（1px = 1mm）に縮め、UI の TextMeshPro を置く
        /// （3D の TextMeshPro をごく小さいフォントサイズで使うと、文字がつぶれて読めなかったため）。画面は 0.62 × 0.38m。
        /// </summary>
        static void BuildScreens(GameObject room)
        {
            foreach (var s in room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Sock_Screen_")).ToArray())
            {
                foreach (var n in new[] { "ScreenText", "ScreenCanvas" })
                {
                    var old = s.Find(n);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }
                var cgo = new GameObject("ScreenCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                var crt = (RectTransform)cgo.transform;
                crt.SetParent(s, false);
                crt.localPosition = new Vector3(0f, 0f, 0.004f);          // 画面から 4mm 手前（見る人の側）
                crt.localRotation = Quaternion.Euler(0f, 180f, 0f);      // 文字の正面を、見る人に向ける
                crt.localScale = Vector3.one * 0.001f;
                crt.sizeDelta = new Vector2(580f, 340f);
                var canvas = cgo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                cgo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var t = Text("Text", crt, Anchor.Stretch, Vector2.zero, new Vector2(-36f, -30f), 30, TextAlignmentOptions.TopLeft,
                             new Color(0.80f, 0.83f, 0.83f), "");
                t.enableAutoSizing = true;
                t.fontSizeMin = 16f;
                t.fontSizeMax = 30f;
                t.lineSpacing = 6f;
            }
        }

        static void BuildLightProbes()
        {
            var go = Roots().FirstOrDefault(g => g.name == "LightProbes");
            if (go == null) go = new GameObject("LightProbes");
            var lpg = go.GetComponent<LightProbeGroup>();
            if (lpg == null) lpg = go.AddComponent<LightProbeGroup>();
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var h in new[] { 0.3f, 1.4f, 3.0f, 5.2f })
            {
                pts.Add(new Vector3(0, h, 1.0f));
                foreach (var rad in new[] { 2.5f, 5.0f, 7.3f })
                    for (int k = 0; k <= 8; k++)
                    {
                        float a = Mathf.Lerp(-80f, 80f, k / 8f) * Mathf.Deg2Rad;
                        pts.Add(new Vector3(Mathf.Sin(a) * rad, h, Mathf.Max(0.3f, Mathf.Cos(a) * rad)));
                    }
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            lpg.probePositions = pts.ToArray();
        }

        static void BuildUI(Transform root, EndingController ctrl)
        {
            // 検査官のテキスト（下中央。他のシーンと同じ見た目）
            var exam = Rect("ExaminerText", root, Anchor.Bottom, new Vector2(0, 230), new Vector2(1200, 84));
            exam.gameObject.AddComponent<Image>().color = new Color(Black.r, Black.g, Black.b, 0.6f);
            var examLabel = Text("Label", exam, Anchor.Stretch, Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center, LightGrey, "");
            var examUI = exam.gameObject.AddComponent<ExaminerTextUI>();
            var eso = new SerializedObject(examUI);
            Set(eso, "textLabel", examLabel);
            eso.FindProperty("autoHideDelay").floatValue = 3.2f;
            eso.ApplyModifiedPropertiesWithoutUndo();
            exam.gameObject.SetActive(false);

            // 着席の表示（ハブの入室の表示と同じ形）
            var pr = Rect("SeatPrompt", root, Anchor.Center, new Vector2(0, -170), new Vector2(560, 70));
            pr.gameObject.AddComponent<Image>().color = new Color(Black.r, Black.g, Black.b, 0.7f);
            Img("Line", pr, Anchor.Bottom, Vector2.zero, new Vector2(560, 2), White);
            var label = Text("Label", pr, Anchor.Stretch, Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center, White, "[E]　着席する");
            var prompt = pr.gameObject.AddComponent<CorridorPromptUI>();
            var pso = new SerializedObject(prompt);
            Set(pso, "label", label);
            pso.ApplyModifiedPropertiesWithoutUndo();

            Img("AimDot", root, Anchor.Center, Vector2.zero, new Vector2(4, 4), new Color(1, 1, 1, 0.5f));

            // 全面の白と黒、結末の文字（この順で手前）
            var white = Overlay(root, "WhiteOverlay", Color.white);
            var black = Overlay(root, "BlackOverlay", Color.black);
            var card = Rect("Card", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            var cg = card.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            var title = Text("Title", card, Anchor.Center, new Vector2(0, 40), new Vector2(1400, 220), 64, TextAlignmentOptions.Center, White, "");
            title.lineSpacing = 30f;
            var sub = Text("Sub", card, Anchor.Center, new Vector2(0, -130), new Vector2(1400, 60), 32, TextAlignmentOptions.Center, LightGrey, "");

            if (ctrl == null) { Debug.LogError("[SZ] Room_Observation に EndingController が無い（Rebuild All）"); return; }
            var so = new SerializedObject(ctrl);
            Set(so, "promptUI", prompt);
            Set(so, "examinerTextUI", examUI);
            Set(so, "blackOverlay", black);
            Set(so, "whiteOverlay", white);
            Set(so, "cardGroup", cg);
            Set(so, "cardTitle", title);
            Set(so, "cardSub", sub);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static CanvasGroup Overlay(Transform root, string name, Color c)
        {
            var rt = Rect(name, root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            return cg;
        }
    }
}
