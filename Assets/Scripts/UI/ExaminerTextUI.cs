using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Displays a single line of examiner text, then hides after a delay (or on Any Key).
/// </summary>
public class ExaminerTextUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI textLabel;
    [SerializeField] private float           autoHideDelay = 2f;

    private Coroutine currentCoroutine;

    public void Show(string message, System.Action onComplete = null)
    {
        if (currentCoroutine != null)
            StopCoroutine(currentCoroutine);

        textLabel.text = message;
        SZAudio.Play(SZAudio.Sfx.Examiner, 0.6f);
        gameObject.SetActive(true);
        currentCoroutine = StartCoroutine(AutoHide(onComplete));
    }

    private IEnumerator AutoHide(System.Action onComplete)
    {
        yield return new WaitForSecondsRealtime(autoHideDelay);
        gameObject.SetActive(false);
        onComplete?.Invoke();
    }

    public void Hide()
    {
        if (currentCoroutine != null)
        {
            StopCoroutine(currentCoroutine);
            currentCoroutine = null;
        }
        gameObject.SetActive(false);
    }
}
