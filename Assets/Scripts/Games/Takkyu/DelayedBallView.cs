using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 卓球（時間感覚を奪う検査）の「遅れて見える球」。
/// 物理で動く本物の球（source）の位置を記録し、delay 秒前の位置に自分を置く。
/// 本物の球は見えなくしておき、被験者にはこの遅れた球だけが見える（点滅は使わない）。
/// 本物の球が見えない状態（待機中など）も、同じだけ遅れて反映する。
/// </summary>
public class DelayedBallView : MonoBehaviour
{
    private struct Sample { public float t; public Vector3 pos; public bool visible; }

    [SerializeField] private float delay = 0.2f;

    private Transform source;
    private System.Func<bool> isVisible;
    private readonly List<Sample> history = new List<Sample>(256);
    private Renderer[] renderers;

    public float Delay { get => delay; set => delay = Mathf.Max(0f, value); }

    /// <summary>本物の球の見た目を写した表示用の球を作る（当たり判定も物理も持たない）。</summary>
    public static DelayedBallView Create(Rigidbody ball, System.Func<bool> visible)
    {
        var go = new GameObject("DelayedBall");
        var view = go.AddComponent<DelayedBallView>();
        view.source = ball.transform;
        view.isVisible = visible;
        foreach (var mr in ball.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || !mr.enabled) continue;
            var child = new GameObject(mr.name);
            child.transform.SetParent(go.transform, false);
            child.transform.localPosition = ball.transform.InverseTransformPoint(mr.transform.position);
            child.transform.localRotation = Quaternion.Inverse(ball.transform.rotation) * mr.transform.rotation;
            child.transform.localScale = mr.transform.lossyScale;
            child.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var r = child.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials;
            r.shadowCastingMode = mr.shadowCastingMode;
            mr.enabled = false;            // 本物の球は見えなくする（物理は動き続ける）
        }
        view.renderers = go.GetComponentsInChildren<Renderer>();
        go.transform.position = ball.transform.position;
        return view;
    }

    /// <summary>記録を消す（フェーズの切り替えなどで、前の球の動きが遅れて出ないように）。</summary>
    public void ClearHistory()
    {
        history.Clear();
    }

    void LateUpdate()
    {
        if (source == null) return;
        float now = Time.time;
        history.Add(new Sample { t = now, pos = source.position, visible = isVisible == null || isVisible() });

        // delay 秒前の位置を探して補間する（古すぎる記録は捨てる）
        float target = now - delay;
        while (history.Count > 2 && history[1].t <= target) history.RemoveAt(0);

        Sample a = history[0], b = history.Count > 1 ? history[1] : history[0];
        Vector3 p;
        bool vis;
        if (target <= a.t || b.t <= a.t) { p = a.pos; vis = a.visible; }
        else
        {
            float k = Mathf.InverseLerp(a.t, b.t, target);
            // 大きく飛んだ（テレポートした）ときは補間しない
            p = (b.pos - a.pos).sqrMagnitude > 1f ? (k < 0.5f ? a.pos : b.pos) : Vector3.Lerp(a.pos, b.pos, k);
            vis = k < 0.5f ? a.visible : b.visible;
        }
        // 記録がまだ delay 分たまっていない間は見せない
        if (history[0].t > target) vis = false;

        transform.position = p;
        if (renderers != null)
            foreach (var r in renderers) r.enabled = vis;
    }
}
