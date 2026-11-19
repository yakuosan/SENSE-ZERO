using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Game_Takkyu を、生成した部屋（Room_Takkyu：台・サーブ機・ラケット・球・TakkyuController を含む）と UI で組み直す。
    /// 時間感覚の検査は「球が遅れて見える」方式（点滅するストロボはやめた）。
    /// 何度実行しても同じ状態になる。
    ///   1. 仮の Directional Light を外す。卓球は固定カメラなので、FPS のプレイヤーは置かない（あれば外す）
    ///   2. Main Camera を部屋の Sock_CameraMount に合わせる
    ///   3. Global Volume、ライトプローブ（動く球とラケットに焼いた明るさを渡す）、ラケット専用のライトを作る
    ///   4. Canvas・HUD・共通 UI と、卓球用の HUD（RALLY と残り時間）を作る
    /// </summary>
    public static class SZTakkyuSceneSetup
    {
        const string ScenePath   = "Assets/Scenes/Game_Takkyu.unity";
        const string RoomPrefab  = "Assets/Prefabs/Generated/Takkyu/Room_Takkyu.prefab";
        const string ProfilePath = "Assets/Settings/Takkyu_PostProcess.asset";
        static readonly Color Accent = Hex("#8A5CF5");   // ゲーム 3 の固有色

        [MenuItem("SenseZero/Scenes/Setup Game_Takkyu")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Takkyu");
            if (room == null) return;
            RemoveRoots("Directional Light", "Floor");
            RemoveOutside<TakkyuController>(room);
            RemoveOutside<StrobeController>(room);
            foreach (var fps in Object.FindObjectsOfType<FPSController>(true))   // 固定カメラなので歩くプレイヤーは要らない
                Object.DestroyImmediate(fps.gameObject);

            // 固定カメラ
            var cam = Object.FindObjectsOfType<Camera>(true).FirstOrDefault(c => c.name == "Main Camera");
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cam = go.GetComponent<Camera>();
            }
            cam.gameObject.tag = "MainCamera";
            cam.transform.SetParent(null, false);
            var mount = FindDeep(room.transform, "Sock_CameraMount");
            if (mount != null) cam.transform.SetPositionAndRotation(mount.position, mount.rotation);
            // 2026-10-19：ソケットの位置（ラケットの 0.65m 後ろ・12° 下向き）では、球がラケットの面を通る高さ（約 1.1m）が
            // 画面の下のほうに映り、画面のかなり下でないと打ち返せなかった。0.35m 後ろ・やや高くして、21.5° 下を向ける
            //（球が通る高さが画面の中央付近、相手側のサーブ機が画面の上側に入る）
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.55f, 2.25f), Quaternion.Euler(21.5f, 0f, 0f));
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.7f);
                bloom.scatter.Override(0.7f);
                Get<Vignette>(p).intensity.Override(0.3f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            });
            SetupIndoorLighting(new Color(0.16f, 0.16f, 0.17f));
            SetupLightProbes(room);
            SetupRacketLight(cam);
            // ラケットをラケット専用のレイヤーに移す（ラケット専用のライトだけが当たるように）
            var racket = FindDeep(room.transform, "Racket");
            if (racket != null)
                foreach (var t in racket.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = StrobeController.RacketLayer;

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildTakkyuHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Takkyu");
        }

        /// <summary>
        /// 台の周りにライトプローブを並べる。焼いた照明は動く物（球・ラケット）には当たらないので、
        /// プローブ経由で明るさを渡す（Generate Lighting で一緒に焼かれる）。
        /// </summary>
        static void SetupLightProbes(GameObject room)
        {
            var old = Roots().FirstOrDefault(g => g.name == "LightProbes");
            if (old != null) Object.DestroyImmediate(old);
            var go = new GameObject("LightProbes");
            var group = go.AddComponent<LightProbeGroup>();
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var x in new[] { -1.5f, 0f, 1.5f })
                foreach (var z in new[] { 2.4f, 3.4f, 4.4f, 5.6f, 6.6f, 7.6f })
                    foreach (var y in new[] { 0.5f, 1.1f, 1.9f })
                        pts.Add(new Vector3(x, y, z));
            group.probePositions = pts.ToArray();
        }

        /// <summary>ラケットだけを照らすライト（ラケット専用のレイヤーだけに当たる）。</summary>
        static void SetupRacketLight(Camera cam)
        {
            var old = cam.transform.Find("RacketLight");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("RacketLight");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0.2f, 0.25f, 0.1f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 2.0f;
            l.intensity = 0.9f;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << StrobeController.RacketLayer;
        }

        /// <summary>UI だけを組み直す（部屋・照明・プレイヤーには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildTakkyuHUD(root, hud);
            RaiseOverlays(root);
            End("Game_Takkyu");
        }

        static void BuildTakkyuHUD(Transform root, HUDController hud)
        {
            // 右下に RALLY、上中央に残り時間（2026-10-19 に作り直し）
            var rally = Readout("RallyLabel", root, Anchor.BottomRight, new Vector2(-48, 80), 360, "RALLY", "00<size=55%><color=#9A9D9B> / 03</color></size>", TextAlignmentOptions.BottomRight, 56);
            var timer = Readout("TimerLabel", root, Anchor.Top, new Vector2(0, -40), 300, "TIME", "45.0", TextAlignmentOptions.Top, 40);
            var hso = new SerializedObject(hud);
            Set(hso, "rallyLabel", rally);
            Set(hso, "timerLabel", timer);
            // 取りこぼしたときのずれ（「0.12 秒 遅い」）。2026-10-27
            var offset = Text("OffsetLabel", root, Anchor.Center, new Vector2(0, -190), new Vector2(900, 60), 34, TextAlignmentOptions.Center, White, "0.12 秒　遅い");
            offset.gameObject.SetActive(false);
            Set(hso, "offsetLabel", offset);
            hso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
