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

        bool roundVisible =
            gameManager != null &&
            gameManager.IsRoundSession;

        bool visible = roundVisible || defense != null;

        healthText.enabled = visible;

        if (!visible)
            return;

        float current = roundVisible
            ? gameManager.RoundCurrentPlayerHealth
            : defense.CurrentPlayerHealth;

        float maximum = roundVisible
            ? gameManager.RoundMaxPlayerHealth
            : defense.MaxPlayerHealth;

        string nextText =
            "체력: " + Mathf.CeilToInt(current) +
            " / " + Mathf.CeilToInt(maximum);

        if (healthText.text != nextText)
        {
            healthText.text = nextText;
        }
    }
}