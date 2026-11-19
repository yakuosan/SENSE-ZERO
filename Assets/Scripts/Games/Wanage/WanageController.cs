using System.Collections;
using UnityEngine;

/// <summary>
/// Game_Wanage – Spatial sense deprivation via top-down orthographic camera.
/// 真上からの平行投影では、ポールの高さが見えない。手がかりは、低い光が作る影の長さと、高さで大きさが変わる輪だけ。
///   ・マウスで投げる方向を決め、W/S（↑/↓）かホイールで投げる力を合わせ、クリックで投げる
///   ・輪は一定の角度で放物線を描いて飛ぶ。ポールの頂上の高さを下向きに通るとき、輪の内側にポールが入っていれば成功
///   ・低すぎる輪はポールの横に当たり、遠すぎる・近すぎる輪は外れる
///   ・ポールの高さはフェーズごとに変わる（真上からは同じ点にしか見えない）
/// </summary>
public class WanageController : BaseGameController
{
    // ─── Phase Parameters ────────────────────────────────────────────────────
    private static readonly float[]   PhaseLightIntensity = { 1.6f, 1.6f, 0.8f, 0.8f, 0.35f };
    private static readonly int[]     PhasePoleCounts     = { 1, 2, 2, 2, 3 };
    private static readonly bool[]    PhasePolesMoves     = { false, false, false, true, true };
    private static readonly float[]   PhasePoleSpeed      = { 0f, 0f, 0f, 0.6f, 0.8f };
    private static readonly int[]     PhaseThrowTotal     = { 3, 3, 3, 3, 3 };
    // 段階制（2026-10-19）：どの段階も 3 投中 1 投で合格。段階 5 より先は、光を 12% ずつ弱く（下限 0.2）、ポールを 1 割ずつ速くする
    private static readonly int[]     PhasePassRequired   = { 1, 1, 1, 1, 1 };
    private static readonly float[][] PhasePoleHeights    = {
        new[] { 0.60f },
        new[] { 0.45f, 0.90f },
        new[] { 0.80f, 0.50f },
        new[] { 0.60f, 1.00f },
        new[] { 0.40f, 0.75f, 1.00f },
    };

    [Header("Wanage References")]
    [SerializeField] private Light            directionalLight;
    [SerializeField] private Transform[]      poles;              // all 3 poles
    [SerializeField] private GameObject       ringPrefab;
    [SerializeField] private Transform        throwOrigin;        // player "hand" position
    [SerializeField] private Camera           topCamera;
    [SerializeField] private ExamGuideUI      guideUI;
    [SerializeField] private AudioSource      audioSource;
    [SerializeField] private AudioClip        clipIn;
    [SerializeField] private AudioClip        clipMiss;
    [SerializeField] private AudioClip        clipPass;

    [Header("Throw")]
    [SerializeField] private float launchAngle    = 40f;   // 投げ上げる角度（度）
    [SerializeField] private float minPower       = 3.0f;  // 初速（m/s）
    [SerializeField] private float maxPower       = 8.0f;
    [SerializeField] private float powerStep      = 1.2f;  // W/S を押しているときの変化（m/s 毎秒）
    [SerializeField] private float wheelStep      = 0.1f;  // ホイール 1 目盛りの変化
    [SerializeField] private float scalePerHeight = 0.25f; // 高さ 1m あたりの輪の見かけの拡大（平行投影の奥行きの代わり）

    [Header("Ring / Pole（アセットの寸法）")]
    [SerializeField] private float ringInner  = 0.125f;
    [SerializeField] private float ringOuter  = 0.15f;
    [SerializeField] private float shaftRadius = 0.02f;
    [SerializeField] private float catchMargin = 0.045f;   // 成功とみなす余裕（2026-10-19：3cm → 4.5cm。難しすぎたため）

