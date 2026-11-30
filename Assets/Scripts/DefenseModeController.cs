using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

public class DefenseModeController : MonoBehaviour
{
    [Header("씬 참조")]
    [SerializeField] private BoxCollider plantZone;
    [SerializeField] private Collider floorCollider;
    [SerializeField] private GameObject objectivePrefab;

    [Header("수비팀 생성")]
    [SerializeField] private DefenseEnemy enemyPrefab;
    [SerializeField] private Transform[] enemySpawnPoints;

    [Header("수비팀 등장 대기")]
    [Tooltip("스파이크 설치 완료 후 수비팀이 생성되기까지의 시간")]
    [SerializeField, Min(0f)]
    private float enemySpawnDelay = 10f;

    private float enemySpawnRemaining;
    private bool waitingForEnemies;

    private readonly List<DefenseEnemy> enemies =
        new List<DefenseEnemy>();

    private bool enemiesSpawned;
    private int defeatedEnemies;

    public int AliveEnemyCount => enemies.Count;
    public int DefeatedEnemies => defeatedEnemies;

    [Header("설치 설정")]
    [SerializeField, Min(0.1f)] private float plantDuration = 3f;
    [SerializeField, Min(0.5f)] private float plantDistance = 0.9f;

    [Header("작동 설정")]
    [SerializeField, Min(1f)] private float activationDuration = 60f;

    private GameManager gameManager;
    private GameObject objectiveInstance;

    private bool running;
    private float plantElapsed;
    private float activationRemaining;

    private Vector3 plantPosition;
    private Quaternion plantRotation;
    private Vector3 playerStartPosition;

    // 장치의 폭은 0.6, 높이는 약 0.74이다.
    // 주변에 약간의 여유 공간을 확보하도록 검사한다.
    private const float ClearanceHalfWidth = 0.4f;
    private const float ClearanceHeight = 0.8f;

    public bool IsPlanting { get; private set; }
    public bool IsPlanted => objectiveInstance != null;

    public Transform ObjectiveTransform =>
        objectiveInstance != null
            ? objectiveInstance.transform
            : null;

    public float ActivationRemaining => activationRemaining;

    public bool BeginRun(GameManager manager)
    {
        EndRun();

        gameManager = manager;

        if (gameManager == null ||
            plantZone == null ||
            floorCollider == null ||
            objectivePrefab == null)
        {
            Debug.LogError(
                "DefenseModeController의 참조 연결을 확인하세요.",
                this
            );
            return false;
        }

        if (!isActiveAndEnabled ||
            !plantZone.enabled ||
            !plantZone.gameObject.activeInHierarchy ||
            !floorCollider.enabled ||
            !floorCollider.gameObject.activeInHierarchy)
        {
            Debug.LogError(
                "DefenseArea, PlantZone, Floor가 활성화되어 있어야 합니다.",
                this
            );
            return false;
        }

        running = true;

        if (enemyPrefab == null ||
            enemySpawnPoints == null ||
            enemySpawnPoints.Length == 0)
        {
            Debug.LogError(
                "적 프리팹과 Enemy Spawn Points를 연결하세요.",
                this
            );
            return false;
        }

        for (int i = 0; i < enemySpawnPoints.Length; i++)
        {
            if (enemySpawnPoints[i] == null)
            {
                Debug.LogError(
                    "Enemy Spawn Points의 "
                    + i
                    + "번 항목이 비어 있습니다.",
                    this
                );
                return false;
            }
        }

        activationRemaining = Mathf.Max(1f, activationDuration);

        gameManager.SetDefenseStatus("설치 구역으로 이동하세요.");
        return true;
    }

