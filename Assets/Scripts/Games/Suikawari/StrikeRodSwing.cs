using System.Collections;
using UnityEngine;

/// <summary>
/// 手元の打撃棒（StrikeRod）を振る動き。カメラの子に置いた棒の Transform に付ける。
/// Animator を使わず、構えの回転から振り下ろしの回転まで、ローカルの X 軸まわりに回して戻す。
/// </summary>
public class StrikeRodSwing : MonoBehaviour
{
    [SerializeField] private float swingAngle  = 85f;    // 振り下ろす角度（度）
    [SerializeField] private float downTime    = 0.12f;  // 振り下ろしの時間
    [SerializeField] private float returnTime  = 0.35f;  // 構えに戻る時間

    private Quaternion rest;
    private Coroutine routine;

    public bool IsSwinging => routine != null;

    void Awake()
    {
        rest = transform.localRotation;
    }

    public void Swing()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(SwingRoutine());
    }

    private IEnumerator SwingRoutine()
    {
        Quaternion down = rest * Quaternion.Euler(swingAngle, 0f, 0f);
        for (float t = 0f; t < downTime; t += Time.deltaTime)
        {
            float k = t / downTime;
            transform.localRotation = Quaternion.Slerp(rest, down, k * k);      // 加速しながら振り下ろす
            yield return null;
        }
        transform.localRotation = down;
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = t / returnTime;
            transform.localRotation = Quaternion.Slerp(down, rest, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        transform.localRotation = rest;
        routine = null;
    }
}
