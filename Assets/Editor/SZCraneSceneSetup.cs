using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using static SenseZero.EditorTools.SZSceneSetupCommon;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// Game_Wanage の遊びを、輪投げからクレーンに置き換える（Docs/GameplayRedesign.md §4、2026-10-27）。
    /// 部屋（Room_Wanage）・真上の平行投影カメラ・低い光は、そのまま使う。何度実行しても同じ状態になる。
    ///   1. 部屋の WanageController を止め、ポール 3 本を隠す
    ///   2. CraneController を置き、光・カメラ・説明パネル・共通の材質をつなぐ
    ///   3. HUD：残りの回数（TRIES）と、失敗したときのずれ（「2.4 cm 高い」）。POWER は使わない
    /// 先に SenseZero → Scenes → Setup Game_Wanage で部屋とカメラを組んでおくこと。
    /// </summary>
    public static class SZCraneSceneSetup
    {
        const string ScenePath = "Assets/Scenes/Game_Wanage.unity";
        const string MatDir = "Assets/Art/MaterialLibrary/Materials/";
        static readonly Color Accent = Hex("#3D7FF0");   // ゲーム 4 の固有色

        [MenuItem("SenseZero/Scenes/Setup Crane (Game_Wanage)")]
        public static void Setup()
        {
            if (!Begin(ScenePath)) return;

            foreach (var w in Object.FindObjectsOfType<WanageController>(true))
            {
                w.enabled = false;
                EditorUtility.SetDirty(w);
                for (int i = 0; i < 3; i++)
                {
                    var pole = FindDeep(w.transform, "Sock_Pole" + i) ?? FindDeep(w.transform, "Pole" + i);
                    if (pole != null) pole.gameObject.SetActive(false);
                }
            }

            // 輪投げの「THROW」の立ち位置の印は、クレーンでは使わないので隠す
            foreach (var r in Object.FindObjectsOfType<MeshRenderer>(true))
                if (r.name == "ThrowZone" || r.name == "ThrowText") r.gameObject.SetActive(false);

            var go = GameObject.Find("CraneController") ?? new GameObject("CraneController");
            var ctrl = go.GetComponent<CraneController>() ?? go.AddComponent<CraneController>();
            var so = new SerializedObject(ctrl);
            var sun = Object.FindObjectsOfType<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
            Set(so, "directionalLight", sun);
            Set(so, "topCamera", Object.FindObjectsOfType<Camera>(true).FirstOrDefault(c => c.name == "Main Camera"));
            Set(so, "guideUI", Object.FindObjectOfType<ExamGuideUI>(true));
            Set(so, "platformMaterial", AssetDatabase.LoadAssetAtPath<Material>(MatDir + "SZ_PaintLightGrey.mat"));
            Set(so, "boxMaterial",      AssetDatabase.LoadAssetAtPath<Material>(MatDir + "SZ_PaintWhite.mat"));
            Set(so, "armMaterial",      AssetDatabase.LoadAssetAtPath<Material>(MatDir + "SZ_SteelBrushed.mat"));
            Set(so, "accentMaterial",   AssetDatabase.LoadAssetAtPath<Material>(MatDir + "SZ_AccentEmit4.mat"));
            so.ApplyModifiedPropertiesWithoutUndo();

            var root = EnsureCanvas();
            var hud = EnsureHUD(root);
            BuildCommonUI(root, hud, Accent);
            BuildCraneHUD(root, hud);
            RaiseOverlays(root);

            End("Game_Wanage");
        }

        static void BuildCraneHUD(Transform root, HUDController hud)
        {
            foreach (var n in new[] { "ThrowsCaption", "PowerLabel", "ChargeBar" }) { var t = root.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
            var tries = Segments("ThrowIndicator", root, Anchor.BottomRight, new Vector2(-48, 120), 3, Accent, "TRIES");
            var offset = Text("OffsetLabel", root, Anchor.Center, new Vector2(0, -190), new Vector2(900, 60), 34, TextAlignmentOptions.Center, White, "2.4 cm 高い");
            offset.gameObject.SetActive(false);

            var hso = new SerializedObject(hud);
            Set(hso, "powerLabel", null);
            Set(hso, "chargeBar", null);
            Set(hso, "throwIndicator", tries);
            Set(hso, "offsetLabel", offset);
            hso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
