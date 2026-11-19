using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 残りの投数を、細長い区切りの印で表示する（2026-10-19 に計器の見た目へ作り直し）。
/// 投げた瞬間に、その印が暗くなる。
/// </summary>
public class ThrowIndicatorUI : MonoBehaviour
{
    [SerializeField] private Image[] indicators;

    [Header("色設定")]
    [SerializeField] private Color activeColor   = new Color(0.224f, 1f, 0.078f, 1f);  // ネオングリーン
    [SerializeField] private Color inactiveColor = new Color(0.04f, 0.10f, 0.04f, 1f); // 暗緑（消灯）

    public void UpdateThrows(int remaining, int total)
    {
        for (int i = 0; i < indicators.Length; i++)
        {
            if (indicators[i] == null) continue;
            indicators[i].gameObject.SetActive(i < total);
            indicators[i].color = (i < remaining) ? activeColor : inactiveColor;
        }
    }

    /// <summary>フェーズ切り替え時に全点灯でリセット</summary>
    public void ResetIndicators(int total)
    {
        UpdateThrows(total, total);
    }
}
