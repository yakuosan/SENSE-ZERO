using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// 各検査シーンの組み立て（SZ*SceneSetup）で共通に使う処理。
    /// 部屋の配置、プレイヤー、ポストプロセス、ライト、Canvas、共通 UI（PHASE、条件、結果の一言、検査官、
    /// 結果レポート、説明パネル、一時停止）と、UI の部品を作るヘルパー。何度実行しても同じ状態になるよう、
    /// 同じ名前の UI は作り直す。
    /// </summary>
    public static class SZSceneSetupCommon
    {
        // フォント（2026-10-19、Docs/ImprovementPlan.md §3）：本文は Noto Sans JP、英数字だけの表示は等幅の IBM Plex Mono、
        // 大きな見出しは Noto Sans JP Light。使い分けは PickFont に 1 か所でまとめる（SZFontMigration も同じ決まりを使う）
        public const string FontPath      = "Assets/Fonts/NotoSansJP/NotoSansJP-Regular SDF.asset";
        public const string LightFontPath = "Assets/Fonts/NotoSansJP/NotoSansJP-Light SDF.asset";
        public const string MonoFontPath  = "Assets/Fonts/IBMPlexMono/IBMPlexMono-Medium SDF.asset";
        public const string OldFontPath   = "Assets/Fonts/BIZUDGothic-Bold SDF.asset";

        public static readonly Color White = Hex("#E8E8E4");
        public static readonly Color LightGrey = Hex("#B8BAB8");
        public static readonly Color Dark  = Hex("#3A3C3E");
        public static readonly Color Black = Hex("#0E0F10");

        public static TMP_FontAsset Font { get; private set; }
        public static TMP_FontAsset LightFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LightFontPath);
        public static TMP_FontAsset MonoFont  => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MonoFontPath);

        /// <summary>
        /// 文字の内容と大きさから、使うフォントを決める。
        ///   英数字と記号だけ（空でない）→ 等幅（数字の桁がそろい、計器らしく見える）
        ///   64px 以上の日本語の見出し → Light（細く静かに）
        ///   それ以外 → Regular
        /// 実行中に書き換わる文字（スコアなど）は、最初に入っている文字で決まる。
        /// </summary>
        public static TMP_FontAsset PickFont(string text, float size)
        {
            var regular = Font != null ? Font : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            string plain = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<[^>]+>", "").Trim();
            bool ascii = plain.Length > 0 && plain.All(c => c < 128);
            if (ascii && MonoFont != null) return MonoFont;
            if (size >= 64f && LightFont != null) return LightFont;
            return regular;
        }

        // ─── シーン ────────────────────────────────────────────────────────────
        /// <summary>シーンを開き、フォントを読み込む。開けなかったら false。</summary>
        public static bool Begin(string scenePath)
        {
            if (EditorSceneManager.GetActiveScene().path != scenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                EditorSceneManager.OpenScene(scenePath);
            }
            Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (Font == null) Debug.LogWarning($"[SZ] フォント {FontPath} が見つからない（日本語が □ になる）");
            return true;
        }

        public static void End(string sceneName)
        {
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SZ] {sceneName} のセットアップ完了。ライトを焼くには Window → Rendering → Lighting → Generate Lighting");
        }

        public static GameObject PlaceRoom(string prefabPath, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogError($"[SZ] {prefabPath} が無い。先に SenseZero → Asset Pipeline → Rebuild All"); return null; }
            var room = Roots().FirstOrDefault(g => g.name == name);
            if (room == null) room = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            room.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return room;
        }

        public static GameObject[] Roots() =>
            EditorSceneManager.GetActiveScene().GetRootGameObjects();

        /// <summary>ルートにある、指定した名前のオブジェクトを消す（仮置きの床など）。</summary>
        public static void RemoveRoots(params string[] names)
        {
            foreach (var go in Roots().Where(g => names.Contains(g.name.Trim())).ToArray())
                Object.DestroyImmediate(go);
        }

        /// <summary>部屋の外にある T を消す（部屋の Prefab が持つので、二重に動かないように）。</summary>
        public static void RemoveOutside<T>(GameObject room) where T : Component
        {
            foreach (var c in Object.FindObjectsOfType<T>(true))
                if (!c.transform.IsChildOf(room.transform)) Object.DestroyImmediate(c);
        }

        public static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // ─── プレイヤー ────────────────────────────────────────────────────────
        /// <summary>Player（FPSController）を、部屋の Sock_PlayerStart に合わせる。無ければ作る。目の高さ 1.6m。</summary>
        public static FPSController SetupPlayer(GameObject room, float stepOffset = 0.3f)
        {
            var fps = Object.FindObjectOfType<FPSController>(true);
            if (fps == null)
            {
                var p = new GameObject("Player", typeof(CharacterController));
                p.tag = "Player";
                fps = p.AddComponent<FPSController>();
            }
            fps.gameObject.tag = "Player";
            var cc = fps.GetComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = stepOffset;
            // CharacterController と物理の Rigidbody が同居すると押し合う。Kinematic にする
            var rb = fps.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

            var start = FindDeep(room.transform, "Sock_PlayerStart");
            var pos = start != null ? start.position : Vector3.zero;
            var rot = start != null ? Quaternion.LookRotation(Vector3.ProjectOnPlane(start.forward, Vector3.up)) : Quaternion.identity;
            fps.transform.SetPositionAndRotation(pos + Vector3.up * 0.02f, rot);

            var cam = fps.GetComponentInChildren<Camera>(true);
            if (cam == null) cam = Object.FindObjectsOfType<Camera>(true).FirstOrDefault();
            if (cam == null)
            {
                var c = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                c.tag = "MainCamera";
                cam = c.GetComponent<Camera>();
            }
            cam.gameObject.tag = "MainCamera";
            if (cam.transform.parent != fps.transform) cam.transform.SetParent(fps.transform, false);
            cam.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane = 0.05f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // 上下の視点操作が効くよう、cameraRoot を設定する（未設定だと上下を向けない）
            var so = new SerializedObject(fps);
            so.FindProperty("cameraRoot").objectReferenceValue = cam.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
            return fps;
        }

        // ─── ポストプロセス・ライト ────────────────────────────────────────────
        public static Volume SetupVolume(string profilePath, Action<VolumeProfile> configure)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            configure(profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vol = Object.FindObjectsOfType<Volume>(true).FirstOrDefault(v => v.isGlobal);
            if (vol == null) vol = new GameObject("GlobalVolume").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0;
            vol.sharedProfile = profile;
            return vol;
        }

        public static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var c)) return c;
            c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        /// <summary>屋内なので空の光は使わない。ライトを焼く前でも空間が読めるよう、弱い一様な環境光を入れる。</summary>
        public static void SetupIndoorLighting(Color ambient)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = false;
        }

        // ─── Canvas と共通 UI ──────────────────────────────────────────────────
        /// <summary>GameCanvas と EventSystem を用意する（無ければ作る）。</summary>
        public static Transform EnsureCanvas()
        {
            var canvas = Object.FindObjectsOfType<Canvas>(true).FirstOrDefault(c => c.name == "GameCanvas");
            if (canvas == null) canvas = Object.FindObjectsOfType<Canvas>(true).FirstOrDefault(c => c.isRootCanvas);
            if (canvas == null)
            {
                var go = new GameObject("GameCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                go.layer = LayerMask.NameToLayer("UI");
                canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
            }
            if (Object.FindObjectOfType<EventSystem>(true) == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return canvas.transform;
        }

        public static HUDController EnsureHUD(Transform canvasRoot)
        {
            var hud = Object.FindObjectOfType<HUDController>(true);
            if (hud == null)
            {
                var go = new GameObject("HUD");
                go.transform.SetParent(canvasRoot, false);
                hud = go.AddComponent<HUDController>();
            }
            return hud;
        }

        /// <summary>
        /// 全検査で共通の UI を作り、HUD に割り当てる。
        /// PHASE（左下）、条件（上中央）、結果の一言（中央）、検査官（下）、結果レポート、説明パネル、一時停止。
        /// </summary>
        public static void BuildCommonUI(Transform root, HUDController hud, Color accent)
        {
            var phaseLabel = Text("PhaseLabel", root, Anchor.BottomLeft, new Vector2(48, 56), new Vector2(520, 96), 36, TextAlignmentOptions.BottomLeft, White, "STAGE 01");
            phaseLabel.lineSpacing = 10f;
            var info  = Text("PhaseInfo", root, Anchor.Top, new Vector2(0, -130), new Vector2(1200, 160), 56, TextAlignmentOptions.Center, White, "STAGE 01");
            var toast = Text("Toast", root, Anchor.Center, new Vector2(0, -110), new Vector2(700, 110), 72, TextAlignmentOptions.Center, accent, "");
            info.gameObject.SetActive(false);
            toast.gameObject.SetActive(false);
            var hso = new SerializedObject(hud);
            Set(hso, "phaseLabel", phaseLabel);
            Set(hso, "phaseInfoLabel", info);
            Set(hso, "toastLabel", toast);
            hso.ApplyModifiedPropertiesWithoutUndo();

            // 検査官のテキスト（下中央）
            var exam = Rect("ExaminerText", root, Anchor.Bottom, new Vector2(0, 230), new Vector2(1200, 84));   // 右下の HUD と重ならない幅
            exam.gameObject.AddComponent<Image>().color = new Color(Black.r, Black.g, Black.b, 0.6f);
            var examLabel = Text("Label", exam, Anchor.Stretch, Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center, LightGrey, "");
            var examUI = exam.gameObject.AddComponent<ExaminerTextUI>();
            var eso = new SerializedObject(examUI);
            Set(eso, "textLabel", examLabel);
            eso.FindProperty("autoHideDelay").floatValue = 3.5f;
            eso.ApplyModifiedPropertiesWithoutUndo();
            exam.gameObject.SetActive(false);

            // 結果レポート（ResultReportUI はパネルではなく Canvas 側に付ける。パネルを非表示にすると Update が止まるため）
            var report = root.GetComponent<ResultReportUI>();   // エディターの GetComponent は偽 null を返すので ?? は使わない
            if (report == null) report = root.gameObject.AddComponent<ResultReportUI>();
            var rPanel = Rect("ReportPanel", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            rPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.55f);
            var cg = rPanel.gameObject.AddComponent<CanvasGroup>();
            var card = Card(rPanel, new Vector2(920, 640), accent);
            var phaseText = Text("PhaseReportText", card, Anchor.Stretch, Vector2.zero, new Vector2(-120, -100), 36, TextAlignmentOptions.TopLeft, White, "");
            var completeText = Text("GameCompleteText", card, Anchor.Stretch, Vector2.zero, new Vector2(-120, -100), 36, TextAlignmentOptions.TopLeft, White, "");
            completeText.lineSpacing = 8f;
            var rso = new SerializedObject(report);
            Set(rso, "reportPanel", rPanel.gameObject);
            Set(rso, "canvasGroup", cg);
            Set(rso, "phaseReportText", phaseText);
            Set(rso, "gameCompleteText", completeText);
            rso.ApplyModifiedPropertiesWithoutUndo();

            // 説明パネル（本文は各ゲームの Controller が渡す）
            var guideRoot = Rect("Guide", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            var guide = guideRoot.gameObject.AddComponent<ExamGuideUI>();
            var gPanel = Rect("GuidePanel", guideRoot, Anchor.Stretch, Vector2.zero, Vector2.zero);
            // 説明書（2026-10-19：見やすく作り直し。本文は GuideText の共通の形）
            gPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.86f);
            var gCard = Card(gPanel, new Vector2(1440, 920), accent);
            Img("TitleBar", gCard, Anchor.TopLeft, new Vector2(80, -64), new Vector2(6, 64), accent).rectTransform.pivot = new Vector2(0, 1);
            var gTitle = Text("Title", gCard, Anchor.Top, new Vector2(30, -60), new Vector2(1220, 76), 60, TextAlignmentOptions.Left, White, "");
            var light = LightFont;
            if (light != null) gTitle.font = light;
            var gBody = Text("Body", gCard, Anchor.Stretch, new Vector2(0, -30), new Vector2(-200, -280), 28, TextAlignmentOptions.TopLeft, White, "");
            gBody.lineSpacing = 8f;
            gBody.enableAutoSizing = true;   // 長い説明でもカードからはみ出さない（28px を上限に縮める）
            gBody.fontSizeMin = 20f;
            gBody.fontSizeMax = 28f;
            Img("FootRule", gCard, Anchor.Bottom, new Vector2(0, 112), new Vector2(1240, 1), Dark);
            var gFoot = Text("Footer", gCard, Anchor.Bottom, new Vector2(0, 56), new Vector2(1240, 50), 28, TextAlignmentOptions.Center, accent, "");
            var gso = new SerializedObject(guide);
            Set(gso, "panel", gPanel.gameObject);
            Set(gso, "titleText", gTitle);
            Set(gso, "bodyText", gBody);
            Set(gso, "footerText", gFoot);
            gso.ApplyModifiedPropertiesWithoutUndo();

            // 一時停止メニュー（Esc）
            var pauseRoot = Rect("Pause", root, Anchor.Stretch, Vector2.zero, Vector2.zero);
            var pause = pauseRoot.gameObject.AddComponent<PauseMenuUI>();
            var pPanel = Rect("PausePanel", pauseRoot, Anchor.Stretch, Vector2.zero, Vector2.zero);
            pPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
            var pCard = Card(pPanel, new Vector2(620, 420), accent);
            Text("Title", pCard, Anchor.Top, new Vector2(0, -80), new Vector2(520, 70), 52, TextAlignmentOptions.Center, White, "PAUSE");
            var resume = Button("Resume", pCard, new Vector2(0, 10), "検査に戻る", accent);
            var hub = Button("ReturnToHub", pCard, new Vector2(0, -100), "ハブに戻る", accent);
            UnityEventTools.AddPersistentListener(resume.onClick, pause.Resume);
            UnityEventTools.AddPersistentListener(hub.onClick, pause.ReturnToHub);
            var pso = new SerializedObject(pause);
            Set(pso, "menuPanel", pPanel.gameObject);
            pso.ApplyModifiedPropertiesWithoutUndo();
            pPanel.gameObject.SetActive(false);

            // 重なり順：HUD < 検査官 < レポート < 説明 < 一時停止
            exam.SetAsLastSibling();
            rPanel.SetAsLastSibling();
            guideRoot.SetAsLastSibling();
            pauseRoot.SetAsLastSibling();
        }

        /// <summary>
        /// 重なり順を直す：ゲームの HUD のあとに、検査官・レポート・説明・一時停止をいちばん手前へ。
        /// HUD を BuildCommonUI のあとに作ると、HUD が説明書の上に描かれてしまうため（2026-10-19）。
        /// </summary>
        public static void RaiseOverlays(Transform root)
        {
            foreach (var n in new[] { "ExaminerText", "ReportPanel", "Guide", "Pause" })
            {
                var t = root.Find(n);
                if (t != null) t.SetAsLastSibling();
            }
        }

        // ─── UI の部品 ─────────────────────────────────────────────────────────
        public enum Anchor { Center, Top, Bottom, BottomLeft, BottomRight, TopLeft, TopRight, Stretch }

        public static RectTransform Rect(string name, Transform parent, Anchor a, Vector2 pos, Vector2 size)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);   // 作り直す（何度実行しても同じ状態）
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Vector2 p = a switch
            {
                Anchor.Top => new Vector2(0.5f, 1f), Anchor.Bottom => new Vector2(0.5f, 0f),
                Anchor.BottomLeft => new Vector2(0f, 0f), Anchor.BottomRight => new Vector2(1f, 0f),
                Anchor.TopLeft => new Vector2(0f, 1f), Anchor.TopRight => new Vector2(1f, 1f),
                _ => new Vector2(0.5f, 0.5f),
            };
            if (a == Anchor.Stretch) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f); }
            else { rt.anchorMin = rt.anchorMax = rt.pivot = p; }
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, Anchor a, Vector2 pos, Vector2 size,
                                           float fontSize, TextAlignmentOptions align, Color color, string text)
        {
            var rt = Rect(name, parent, a, pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var picked = PickFont(text, fontSize);
            if (picked != null) t.font = picked;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.text = text;
            t.richText = true;
            t.raycastTarget = false;
            t.enableWordWrapping = true;
            return t;
        }

        public static Image Img(string name, Transform parent, Anchor a, Vector2 pos, Vector2 size, Color color)
        {
            var img = Rect(name, parent, a, pos, size).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static RectTransform Card(Transform parent, Vector2 size, Color accent)
        {
            var rt = Rect("Card", parent, Anchor.Center, Vector2.zero, size);
            rt.gameObject.AddComponent<Image>().color = new Color(Black.r, Black.g, Black.b, 0.94f);
            Img("AccentLine", rt, Anchor.Top, Vector2.zero, new Vector2(size.x, 4), accent);
            return rt;
        }

        /// <summary>
        /// 計器のゲージ（2026-10-19）：細い線、10% ごとの目盛り（0・50・100% は長い）、細い塗り、値の位置の針。
        /// size.y は全体の高さの目安（線は中央に 2px）。値は Slider で動かす。
        /// </summary>
        public static Slider Bar(string name, Transform parent, Anchor a, Vector2 pos, Vector2 size, Color fillColor)
        {
            var rt = Rect(name, parent, a, pos, new Vector2(size.x, Mathf.Max(size.y, 18f)));
            var track = Img("Track", rt, Anchor.Center, Vector2.zero, new Vector2(size.x, 2), Dark);
            for (int i = 0; i <= 10; i++)
            {
                bool major = i % 5 == 0;
                var tk = Img($"Tick_{i}", rt, Anchor.Center, new Vector2(-size.x / 2 + size.x * i / 10f, major ? -8 : -6),
                             new Vector2(1, major ? 10 : 5), Hex("#6E7072"));
            }
            var fillArea = Rect("Fill Area", rt, Anchor.Center, Vector2.zero, new Vector2(size.x, 3));
            var fill = Img("Fill", fillArea, Anchor.Stretch, Vector2.zero, Vector2.zero, fillColor);
            var slide = Rect("Handle Slide Area", rt, Anchor.Center, Vector2.zero, new Vector2(size.x, 16));
            var needle = Img("Needle", slide, Anchor.Center, Vector2.zero, new Vector2(2, 16), White);
            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = needle.rectTransform;
            s.targetGraphic = track;
            s.interactable = false;
            s.transition = Selectable.Transition.None;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f; s.maxValue = 1f; s.value = 1f;
            return s;
        }

        /// <summary>計器の読み取り値の文字（小さな灰色の見出し＋大きな等幅の数字。HUDController.Readout と同じ形）。</summary>
        public static TextMeshProUGUI Readout(string name, Transform parent, Anchor a, Vector2 pos, float width, string caption, string value,
                                              TextAlignmentOptions align = TextAlignmentOptions.BottomRight, float size = 46)
        {
            var t = Text(name, parent, a, pos, new Vector2(width, size * 2.1f), size, align, White,
                         $"<size=46%><color=#9A9D9B>{caption}</color></size>\n{value}");
            t.lineSpacing = -6f;
            return t;
        }

        /// <summary>残りの投数などの区切りの印（細長い印を並べる）。ThrowIndicatorUI を付けて返す。</summary>
        public static ThrowIndicatorUI Segments(string name, Transform parent, Anchor a, Vector2 pos, int count, Color active, string caption)
        {
            float w = 10f, gap = 10f;
            var rt = Rect(name, parent, a, pos, new Vector2(count * w + (count - 1) * gap, 64));
            var marks = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var m = Img($"Mark_{i}", rt, Anchor.BottomLeft, new Vector2(i * (w + gap), 0), new Vector2(w, 30), active);
                m.rectTransform.pivot = new Vector2(0, 0);
                marks[i] = m;
            }
            Text("Caption", rt, Anchor.Top, new Vector2(0, 0), new Vector2(240, 26), 20, TextAlignmentOptions.TopRight, Hex("#9A9D9B"), caption)
                .rectTransform.anchorMin = new Vector2(1, 1);
            var cap = rt.Find("Caption") as RectTransform;
            cap.anchorMin = cap.anchorMax = cap.pivot = new Vector2(1, 1);
            cap.anchoredPosition = Vector2.zero;
            var ti = rt.gameObject.AddComponent<ThrowIndicatorUI>();
            var so = new SerializedObject(ti);
            var arr = so.FindProperty("indicators");
            arr.arraySize = count;
            for (int i = 0; i < count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = marks[i];
            so.FindProperty("activeColor").colorValue = active;
            so.FindProperty("inactiveColor").colorValue = Hex("#2A2C2E");
            so.ApplyModifiedPropertiesWithoutUndo();
            return ti;
        }

        /// <summary>
        /// 弧の目盛り（角度の計器）。中心から右向きを 0° として、minDeg〜maxDeg に stepDeg ごとの目盛り（10° ごとに長い）と数字。
        /// 返すのは針（中心が回転の軸、右向きが 0°）。HUDController が角度をそのまま針の回転に入れる。
        /// </summary>
        public static RectTransform ArcGauge(string name, Transform parent, Anchor a, Vector2 pos, float radius,
                                             float minDeg, float maxDeg, float stepDeg, Color accent)
        {
            var rt = Rect(name, parent, a, pos, new Vector2(radius + 40, radius + 40));
            rt.pivot = new Vector2(0, 0);
            rt.anchoredPosition = pos;
            Img("Base", rt, Anchor.BottomLeft, Vector2.zero, new Vector2(radius + 12, 1), Dark).rectTransform.pivot = new Vector2(0, 0.5f);
            for (float d = minDeg; d <= maxDeg + 0.01f; d += stepDeg)
            {
                bool major = Mathf.Abs(d % 10f) < 0.01f;
                float len = major ? 14f : 7f;
                var tk = Img($"Tick_{d:0}", rt, Anchor.BottomLeft, Vector2.zero, new Vector2(len, 1.5f), major ? LightGrey : Hex("#6E7072"));
                var tr = tk.rectTransform;
                tr.pivot = new Vector2(0, 0.5f);
                float rad = d * Mathf.Deg2Rad;
                tr.anchoredPosition = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (radius - len);
                tr.localEulerAngles = new Vector3(0, 0, d);
                if (major && (Mathf.Abs(d - minDeg) < 0.01f || Mathf.Abs(d - maxDeg) < 0.01f || Mathf.Abs(d - 30f) < 0.01f))
                {
                    var lb = Text($"Num_{d:0}", rt, Anchor.BottomLeft, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (radius + 16),
                                  new Vector2(40, 22), 16, TextAlignmentOptions.Center, Hex("#9A9D9B"), $"{d:0}");
                    lb.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                }
            }
            var needle = Img("Needle", rt, Anchor.BottomLeft, Vector2.zero, new Vector2(radius - 4, 2), accent).rectTransform;
            needle.pivot = new Vector2(0, 0.5f);
            needle.localEulerAngles = new Vector3(0, 0, (minDeg + maxDeg) / 2);
            Img("Hub", rt, Anchor.BottomLeft, Vector2.zero, new Vector2(6, 6), White).rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return needle;
        }

        public static Button Button(string name, Transform parent, Vector2 pos, string label, Color accent)
        {
            var rt = Rect(name, parent, Anchor.Center, pos, new Vector2(420, 76));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Dark;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = Hex("#55585A");
            colors.pressedColor = accent;
            b.colors = colors;
            Text("Label", rt, Anchor.Stretch, Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center, White, label);
            return b;
        }

        public static void Set(SerializedObject so, string prop, Object value)
        {
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning($"[SZ] {so.targetObject.GetType().Name}.{prop} が無い"); return; }
            p.objectReferenceValue = value;
        }

        public static void SetIfNull(SerializedObject so, string prop, Object value)
        {
            var p = so.FindProperty(prop);
            if (p != null && p.objectReferenceValue == null && value != null) p.objectReferenceValue = value;
        }

        public static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
    }
}
