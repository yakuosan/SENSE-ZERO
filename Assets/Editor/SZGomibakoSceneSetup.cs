using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Game_Gomibako を、生成した部屋（Room_Gomibako）と新しい UI で組み直す。何度実行しても同じ状態になる。
    ///   1. 仮置きの床・ゴミ箱・投てき位置・Directional Light と、古い GomibakoController を外す
    ///   2. Room_Gomibako を (0,0,0) に置き、Player を Sock_PlayerStart に合わせる（目の高さ 1.6m）
    ///   3. 被写界深度・Bloom の Global Volume を作る
    ///   4. 共通 UI（SZSceneSetupCommon）と、ゴミ箱投げ用の HUD（FOCUS・ANGLE・POWER・THROWS・照準）を作る
    /// </summary>
    public static class SZGomibakoSceneSetup
    {
        const string ScenePath   = "Assets/Scenes/Game_Gomibako.unity";
        const string RoomPrefab  = "Assets/Prefabs/Generated/Gomibako/Room_Gomibako.prefab";
        const string ProfilePath = "Assets/Settings/Gomibako_PostProcess.asset";
        static readonly Color Accent = Hex("#4CC38A");

        [MenuItem("SenseZero/Scenes/Setup Game_Gomibako")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            var room = PlaceRoom(RoomPrefab, "Room_Gomibako");
            if (room == null) return;
            RemoveRoots("Floor", "Trashcan", "ThrowOrigin", "HitZone", "Directional Light");
            RemoveOutside<GomibakoController>(room);
            RemoveEmptyRoot("GameController");

            SetupPlayer(room);
            SetupVolume(ProfilePath, p =>
            {
                var dof = Get<DepthOfField>(p);
                dof.mode.Override(DepthOfFieldMode.Bokeh);
                dof.focusDistance.Override(1f);
                dof.focalLength.Override(35f);
                dof.aperture.Override(1.8f);   // f/5.6 だと 35mm で数 px しかぼけない。「強くぼかす」ため開放寄りにする
                var bloom = Get<Bloom>(p);
                bloom.threshold.Override(0.9f);
                bloom.intensity.Override(0.8f);
                bloom.scatter.Override(0.75f);
                Get<Vignette>(p).intensity.Override(0.25f);
                Get<Tonemapping>(p).mode.Override(TonemappingMode.Neutral);
            });
            SetupIndoorLighting(new Color(0.30f, 0.31f, 0.32f));

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildGomibakoHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Gomibako");
        }

        static void RemoveEmptyRoot(string name)
        {
            foreach (var go in Roots())
                if (go.name == name && go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(go);
        }

        /// <summary>UI だけを組み直す（部屋・照明・プレイヤーには触れない）。SZUIRebuild から呼ぶ。</summary>
        public static void RebuildUI()
        {
            if (!Begin(ScenePath)) return;
            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildGomibakoHUD(root, hud);
            RaiseOverlays(root);
            End("Game_Gomibako");
        }

        static void BuildGomibakoHUD(Transform root, HUDController hud)
        {
            // 右下の計器：残りの投数 → ピントの針（数字なし）→ ANGLE（弧の目盛り）。下中央に POWER（1〜10 の目盛り）
            // 左に投げの記録、中央の下に着地のずれ（2026-10-27 に作り直し。GameplayRedesign.md §3）
            var old = Object.FindObjectsOfType<ThrowIndicatorUI>(true);
            foreach (var o in old) if (o.name != "ThrowIndicator") Object.DestroyImmediate(o.gameObject);
            foreach (var n in new[] { "ThrowsCaption", "AngleBar", "ChargeCaption", "FocusLabel", "FocusCaption" }) { var t = root.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
            var throwsUI = Segments("ThrowIndicator", root, Anchor.BottomRight, new Vector2(-48, 330), 3, Accent, "THROWS");
            var focus = Bar("FocusBar", root, Anchor.BottomRight, new Vector2(-188, 250), new Vector2(280, 18), Accent);
            focus.value = 0.05f;
            Text("FocusCaption", root, Anchor.BottomRight, new Vector2(-188, 272), new Vector2(280, 26), 20, TextAlignmentOptions.Right, Hex("#9A9D9B"), "FOCUS");
            var angle = Readout("AngleLabel", root, Anchor.BottomRight, new Vector2(-48, 100), 200, "ANGLE", "30°");
            var needle = ArcGauge("AngleGauge", root, Anchor.BottomRight, new Vector2(-370, 92), 110f, 10f, 60f, 5f, Accent);
            var gauge = needle.parent as RectTransform;
            gauge.anchorMin = gauge.anchorMax = new Vector2(1, 0);
            gauge.anchoredPosition = new Vector2(-370, 92);
            var dot    = Img("AimDot", root, Anchor.Center, Vector2.zero, new Vector2(4, 4), new Color(1, 1, 1, 0.85f));
            var charge = Bar("ChargeBar", root, Anchor.Bottom, new Vector2(0, 110), new Vector2(420, 18), Accent);
            charge.value = 0.33f;
            var power = Readout("PowerLabel", root, Anchor.Bottom, new Vector2(300, 96), 140, "POWER", "04", TextAlignmentOptions.BottomLeft, 40);
            var log = Text("ThrowLog", root, Anchor.TopLeft, new Vector2(48, -200), new Vector2(560, 330), 22, TextAlignmentOptions.TopLeft, White, "投げの記録");
            log.lineSpacing = 12f;
            var offset = Text("OffsetLabel", root, Anchor.Center, new Vector2(0, -190), new Vector2(900, 60), 34, TextAlignmentOptions.Center, White, "1.2 m 手前　0.4 m 右");
            offset.gameObject.SetActive(false);

            var hso = new SerializedObject(hud);
            Set(hso, "focusLabel", null);
            Set(hso, "focusBar", focus);
            Set(hso, "angleLabel", angle);
            Set(hso, "angleBar", null);
            Set(hso, "angleNeedle", needle);
            Set(hso, "aimDot", dot.gameObject);
            Set(hso, "chargeBar", charge);
            Set(hso, "powerLabel", power);
            Set(hso, "throwIndicator", throwsUI);
            Set(hso, "throwLogLabel", log);
            Set(hso, "offsetLabel", offset);
            hso.ApplyModifiedPropertiesWithoutUndo();

            // 着地点の印の材質（URP Unlit、ゲーム 2 の色）
            const string MatPath = "Assets/Art/Gomibako/M_LandingMark.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                System.IO.Directory.CreateDirectory("Assets/Art/Gomibako");
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetColor("_BaseColor", Hex("#4CC38A"));
            EditorUtility.SetDirty(mat);
            var ctrl = Object.FindObjectOfType<GomibakoController>(true);
            if (ctrl != null)
            {
                var cso = new SerializedObject(ctrl);
                cso.FindProperty("landingMarkMaterial").objectReferenceValue = mat;
                // 古い長押し方式の値がシーンに残っているので、再現できる投げの値を書き直す（2026-10-27）
                cso.FindProperty("minThrowSpeed").floatValue = 6f;
                cso.FindProperty("maxThrowSpeed").floatValue = 20f;
                cso.FindProperty("launchAngle").floatValue = 30f;
                cso.FindProperty("minAngle").floatValue = 10f;
                cso.FindProperty("maxAngle").floatValue = 60f;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
