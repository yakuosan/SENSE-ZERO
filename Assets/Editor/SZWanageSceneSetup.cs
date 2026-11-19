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
    /// Game_Wanage を、生成した部屋（Room_Wanage：床・ポール 3 本・低い光・WanageController を含む）と UI で組み直す。
    /// 何度実行しても同じ状態になる。
    ///   1. 仮の Directional Light を外す（部屋の Sock_Sun の光を使う）。真上のカメラだけなので、歩くプレイヤーは置かない
    ///   2. Main Camera を平行投影にして、部屋の Sock_TopCameraMount に合わせる（8 × 8m の床が収まる大きさ）
    ///   3. Global Volume と、暗めの環境光（影が読めるように）
    ///   4. Canvas・HUD・共通 UI と、輪投げ用の HUD（残りの投数、POWER の数字とバー）を作る
    /// </summary>
    public static class SZWanageSceneSetup
    {
        const string ScenePath   = "Assets/Scenes/Game_Wanage.unity";
        const string RoomPrefab  = "Assets/Prefabs/Generated/Wanage/Room_Wanage.prefab";
        const string ProfilePath = "Assets/Settings/Wanage_PostProcess.asset";
        static readonly Color Accent = Hex("#3D7FF0");   // ゲーム 4 の固有色

        [MenuItem("SenseZero/Scenes/Setup Game_Wanage")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Wanage");
            if (room == null) return;
            RemoveRoots("Directional Light", "Floor");
            RemoveOutside<WanageController>(room);

            // 部屋（壁・天井・床）は影を落とさない。高さ 8m の壁がスリットからの低い光をさえぎると、
            // 光が壁ぎわの床にしか届かず、ポールの長い影（高さの唯一の手がかり）が出ないため。
            // ポールだけは影を落とす（輪は実行時に作られ、影を落とす）。
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
                if (FindParentPole(r.transform) == null)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var fps in Object.FindObjectsOfType<FPSController>(true))
                Object.DestroyImmediate(fps.gameObject);

            // 真上の平行投影カメラ
            var cam = Object.FindObjectsOfType<Camera>(true).FirstOrDefault(c => c.name == "Main Camera");
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.gameObject.tag = "MainCamera";
            cam.transform.SetParent(null, false);
            var mount = FindDeep(room.transform, "Sock_TopCameraMount");
            if (mount != null) cam.transform.SetPositionAndRotation(mount.position, mount.rotation);
            cam.orthographic = true;
            cam.orthographicSize = 4.4f;          // 縦 8.8m（8 × 8m の床と、手前の投げる位置が収まる）
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var ctrl = room.GetComponent<WanageController>();
            if (ctrl != null)
            {
                var so = new SerializedObject(ctrl);
                Set(so, "topCamera", cam);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.6f);
                bloom.scatter.Override(0.7f);
                Get<Vignette>(p).intensity.Override(0.25f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            });
            SetupIndoorLighting(new Color(0.22f, 0.23f, 0.24f));

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildWanageHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Wanage");
        }

        static Transform FindParentPole(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name.StartsWith("Pole")) return p;
            return null;
        }

        /// <summary>UI だけを組み直す（部屋・照明・プレイヤーには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildWanageHUD(root, hud);
            RaiseOverlays(root);
            End("Game_Wanage");
        }

        static void BuildWanageHUD(Transform root, HUDController hud)
        {
            // 右下の計器：残りの投数 → POWER の数字とゲージ（2026-10-19 に作り直し）
            foreach (var n in new[] { "ThrowsCaption" }) { var t = root.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
            var throwsUI = Segments("ThrowIndicator", root, Anchor.BottomRight, new Vector2(-48, 236), 3, Accent, "THROWS");
            var power = Readout("PowerLabel", root, Anchor.BottomRight, new Vector2(-48, 118), 300, "POWER", "5.5");
            var bar = Bar("ChargeBar", root, Anchor.BottomRight, new Vector2(-48, 84), new Vector2(300, 18), Accent);
            bar.value = 0.5f;

            var hso = new SerializedObject(hud);
            Set(hso, "powerLabel", power);
            Set(hso, "chargeBar", bar);
            Set(hso, "throwIndicator", throwsUI);
            hso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
