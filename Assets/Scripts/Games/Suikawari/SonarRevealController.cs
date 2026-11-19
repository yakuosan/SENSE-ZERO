using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the sonar wave effect for Game_Suikawari.
/// 開始時に、シーンのメッシュをワイヤーフレーム表示（SenseZero/SonarWire）に置き換え、
/// ソナーの波の位置・半径・強さをシェーダーのグローバル値として毎フレーム設定する。
/// プレイヤーの子（手元の打撃棒など）は置き換えない。
/// </summary>
public class SonarRevealController : MonoBehaviour
{
    [SerializeField] private Material       wireMaterial;     // SenseZero/SonarWire のマテリアル（未設定ならシェーダーから作る）
    [SerializeField] private ParticleSystem rippleParticle;

    [Header("Wire Colors")]
    [SerializeField] private Color roomColor       = new Color(0.62f, 0.65f, 0.64f);
    [SerializeField] private Color watermelonColor = new Color(0.88f, 0.27f, 0.23f);   // #E0453A（ゲーム 0 の固有色）
    [SerializeField] private Color obstacleColor   = new Color(0.91f, 0.91f, 0.89f);

    [Header("Wave")]
    [SerializeField] private float band     = 0.5f;    // 輪の太さ（m）
    [SerializeField] private float trail    = 3.0f;    // 輪の内側に残る光の長さ（m）
    [SerializeField] private float fadeTime = 0.6f;    // 広がりきった後に消えていく時間

    private float sonarMaxRadius = 5f;
    private float sonarDuration  = 1.5f;

    // Shader global property IDs (cached for performance)
    private static readonly int SonarOriginID = Shader.PropertyToID("_SonarOrigin");
    private static readonly int SonarRadiusID = Shader.PropertyToID("_SonarRadius");
    private static readonly int SonarActiveID = Shader.PropertyToID("_SonarActive");
    private static readonly int SonarBandID   = Shader.PropertyToID("_SonarBand");
    private static readonly int SonarTrailID  = Shader.PropertyToID("_SonarTrail");
    private static readonly int WireColorID   = Shader.PropertyToID("_WireColor");
    private static readonly int SonarFlashID  = Shader.PropertyToID("_SonarFlash");

    private Coroutine activeCoroutine;
    private Coroutine flashCoroutine;

    void Awake()
    {
        Shader.SetGlobalFloat(SonarRadiusID, 0f);
        Shader.SetGlobalFloat(SonarActiveID, 0f);
        Shader.SetGlobalFloat(SonarBandID, band);
        Shader.SetGlobalFloat(SonarTrailID, trail);
        Shader.SetGlobalFloat(SonarFlashID, 0f);
        ConvertScene();
    }

    void OnDestroy()
    {
        // 他のシーンに影響しないよう、グローバル値を戻す
        Shader.SetGlobalFloat(SonarActiveID, 0f);
        Shader.SetGlobalFloat(SonarFlashID, 0f);
    }

    /// <summary>部屋全体を hold 秒だけ見せ、fade 秒で暗闇に戻す（一瞬の光。GameplayRedesign.md §2）。</summary>
    public void Flash(float hold, float fade = 0.4f)
    {
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashRoutine(hold, fade));
    }

    private IEnumerator FlashRoutine(float hold, float fade)
    {
        Shader.SetGlobalFloat(SonarFlashID, 1f);
        yield return new WaitForSeconds(hold);
        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            Shader.SetGlobalFloat(SonarFlashID, 1f - t / fade);
            yield return null;
        }
        Shader.SetGlobalFloat(SonarFlashID, 0f);
        flashCoroutine = null;
    }

    /// <summary>シーンのメッシュをワイヤーフレーム表示に置き換える（プレイヤーの子は除く）。</summary>
    private void ConvertScene()
    {
        if (wireMaterial == null)
        {
            var shader = Shader.Find("SenseZero/SonarWire");
            if (shader == null) { Debug.LogError("[Sonar] SenseZero/SonarWire シェーダーが見つかりません"); return; }
            wireMaterial = new Material(shader);
        }
        var player = GameObject.FindGameObjectWithTag("Player");

        var mats = new System.Collections.Generic.Dictionary<Color, Material>();
        Material MatFor(Color c)
        {
            if (!mats.TryGetValue(c, out var m))
            {
                m = new Material(wireMaterial) { name = "SonarWire_" + ColorUtility.ToHtmlStringRGB(c) };
                m.SetColor(WireColorID, c);
                mats[c] = m;
            }
            return m;
        }

        int count = 0;
        foreach (var r in FindObjectsOfType<MeshRenderer>(true))
        {
            if (player != null && r.transform.IsChildOf(player.transform)) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            mf.sharedMesh = SonarWireMesh.Get(mf.sharedMesh);
            var m = MatFor(ColorFor(r.transform));
            var arr = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = m;
            r.sharedMaterials = arr;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            count++;
        }
        Debug.Log($"[Sonar] {count} 個のメッシュをワイヤーフレーム表示にしました");
    }

    private Color ColorFor(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
        {
            if (p.name == "Watermelon") return watermelonColor;
            if (p.name.StartsWith("Obstacle")) return obstacleColor;
        }
        return roomColor;
    }

    public void SetParams(float maxRadius, float duration)
    {
        sonarMaxRadius = maxRadius;
        sonarDuration  = duration;
    }

    public void TriggerSonar(Vector3 origin) => TriggerSonar(origin, sonarMaxRadius, sonarDuration);

    public void TriggerSonar(Vector3 origin, float maxRadius, float duration)
    {
        if (activeCoroutine != null)
            StopCoroutine(activeCoroutine);

        Shader.SetGlobalVector(SonarOriginID, origin);

        if (rippleParticle != null)
        {
            rippleParticle.transform.position = origin;
            rippleParticle.Play();
        }

        activeCoroutine = StartCoroutine(SonarPulse(origin, maxRadius, duration));
    }

    private IEnumerator SonarPulse(Vector3 origin, float maxRadius, float duration)
    {
        Shader.SetGlobalVector(SonarOriginID, origin);
        Shader.SetGlobalFloat(SonarActiveID, 1f);

        // 広がる
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Shader.SetGlobalFloat(SonarRadiusID, Mathf.Lerp(0f, maxRadius, 1f - (1f - t) * (1f - t)));   // 減速しながら広がる
            yield return null;
        }

        // 消えていく
        elapsed = 0f;
        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            Shader.SetGlobalFloat(SonarActiveID, 1f - Mathf.Clamp01(elapsed / fadeTime));
            yield return null;
        }

        Shader.SetGlobalFloat(SonarRadiusID, 0f);
        Shader.SetGlobalFloat(SonarActiveID, 0f);
        activeCoroutine = null;
    }
}
