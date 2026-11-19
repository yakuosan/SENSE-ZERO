using UnityEditor;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// 5 つの検査シーンの UI だけを、新しい見た目（計器の部品・説明書・段階の表示）で組み直す（2026-10-19）。
    /// 部屋・照明・プレイヤーには触れないので、ライトの焼き込みをやり直す必要はない。
    /// メニュー：SenseZero → UI → Rebuild Game UI (All)
    /// </summary>
    public static class SZUIRebuild
    {
        [MenuItem("SenseZero/UI/Rebuild Game UI (All)")]
        public static void RebuildAll()
        {
            SZSuikawariSceneSetup.RebuildUI();
            SZDarumaSceneSetup.RebuildUI();
            SZGomibakoSceneSetup.RebuildUI();
            SZTakkyuSceneSetup.RebuildUI();
            SZWanageSceneSetup.RebuildUI();
            SZHubSceneSetup.RebuildUI();
            UnityEngine.Debug.Log("[SZ] 5 つの検査シーンとハブの UI を組み直しました");
        }
    }
}
