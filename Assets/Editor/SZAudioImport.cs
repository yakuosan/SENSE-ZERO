using UnityEditor;
using UnityEngine;

namespace SenseZero.EditorTools
{
    /// <summary>
    /// 合成した音（Assets/Resources/Audio）の取り込みの設定を、自動で付ける（2026-10-19）。
    ///   BGM：Vorbis で圧縮し、メモリには圧縮のまま置く（WebGL でも鳴る。46 秒のループ 1 曲が数百 KB）
    ///   効果音：読み込み時に展開（鳴らすまでの遅れが無い）。短いので ADPCM で小さくする
    /// </summary>
    public class SZAudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            if (assetPath.Contains("/Bgm/"))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.45f;
                imp.loadInBackground = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                imp.forceToMono = true;
            }
            imp.defaultSampleSettings = s;
        }
    }
}
