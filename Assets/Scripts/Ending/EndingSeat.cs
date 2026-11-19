using UnityEngine;

/// <summary>
/// 観測室の席の前の着席判定（Trg_Seat_C / Trg_Seat_0・1・3・4）。
/// プレイヤーが入ると EndingController に知らせる。seatId が "C" なら中央の席。
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class EndingSeat : MonoBehaviour
{
    [SerializeField] private string    seatId = "C";
    [SerializeField] private Transform seatPoint;   // 座ったときの位置と向き（Sock_Seat<id>）

    public string    SeatId    => seatId;
    public bool      IsCenter  => seatId == "C";
    public Transform SeatPoint => seatPoint != null ? seatPoint : transform;

    private EndingController controller;

    void Start()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        controller = FindObjectOfType<EndingController>();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && controller != null) controller.OnSeatEnter(this);
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") && controller != null) controller.OnSeatExit(this);
    }
}
