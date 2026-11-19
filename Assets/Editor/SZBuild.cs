using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// WebGL のビルド（Docs/Roadmap.md 段階 0）。
/// メニュー SenseZero → Build → WebGL、またはコマンドラインから：
///   Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod SZBuild.BuildWebGL -logFile Builds/build.log
/// 出力先は プロジェクト直下の Builds/WebGL。
/// 公開先（unityroom・itch.io・自分のサーバー）を選ばずに動くよう、Gzip 圧縮＋展開のフォールバックにする。
/// </summary>
public static class SZBuild
{
    const string OutDir = "Builds/WebGL";
    const string UnityroomDir = "Builds/WebGL_unityroom";

    /// <summary>itch.io・自分のサーバー向け（Gzip ＋ 展開のフォールバック。サーバーの設定がいらない）。</summary>
    [MenuItem("SenseZero/Build/WebGL")]
    public static void BuildWebGL() => Build(OutDir, true);

    /// <summary>unityroom 向け（Gzip、フォールバックなし。ファイルは .gz になる。unityroom の推奨、2026-11-08）。</summary>
    [MenuItem("SenseZero/Build/WebGL (unityroom)")]
    public static void BuildWebGLUnityroom() => Build(UnityroomDir, false);

    static void Build(string outDir, bool fallback)
    {
        ApplyWebGLSettings();
        PlayerSettings.WebGL.decompressionFallback = fallback;

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        Directory.CreateDirectory(outDir);
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var sum = report.summary;
        PlayerSettings.WebGL.decompressionFallback = true;   // 普段の設定に戻す
        Debug.Log($"[SZBuild] {outDir} 結果 {sum.result}  サイズ {sum.totalSize / (1024f * 1024f):0.0} MB  時間 {sum.totalTime}  警告 {sum.totalWarnings}  エラー {sum.totalErrors}");
        if (Application.isBatchMode) EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
    }

    static void ApplyWebGLSettings()
    {
        PlayerSettings.productName = "SENSE ZERO";
        PlayerSettings.defaultWebScreenWidth = 1280;
        PlayerSettings.defaultWebScreenHeight = 720;
        // true のままにする。false だと、エディターで再生中に Unity が裏にあるとき、ゲームも MCP の命令も止まる（2026-10-27）。
        // WebGL では、裏のタブはブラウザがもともと止めるので影響はない
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;      // サーバーの設定に関係なく読み込める
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.template = "PROJECT:SenseZero";   // Assets/WebGLTemplates/SenseZero（暗いページ、16:9 で収める、描画は 1 倍）
        PlayerSettings.WebGL.memorySize = 32;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        // URP は WebGL 2 が必要
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        EditorUserBuildSettings.development = false;
        AssetDatabase.SaveAssets();
    }
}
