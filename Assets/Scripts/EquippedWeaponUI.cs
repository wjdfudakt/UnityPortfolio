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

        // 게임 시작이나 재시작으로 플레이어가 바뀌면 다시 연결한다.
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

        // 플레이어 생성 및 초기 장착 전에는 문구를 비운다.
        string nextText = weapon != null
            ? "현재 장착: " + weapon.DisplayName
            : "";

        // 실제 표시 내용이 바뀌었을 때만 갱신한다.
        if (equippedText.text != nextText)
        {
            equippedText.text = nextText;
        }
    }
}