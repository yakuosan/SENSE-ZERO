#if UNITY_EDITOR   // 撮影専用。製品のビルドには含めない
using UnityEngine;

/// <summary>
/// 企画書の動画用：撮影中に毎フレーム Tick を呼ぶだけの入れ物（エディターでの撮影専用）。
/// プレイヤーの動かし方は、撮影する側が Tick に入れる。
/// </summary>
public class SZDemoBot : MonoBehaviour
{
    public static System.Action Tick;

    public static void Ensure()
    {
        if (FindObjectOfType<SZDemoBot>() == null) new GameObject("SZDemoBot").AddComponent<SZDemoBot>();
    }

    void Update() => Tick?.Invoke();
    void OnDestroy() => Tick = null;
}
#endif
