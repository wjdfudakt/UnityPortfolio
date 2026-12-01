using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class DefenseHealthUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    private TMP_Text healthText;

    private void Awake()
    {
        healthText = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        RefreshUI();
    }

    private void LateUpdate()
    {
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (healthText == null)
        {
            healthText = GetComponent<TMP_Text>();
        }

        DefenseModeController defense =
            gameManager != null
                ? gameManager.ActiveDefense
                : null;

        // 허브와 다른 사격 모드에서는 체력 표시를 숨긴다.
        // 스크립트는 계속 실행되어야 하므로 텍스트만 숨긴다.
        bool visible = defense != null;

        if (healthText.enabled != visible)
        {
            healthText.enabled = visible;
        }

        if (!visible)
            return;

        int current = Mathf.CeilToInt(defense.CurrentPlayerHealth);
        int maximum = Mathf.CeilToInt(defense.MaxPlayerHealth);

        string nextText = "체력: " + current + " / " + maximum;

        if (healthText.text != nextText)
        {
            healthText.text = nextText;
        }
    }
}