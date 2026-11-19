using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Game_Daruma を、生成した部屋（Room_Daruma：鬼・床マーカー・DarumaController を含む）と UI で組み直す。
    /// 何度実行しても同じ状態になる。
    ///   1. FacilityKit で手組みした Environment、仮の床・Daruma・Directional Light と、部屋の外の Daruma の部品を外す
    ///   2. Room_Daruma を (0,0,0) に置き、Player を Sock_PlayerStart に合わせる（ステージに上がれる段差 0.35m）
    ///   3. Bloom・Vignette の Global Volume と PostProcessController（捕まったときの演出）
    ///   4. Canvas・EventSystem・HUD・共通 UI と、ダルマ用の HUD（残り時間のバーと数字、中央の照準）を作る
    /// </summary>
    public static class SZDarumaSceneSetup
    {
        const string ScenePath   = "Assets/Scenes/Game_Daruma.unity";
        const string RoomPrefab  = "Assets/Prefabs/Generated/Daruma/Room_Daruma.prefab";
        const string ProfilePath = "Assets/Settings/Daruma_PostProcess.asset";
        static readonly Color Accent = Hex("#F0A030");   // ゲーム 1 の固有色

        [MenuItem("SenseZero/Scenes/Setup Game_Daruma")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Daruma");
            if (room == null) return;
            RemoveRoots("Floor", "Environment", "Daruma", "Directional Light");
            RemoveOutside<DarumaController>(room);
            RemoveOutside<DarumaEnemy>(room);

            SetupPlayer(room, stepOffset: 0.35f);   // 高さ 0.3m のステージに上がれるように
            var vol = SetupVolume(ProfilePath, p =>
            {
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.6f);
                bloom.scatter.Override(0.7f);
                Get<Vignette>(p).intensity.Override(0.25f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
                Get<ColorAdjustments>(p).postExposure.Override(0f);
            });
            if (vol.GetComponent<PostProcessController>() == null)
                vol.gameObject.AddComponent<PostProcessController>();
            SetupIndoorLighting(new Color(0.34f, 0.35f, 0.36f));

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildDarumaHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Daruma");
        }

        /// <summary>UI だけを組み直す（部屋・照明・プレイヤーには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildDarumaHUD(root, hud);
            RaiseOverlays(root);
            End("Game_Daruma");
        }

        static void BuildDarumaHUD(Transform root, HUDController hud)
        {
            // 上中央の計器：残り時間のゲージと、その右に数字。中央に小さな照準（2026-10-19 に作り直し）
            // 数字はゲージの下に置くと段階の表示（PhaseInfo、上中央 -130）と重なるので、ゲージの右に並べる
            var timerBar = Bar("TimerBar", root, Anchor.Top, new Vector2(0, -56), new Vector2(720, 18), Accent);
            var timerLabel = Readout("TimerLabel", root, Anchor.Top, new Vector2(560, -14), 300, "TIME", "40.0", TextAlignmentOptions.TopLeft, 40);
            var cross = Rect("Crosshair", root, Anchor.Center, Vector2.zero, new Vector2(18, 18));
            Img("H", cross, Anchor.Center, Vector2.zero, new Vector2(14, 1), new Color(1, 1, 1, 0.75f));
            Img("V", cross, Anchor.Center, Vector2.zero, new Vector2(1, 14), new Color(1, 1, 1, 0.75f));

            var hso = new SerializedObject(hud);
            Set(hso, "timerBar", timerBar);
            Set(hso, "timerLabel", timerLabel);
            Set(hso, "crosshair", cross.gameObject);
            hso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
