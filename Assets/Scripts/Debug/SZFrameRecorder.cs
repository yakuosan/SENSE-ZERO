#if UNITY_EDITOR   // 撮影専用。製品のビルドには含めない
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// 企画書の動画用：再生中の画面を 1 コマずつ JPG に書き出す（エディターでの撮影専用）。
/// Time.captureFramerate で時間の進みをコマ数に合わせるので、重い場面でもなめらかな動画になる。
/// 使い方：SZFrameRecorder.Begin(フォルダ, fps, 秒数)。終わると自分で消える。
/// </summary>
public class SZFrameRecorder : MonoBehaviour
{
    private string folder;
    private int frames, done;
    private int fps;

    public static bool IsRecording { get; private set; }
    public static int Done { get; private set; }

    public static SZFrameRecorder Begin(string folder, int fps, float seconds)
    {
        var go = new GameObject("SZFrameRecorder");
        DontDestroyOnLoad(go);   // エンディング → 最後の画面のように、シーンをまたいで撮り続ける
        var r = go.AddComponent<SZFrameRecorder>();
        r.folder = folder;
        r.fps = fps;
        r.frames = Mathf.RoundToInt(fps * seconds);
        Directory.CreateDirectory(folder);
        foreach (var f in Directory.GetFiles(folder, "*.jpg")) File.Delete(f);
        Time.captureFramerate = fps;
        IsRecording = true;
        Done = 0;
        r.StartCoroutine(r.Run());
        return r;
    }

    private IEnumerator Run()
    {
        var wait = new WaitForEndOfFrame();
        while (done < frames)
        {
            yield return wait;
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, $"f{done:00000}.jpg"), tex.EncodeToJPG(92));
            Destroy(tex);
            done++;
            Done = done;
        }
        Time.captureFramerate = 0;
        IsRecording = false;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (IsRecording) { Time.captureFramerate = 0; IsRecording = false; }
    }
}
#endif
