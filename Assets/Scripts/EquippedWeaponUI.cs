using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class EquippedWeaponUI : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    private TMP_Text equippedText;
    private HubPlayerController boundPlayer;
    private PlayerWeapon playerWeapon;

    private void Awake()
    {
        equippedText = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        RefreshText();
    }

    private void LateUpdate()
    {
        RefreshText();
    }

    private void RefreshText()
    {
        if (equippedText == null)
        {
            equippedText = GetComponent<TMP_Text>();
        }

        HubPlayerController currentPlayer =
            gameManager != null ? gameManager.Player : null;

        // 플레이어가 생성되거나 교체되면 다시 연결한다.
        if (currentPlayer != boundPlayer)
        {
            boundPlayer = currentPlayer;

            playerWeapon = boundPlayer != null
                ? boundPlayer.GetComponent<PlayerWeapon>()
                : null;
        }

        WeaponData weapon = playerWeapon != null
            ? playerWeapon.EquippedWeapon
            : null;

        string nextText = "";

        if (weapon != null)
        {
            nextText = "현재 장착: " + weapon.DisplayName;

            // 실제로 무기를 교체할 수 있을 때만 안내한다.
            if (gameManager != null &&
                gameManager.CanChangeWeapon)
            {
                nextText += "\nB를 눌러 교체";
            }
        }

        if (equippedText.text != nextText)
        {
            equippedText.text = nextText;
        }
    }
}