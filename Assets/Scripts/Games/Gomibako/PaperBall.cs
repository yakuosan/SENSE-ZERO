using UnityEngine;

/// <summary>
/// Attached to each thrown paper ball. Reports hit/miss back to GomibakoController.
/// 結果は 1 球につき 1 回だけ報告する。外れた球は少し後に消し、どこにも当たらない球は時間切れで「外れ」にする。
/// </summary>
public class PaperBall : MonoBehaviour
{
    [SerializeField] private float lifetime       = 8f;    // これを過ぎても結果が出なければ「外れ」
    [SerializeField] private float missDespawn    = 3f;    // 外れた球を消すまでの時間
    [SerializeField] private float inBinDespawn   = 4f;    // 入った球を消すまでの時間
    [SerializeField] private float killHeight     = -5f;   // 部屋の外に落ちたら「外れ」

    private GomibakoController controller;
    private bool  hasReported = false;
    private float age = 0f;

    public void Init(GomibakoController ctrl)
    {
        controller = ctrl;
    }

    void Update()
    {
        if (hasReported) return;
        age += Time.deltaTime;
        if (age > lifetime || transform.position.y < killHeight)
            ReportMiss(null);
    }

    void OnTriggerEnter(Collider other)
    {
        if (hasReported) return;

        if (other.CompareTag("Trashcan"))
        {
            hasReported = true;
            controller?.OnBallIn();
            Destroy(gameObject, inBinDespawn);
        }
    }

    void OnCollisionEnter(Collision col)
    {
        if (hasReported) return;

        // ゴミ箱の本体（Trashcan タグ）に当たっただけでは判定しない（縁で跳ねて入ることがあるため）
        // 最初に当たった所を着地点として渡す（ずれの表示に使う）
        if (!col.collider.CompareTag("Trashcan"))
            ReportMiss(col.contactCount > 0 ? col.GetContact(0).point : transform.position);
    }

    private void ReportMiss(Vector3? landing)
    {
        hasReported = true;
        controller?.OnBallMiss(landing);
        Destroy(gameObject, missDespawn);
    }
}