    // GameManager.Update에서 호출한다.
    // 이 스크립트에는 별도의 Update 함수를 만들지 않는다.
    public void Tick()
    {
        if (!running)
            return;

        if (gameManager == null ||
            !gameManager.IsPlaying ||
            !gameManager.CanLook)
        {
            CancelPlanting();
            return;
        }

        if (IsPlanted)
        {
            // 준비 시간에도 스파이크의 작동 시간은 줄어든다.
            activationRemaining = Mathf.Max(
                0f,
                activationRemaining - Time.deltaTime
            );

            // 스파이크가 먼저 작동했다면 적을 추가로 생성하지 않는다.
            if (activationRemaining <= 0f)
            {
                StopRun();

                gameManager.FinishDefense(
                    true,
                    "스파이크가 작동했습니다."
                );

                return;
            }

            if (waitingForEnemies)
            {
                enemySpawnRemaining = Mathf.Max(
                    0f,
                    enemySpawnRemaining - Time.deltaTime
                );

                if (enemySpawnRemaining <= 0f)
                {
                    // 대기가 끝난 시점에 한 번만 생성한다.
                    waitingForEnemies = false;

                    if (!SpawnEnemies())
                    {
                        Debug.LogError(
                            "수비팀을 생성하거나 이동 경로를 연결하지 못해 모드를 종료합니다.",
                            this
                        );

                        gameManager.CancelMode();
                        return;
                    }
                }
            }

            if (waitingForEnemies)
            {
                gameManager.SetDefenseStatus(
                    "작동까지: "
                    + activationRemaining.ToString("F1")
                    + "초"
                    + "\n수비팀 등장까지: "
                    + enemySpawnRemaining.ToString("F1")
                    + "초"
                );
            }
            else
            {
                gameManager.SetDefenseStatus(
                    "작동까지: "
                    + activationRemaining.ToString("F1")
                    + "초"
                    + "\n남은 수비팀: "
                    + AliveEnemyCount
                );
            }

            return;
        }

        HubPlayerController player = gameManager.Player;
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (player == null || keyboard == null)
        {
            CancelPlanting();
            return;
        }

        if (!ContainsPoint(player.CenterPosition))
        {
            CancelPlanting();
            gameManager.SetDefenseStatus("설치 구역으로 이동하세요.");
            return;
        }

        bool interruptInput =
            keyboard.wKey.isPressed ||
            keyboard.aKey.isPressed ||
            keyboard.sKey.isPressed ||
            keyboard.dKey.isPressed ||
            keyboard.rKey.isPressed ||
            (mouse != null && mouse.leftButton.isPressed);

        if (interruptInput)
        {
            CancelPlanting();

            gameManager.SetDefenseStatus(
                "멈춘 상태에서 E키를 길게 눌러 설치하세요."
            );

            return;
        }

        if (!keyboard.eKey.isPressed)
        {
            CancelPlanting();

            bool canPlant = TryFindPlantPosition(
                player,
                out _,
                out _
            );

            gameManager.SetDefenseStatus(
                canPlant
                    ? "E키를 길게 눌러 설치하세요."
                    : "설치할 공간이 부족합니다."
            );

            return;
        }

        if (!IsPlanting)
        {
            if (!TryFindPlantPosition(
                player,
                out plantPosition,
                out plantRotation))
            {
                gameManager.SetDefenseStatus(
                    "설치할 공간이 부족합니다."
                );
                return;
            }

            playerStartPosition = player.transform.position;
            plantElapsed = 0f;
            IsPlanting = true;
        }

        // 외부 요인으로 밀리는 경우도 수평 위치가 변하면 취소한다.
        Vector3 movement =
            player.transform.position - playerStartPosition;

        movement.y = 0f;

        if (movement.sqrMagnitude > 0.05f * 0.05f ||
            !IsPlacementClear(
                plantPosition,
                plantRotation,
                player))
        {
            CancelPlanting();
            gameManager.SetDefenseStatus("설치가 취소되었습니다.");
            return;
        }

        plantElapsed += Time.deltaTime;

        float duration = Mathf.Max(0.1f, plantDuration);
        float progress = Mathf.Clamp01(plantElapsed / duration);

        gameManager.SetDefenseStatus(
            "설치 중: "
            + Mathf.FloorToInt(progress * 100f)
            + "%"
        );

        if (plantElapsed < duration)
            return;

        objectiveInstance = Instantiate(
            objectivePrefab,
            plantPosition,
            plantRotation,
            transform
        );

        objectiveInstance.SetActive(true);

        activationRemaining = Mathf.Max(1f, activationDuration);
        CancelPlanting();

        // 설치 직후에는 적을 생성하지 않고 준비 시간을 제공한다.
        enemySpawnRemaining = Mathf.Max(0f, enemySpawnDelay);
        waitingForEnemies = true;

        gameManager.SetDefenseStatus(
            "설치 완료!"
            + "\n수비팀 등장까지: "
            + enemySpawnRemaining.ToString("F1")
            + "초"
        );
    }

    private bool TryFindPlantPosition(
        HubPlayerController player,
        out Vector3 position,
        out Quaternion rotation)
    {
        position = Vector3.zero;

        // 위아래 시선과 관계없이 플레이어의 수평 방향을 사용한다.
        rotation = Quaternion.Euler(
            0f,
            player.transform.eulerAngles.y,
            0f
        );

        Vector3 forward = rotation * Vector3.forward;

        Vector3 candidate =
            player.transform.position + forward * plantDistance;

        // 지정한 바닥만 검사한다.
        // 벽이나 엄폐물의 윗면을 설치 바닥으로 사용하지 않는다.
        Ray ray = new Ray(
            candidate + Vector3.up * 2f,
            Vector3.down
        );

        if (!floorCollider.Raycast(
            ray,
            out RaycastHit hit,
            4f))
        {
            return false;
        }

        if (Mathf.Abs(
            hit.point.y - player.transform.position.y) > 0.3f)
        {
            return false;
        }

        position = hit.point + Vector3.up * 0.01f;

        return IsPlacementClear(position, rotation, player);
    }

