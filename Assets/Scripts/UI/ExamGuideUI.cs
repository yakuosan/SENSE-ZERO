using System;
using TMPro;
using UnityEngine;

/// <summary>
/// 検査の説明パネル（全検査で共通）。本文は各ゲームの Controller が渡す。
/// 検査の開始時と H キーで表示し、クリック / Space / Enter / H で閉じる。
/// 表示中はゲームの入力を止める（各 Controller が IsOpen を見る）。
/// </summary>
public class ExamGuideUI : MonoBehaviour
{
    [SerializeField] private GameObject      panel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI footerText;

    private Action onClosed;
    private float  openedAt;

    public bool IsOpen => panel != null && panel.activeSelf;

    void Awake()
    {
        if (panel != null) panel.SetActive(false);
    }

    public void Show(string title, string body, bool firstTime, Action closed = null)
    {
        onClosed = closed;
        openedAt = Time.unscaledTime;
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = body;
        if (footerText != null) footerText.text = firstTime ? "[ クリックで検査を開始 ]" : "[ クリックで戻る ]";
        panel.SetActive(true);
    }

    void Update()
    {
        if (!IsOpen) return;
        // 開いた直後の同じクリックで閉じないよう、少し待つ
        if (Time.unscaledTime - openedAt < 0.3f) return;
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.H))
        {
            panel.SetActive(false);
            var cb = onClosed;
            onClosed = null;
            cb?.Invoke();
        }
    }
}
