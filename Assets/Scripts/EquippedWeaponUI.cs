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

    private const string ControlsGuide =
        "[W A S D]  이동\n" +
        "[마우스 이동]  시점 회전\n" +
        "[좌클릭]  사격\n" +
        "[우클릭 유지]  확대 조준\n" +
        "[R]  재장전\n" +
        "[J]  도전과제\n" +
        "[Esc]  일시정지";

    private string lastWeaponName;
    private bool lastCanChangeWeapon;

    private void RefreshText()
    {
        if (equippedText == null)
            equippedText = GetComponent<TMP_Text>();

        HubPlayerController currentPlayer =
            gameManager != null ? gameManager.Player : null;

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

        if (weapon == null)
        {
            lastWeaponName = null;

            if (!string.IsNullOrEmpty(equippedText.text))
                equippedText.text = "";

            return;
        }

        string weaponName = weapon.DisplayName;
        bool canChangeWeapon =
            gameManager != null && gameManager.CanChangeWeapon;

        if (weaponName == lastWeaponName &&
            canChangeWeapon == lastCanChangeWeapon &&
            !string.IsNullOrEmpty(equippedText.text))
        {
            return;
        }

        lastWeaponName = weaponName;
        lastCanChangeWeapon = canChangeWeapon;

        string message = ControlsGuide + "\n\n현재 장착: " + weaponName;

        if (canChangeWeapon)
            message += "\n[B]  무기 교체";

        equippedText.text = message;
    }
}