    private int   throwsRemaining;
    private int   throwsSucceeded;
    private int   ringsInFlight;
    private bool  phaseActive  = false;
    private bool  introDone    = false;
    private float power        = 5.5f;
    private float[] poleHeights = new float[0];
    private Coroutine[] moveCoroutines;
    private Vector3[] poleOrigins;
    private LineRenderer aimLine;
    private const float G = 9.81f;

    private HUDController Hud => hudController != null ? hudController : null;

    private const string GuideTitle = "検査 04　奥行き";
    private static readonly string GuideBody = GuideText.Build(
        "空間認識センサーを無効化します。真上視点から棒を特定してください。",
        "真上から見下ろした部屋で、輪をポールに入れる。3 投のうち 1 投入れば段階クリア。",
        new[] { ("マウス", "投げる方向（床の上を指す）"),
                ("W / S / ホイール", "投げる力（POWER）"),
                ("左クリック", "投げる") },
        "真上からは高さが見えない。影の長さがポールの高さ。輪は頂上より上から下りないと入らない。");

    protected override void Start()
    {
        gameIndex = 4;
        gameName  = "WANAGE";
        moveCoroutines = new Coroutine[poles != null ? poles.Length : 0];
        poleOrigins = new Vector3[moveCoroutines.Length];
        for (int i = 0; i < moveCoroutines.Length; i++) poleOrigins[i] = poles[i].localPosition;
        if (topCamera == null) topCamera = Camera.main;
        if (guideUI == null) guideUI = FindObjectOfType<ExamGuideUI>(true);
        CreateAimLine();
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;

        base.Start();

        if (Hud != null)
        {
            Hud.ActivateMode(GameMode.Wanage);
            Hud.UpdatePower(power, minPower, maxPower);
        }
        if (guideUI != null) OpenGuide(true);
        else AfterGuideFirstTime();
    }

    private void CreateAimLine()
    {
        var go = new GameObject("AimLine");
        aimLine = go.AddComponent<LineRenderer>();
        aimLine.positionCount = 2;
        aimLine.widthMultiplier = 0.025f;
        aimLine.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        aimLine.material.SetColor("_BaseColor", new Color(0.24f, 0.50f, 0.94f));   // #3D7FF0
        aimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        aimLine.receiveShadows = false;
    }

    // ─── 説明パネル（表示中は時間を止める）────────────────────────────────────
    private void OpenGuide(bool firstTime)
    {
        Time.timeScale = 0f;
        guideUI.Show(GuideTitle, GuideBody, firstTime, () =>
        {
            Time.timeScale = 1f;
            if (firstTime) AfterGuideFirstTime();
        });
    }

    private void AfterGuideFirstTime()
    {
        introDone = true;
        string intro = ExaminerManager.Instance != null
            ? ExaminerManager.Instance.GetGameIntroComment(gameIndex)
            : "真上視点から棒を特定してください。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
        AnnouncePhase(currentPhase);
    }

