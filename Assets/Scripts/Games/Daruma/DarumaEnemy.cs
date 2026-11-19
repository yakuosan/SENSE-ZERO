using System.Collections;
using UnityEngine;

/// <summary>
/// ダルマ（聴覚の検査）の鬼。Docs/GameplayRedesign.md §1（2026-10-19 に作り直し）。
/// 音の無い検査室で、鬼の「だるまさんがころんだ」を、奥の壁の 10 個のランプ（ChantBoard）が光で唱える。
///   1. 唱え声：ランプが 1 つずつ灯る。進み方は毎回変わる（一定・加速・減速・終盤で急に速く）
///   2. 予備動作：10 個目のあと、肩から体を大きくひねり、首が先に回る
///   3. 振り返り：体ごとゆっくり振り返る。振り返り終えてから猶予のあとに動いていたら捕まえる
///   4. 背を戻す：ランプが消える
/// 段階が上がると、唱え声の進み方の変化が大きくなり、途中で止まるフェイント（唱え声）や、
/// 予備動作を途中でやめるフェイントが入る。プレイヤーは光と体の動きを読んで止まる。
/// </summary>
public class DarumaEnemy : MonoBehaviour
{
    /// <summary>段階ごとの唱え声の設定（DarumaController が渡す）。</summary>
    public struct ChantSettings
    {
        public float durationMin, durationMax;   // 10 文字を唱え終えるまでの時間（秒）
        public float variance;                   // 進み方の変化の大きさ（0 = 一定、1 = 大きく変わる）
        public float pauseChance;                // 唱え声が途中で止まるフェイントの確率
        public float windupFakeChance;           // 予備動作を途中でやめるフェイントの確率
        public float windupTime;                 // 予備動作の長さ（秒）
    }

    [Header("References")]
    [SerializeField] private DarumaController controller;
    [SerializeField] private Transform         playerTransform;
    [SerializeField] private Renderer          enemyRenderer;   // 頭のセンサー帯（振り返っている間は赤く光る）
    [SerializeField] private Transform         neckBone;        // 首（予備動作で体より先に回る）
    [SerializeField] private Transform         shadowObject;    // 互換のため（今は使わない）
    [SerializeField] private ChantBoard        chantBoard;

    [Header("Motion")]
    [SerializeField] private float windupBodyAngle = 35f;   // 予備動作で体をひねる角度
    [SerializeField] private float windupNeckAngle = 30f;   // 首がさらに先行して回る角度
    [SerializeField] private float turnTime        = 0.25f; // 振り返る動き
    [SerializeField] private float turnBackTime    = 0.4f;  // 背を戻す動き
    [SerializeField] private float facingDuration  = 1.2f;  // 振り返っている時間
    [SerializeField] private float reactionGrace   = 0.2f;  // 振り返り終えてから、止まるまでの猶予
    [SerializeField] private float restBetween     = 0.6f;  // 背を戻してから、次の唱え声までの間

    [Header("Debug")]
    [SerializeField] private bool logStates = false;   // 確認用：状態が変わるたびに Console に出す

    private void Log(string s)
    {
        if (logStates) Debug.Log($"[Oni] t={Time.time:0.00} {s} yaw={transform.eulerAngles.y:0}");
    }

    private ChantSettings settings = new ChantSettings
    {
        durationMin = 4f, durationMax = 5f, variance = 0.1f, windupTime = 0.6f,
    };

    private bool isFacing;
    private bool isRunning;
    private Coroutine patternCoroutine;
    private Quaternion restRotation;
    private FPSController playerFps;
    private MaterialPropertyBlock mpb;
    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

