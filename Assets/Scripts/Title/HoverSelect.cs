using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>マウスが乗ったら知らせる（メニューの選択をマウスに合わせるため）。</summary>
public class HoverSelect : MonoBehaviour, IPointerEnterHandler
{
    public System.Action onHover;
    public void OnPointerEnter(PointerEventData e) => onHover?.Invoke();
}
