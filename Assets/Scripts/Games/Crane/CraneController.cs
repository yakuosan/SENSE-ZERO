using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Game_Wanage（奥行きの検査）を、輪投げからクレーンに置き換えたもの（Docs/GameplayRedesign.md §4、2026-10-27）。
/// 真上の平行投影カメラでは、台の高さが見えない。手がかりは、横から差す低い光が作る影の長さと、
/// 下りるほど大きく見えるアーム、そして箱の影に近づいていくアームの影。
///   ・WASD でアームを動かし、箱の真上に合わせる
///   ・クリック（または Space）を押している間、アームが一定の速さで下りる。離した高さでつかむ
///   ・つかめるのは、箱の上面からの高さが「つかめる幅」の中のときだけ。下ろしすぎると箱に当たって失敗
///   ・失敗したら「2.4 cm 高い」のように、ずれを出す
/// 台・箱・アームは、共通の材質で実行時に組み立てる（Unity の基本形状。顔・汚れなどは無い）。
/// </summary>
public class CraneController : BaseGameController
{
    // ─── 段階の表 ──────────────────────────────────────────────────────────
    private static readonly float[][] PhaseHeights = {        // 台の高さ（m）
        new[] { 0.80f },
        new[] { 0.50f, 1.10f },
        new[] { 0.70f, 0.95f },
        new[] { 0.55f, 0.80f, 1.05f },
        new[] { 0.60f, 0.72f, 0.86f },
    };
    private static readonly Vector2[] Spots = {                 // 台を置く位置（x, z）
        new Vector2(0.4f, 6.4f), new Vector2(-1.6f, 7.6f), new Vector2(1.9f, 4.9f),
    };
    private static readonly float[] PhaseWindow  = { 0.08f, 0.07f, 0.06f, 0.05f, 0.045f };  // つかめる幅（m）
    private static readonly float[] PhaseDescent = { 0.45f, 0.50f, 0.55f, 0.60f, 0.70f };   // 下りる速さ（m/s）
    private static readonly float[] PhaseLight   = { 1.6f, 1.4f, 1.0f, 0.8f, 0.6f };        // 光の強さ（影の濃さ）
    private static readonly bool[]  PhaseMoves   = { false, false, false, true, true };
    private const int Tries = 3;
    // 段階 5 より先は、幅を 1 割ずつ狭め（下限 3cm）、下りる速さを 1 割ずつ上げ、光を 1 割ずつ弱める（下限 0.35）

    [Header("References")]
    [SerializeField] private Light       directionalLight;
    [SerializeField] private Camera      topCamera;
    [SerializeField] private ExamGuideUI guideUI;
    [SerializeField] private Material    platformMaterial;
    [SerializeField] private Material    boxMaterial;
    [SerializeField] private Material    armMaterial;
    [SerializeField] private Material    accentMaterial;

    [Header("Arm")]
    [SerializeField] private float armTop      = 2.4f;   // 待機の高さ（ヘッドの下面）
    [SerializeField] private float moveSpeed   = 1.1f;
    [SerializeField] private float grabRadius  = 0.08f;  // 箱の中心からこの範囲にヘッドがあれば、つかめる位置
    [SerializeField] private float growPerMeter = 0.22f; // 下りた 1m あたりの見かけの拡大（平行投影の奥行きの代わり）
    [SerializeField] private Vector2 boundsX = new Vector2(-3.7f, 3.7f);
    [SerializeField] private Vector2 boundsZ = new Vector2(2.4f, 9.7f);

    private const float BoxSize = 0.24f;
    private const float PlatformSize = 0.5f;

    private enum ArmState { Idle, Descending, Resolving }
    private ArmState armState = ArmState.Idle;

    private Transform arm, head, cable;
    private readonly List<Transform> claws = new List<Transform>();
    private readonly List<Transform> platforms = new List<Transform>();
    private readonly List<Transform> boxes = new List<Transform>();
    private readonly List<Coroutine> movers = new List<Coroutine>();
    private int  triesLeft;
    private bool phaseActive;
    private bool introDone;

    private HUDController Hud => hudController != null ? hudController : null;

