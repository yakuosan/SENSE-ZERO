using UnityEngine;

/// <summary>
/// Placed on boundary colliders (floor, sides) around the table.
/// Reports miss to TakkyuController when the ball exits the play area.
/// </summary>
public class BallBoundsChecker : MonoBehaviour
{
    [SerializeField] private TakkyuController controller;

    void Awake()
    {
        if (controller == null)
            controller = FindObjectOfType<TakkyuController>();
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Ball"))
            controller?.OnBallMiss();
    }
}
