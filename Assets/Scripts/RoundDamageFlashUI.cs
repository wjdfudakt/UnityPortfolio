using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class RoundDamageFlashUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    [Header("피격 표시")]
    [SerializeField] private Color flashColor = Color.red;

    [SerializeField, Range(0f, 0.5f)]
    private float maxOpacity = 0.18f;

    [SerializeField, Min(0.05f)]
    private float flashDuration = 0.25f;

    private Image flashImage;
    private HubPlayerController boundPlayer;
    private DefenseModeController boundDefense;

    // 모드가 바뀌면 이전 모드의 체력과 비교하지 않는다.
    private bool monitoringRound;

    private bool hasHealthSample;
    private float previousHealth;
    private float flashRemaining;

    private void Awake()
    {
        flashImage = GetComponent<Image>();
        flashImage.raycastTarget = false;

        ResetState();
    }

    private void LateUpdate()
    {
        if (gameManager == null ||
            gameManager.Player == null)
        {
            ResetState();
            return;
        }

        bool isRound = gameManager.IsRoundSession;

        DefenseModeController defense =
            !isRound && gameManager.IsDefense
                ? gameManager.ActiveDefense
                : null;

        // 라운드와 방어 모드에서만 사용한다.
        if (!isRound && defense == null)
        {
            ResetState();
            return;
        }

        // 플레이어 또는 체력을 확인할 대상이 바뀌면
        // 이전 체력 기록과 남아 있는 효과를 초기화한다.
        if (boundPlayer != gameManager.Player ||
            monitoringRound != isRound ||
            boundDefense != defense)
        {
            ResetState();

            boundPlayer = gameManager.Player;
            monitoringRound = isRound;
            boundDefense = defense;
        }

        float currentHealth = isRound
            ? gameManager.RoundCurrentPlayerHealth
            : defense.CurrentPlayerHealth;

        // 처음 연결할 때는 현재 체력만 기억한다.
        if (!hasHealthSample)
        {
            previousHealth = currentHealth;
            hasHealthSample = true;
            return;
        }

        bool tookDamage = currentHealth < previousHealth;
        bool healthRestored = currentHealth > previousHealth;

        previousHealth = currentHealth;

        // 일시정지, 결과창, 체력 회복 시 효과를 지운다.
        // 재도전으로 체력이 회복된 경우도 포함한다.
        if (!gameManager.IsPlaying ||
            !gameManager.CanLook ||
            healthRestored)
        {
            HideFlash();
            return;
        }

        if (tookDamage)
        {
            // 연속으로 맞아도 불투명도를 누적하지 않고
            // 표시 시간만 처음부터 다시 시작한다.
            flashRemaining = Mathf.Max(0.05f, flashDuration);
        }

        if (flashRemaining <= 0f)
        {
            HideFlash();
            return;
        }

        float duration = Mathf.Max(0.05f, flashDuration);
        float ratio = Mathf.Clamp01(flashRemaining / duration);

        SetOpacity(maxOpacity * ratio);

        flashRemaining = Mathf.Max(
            0f,
            flashRemaining - Time.deltaTime
        );
    }

    private void SetOpacity(float opacity)
    {
        if (flashImage == null)
            return;

        Color color = flashColor;
        color.a = Mathf.Clamp01(opacity);

        flashImage.color = color;
    }

    private void HideFlash()
    {
        flashRemaining = 0f;
        SetOpacity(0f);
    }

    private void ResetState()
    {
        boundPlayer = null;
        boundDefense = null;
        monitoringRound = false;

        hasHealthSample = false;
        previousHealth = 0f;

        HideFlash();
    }

    private void OnDisable()
    {
        ResetState();
    }
}