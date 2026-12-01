using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ModeEntrance : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameMode mode = GameMode.Score;
    [SerializeField] private string displayName = "score mode";
    [SerializeField] private TargetSpawner spawner;
    [SerializeField] private Transform playPoint;
    [SerializeField] private Transform exitPoint;

    [SerializeField, Min(0.1f)]
    private float enterDuration = 2f;

    private BoxCollider area;
    private float dwellTime;

    public GameMode Mode => mode;
    public TargetSpawner Spawner => spawner;
    public Transform PlayPoint => playPoint;
    public Transform ExitPoint => exitPoint;

    private void Awake()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
    }

    private void Update()
    {
        if (gameManager == null ||
            !gameManager.CanEnterZone ||
            gameManager.Player == null ||
            !area.enabled)
        {
            ResetDwell();
            return;
        }

        // 순간이동 후에도 플레이어의 실제 위치로 입장 여부를 판단한다.
        Vector3 localCenter = transform.InverseTransformPoint(
            gameManager.Player.CenterPosition
        );

        bool inside = new Bounds(
            area.center,
            area.size
        ).Contains(localCenter);

        if (!inside)
        {
            ResetDwell();
            return;
        }

        dwellTime += Time.deltaTime;

        float duration = Mathf.Max(0.1f, enterDuration);
        float remaining = Mathf.Max(0f, duration - dwellTime);

        gameManager.ShowEntryPrompt(
            this,
            displayName + "  " + remaining.ToString("F1") + " s"
        );

        if (dwellTime < duration)
            return;

        dwellTime = 0f;
        gameManager.TryEnterZone(this);
    }

    private void ResetDwell()
    {
        dwellTime = 0f;

        if (gameManager != null)
            gameManager.ClearEntryPrompt(this);
    }

    private void OnDisable()
    {
        ResetDwell();
    }
}