    private const string GuideTitle = "検査 04　奥行き";
    private static readonly string GuideBody = GuideText.Build(
        "空間認識センサーを無効化します。真上視点から高さを推定してください。",
        "真上から見下ろした部屋で、台の上の箱をアームでつかむ。3 回のうち 1 回つかめば段階クリア。",
        new[] { ("W / A / S / D", "アームを動かす"),
                ("クリック（押し続ける）", "アームを下ろす"),
                ("離す", "その高さでつかむ") },
        "影が長い台ほど高い。下りるほどアームは大きく見え、アームの影は箱の影に近づく。");

    private float Window(int stage)  => Mathf.Max(0.03f, PhaseWindow[Idx(stage)] * Mathf.Pow(0.9f, Over(stage)));
    private float Descent(int stage) => PhaseDescent[Idx(stage)] * Mathf.Pow(1.1f, Over(stage));
    private float LightLevel(int stage) => Mathf.Max(0.35f, PhaseLight[Idx(stage)] * Mathf.Pow(0.9f, Over(stage)));

    protected override void Start()
    {
        gameIndex = 4;
        gameName  = "CRANE";
        if (topCamera == null) topCamera = Camera.main;
        if (guideUI == null) guideUI = FindObjectOfType<ExamGuideUI>(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        BuildArm();

        base.Start();

        if (Hud != null)
        {
            Hud.ActivateMode(GameMode.Crane);
            Hud.UpdateThrows(triesLeft, Tries);
        }
        if (guideUI != null) OpenGuide(true);
        else AfterGuideFirstTime();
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
            : "真上視点から高さを推定してください。";
        if (examinerTextUI != null) examinerTextUI.Show(intro);
        AnnouncePhase(currentPhase);
    }

    private void AnnouncePhase(int phase)
    {
        if (Hud == null) return;
        string move = PhaseMoves[Idx(phase)] ? "　台が動く" : "";
        Hud.ShowPhaseInfo($"STAGE {phase:00}\n<size=70%>つかめる幅 {Window(phase) * 100f:0} cm　{Tries} 回中 1 回{move}</size>");
    }

    // ─── 段階の組み立て ───────────────────────────────────────────────────────
    protected override void OnPhaseStart(int phase)
    {
        int idx = Idx(phase);
        foreach (var c in movers) if (c != null) StopCoroutine(c);
        movers.Clear();
        foreach (var p in platforms) if (p != null) Destroy(p.gameObject);
        platforms.Clear();
        if (head != null)   // 前の段階でつかんだ箱を外す
            foreach (Transform c in head) if (c.name == "Box") Destroy(c.gameObject);
        boxes.Clear();

        if (directionalLight != null) directionalLight.intensity = LightLevel(phase);

        // 台の高さは、表の値を少しだけ揺らし、並び順も入れ替える（覚えるだけでは解けないように）
        var heights = new List<float>(PhaseHeights[idx]);
        for (int i = 0; i < heights.Count; i++) heights[i] += Random.Range(-0.04f, 0.04f);
        for (int i = heights.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (heights[i], heights[j]) = (heights[j], heights[i]); }
        for (int i = 0; i < heights.Count; i++)
        {
            var pf = BuildPlatform(Spots[i], heights[i]);
            platforms.Add(pf);
            if (PhaseMoves[idx]) movers.Add(StartCoroutine(MovePlatform(pf, 0.3f * Mathf.Pow(1.1f, Over(phase)), i)));
        }

        triesLeft = Tries;
        Hud?.UpdateThrows(triesLeft, Tries);
        ResetArm(new Vector3(0f, armTop, 3.2f));
        armState = ArmState.Idle;
        phaseActive = true;
        if (introDone) AnnouncePhase(phase);
    }

    private Transform BuildPlatform(Vector2 xz, float h)
    {
        var root = new GameObject("Platform").transform;
        root.position = new Vector3(xz.x, 0f, xz.y);
        var col = Prim(PrimitiveType.Cube, "Column", root, platformMaterial);
        col.localScale = new Vector3(PlatformSize, h, PlatformSize);
        col.localPosition = new Vector3(0f, h / 2f, 0f);
        var box = Prim(PrimitiveType.Cube, "Box", root, boxMaterial);
        box.localScale = Vector3.one * BoxSize;
        box.localPosition = new Vector3(0f, h + BoxSize / 2f, 0f);
        boxes.Add(box);
        return root;
    }

    private IEnumerator MovePlatform(Transform pf, float speed, int i)
    {
        Vector3 origin = pf.position;
        float phase0 = i * 1.3f;
        float range = 0.8f;
        float t = 0f;
        while (true)
        {
            t += Time.deltaTime;
            // 一定の速さで往復する（読める動き）
            float s = Mathf.PingPong(t * speed + phase0, range * 2f) - range;
            pf.position = origin + new Vector3(s, 0f, 0f);
            yield return null;
        }
    }

    // ─── アーム ─────────────────────────────────────────────────────────────
    private void BuildArm()
    {
        arm = new GameObject("CraneArm").transform;
        head = new GameObject("Head").transform;
        head.SetParent(arm, false);
        var plate = Prim(PrimitiveType.Cylinder, "Plate", head, armMaterial);
        plate.localScale = new Vector3(0.34f, 0.02f, 0.34f);
        plate.localPosition = new Vector3(0f, 0.02f, 0f);
        var ring = Prim(PrimitiveType.Cylinder, "Ring", head, accentMaterial);
        ring.localScale = new Vector3(0.36f, 0.006f, 0.36f);
        ring.localPosition = new Vector3(0f, 0.045f, 0f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2f;
            var claw = Prim(PrimitiveType.Cube, $"Claw{i}", head, armMaterial);
            claw.localScale = new Vector3(0.03f, 0.12f, 0.06f);
            claw.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            claw.localPosition = new Vector3(Mathf.Cos(a) * 0.17f, -0.05f, Mathf.Sin(a) * 0.17f);
            claws.Add(claw);
        }
        cable = Prim(PrimitiveType.Cylinder, "Cable", arm, armMaterial);
    }

    private void ResetArm(Vector3 pos)
    {
        arm.position = pos;
        OpenClaws(1f);
        UpdateArmVisual();
    }

    /// <summary>ヘッドの見かけの大きさ（下りるほど大きく）と、天井からのケーブル。</summary>
    private void UpdateArmVisual()
    {
        float down = Mathf.Max(0f, armTop - arm.position.y);
        head.localScale = Vector3.one * (1f + growPerMeter * down);
        float top = 7.2f, y = arm.position.y + 0.05f;
        cable.localScale = new Vector3(0.025f, (top - y) / 2f, 0.025f);
        cable.position = new Vector3(arm.position.x, (top + y) / 2f, arm.position.z);
    }

    private void OpenClaws(float open)
    {
        for (int i = 0; i < claws.Count; i++)
        {
            float a = i * Mathf.PI / 2f;
            float r = Mathf.Lerp(0.13f, 0.17f, open);
            claws[i].localPosition = new Vector3(Mathf.Cos(a) * r, -0.05f, Mathf.Sin(a) * r);
        }
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (Input.GetKeyDown(KeyCode.H) && guideUI != null && !guideUI.IsOpen && armState == ArmState.Idle)
        {
            OpenGuide(false);
            return;
        }
        if (!phaseActive || arm == null) return;

        bool hold = Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space);
        switch (armState)
        {
            case ArmState.Idle:
                MoveArm();
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)) armState = ArmState.Descending;
                break;
            case ArmState.Descending:
                if (hold) Descend();
                else StartCoroutine(Resolve(false));
                break;
        }
    }

    private void MoveArm()
    {
        float h = 0f, v = 0f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  h -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    v += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  v -= 1f;
        if (h == 0f && v == 0f) return;
        Vector3 p = arm.position + new Vector3(h, 0f, v).normalized * moveSpeed * Time.deltaTime;
        p.x = Mathf.Clamp(p.x, boundsX.x, boundsX.y);
        p.z = Mathf.Clamp(p.z, boundsZ.x, boundsZ.y);
        arm.position = p;
        UpdateArmVisual();
    }

    private void Descend()
    {
        float y = arm.position.y - Descent(currentPhase) * Time.deltaTime;
        float surface = SurfaceBelow(arm.position, out _);
        if (y <= surface)
        {
            arm.position = new Vector3(arm.position.x, surface, arm.position.z);
            UpdateArmVisual();
            StartCoroutine(Resolve(true));   // 何かに当たった：下ろしすぎ
            return;
        }
        arm.position = new Vector3(arm.position.x, y, arm.position.z);
        UpdateArmVisual();
    }

    /// <summary>ヘッドの真下にある一番高い面（箱の上面、台の上面、床）。一番高い面が箱なら、その箱を返す。</summary>
    private float SurfaceBelow(Vector3 p, out Transform box)
    {
        box = null;
        float best = 0f;
        float margin = 0.17f * head.localScale.x * 0.6f;   // ヘッドの縁が掛かったら当たる
        foreach (var b in boxes)
        {
            if (b == null) continue;
            Transform pf = b.parent;
            float colTop = pf.Find("Column").localScale.y;
            if (Within(p, pf.position, PlatformSize / 2f + margin) && colTop > best) { best = colTop; box = null; }
            float top = b.position.y + BoxSize / 2f;
            if (Within(p, b.position, BoxSize / 2f + margin) && top > best) { best = top; box = b; }
        }
        return best;
    }

    private static bool Within(Vector3 p, Vector3 c, float half) => Mathf.Abs(p.x - c.x) < half && Mathf.Abs(p.z - c.z) < half;

    // ─── つかむ ─────────────────────────────────────────────────────────────
    private IEnumerator Resolve(bool crashed)
    {
        armState = ArmState.Resolving;
        Vector3 p = arm.position;
        Transform target = NearestBox(p, out float horiz);
        float boxTop = target != null ? target.position.y + BoxSize / 2f : 0f;
        float gap = p.y - boxTop;   // ヘッドの下面と箱の上面の間
        float w = Window(currentPhase);

        // 爪を閉じる
        for (float t = 0f; t < 0.3f; t += Time.deltaTime) { OpenClaws(1f - t / 0.3f); yield return null; }

        bool aligned = target != null && horiz <= grabRadius;
        bool success = !crashed && aligned && gap >= 0f && gap <= w;

        if (success)
        {
            float accuracy = 1f - Mathf.Abs(gap - w / 2f) / (w / 2f);   // 幅の真ん中ほど高い
            currentScore = Mathf.RoundToInt((100f + 100f * Mathf.Clamp01(accuracy)) * currentPhase);
            SZAudio.Play(SZAudio.Sfx.RingIn);
            Hud?.ShowToast("CATCH", new Color(0.24f, 0.50f, 0.94f), 1.2f);   // #3D7FF0
            target.SetParent(head, true);
            yield return RaiseArm(1.0f);
            phaseActive = false;
            yield return new WaitForSeconds(0.4f);
            OnPass();
            yield break;
        }

        // 失敗：ずれを出す
        SZAudio.Play(SZAudio.Sfx.RingMiss, 0.7f);
        string why;
        if (target == null || !aligned) why = target == null ? "箱の真上ではない" : $"箱の中心から {horiz * 100f:0} cm ずれている";
        else if (crashed) why = "下ろしすぎ（箱に当たった）";
        else why = $"{(gap - w) * 100f:0.0} cm 高い";
        Hud?.ShowToast("MISS", new Color(0.72f, 0.73f, 0.72f), 0.9f);
        Hud?.ShowOffset(why, 2.4f);

        triesLeft--;
        Hud?.UpdateThrows(triesLeft, Tries);
        yield return RaiseArm(0.8f);
        OpenClaws(1f);

        if (triesLeft <= 0)
        {
            phaseActive = false;
            currentScore = 0;
            yield return new WaitForSeconds(0.4f);
            OnFail();
            yield break;
        }
        armState = ArmState.Idle;
    }

    private Transform NearestBox(Vector3 p, out float horiz)
    {
        Transform best = null; horiz = float.MaxValue;
        foreach (var b in boxes)
        {
            if (b == null) continue;
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(b.position.x, b.position.z));
            if (d < horiz) { horiz = d; best = b; }
        }
        return best;
    }

    private IEnumerator RaiseArm(float seconds)
    {
        float y0 = arm.position.y;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            arm.position = new Vector3(arm.position.x, Mathf.Lerp(y0, armTop, Mathf.SmoothStep(0f, 1f, t / seconds)), arm.position.z);
            UpdateArmVisual();
            yield return null;
        }
        arm.position = new Vector3(arm.position.x, armTop, arm.position.z);
        UpdateArmVisual();
    }

    private static Transform Prim(PrimitiveType type, string name, Transform parent, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<Renderer>();
        if (m != null) r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go.transform;
    }
}