    private void AnnouncePhase(int phase)
    {
        if (Hud == null) return;
        int idx = Idx(phase);
        string move = PhasePolesMoves[idx] ? "　動く" : "";
        Hud.ShowPhaseInfo($"STAGE {phase:00}\n<size=70%>ポール {PhasePoleCounts[idx]} 本{move}　{PhaseThrowTotal[idx]} 投中 {PhasePassRequired[idx]} 投で合格</size>");
    }

    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);

        if (directionalLight != null)
            directionalLight.intensity = Mathf.Max(0.2f, PhaseLightIntensity[idx] * Mathf.Pow(0.88f, Over(phase)));

        // ポールの本数と高さ
        int poleCount = Mathf.Min(PhasePoleCounts[idx], poles.Length);
        poleHeights = new float[poles.Length];
        for (int i = 0; i < poles.Length; i++)
        {
            bool on = i < poleCount;
            poles[i].gameObject.SetActive(on);
            if (moveCoroutines[i] != null) { StopCoroutine(moveCoroutines[i]); moveCoroutines[i] = null; }
            poles[i].localPosition = poleOrigins[i];
            if (on)
            {
                poleHeights[i] = PhasePoleHeights[idx][i];
                SetPoleHeight(poles[i], poleHeights[i]);
                if (PhasePolesMoves[idx])
                    moveCoroutines[i] = StartCoroutine(MovePole(poles[i], PhasePoleSpeed[idx] * Mathf.Pow(1.1f, Over(phase)), i));
            }
        }

        throwsRemaining = PhaseThrowTotal[idx];
        throwsSucceeded = 0;
        ringsInFlight   = 0;
        Hud?.UpdateThrows(throwsRemaining, PhaseThrowTotal[idx]);
        phaseActive = true;

        if (introDone) AnnouncePhase(phase);
    }

    /// <summary>ポールの高さを変える（Shaft と Ticks を伸ばし、TopCap を上下に動かす。下端 0.04m は動かさない）。</summary>
    private static void SetPoleHeight(Transform pole, float h)
    {
        const float bottom = 0.04f, baseLen = 0.6f;
        float k = Mathf.Max(0.1f, (h - bottom) / baseLen);
        foreach (var name in new[] { "Shaft", "Ticks" })
        {
            var t = FindChild(pole, name);
            if (t == null) continue;
            t.localScale = new Vector3(1f, k, 1f);
            t.localPosition = new Vector3(t.localPosition.x, bottom - bottom * k, t.localPosition.z);
        }
        var cap = FindChild(pole, "TopCap");
        if (cap != null) cap.localPosition = new Vector3(cap.localPosition.x, h - (bottom + baseLen), cap.localPosition.z);
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        if (Input.GetKeyDown(KeyCode.H) && guideUI != null && !guideUI.IsOpen)
        {
            OpenGuide(false);
            return;
        }

        HandlePower();
        Vector3 target;
        bool hasTarget = AimPoint(out target);
        UpdateAimLine(hasTarget, target);

        if (phaseActive && hasTarget && throwsRemaining > 0 && Input.GetMouseButtonDown(0))
            Throw(target);
    }

    private void HandlePower()
    {
        float d = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))   d += powerStep * Time.deltaTime;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) d -= powerStep * Time.deltaTime;
        float wheel = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(wheel) > 0.001f) d += Mathf.Sign(wheel) * wheelStep;
        if (d == 0f) return;
        power = Mathf.Clamp(power + d, minPower, maxPower);
        Hud?.UpdatePower(power, minPower, maxPower);
    }

    /// <summary>マウスが指す床の上の点（平行投影のカメラから真下へ）。</summary>
    private bool AimPoint(out Vector3 p)
    {
        p = Vector3.zero;
        if (topCamera == null) return false;
        Ray ray = topCamera.ScreenPointToRay(Input.mousePosition);
        if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
        float t = -ray.origin.y / ray.direction.y;
        if (t < 0f) return false;
        p = ray.origin + ray.direction * t;
        return true;
    }

    private void UpdateAimLine(bool show, Vector3 target)
    {
        if (aimLine == null) return;
        aimLine.enabled = show && phaseActive && throwsRemaining > 0 && throwOrigin != null;
        if (!aimLine.enabled) return;
        Vector3 a = throwOrigin.position; a.y = 0.01f;
        Vector3 dir = target - a; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) { aimLine.enabled = false; return; }
        aimLine.SetPosition(0, a);
        aimLine.SetPosition(1, a + dir.normalized * 1.2f);   // 方向だけを示す（届く距離は示さない）
    }

    // ─── Throw ────────────────────────────────────────────────────────────────
    private void Throw(Vector3 target)
    {
        if (ringPrefab == null || throwOrigin == null) { Debug.LogWarning("[Wanage] ringPrefab か throwOrigin が未設定です"); return; }
        Vector3 from = throwOrigin.position;
        Vector3 flat = target - from; flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) return;
        flat.Normalize();
        float a = launchAngle * Mathf.Deg2Rad;
        Vector3 v = flat * (power * Mathf.Cos(a)) + Vector3.up * (power * Mathf.Sin(a));

        throwsRemaining--;
        SZAudio.Play(SZAudio.Sfx.Throw);
        ringsInFlight++;
        Hud?.UpdateThrows(throwsRemaining, PhaseThrowTotal[Idx(currentPhase)]);

        GameObject ring = Instantiate(ringPrefab, from, Quaternion.identity);
        StartCoroutine(FlyRing(ring.transform, from, v));
    }

    /// <summary>
    /// 輪を飛ばす。軌道は「投げてからの時間」で直接求める（フレームの間隔に左右されない）。
    /// ポールの頂上の高さを通る瞬間は、放物線の方程式を解いて正確に求める。
    /// ポールに弾かれたときは、その位置と速度から新しい放物線を始める。
    /// </summary>
    private IEnumerator FlyRing(Transform ring, Vector3 startPos, Vector3 startVel)
    {
        float spin = Random.Range(-360f, 360f);
        Vector3 p0 = startPos, v0 = startVel;   // 今の放物線の始点と初速
        float tPrev = 0f, tCur = 0f;
        var hitSide = new bool[poles.Length];

        while (true)
        {
            tPrev = tCur;
            tCur += Time.deltaTime;
            Vector3 pos = PointAt(p0, v0, tCur);
            ring.position = pos;
            ring.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
            ring.localScale = Vector3.one * (1f + Mathf.Max(0f, pos.y) * scalePerHeight);

            bool deflected = false;
            for (int i = 0; i < poles.Length && !deflected; i++)
            {
                if (!poles[i].gameObject.activeInHierarchy) continue;
                float top = poleHeights[i];
                Vector3 c = poles[i].position;

                // 頂上の高さを下向きに通る時刻（放物線の下りの解）
                float disc = v0.y * v0.y + 2f * G * (p0.y - top);
                if (disc >= 0f)
                {
                    float tTop = (v0.y + Mathf.Sqrt(disc)) / G;
                    if (tTop > tPrev && tTop <= tCur)
                    {
                        Vector3 cross = PointAt(p0, v0, tTop);
                        float r = Vector2.Distance(new Vector2(cross.x, cross.z), new Vector2(c.x, c.z));
                        if (r <= ringInner - shaftRadius + catchMargin)
                        {
                            yield return StartCoroutine(SlideDown(ring, new Vector3(c.x, top, c.z), poles[i]));
                            OnRingIn();
                            yield break;
                        }
                        if (r <= ringOuter + shaftRadius)
                        {
                            // 頂上の縁に当たって弾かれる
                            Vector3 vel = VelocityAt(v0, tTop);
                            p0 = cross; v0 = new Vector3(-vel.x * 0.3f, 0.5f, -vel.z * 0.3f);
                            tPrev = tCur = 0f;
                            deflected = true;
                            continue;
                        }
                    }
                }

                // 頂上より低い高さで、輪の帯がポールに重なったら横に当たる
                if (!hitSide[i] && pos.y < top)
                {
                    float r = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(c.x, c.z));
                    if (r < ringOuter + shaftRadius && r > ringInner - shaftRadius)
                    {
                        hitSide[i] = true;
                        Vector3 vel = VelocityAt(v0, tCur);
                        p0 = pos; v0 = new Vector3(-vel.x * 0.2f, Mathf.Min(vel.y, 0f), -vel.z * 0.2f);
                        tPrev = tCur = 0f;
                        deflected = true;
                    }
                }
            }

            if (pos.y <= 0.0075f)
            {
                ring.position = new Vector3(pos.x, 0.0075f, pos.z);
                ring.localScale = Vector3.one;
                OnRingMiss();
                Destroy(ring.gameObject, 1.5f);
                yield break;
            }
            yield return null;
        }
    }

    private static Vector3 PointAt(Vector3 p0, Vector3 v0, float t) =>
        p0 + v0 * t + 0.5f * G * t * t * Vector3.down;

    private static Vector3 VelocityAt(Vector3 v0, float t) =>
        v0 + G * t * Vector3.down;

    /// <summary>入った輪を、ポールに沿って台座まで落とす（動くポールにも付いていく）。</summary>
    private IEnumerator SlideDown(Transform ring, Vector3 start, Transform pole)
    {
        float y = start.y, vy = 0f;
        while (y > 0.06f)
        {
            vy -= G * Time.deltaTime;
            y = Mathf.Max(0.06f, y + vy * Time.deltaTime);
            Vector3 c = pole.position;
            ring.position = new Vector3(c.x, y, c.z);
            ring.localScale = Vector3.one * (1f + y * scalePerHeight);
            yield return null;
        }
        ring.SetParent(pole, true);
        Destroy(ring.gameObject, 2.5f);
    }

    private void OnRingIn()
    {
        if (!phaseActive) return;
        throwsSucceeded++;
        ringsInFlight = Mathf.Max(0, ringsInFlight - 1);
        PlaySfx(clipIn);
        SZAudio.Play(SZAudio.Sfx.RingIn);
        Hud?.ShowToast("IN", new Color(0.24f, 0.50f, 0.94f), 1.2f);   // #3D7FF0
        CheckPhaseEnd();
    }

    private void OnRingMiss()
    {
        if (!phaseActive) return;
        ringsInFlight = Mathf.Max(0, ringsInFlight - 1);
        PlaySfx(clipMiss);
        SZAudio.Play(SZAudio.Sfx.RingMiss);
        Hud?.ShowToast("MISS", new Color(0.72f, 0.73f, 0.72f), 1.0f);
        CheckPhaseEnd();
    }

    private void CheckPhaseEnd()
    {
        int required = PhasePassRequired[Idx(currentPhase)];
        if (throwsSucceeded >= required || (throwsRemaining <= 0 && ringsInFlight == 0))
            StartCoroutine(EvaluateAfter(0.8f));
    }

    private IEnumerator EvaluateAfter(float delay)
    {
        if (!phaseActive) yield break;
        phaseActive = false;
        yield return new WaitForSeconds(delay);
        int required = PhasePassRequired[Idx(currentPhase)];
        currentScore = throwsSucceeded * currentPhase * 100 + throwsRemaining * 50;
        if (throwsSucceeded >= required) StartCoroutine(PassCelebration());
        else OnFail();
    }

    private IEnumerator PassCelebration()
    {
        // 部屋の中心を軸に、カメラを一瞬傾けて、高さのある空間を見せる
        if (topCamera != null)
        {
            // 回転の中心：最初のポールのソケット（部屋の中心）の床
            Vector3 pivot = (poles.Length > 0 && poles[0].parent != null) ? poles[0].parent.position : Vector3.zero;
            pivot.y = 0f;
            Vector3 p0 = topCamera.transform.position;
            Quaternion r0 = topCamera.transform.rotation;
            float angle = 0f;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float a = Mathf.SmoothStep(0f, -40f, t / 0.6f);
                topCamera.transform.RotateAround(pivot, Vector3.right, a - angle);
                angle = a;
                yield return null;
            }
            PlaySfx(clipPass);
            Hud?.ShowToast("CLEAR", new Color(0.24f, 0.50f, 0.94f), 1.4f);
            yield return new WaitForSeconds(1.4f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float a = Mathf.SmoothStep(-40f, 0f, t / 0.6f);
                topCamera.transform.RotateAround(pivot, Vector3.right, a - angle);
                angle = a;
                yield return null;
            }
            topCamera.transform.SetPositionAndRotation(p0, r0);
        }
        OnPass();
    }

    // ─── Pole Movement ────────────────────────────────────────────────────────
    private IEnumerator MovePole(Transform pole, float speed, int index)
    {
        float dir   = (index % 2 == 0) ? 1f : -1f;
        float range = 1.5f;
        Vector3 origin = pole.localPosition;
        while (true)
        {
            pole.localPosition += Vector3.right * dir * speed * Time.deltaTime;
            if (Mathf.Abs(pole.localPosition.x - origin.x) >= range) dir *= -1f;
            yield return null;
        }
    }

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
