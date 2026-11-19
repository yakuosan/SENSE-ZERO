using TMPro;
using UnityEngine;

/// <summary>
/// HubScene に1つ置く廊下入室プロンプトUI。
/// CorridorTrigger から Show / Hide を呼ぶ。
///
/// 表示例:  [E]  検査室 1 に入る
/// </summary>
public class CorridorPromptUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI label;

    void Awake()
    {
        gameObject.SetActive(false);
    }

    public void Show(string message)
    {
        if (label != null) label.text = message;
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
