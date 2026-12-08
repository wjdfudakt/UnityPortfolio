using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasGroup))]
public class AchievementToastUI : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private AchievementManager achievementManager;
    [SerializeField] private TMP_Text achievementNameText;

    [Header("위치 - 화면 하단 기준")]
    [SerializeField] private float hiddenY = -110f;
    [SerializeField] private float visibleY = 90f;

    [Header("표시 시간")]
    [SerializeField, Min(0.01f)]
    private float slideDuration = 0.25f;

    [SerializeField, Min(0f)]
    private float holdDuration = 2.5f;

    private enum ToastState
    {
        Hidden,
        Entering,
        Holding,
        Exiting
    }

    private readonly Queue<string> pendingTitles =
        new Queue<string>();

    private RectTransform panel;
    private CanvasGroup canvasGroup;
    private AchievementManager boundManager;

    private ToastState state;
    private float elapsed;

    private void Awake()
    {
        panel = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();

        // 알림이 사격이나 UI 클릭을 가로막지 않게 한다.
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        HideImmediately();
    }

    private void OnEnable()
    {
        BindManager();
    }

    private void BindManager()
    {
        AchievementManager nextManager =
            achievementManager != null
                ? achievementManager
                : AchievementManager.Instance;

        if (nextManager == boundManager)
            return;

        UnbindManager();

        boundManager = nextManager;

        if (boundManager != null)
        {
            boundManager.AchievementUnlocked +=
                OnAchievementUnlocked;
        }
    }

    private void UnbindManager()
    {
        if (boundManager != null)
        {
            boundManager.AchievementUnlocked -=
                OnAchievementUnlocked;
        }

        boundManager = null;
    }

    private void OnAchievementUnlocked(AchievementData data)
    {
        if (data == null)
            return;

        EnqueueNotification(data.Title);
    }

    private void EnqueueNotification(string title)
    {
        if (!isActiveAndEnabled ||
            achievementNameText == null ||
            string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        // 동시에 달성한 도전과제는 순서대로 표시한다.
        pendingTitles.Enqueue(title);
    }

    private void Update()
    {
        // 매니저가 늦게 생성된 경우에도 연결한다.
        if (boundManager == null)
        {
            BindManager();
        }

        if (state == ToastState.Hidden)
        {
            if (pendingTitles.Count > 0)
            {
                BeginNextNotification();
            }

            return;
        }

        // 게임의 Time.timeScale이 0이어도 알림은 진행한다.
        elapsed += Time.unscaledDeltaTime;

        float duration = Mathf.Max(0.01f, slideDuration);

        switch (state)
        {
            case ToastState.Entering:
                {
                    float progress = Mathf.Clamp01(
                        elapsed / duration
                    );

                    float blend = Mathf.SmoothStep(
                        0f,
                        1f,
                        progress
                    );

                    SetPanelY(Mathf.Lerp(
                        hiddenY,
                        visibleY,
                        blend
                    ));

                    if (progress >= 1f)
                    {
                        SetPanelY(visibleY);
                        elapsed = 0f;
                        state = ToastState.Holding;
                    }

                    break;
                }

            case ToastState.Holding:
                {
                    if (elapsed >= Mathf.Max(0f, holdDuration))
                    {
                        elapsed = 0f;
                        state = ToastState.Exiting;
                    }

                    break;
                }

            case ToastState.Exiting:
                {
                    float progress = Mathf.Clamp01(
                        elapsed / duration
                    );

                    float blend = Mathf.SmoothStep(
                        0f,
                        1f,
                        progress
                    );

                    SetPanelY(Mathf.Lerp(
                        visibleY,
                        hiddenY,
                        blend
                    ));

                    if (progress >= 1f)
                    {
                        HideImmediately();
                    }

                    break;
                }
        }
    }

    private void BeginNextNotification()
    {
        achievementNameText.text = pendingTitles.Dequeue();

        SetPanelY(hiddenY);
        canvasGroup.alpha = 1f;

        elapsed = 0f;
        state = ToastState.Entering;
    }

    private void SetPanelY(float y)
    {
        if (panel == null)
            return;

        Vector2 position = panel.anchoredPosition;
        position.y = y;
        panel.anchoredPosition = position;
    }

    private void HideImmediately()
    {
        elapsed = 0f;
        state = ToastState.Hidden;

        SetPanelY(hiddenY);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }
    }

    // 저장 기록을 변경하지 않고 UI만 시험한다.
    [ContextMenu("알림 테스트 - 두 개 연속")]
    private void TestNotifications()
    {
        if (!Application.isPlaying || !isActiveAndEnabled)
            return;

        EnqueueNotification("첫 발걸음");
        EnqueueNotification("백발백중");
    }

    private void OnDisable()
    {
        UnbindManager();

        pendingTitles.Clear();
        HideImmediately();
    }
}