    private bool IsPlacementClear(
        Vector3 position,
        Quaternion rotation,
        HubPlayerController player)
    {
        // 장치 전체가 설치 구역 안에 들어가는지 네 모서리로 검사한다.
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = position + rotation * new Vector3(
                    x * ClearanceHalfWidth,
                    0.1f,
                    z * ClearanceHalfWidth
                );

                if (!ContainsPoint(corner))
                    return false;
            }
        }

        int walkableArea = NavMesh.GetAreaFromName("Walkable");

        if (walkableArea < 0 ||
            !NavMesh.SamplePosition(
                position,
                out NavMeshHit navHit,
                0.15f,
                1 << walkableArea))
        {
            return false;
        }

        // 근처의 다른 지점으로 설치 위치가 바뀌는 것을 허용하지 않는다.
        if (Vector3.Distance(navHit.position, position) > 0.1f)
            return false;

        Vector3 halfExtents = new Vector3(
            ClearanceHalfWidth,
            ClearanceHeight * 0.5f,
            ClearanceHalfWidth
        );

        Vector3 center =
            position + Vector3.up * halfExtents.y;

        Collider[] overlaps = Physics.OverlapBox(
            center,
            halfExtents,
            rotation,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider overlap in overlaps)
        {
            // 바닥과 플레이어 자신의 Collider는 제외한다.
            if (overlap == floorCollider)
                continue;

            if (overlap.transform.IsChildOf(player.transform))
                continue;

            // 다른 물체가 겹치면 설치할 수 없다.
            return false;
        }

        return true;
    }

    private bool ContainsPoint(Vector3 worldPoint)
    {
        Vector3 localPoint =
            plantZone.transform.InverseTransformPoint(worldPoint);

        return new Bounds(
            plantZone.center,
            plantZone.size
        ).Contains(localPoint);
    }

    private bool SpawnEnemies()
    {
        if (objectiveInstance == null)
            return false;

        ClearEnemies();

        for (int i = 0; i < enemySpawnPoints.Length; i++)
        {
            Transform spawnPoint = enemySpawnPoints[i];

            if (spawnPoint == null || enemyPrefab == null)
            {
                Debug.LogError(
                    "수비팀 생성에 필요한 참조가 사라졌습니다.",
                    this
                );
                return false;
            }

            DefenseEnemy enemy = Instantiate(
                enemyPrefab,
                spawnPoint.position,
                spawnPoint.rotation,
                transform
            );

            enemy.gameObject.SetActive(true);
            enemies.Add(enemy);

            bool success = enemy.Initialize(
                gameManager,
                objectiveInstance.transform,
                40 + i
            );

            if (!success)
                return false;
        }

        // 모든 적의 생성과 초기화가 끝난 뒤에만 전멸 판정을 허용한다.
        enemiesSpawned = enemies.Count > 0;

        return enemiesSpawned;
    }

    private void ClearEnemies()
    {
        enemiesSpawned = false;
        defeatedEnemies = 0;

        foreach (DefenseEnemy enemy in enemies)
        {
            if (enemy == null)
                continue;

            enemy.StopMoving();
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }

        enemies.Clear();
    }

    public bool ApplyDamage(DefenseEnemy enemy, float damage)
    {
        if (!running ||
            !enemiesSpawned ||
            gameManager == null ||
            !gameManager.IsDefense ||
            !gameManager.IsPlaying ||
            enemy == null ||
            !enemy.IsAlive ||
            !enemies.Contains(enemy))
        {
            return false;
        }

        // 현재 방어 모드에서 생성한 적만 피해를 받는다.
        if (!enemy.TakeDamage(damage))
            return false;

        if (!enemy.IsAlive)
        {
            enemies.Remove(enemy);
            defeatedEnemies++;
        }

        return true;
    }

    public void CheckEliminationVictory()
    {
        if (!running ||
            !enemiesSpawned ||
            !IsPlanted ||
            gameManager == null ||
            !gameManager.IsDefense ||
            !gameManager.IsPlaying)
        {
            return;
        }

        if (enemies.Count > 0)
            return;

        gameManager.FinishDefense(
            true,
            "수비팀 " + defeatedEnemies + "명을 모두 처치했습니다."
        );
    }

    public void CancelPlanting()
    {
        IsPlanting = false;
        plantElapsed = 0f;
    }

    // 결과창에서는 장치를 남겨 두고 진행만 멈춘다.
    public void StopRun()
    {
        running = false;
        CancelPlanting();

        // 결과 표시나 모드 종료 후에는 적이 생성되지 않게 한다.
        waitingForEnemies = false;
        enemySpawnRemaining = 0f;

        foreach (DefenseEnemy enemy in enemies)
        {
            if (enemy != null)
            {
                enemy.StopMoving();
            }
        }
    }

    // 재시작하거나 모드를 종료하면 장치도 제거한다.
    public void EndRun()
    {
        StopRun();
        ClearEnemies();

        activationRemaining = 0f;

        if (objectiveInstance != null)
        {
            objectiveInstance.SetActive(false);
            Destroy(objectiveInstance);
            objectiveInstance = null;
        }
    }

    private void OnDisable()
    {
        EndRun();
    }
}