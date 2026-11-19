using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 卓球（時間感覚を奪う検査）のストロボ表示。
/// 時間は止めずに、画面だけを閃光のタイミングでしか更新しない（コマ送り）。
///   ・部屋を映すカメラ（mainCam）は RenderTexture に描き、閃光のときだけ有効にする。間の時間は最後のコマのまま。
///   ・ラケットだけは別のカメラ（racketCam）で毎フレーム描く。その奥に、最後のコマを貼った板を置く。
///   ・閃光の瞬間は、ColorAdjustments の露出を上げた明るいコマを一瞬見せ、すぐ通常の明るさのコマに差し替える。
/// 間隔が長いほど見えるコマが減るので、難しくなる。
/// </summary>
public class StrobeController : MonoBehaviour
{
    public const int RacketLayer = 30;   // ラケットだけを描くレイヤー
    public const int ScreenLayer = 31;   // 最後のコマを貼った板のレイヤー

    [SerializeField] private Camera mainCam;
    [SerializeField] private Volume ppVolume;
    [SerializeField] private float  flashExposure = 2.0f;   // 閃光のコマの露出（EV）
    [SerializeField] private float  flashHold     = 0.035f; // 閃光のコマを見せる時間

    private float interval = 0.2f;     // set per phase
    private bool  isRunning;
    private Coroutine strobeCoroutine;
    private ColorAdjustments colorAdj;
    private RenderTexture rt;
    private Camera racketCam;
    private Transform screenQuad;
    private bool ready;

    /// <summary>コマが更新されるたびに呼ばれる（残像の位置の更新に使う）。</summary>
    public event Action OnFrame;

    public bool IsRunning => isRunning;

    void Awake()
    {
        if (ppVolume == null) ppVolume = FindObjectOfType<Volume>();
        if (ppVolume != null && ppVolume.profile != null) ppVolume.profile.TryGet(out colorAdj);
    }

    /// <summary>カメラとラケットを受け取り、二重のカメラの仕組みを作る。</summary>
    public void Setup(Camera cam, Transform racketRoot)
    {
        if (ready) return;
        mainCam = cam != null ? cam : Camera.main;
        if (mainCam == null) { Debug.LogError("[Strobe] カメラが見つかりません"); return; }

        rt = new RenderTexture(Mathf.Max(Screen.width, 640), Mathf.Max(Screen.height, 360), 24) { name = "StrobeFrame" };
        mainCam.targetTexture = rt;
        mainCam.cullingMask &= ~((1 << RacketLayer) | (1 << ScreenLayer));

        // ラケット用のカメラ（同じ位置・画角で、画面に直接描く）
        var go = new GameObject("RacketCamera");
        go.transform.SetParent(mainCam.transform, false);
        racketCam = go.AddComponent<Camera>();
        racketCam.CopyFrom(mainCam);
        racketCam.targetTexture = null;
        racketCam.cullingMask = (1 << RacketLayer) | (1 << ScreenLayer);
        racketCam.clearFlags = CameraClearFlags.SolidColor;
        racketCam.backgroundColor = Color.black;
        var data = racketCam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;

        // 最後のコマを貼る板（ラケット用カメラの奥いっぱい）
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.name = "StrobeScreen";
        quad.layer = ScreenLayer;
        quad.transform.SetParent(go.transform, false);
        float d = Mathf.Min(racketCam.farClipPlane * 0.9f, 50f);
        float h = 2f * d * Mathf.Tan(racketCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        quad.transform.localPosition = new Vector3(0f, 0f, d);
        quad.transform.localScale = new Vector3(h * racketCam.aspect, h, 1f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "StrobeScreen" };
        mat.SetTexture("_BaseMap", rt);
        quad.GetComponent<MeshRenderer>().sharedMaterial = mat;
        screenQuad = quad.transform;

        if (racketRoot != null)
            foreach (var t in racketRoot.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = RacketLayer;

        ready = true;
    }

    void LateUpdate()
    {
        // 画面サイズが変わったら、板の大きさを合わせる
        if (!ready || racketCam == null) return;
        float d = screenQuad.localPosition.z;
        float h = 2f * d * Mathf.Tan(racketCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        screenQuad.localScale = new Vector3(h * racketCam.aspect, h, 1f);
    }

    public void SetInterval(float newInterval)
    {
        interval = Mathf.Max(0.05f, newInterval);
    }

    public void StartStrobe()
    {
        isRunning = true;
        if (strobeCoroutine != null) StopCoroutine(strobeCoroutine);
        strobeCoroutine = StartCoroutine(StrobeLoop());
    }

    /// <summary>ストロボを止めて、ふつうの連続した映像に戻す。</summary>
    public void StopStrobe()
    {
        isRunning = false;
        if (strobeCoroutine != null)
        {
            StopCoroutine(strobeCoroutine);
            strobeCoroutine = null;
        }
        SetExposure(0f);
        if (mainCam != null) mainCam.enabled = true;
    }

    private IEnumerator StrobeLoop()
    {
        var wait = new WaitForEndOfFrame();
        while (isRunning)
        {
            float start = Time.unscaledTime;

            // 閃光のコマ
            SetExposure(flashExposure);
            if (mainCam != null) mainCam.enabled = true;
            OnFrame?.Invoke();
            yield return wait;
            yield return new WaitForSecondsRealtime(flashHold);

            // 通常の明るさのコマを 1 枚描いて止める（次の閃光まで、このコマが見え続ける）
            SetExposure(0f);
            yield return null;
            yield return wait;
            if (mainCam != null && isRunning) mainCam.enabled = false;

            float rest = interval - (Time.unscaledTime - start);
            if (rest > 0f) yield return new WaitForSecondsRealtime(rest);
        }
    }

    private void SetExposure(float ev)
    {
        if (colorAdj != null) colorAdj.postExposure.value = ev;
    }

    /// <summary>合格の演出：ストロボを止め、なめらかな時間を少しだけ見せる。</summary>
    public IEnumerator SmoothTimeCelebration(float duration)
    {
        StopStrobe();
        yield return new WaitForSecondsRealtime(duration);
    }

    void OnDestroy()
    {
        if (mainCam != null) mainCam.targetTexture = null;
        if (rt != null) rt.Release();
    }
}
