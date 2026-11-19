using System.Collections;
using UnityEngine;

/// <summary>
/// 廊下の突き当たり（扉の手前）の入室トリガー。
/// ・未クリア : 近づくとプロンプト表示 → E キーで扉が左右に開き、検査室へ移る
/// ・クリア済み: コライダー無効・入口の状態ランプを消灯（扉は閉じたまま）
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class CorridorTrigger : MonoBehaviour
{
    [Tooltip("0=Suikawari, 1=Daruma, 2=Gomibako, 3=Takkyu, 4=Wanage")]
    [SerializeField] private int gameIndex;

    [Header("封鎖ビジュアル")]
    [SerializeField] private Renderer corridorRenderer;  // 入口の上の状態ランプ

    [Header("扉（引き戸 2 枚のピボット。閉じ合わせ側の下端）")]
    [SerializeField] private Transform doorLeft;
    [SerializeField] private Transform doorRight;
    [SerializeField] private float     doorTravel   = 0.68f;
    [SerializeField] private float     doorOpenTime = 0.9f;

    [Header("UI")]
    [SerializeField] private CorridorPromptUI promptUI;  // HubScene に1つ置く共有UI

    private BoxCollider triggerCollider;
    private bool        playerInside    = false;
    private bool        isTransitioning = false;

    public static readonly string[] RoomNames =
    {
        "EXAM 01　視覚", "EXAM 02　聴覚", "EXAM 03　距離感", "EXAM 04　時間感覚", "EXAM 05　奥行き"
    };

    public int GameIndex => gameIndex;

    void Start()
    {
        triggerCollider           = GetComponent<BoxCollider>();
        if (promptUI == null)
            promptUI = FindObjectOfType<CorridorPromptUI>(true);
        triggerCollider.isTrigger = true;
        ApplyClearedState();
    }

    void Update()
    {
        if (!playerInside || isTransitioning || Time.timeScale == 0f) return;

        if (Input.GetKeyDown(KeyCode.E))
        {
            isTransitioning = true;
            if (promptUI != null) promptUI.Hide();
            StartCoroutine(OpenAndEnter());
        }
    }

    private IEnumerator OpenAndEnter()
    {
        var player = FindObjectOfType<FPSController>();
        if (player != null) player.SetMovementEnabled(false);
        SZAudio.Play(SZAudio.Sfx.DoorOpen);

        if (doorLeft != null && doorRight != null)
        {
            Vector3 dir = (doorRight.position - doorLeft.position);
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : doorRight.right;
            Vector3 l0 = doorLeft.position, r0 = doorRight.position;
            for (float t = 0f; t < doorOpenTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / doorOpenTime);
                doorLeft.position  = l0 - dir * doorTravel * k;
                doorRight.position = r0 + dir * doorTravel * k;
                yield return null;
            }
            doorLeft.position  = l0 - dir * doorTravel;
            doorRight.position = r0 + dir * doorTravel;
            yield return new WaitForSeconds(0.25f);
        }

        GameManager.GetOrCreate().TransitionTo(GameManager.GameSceneNames[gameIndex]);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || isTransitioning) return;
        playerInside = true;
        if (promptUI != null)
            promptUI.Show($"<b>[E]</b>　{RoomNames[gameIndex]}　に入室する");
        else
            Debug.LogWarning($"[CorridorTrigger] promptUI が見つからない（gameIndex={gameIndex}）");
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        if (promptUI != null && !isTransitioning) promptUI.Hide();
    }

    // ─── クリア状態の反映 ──────────────────────────────────────────────────
    public void ApplyClearedState()
    {
        if (GameManager.Instance == null) return;
        bool cleared = GameManager.Instance.gameClearedFlags[gameIndex];
        if (!cleared) return;

        // 入室不可にする
        if (triggerCollider == null) triggerCollider = GetComponent<BoxCollider>();
        triggerCollider.enabled = false;

        // 入口の状態ランプを消す（Emissive を落とす）
        if (corridorRenderer != null)
        {
            var mpb = new MaterialPropertyBlock();
            corridorRenderer.GetPropertyBlock(mpb);
            mpb.SetColor("_EmissionColor", Color.black);
            corridorRenderer.SetPropertyBlock(mpb);
        }
    }
}
