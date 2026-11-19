using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Handles full-screen fade in/out using a UI Image overlay.
/// Attach to a Canvas with a full-screen black Image child.
/// </summary>
public class FadeController : MonoBehaviour
{
    [SerializeField] private Image fadeImage;
    [SerializeField] private float fadeDuration = 0.5f;

    /// <summary>
    /// シーンにフェードが無いとき、GameManager が呼ぶ。最前面の Canvas と黒い全面の Image を作り、シーンをまたいで残す。
    /// </summary>
    public static FadeController CreateRuntime()
    {
        var go = new GameObject("Fade [Auto]", typeof(Canvas), typeof(CanvasScaler));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var img = new GameObject("Black", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)img.transform;
        rt.SetParent(go.transform, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var image = img.GetComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;
        var fc = go.AddComponent<FadeController>();
        fc.fadeImage = image;
        fc.fadeDuration = 0.6f;
        return fc;
    }

    void Awake()
    {
        if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
        }
        DontDestroyOnLoad(gameObject);
    }

    public IEnumerator FadeOut()
    {
        yield return Fade(0f, 1f);
    }

    public IEnumerator FadeIn()
    {
        yield return Fade(1f, 0f);
    }

    private IEnumerator Fade(float from, float to)
    {
        if (fadeImage == null) yield break;

        float elapsed = 0f;
        Color c = fadeImage.color;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(from, to, elapsed / fadeDuration);
            fadeImage.color = c;
            yield return null;
        }

        c.a = to;
        fadeImage.color = c;
    }
}
