using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Game_Suikawari を、生成した部屋（Room_Suikawari：スイカ・障害物・ソナー・SuikawariController を含む）と UI で組み直す。
    /// 何度実行しても同じ状態になる。
    ///   1. 仮の Directional Light と、部屋の外のスイカ割りの部品を外す
    ///   2. Room_Suikawari を (0,0,0) に置き、Player を Sock_PlayerStart に合わせる。カメラの背景と環境光は黒（暗室）
    ///   3. 手元の打撃棒（StrikeRod）をカメラの子に置き、振る動き（StrikeRodSwing）と、棒だけを照らす小さなライトを付ける
    ///   4. ソナー表示のマテリアル（SenseZero/SonarWire）を作って SonarRevealController に割り当てる
    ///   5. Canvas・HUD・共通 UI と、スイカ割り用の HUD（歩数と歩数のバー、照準）を作る
    /// </summary>
    public static class SZSuikawariSceneSetup
    {
        const string ScenePath    = "Assets/Scenes/Game_Suikawari.unity";
        const string RoomPrefab   = "Assets/Prefabs/Generated/Suikawari/Room_Suikawari.prefab";
        const string RodPrefab    = "Assets/Prefabs/Generated/Suikawari/StrikeRod.prefab";
        const string ProfilePath  = "Assets/Settings/Suikawari_PostProcess.asset";
        const string WireMatPath  = "Assets/Shaders/M_SonarWire.mat";
        static readonly Color Accent = Hex("#E0453A");   // ゲーム 0 の固有色

        [MenuItem("SenseZero/Scenes/Setup Game_Suikawari")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Suikawari");
            if (room == null) return;
            RemoveRoots("Directional Light", "Floor");
            RemoveOutside<SuikawariController>(room);
            RemoveOutside<SonarRevealController>(room);

            // 静的バッチングを切る。Play 開始時にメッシュが 1 つに結合されると、SonarRevealController が
            // 個々のメッシュをワイヤーフレーム用に作り直せないため（結合後は "Combined Mesh" になる）
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.BatchingStatic);
            }

            var fps = SetupPlayer(room);
            var cam = fps.GetComponentInChildren<Camera>(true);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            RenderSettings.skybox = null;
            SetupIndoorLighting(Color.black);

            SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.6f);
                bloom.intensity.Override(0.9f);    // ワイヤーフレームの線をにじませる
                bloom.scatter.Override(0.6f);
                Get<Vignette>(p).intensity.Override(0.35f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            });

            var rodSwing = SetupRod(cam);
            var wireMat = EnsureWireMaterial();

            var sonar = room.GetComponent<SonarRevealController>();
            var ctrl = room.GetComponent<SuikawariController>();
            if (sonar != null)
            {
                var so = new SerializedObject(sonar);
                Set(so, "wireMaterial", wireMat);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (ctrl != null && rodSwing != null)
            {
                var so = new SerializedObject(ctrl);
                Set(so, "rodSwing", rodSwing);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildSuikawariHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Suikawari");
        }

        static StrikeRodSwing SetupRod(Camera cam)
        {
            var old = cam.transform.Find("StrikeRod");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var oldLight = cam.transform.Find("RodLight");
            if (oldLight != null) Object.DestroyImmediate(oldLight.gameObject);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RodPrefab);
            if (prefab == null) { Debug.LogWarning($"[SZ] {RodPrefab} が無い（打撃棒なしで続ける）"); return null; }
            var rod = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cam.transform);
            rod.name = "StrikeRod";
            // 右下に構える。棒は Unity の +Z に伸びるので、X まわりに -35° で先を上げる
            rod.transform.localPosition = new Vector3(0.34f, -0.52f, 0.20f);
            rod.transform.localRotation = Quaternion.Euler(-18f, -18f, 0f);   // 先を少しだけ上げ、内側へ向ける（視界の中央をふさがない）
            foreach (var r in rod.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var swing = rod.AddComponent<StrikeRodSwing>();

            // 棒だけを照らす小さなライト（部屋はソナーのシェーダーなので、ライトの影響を受けない）
            var lightGo = new GameObject("RodLight");
            lightGo.transform.SetParent(cam.transform, false);
            lightGo.transform.localPosition = new Vector3(0.1f, 0.1f, 0.1f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 1.4f;
            l.intensity = 0.3f;
            l.color = new Color(0.85f, 0.88f, 0.9f);
            l.shadows = LightShadows.None;
            return swing;
        }

        static Material EnsureWireMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(WireMatPath);
            var shader = Shader.Find("SenseZero/SonarWire");
            if (shader == null) { Debug.LogError("[SZ] SenseZero/SonarWire シェーダーが見つからない"); return null; }
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_SonarWire" };
                AssetDatabase.CreateAsset(mat, WireMatPath);
            }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>UI だけを組み直す（部屋・照明・プレイヤーには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildSuikawariHUD(root, hud);
            RaiseOverlays(root);
            End("Game_Suikawari");
        }

        static void BuildSuikawariHUD(Transform root, HUDController hud)
        {
            // 右下の計器：残りの歩数と、そのゲージ（2026-10-19 に作り直し）
            var steps = Readout("StepsLabel", root, Anchor.BottomRight, new Vector2(-48, 128), 320, "STEPS", "25");
            var bar = Bar("StepBar", root, Anchor.BottomRight, new Vector2(-48, 90), new Vector2(320, 18), Accent);
            var dot = Img("AimDot", root, Anchor.Center, Vector2.zero, new Vector2(4, 4), new Color(1, 1, 1, 0.7f));

            var hso = new SerializedObject(hud);
            Set(hso, "stepsLabel", steps);
            Set(hso, "timeBar", bar);
            Set(hso, "aimDot", dot.gameObject);
            // 振ったあとのずれ（「スイカは 0.8 m 先・0.3 m 右」）。2026-10-27
            var offset = Text("OffsetLabel", root, Anchor.Center, new Vector2(0, -190), new Vector2(900, 60), 34, TextAlignmentOptions.Center, White, "スイカは 0.8 m 先");
            offset.gameObject.SetActive(false);
            Set(hso, "offsetLabel", offset);
            hso.ApplyModifiedPropertiesWithoutUndo();

            // 歩いた跡の線の材質（URP Unlit、明灰）
            const string MatPath = "Assets/Art/Suikawari/M_WalkTrail.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                System.IO.Directory.CreateDirectory("Assets/Art/Suikawari");
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetColor("_BaseColor", Hex("#B8BAB8"));
            EditorUtility.SetDirty(mat);
            var ctrl = Object.FindObjectOfType<SuikawariController>(true);
            if (ctrl != null)
            {
                var cso = new SerializedObject(ctrl);
                cso.FindProperty("trailMaterial").objectReferenceValue = mat;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
