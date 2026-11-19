using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// すべてのシーンの文字のフォントを、新しい決まり（SZSceneSetupCommon.PickFont）に入れ替える。
    /// メニュー：SenseZero → UI → Apply Fonts To All Scenes。何度実行しても同じ結果になる。
    /// 組み立てメニューを全部やり直さずに済むよう、文字の位置や大きさは変えず、フォントだけを差し替える。
    /// 実行中に作られる文字のために、TMP Settings の既定のフォントも Noto Sans JP にする。
    /// </summary>
    public static class SZFontMigration
    {
        [MenuItem("SenseZero/UI/Apply Fonts To All Scenes")]
        public static void Apply()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string current = EditorSceneManager.GetActiveScene().path;
            var regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SZSceneSetupCommon.FontPath);
            if (regular == null) { Debug.LogError("[SZ] Noto Sans JP のフォントアセットが無い"); return; }

            // 実行中に作られる文字の既定のフォント
            var settings = TMP_Settings.instance;
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                var p = so.FindProperty("m_defaultFontAsset");
                if (p != null) { p.objectReferenceValue = regular; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            int total = 0;
            var log = new System.Text.StringBuilder("[SZ] フォントの入れ替え\n");
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0, mono = 0, light = 0;
                foreach (var t in Object.FindObjectsOfType<TMP_Text>(true))
                {
                    var f = SZSceneSetupCommon.PickFont(t.text, t.fontSize);
                    if (f == null || t.font == f) continue;
                    t.font = f;
                    t.fontSharedMaterial = f.material;
                    EditorUtility.SetDirty(t);
                    n++;
                    if (f.name.Contains("Mono")) mono++;
                    else if (f.name.Contains("Light")) light++;
                }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                log.AppendLine($"  {System.IO.Path.GetFileNameWithoutExtension(path)}：{n} 個（等幅 {mono}、Light {light}）");
                total += n;
            }
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(current)) EditorSceneManager.OpenScene(current);
            log.Append($"  合計 {total} 個");
            Debug.Log(log.ToString());
        }
    }
}
