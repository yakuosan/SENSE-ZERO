using UnityEngine;

/// <summary>
/// 卓球のラケットを、マウスで上下左右に動かす。ストロボのコマ送りとは関係なく、毎フレーム動く。
/// マウスの移動量はフレームごとの量なので、Time.deltaTime は掛けない。
/// </summary>
public class RacketController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float sensitivity = 0.012f;   // マウスの 1 単位あたりの移動量（m）
    [SerializeField] private float xRange      = 0.75f;    // 左右の可動範囲（片側）
    [SerializeField] private float yRange      = 0.35f;    // 上下の可動範囲（片側）

    private Vector3 startPos;
    private bool started;

    public bool InputEnabled { get; set; } = true;

    void Start()
    {
        startPos = transform.localPosition;
        started = true;
    }

    void Update()
    {
        if (!InputEnabled || Time.timeScale == 0f) return;
        float sens = sensitivity * SZSettings.Sensitivity;   // 設定のマウス感度を掛ける
        float dx = Input.GetAxisRaw("Mouse X") * sens;
        float dy = Input.GetAxisRaw("Mouse Y") * sens;

        Vector3 pos = transform.localPosition;
        pos.x = Mathf.Clamp(pos.x + dx, startPos.x - xRange, startPos.x + xRange);
        pos.y = Mathf.Clamp(pos.y + dy, startPos.y - yRange, startPos.y + yRange);
        transform.localPosition = pos;
    }

    public void ResetPosition()
    {
        if (started) transform.localPosition = startPos;
    }
}
