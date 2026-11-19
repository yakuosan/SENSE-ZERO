using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// エンディングを自分で試すためのメニュー（SenseZero → Debug → Ending）。
    /// 記録（PlayerPrefs）を、試したい状態に書き換えてから、シーンを開いて再生する。
    /// 最初に書き換える前の記録を EditorPrefs に退避し、「記録を元に戻す」で戻せる。
    /// </summary>
    public static class SZEndingDebug
    {
        const string Root = "SenseZero/Debug/Ending/";
        const string BackupKey = "SZ_EndingDebug_Backup";
        const string EndingScene = "Assets/Scenes/EndingScene.unity";
        const string HubScene = "Assets/Scenes/HubScene.unity";

        // 書き換える記録のキー（GameManager.SaveAll と同じ）
        static string[] Keys()
        {
            var list = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 5; i++)
            {
                list.Add($"game_result_{i}"); list.Add($"game_score_{i}");
                list.Add($"best_score_{i}"); list.Add($"log_unlocked_{i}");
            }
            for (int e = 0; e < 3; e++) list.Add($"ending_reached_{e}");
            list.Add("total_cleared"); list.Add("run_finished"); list.Add("hub_visited"); list.Add("debug_observer_view");
            return list.ToArray();
        }

        // ─── 結末を選んで再生 ────────────────────────────────────────────────
        [MenuItem(Root + "観測者（全 PASS）で再生", false, 1)]
        static void PlayObserver() => PlayEnding(new[] { 1, 1, 1, 1, 1 });

        [MenuItem(Root + "観測補助（PASS 3）で再生", false, 2)]
        static void PlayAssistant() => PlayEnding(new[] { 1, 1, 2, 1, 3 });

        [MenuItem(Root + "被験者（PASS 2）で再生", false, 3)]
        static void PlaySubject() => PlayEnding(new[] { 1, 2, 3, 2, 1 });

        [MenuItem(Root + "ハブから再生（全検査済み → エンディングへ）", false, 20)]
        static void PlayFromHub()
        {
            if (!Prepare()) return;
            SetResults(new[] { 1, 1, 1, 1, 1 });
            Open(HubScene);
        }

        [MenuItem(Root + "最後の画面だけ再生（観測ユニットの視点）", false, 21)]
        static void PlayObserverView()
        {
            if (!Prepare()) return;
            SetResults(new[] { 1, 1, 1, 1, 1 });
            PlayerPrefs.SetInt("debug_observer_view", 1);   // HubController が一度だけ読んで消す
            PlayerPrefs.Save();
            Open(HubScene);
        }

        // ─── 観測ログ ────────────────────────────────────────────────────────
        [MenuItem(Root + "観測ログをすべて開く", false, 40)]
        static void UnlockLogs() => SetLogs(true);

        [MenuItem(Root + "観測ログをすべて閉じる", false, 41)]
        static void LockLogs() => SetLogs(false);

        // ─── 記録 ────────────────────────────────────────────────────────────
        [MenuItem(Root + "今の記録を表示", false, 60)]
        static void Dump()
        {
            var sb = new System.Text.StringBuilder("[SZ] 今の記録\n");
            for (int i = 0; i < 5; i++)
                sb.AppendLine($"  0{i + 1}  結果 {PlayerPrefs.GetInt($"game_result_{i}", 0)}（1=PASS 2=FAIL 3=SKIP）" +
                              $"  今回 {PlayerPrefs.GetInt($"game_score_{i}", 0)}  ベスト {PlayerPrefs.GetInt($"best_score_{i}", 0)}" +
                              $"  前任者 {GameManager.PredecessorScores[i]}  ログ {(PlayerPrefs.GetInt($"log_unlocked_{i}", 0) == 1 ? "開" : "閉")}");
            sb.Append("  結末の到達：");
            for (int e = 0; e < 3; e++)
                sb.Append($"{GameManager.EndingNames[e]} {(PlayerPrefs.GetInt($"ending_reached_{e}", 0) == 1 ? "済" : "未")}　");
            sb.Append($"\n  run_finished {PlayerPrefs.GetInt("run_finished", 0)}  hub_visited {PlayerPrefs.GetInt("hub_visited", 0)}" +
                      $"  退避 {(EditorPrefs.HasKey(BackupKey) ? "あり" : "なし")}");
            Debug.Log(sb.ToString());
        }

        [MenuItem(Root + "記録を元に戻す（デバッグ前の状態）", false, 61)]
        static void Restore()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[SZ] 再生を止めてから実行してください"); return; }
            if (!EditorPrefs.HasKey(BackupKey)) { Debug.Log("[SZ] 退避した記録はありません（まだデバッグで書き換えていない）"); return; }
            var parts = EditorPrefs.GetString(BackupKey).Split(';');
            foreach (var p in parts)
            {
                var kv = p.Split('=');
                if (kv.Length != 2) continue;
                if (kv[1] == "-") PlayerPrefs.DeleteKey(kv[0]);
                else PlayerPrefs.SetInt(kv[0], int.Parse(kv[1]));
            }
            PlayerPrefs.Save();
            EditorPrefs.DeleteKey(BackupKey);
            Debug.Log("[SZ] 記録を、デバッグ前の状態に戻しました");
        }

        [MenuItem(Root + "記録をすべて消す（新しいプレイ状態）", false, 62)]
        static void ClearAll()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[SZ] 再生を止めてから実行してください"); return; }
            if (!EditorUtility.DisplayDialog("記録をすべて消す", "検査の結果・自己ベスト・観測ログ・結末の到達を、すべて消します。", "消す", "やめる")) return;
            Backup();
            foreach (var k in Keys()) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            Debug.Log("[SZ] 記録をすべて消しました（「記録を元に戻す」で戻せます）");
        }

        // ─── 内部 ────────────────────────────────────────────────────────────
        static bool Prepare()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[SZ] 再生を止めてから実行してください"); return false; }
            Backup();
            return true;
        }

        /// <summary>最初の 1 回だけ、デバッグで書き換える前の記録を退避する。</summary>
        static void Backup()
        {
            if (EditorPrefs.HasKey(BackupKey)) return;
            var sb = new System.Text.StringBuilder();
            foreach (var k in Keys())
                sb.Append(k).Append('=').Append(PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k).ToString() : "-").Append(';');
            EditorPrefs.SetString(BackupKey, sb.ToString());
        }

        static void PlayEnding(int[] results)
        {
            if (!Prepare()) return;
            SetResults(results);
            Open(EndingScene);
        }

        /// <summary>結果を書き込む。スコアは、PASS なら前任者の記録の少し下（ログは開かない）、それ以外は低めにする。</summary>
        static void SetResults(int[] results)
        {
            for (int i = 0; i < 5; i++)
            {
                int score = results[i] == 1 ? Mathf.RoundToInt(GameManager.PredecessorScores[i] * 0.9f)
                          : results[i] == 2 ? Mathf.RoundToInt(GameManager.PredecessorScores[i] * 0.4f) : 0;
                PlayerPrefs.SetInt($"game_result_{i}", results[i]);
                PlayerPrefs.SetInt($"game_score_{i}", score);
                PlayerPrefs.SetInt($"best_score_{i}", Mathf.Max(score, PlayerPrefs.GetInt($"best_score_{i}", 0)));
            }
            PlayerPrefs.SetInt("total_cleared", 5);
            PlayerPrefs.SetInt("run_finished", 0);
            PlayerPrefs.SetInt("hub_visited", 1);
            PlayerPrefs.Save();
        }

        static void SetLogs(bool open)
        {
            if (!Prepare()) return;
            for (int i = 0; i < 5; i++) PlayerPrefs.SetInt($"log_unlocked_{i}", open ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log(open ? "[SZ] 観測ログをすべて開きました" : "[SZ] 観測ログをすべて閉じました");
        }

        static void Open(string scene)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scene);
            EditorApplication.isPlaying = true;
        }
    }
}