    public bool IsFacing => isFacing;

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
        restRotation = transform.rotation;
        if (controller == null) controller = FindObjectOfType<DarumaController>();
        if (chantBoard == null) chantBoard = FindObjectOfType<ChantBoard>(true);
        if (playerTransform == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player) playerTransform = player.transform;
        }
        if (playerTransform != null) playerFps = playerTransform.GetComponent<FPSController>();
    }

    public void Configure(ChantSettings s) => settings = s;

    public void StartPattern()
    {
        StopPattern();
        isRunning = true;
        patternCoroutine = StartCoroutine(Pattern());
    }

    public void StopPattern()
    {
        isRunning = false;
        if (patternCoroutine != null) StopCoroutine(patternCoroutine);
        patternCoroutine = null;
        isFacing = false;
        transform.rotation = restRotation;
        if (neckBone != null) neckBone.localRotation = Quaternion.identity;
        chantBoard?.SetLit(0);
        SetEmissiveFacing(false);
    }

    // ─── 1 回の唱え声 → 予備動作 → 振り返り ──────────────────────────────────
    private IEnumerator Pattern()
    {
        yield return new WaitForSeconds(1.0f);
        while (isRunning)
        {
            Log("唱え声を始める");
            yield return Chant(0);
            Log("唱え声おわり → 予備動作");

            // 予備動作（フェイントなら途中でやめ、唱え声の終わり 3 文字を唱え直す）
            float side = Random.value < 0.5f ? -1f : 1f;
            if (Random.value < settings.windupFakeChance)
            {
                yield return Windup(side, 0.55f, settings.windupTime * 0.6f);
                yield return Rotate(transform.rotation, restRotation, 0.35f, true);
                yield return Chant(7);
            }
            yield return Windup(side, 1f, settings.windupTime);

            // 振り返り（体ごと、ゆっくり）
            Quaternion from = transform.rotation;
            Quaternion facing = restRotation;
            if (playerTransform != null)
            {
                Vector3 d = playerTransform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) facing = Quaternion.LookRotation(d);
            }
            Log("予備動作おわり → 振り返る");
            chantBoard?.SetAllBright(true);
            yield return Rotate(from, facing, turnTime, true);
            isFacing = true;
            Log("振り返った");
            SetEmissiveFacing(true);

            // 振り返っている間、猶予の後に動いていたら捕まえる（1 回の振り返りで 1 回だけ）
            bool caught = false;
            for (float t = 0f; t < facingDuration; t += Time.deltaTime)
            {
                if (!caught && t > reactionGrace && playerFps != null && playerFps.IsMoving())
                {
                    caught = true;
                    controller?.OnCaught();
                }
                yield return null;
            }

            // 背を戻す
            Log("背を戻す");
            isFacing = false;
            SetEmissiveFacing(false);
            chantBoard?.SetLit(0);
            yield return Rotate(transform.rotation, restRotation, turnBackTime, true);
            yield return new WaitForSeconds(restBetween);
        }
    }

    /// <summary>唱え声：from 個目の次から 10 個目まで、ランプを 1 つずつ灯す。</summary>
    private IEnumerator Chant(int from)
    {
        int n = chantBoard != null && chantBoard.Count > 0 ? chantBoard.Count : 10;
        float total = Random.Range(settings.durationMin, settings.durationMax) * (n - from) / n;
        float[] steps = ChantSteps(n - from, total);
        int pauseAt = Random.value < settings.pauseChance ? Random.Range(Mathf.Max(from + 1, 4), n - 2) : -1;
        chantBoard?.SetLit(from);
        for (int i = 0; i < steps.Length; i++)
        {
            yield return new WaitForSeconds(steps[i]);
            int lit = from + i + 1;
            chantBoard?.SetLit(lit);
            if (lit == pauseAt) yield return new WaitForSeconds(Random.Range(0.7f, 1.3f));   // 途中で止まるフェイント
        }
    }

    /// <summary>
    /// 1 文字ずつの間隔。進み方（一定・加速・減速・終盤で急に速く）を毎回選び、variance の大きさで混ぜる。
    /// 合計が total になるようにそろえる。
    /// </summary>
    private float[] ChantSteps(int count, float total)
    {
        int kind = Random.Range(0, 4);
        var w = new float[count];
        float sum = 0f;
        for (int i = 0; i < count; i++)
        {
            float u = count > 1 ? (float)i / (count - 1) : 0f;
            float shape = kind switch
            {
                1 => Mathf.Lerp(1.4f, 0.6f, u),             // 加速
                2 => Mathf.Lerp(0.7f, 1.3f, u),             // 減速
                3 => u > 0.6f ? 0.4f : 1.3f,                // 終盤で急に速く
                _ => 1f,                                    // 一定
            };
            float f = Mathf.Lerp(1f, shape, settings.variance) * (1f + Random.Range(-0.12f, 0.12f) * settings.variance);
            w[i] = Mathf.Max(0.05f, f);
            sum += w[i];
        }
        for (int i = 0; i < count; i++) w[i] = w[i] / sum * total;
        return w;
    }

    /// <summary>予備動作：肩から体を side の向きにひねり、首はさらに先に回る。amount は 0〜1（フェイントは途中まで）。</summary>
    private IEnumerator Windup(float side, float amount, float duration)
    {
        Quaternion from = transform.rotation;
        Quaternion to = restRotation * Quaternion.Euler(0f, side * windupBodyAngle * amount, 0f);
        Quaternion neckTo = Quaternion.Euler(0f, side * windupNeckAngle * amount, 0f);   // 首を上下の軸（Unity の Y）まわりに回す
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            transform.rotation = Quaternion.Slerp(from, to, k);
            if (neckBone != null) neckBone.localRotation = Quaternion.Slerp(Quaternion.identity, neckTo, Mathf.Clamp01(k * 1.6f));
            yield return null;
        }
        transform.rotation = to;
    }

    private IEnumerator Rotate(Quaternion from, Quaternion to, float duration, bool resetNeck)
    {
        Quaternion neck0 = neckBone != null ? neckBone.localRotation : Quaternion.identity;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            transform.rotation = Quaternion.Slerp(from, to, k);
            if (resetNeck && neckBone != null) neckBone.localRotation = Quaternion.Slerp(neck0, Quaternion.identity, k);
            yield return null;
        }
        transform.rotation = to;
        if (resetNeck && neckBone != null) neckBone.localRotation = Quaternion.identity;
    }

    private void SetEmissiveFacing(bool on)
    {
        if (enemyRenderer == null) return;
        enemyRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(EmissionColorID, on ? new Color(0.88f, 0.27f, 0.23f) * 4f : Color.black);   // #E0453A
        enemyRenderer.SetPropertyBlock(mpb);
    }

    // タッチの判定：振り返っていない間に触れたら成功
    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || controller == null) return;
        if (!isFacing) controller.OnTagSuccess();
        else controller.OnCaught();
    }
}
