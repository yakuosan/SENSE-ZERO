using UnityEngine;

/// <summary>
/// ラケットの当たり判定に付ける。球がラケットの箱に当たったら TakkyuController に知らせる。
/// 主な判定は TakkyuController の幾何判定（球がラケットの面を通り抜けたか）で、これは取りこぼしの保険。
/// 同じ打球を二重に数えないよう、Controller の側で重複を無視する。
/// </summary>
public class RacketHitReporter : MonoBehaviour
{
    [SerializeField] private TakkyuController controller;

    void Awake()
    {
        if (controller == null)
            controller = FindObjectOfType<TakkyuController>();
    }

    void OnCollisionEnter(Collision col)
    {
        if (controller != null && col.collider.CompareTag("Ball"))
            controller.OnRacketContact();
    }
}
