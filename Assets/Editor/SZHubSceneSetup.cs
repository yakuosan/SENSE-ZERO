using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// HubScene を、生成した施設（SenseZeroFacility：建物・照明・入室トリガー・反射プローブを含む）と UI で組み直す。
    /// 何度実行しても同じ状態になる。
    ///   1. FacilityKit で手組みした Environment・仮の Corridors・Directional Light と、施設の外の CorridorTrigger を外す
    ///   2. SenseZeroFacility を (0,0,0) に置き、Player を Sock_PlayerSpawn（待機室）に合わせる
    ///   3. 扉の引き戸は開くので、静的バッチングから外す
    ///   4. Global Volume（発光ラインのにじみ）と、暗めの環境光（光は焼き込みの照明から）
    ///   5. Canvas・共通 UI（検査官・説明・一時停止）と、ハブ用の UI（入室の表示、検査の状態、照準）を作り、HubController に割り当てる
    /// </summary>
    public static class SZHubSceneSetup
    {
        const string ScenePath    = "Assets/Scenes/HubScene.unity";
        const string FacilityPath = "Assets/Prefabs/Generated/Hub/SenseZeroFacility.prefab";
        const string ProfilePath  = "Assets/Settings/Hub_PostProcess.asset";
        static readonly Color Accent = Hex("#E8E8E4");   // ハブは無彩色（ゲームの色はエンディングで戻る）

        [MenuItem("SenseZero/Scenes/Setup HubScene")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(FacilityPath, "SenseZeroFacility");
            if (room == null) return;
            RemoveRoots("Directional Light", "Corridors", "Environment", "Floor", "Hallway");
            RemoveOutside<CorridorTrigger>(room);
            // 以前のプロンプトに誤って付いていたトリガー用の BoxCollider を外す
            foreach (var p in Object.FindObjectsOfType<CorridorPromptUI>(true))
            {
                var bc = p.GetComponent<BoxCollider>();
                if (bc != null) Object.DestroyImmediate(bc);
            }

            // 引き戸（ピボットの子）は開くので、静的バッチングから外す（ライトマップの焼き込みには使う）
            foreach (var t in room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Wing_DoorPivot_")))
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                }

            TuneLighting(room);
            BuildLightProbes();

            var fps = SetupPlayer(room);
            var spawn = FindDeep(room.transform, "Sock_PlayerSpawn");
            if (spawn != null)
                fps.transform.SetPositionAndRotation(spawn.position + Vector3.up * 0.02f,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(spawn.forward, Vector3.up)));

            SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(1.0f);
                bloom.intensity.Override(0.45f);
                bloom.scatter.Override(0.65f);
                Get<Vignette>(p).intensity.Override(0.2f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                Get<ColorAdjustments>(p).postExposure.Override(0.6f);   // 白い壁を白く（焼き込みの明るさに合わせる）
            });
            SetupIndoorLighting(new Color(0.16f, 0.165f, 0.17f));

            BuildUI(room);

            End("HubScene");
        }

        // 幅数 mm の目地・文字・小物はライトマップの解像度に収まらず、点線のように途切れる。
        // ライトマップには入れず（Contribute GI を外す）、ライトプローブで照らす。
        static readonly string[] ProbeLit =
        {
            "Joints", "PlateText", "Plates", "Lamp_Caps", "Observer_", "Arrival_Intercom", "Arrival_Drain",
            "Handrails", "Wing_StatusLamp", "Arrival_DoorLamp", "Arrival_Seal", "Ring_DownlightRims", "Arrival_BenchBrackets",
        };

        /// <summary>UI だけを組み直す（建物・照明・ライトプローブには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var room = Roots().FirstOrDefault(g => g.name == "SenseZeroFacility");
            if (room == null) { Debug.LogError("[SZ] HubScene に SenseZeroFacility が無い（先に Setup HubScene）"); return; }
            BuildUI(room);
            End("HubScene");
        }

        static void BuildUI(GameObject room)
        {
            var root = EnsureCanvas();
            root.name = "GameCanvas";
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            AdaptForHub(root);
            var (prompt, status) = BuildHubUI(root);

            var ctrl = Object.FindObjectOfType<HubController>(true);
            if (ctrl == null) ctrl = new GameObject("HubManager").AddComponent<HubController>();
            var so = new SerializedObject(ctrl);
            Set(so, "examinerTextUI", root.Find("ExaminerText").GetComponent<ExaminerTextUI>());
            Set(so, "guideUI", root.Find("Guide").GetComponent<ExamGuideUI>());
            Set(so, "statusLabel", status);
            var triggers = room.GetComponentsInChildren<CorridorTrigger>(true).OrderBy(c => c.GameIndex).ToArray();
            var arr = so.FindProperty("corridorTriggers");
            arr.arraySize = triggers.Length;
            for (int i = 0; i < triggers.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = triggers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (var ct in triggers)
            {
                var cso = new SerializedObject(ct);
                Set(cso, "promptUI", prompt);
                cso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>シーン上の施設のインスタンスで、焼き込みの設定とライトの強さを整える。</summary>
        static void TuneLighting(GameObject room)
        {
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n == "Ring_LightShaft")
                {
                    // 光の柱は加算の見た目だけ。焼き込みで光をさえぎらない・影を落とさない
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var f0 = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, f0 & ~StaticEditorFlags.ContributeGI);
                    r.sharedMaterial = ShaftMaterial();
                    continue;
                }
                if (ProbeLit.Any(k => n.Contains(k)))
                {
                    var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.ContributeGI);
                    r.receiveGI = ReceiveGI.LightProbes;
                }
            }
            // 仕様の強さ（2.5 / 3 / 8 / 1.2）では、白い壁が灰色に沈んだ。病院の診察室の明るさに寄せる
            foreach (var l in room.GetComponentsInChildren<Light>(true))
            {
                string n = l.transform.name;
                if (n.StartsWith("Sock_ArrivalPanel")) l.intensity = 6f;
                else if (n.StartsWith("Sock_WingLamp")) l.intensity = 6f;
                else if (n == "Sock_Skylight") l.intensity = 60f;   // 床まで 9.8m。光の柱の真下を最も明るく
                else if (n.StartsWith("Sock_Downlight")) l.intensity = 5f;
                l.bounceIntensity = 1.2f;
            }
        }

        /// <summary>
        /// 光の柱の材質。Lit の加算だと、照明の映り込み（スペキュラー・反射プローブ）まで足されて白い円柱に見えたため、
        /// 照明の影響を受けない Unlit の加算にする（空気中の微粒子に当たって見える程度の、ごく弱い白）。
        /// </summary>
        static Material ShaftMaterial()
        {
            const string path = "Assets/Settings/Hub_LightShaft.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.035f, 0.036f, 0.038f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>プローブで照らす小物のための、ライトプローブの格子（待機室・通路・アトリウム・廊下）。</summary>
        static void BuildLightProbes()
        {
            var go = Roots().FirstOrDefault(g => g.name == "LightProbes");
            if (go == null) go = new GameObject("LightProbes");
            var lpg = go.GetComponent<LightProbeGroup>();
            if (lpg == null) lpg = go.AddComponent<LightProbeGroup>();
            var pts = new System.Collections.Generic.List<Vector3>();
            float[] hs = { 0.3f, 1.5f, 2.8f };
            // 待機室（X −3.5〜3.5、Z −19.5〜−12.5）と通路
            for (float x = -3.5f; x <= 3.51f; x += 1.75f)
                for (float z = -19.5f; z <= -12.4f; z += 1.75f)
                    foreach (var h in hs) pts.Add(new Vector3(x, h, z));
            for (float z = -11.5f; z <= -8.4f; z += 1.5f)
                foreach (var x in new[] { -1.2f, 0f, 1.2f })
                    foreach (var h in new[] { 0.3f, 1.5f, 3.4f }) pts.Add(new Vector3(x, h, z));
            // アトリウム（同心円）と、観測回廊の高さ
            foreach (var h in new[] { 0.3f, 1.5f, 3.2f, 5.6f, 7.5f })
            {
                pts.Add(new Vector3(0, h, 0));
                foreach (var rad in new[] { 3f, 5.5f, 7.6f })
                    for (int k = 0; k < 16; k++)
                    {
                        float a = k * Mathf.PI * 2f / 16f;
                        pts.Add(new Vector3(Mathf.Sin(a) * rad, h, Mathf.Cos(a) * rad));
                    }
            }
            // 廊下（中心線と左右の壁ぎわ）
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var r = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
                for (float v = 8.8f; v <= 17.3f; v += 1.4f)
                    foreach (var u in new[] { -0.75f, 0f, 0.75f })
                        foreach (var h in new[] { 0.3f, 1.4f, 2.7f }) pts.Add(d * v + r * u + Vector3.up * h);
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            lpg.probePositions = pts.ToArray();
        }

        /// <summary>共通 UI のうち、ハブで使わないものを隠し、一時停止の 2 つ目のボタンを「タイトルに戻る」にする。</summary>
        static void AdaptForHub(Transform root)
        {
            foreach (var n in new[] { "PhaseLabel", "PhaseInfo", "Toast", "ReportPanel" })
            {
                var t = root.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            var pause = root.Find("Pause");
            if (pause == null) return;
            var menu = pause.GetComponent<PauseMenuUI>();
            var resume = pause.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Resume");
            if (resume != null) resume.GetComponentInChildren<TextMeshProUGUI>(true).text = "再開する";
            var hubBtn = pause.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "ReturnToHub");
            if (hubBtn != null)
            {
                hubBtn.name = "ReturnToTitle";
                hubBtn.GetComponentInChildren<TextMeshProUGUI>(true).text = "タイトルに戻る";
                for (int i = hubBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                    UnityEventTools.RemovePersistentListener(hubBtn.onClick, i);
                UnityEventTools.AddPersistentListener(hubBtn.onClick, menu.ReturnToTitle);
            }
        }

        static (CorridorPromptUI, TextMeshProUGUI) BuildHubUI(Transform root)
        {
            // 入室の表示（画面の中央より下。扉の前に立ったときだけ出る）
            var pr = Rect("CorridorPrompt", root, Anchor.Center, new Vector2(0, -170), new Vector2(760, 70));
            pr.gameObject.AddComponent<Image>().color = new Color(Black.r, Black.g, Black.b, 0.7f);
            Img("Line", pr, Anchor.Bottom, Vector2.zero, new Vector2(760, 2), White);
            var label = Text("Label", pr, Anchor.Stretch, Vector2.zero, Vector2.zero, 34, TextAlignmentOptions.Center, White, "[E]　EXAM 01　に入室する");
            var prompt = pr.gameObject.AddComponent<CorridorPromptUI>();
            var pso = new SerializedObject(prompt);
            Set(pso, "label", label);
            pso.ApplyModifiedPropertiesWithoutUndo();

            // 検査の状態（左上）
            var st = Rect("HubStatus", root, Anchor.TopLeft, new Vector2(48, -48), new Vector2(620, 270));
            st.pivot = new Vector2(0, 1);
            st.anchoredPosition = new Vector2(48, -48);
            Img("Line", st, Anchor.Top, Vector2.zero, new Vector2(620, 2), LightGrey);
            var status = Text("Label", st, Anchor.Stretch, new Vector2(0, -16), new Vector2(0, -16), 28, TextAlignmentOptions.TopLeft, White, "");
            status.lineSpacing = 22f;
            Text("Hint", root, Anchor.TopRight, new Vector2(-48, -48), new Vector2(360, 40), 24, TextAlignmentOptions.Right, LightGrey, "H　説明");

            // 照準（小さな点）
            Img("AimDot", root, Anchor.Center, Vector2.zero, new Vector2(4, 4), new Color(1, 1, 1, 0.6f));

            // 重なり順：説明・一時停止を最前面のまま保つ
            pr.SetSiblingIndex(0);
            st.SetSiblingIndex(0);
            return (prompt, status);
        }
    }
}
