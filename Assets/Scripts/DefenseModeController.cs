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

    [Tooltip("매 생성 주기마다 각 스폰 지점에서 생성할 적의 수")]
    [SerializeField, Min(1)]
    private int enemiesPerSpawnPoint = 3;

    [Tooltip("같은 스폰 지점에서 함께 생성하는 적 사이의 거리")]
    [SerializeField, Min(0.1f)]
    private float enemySpawnSpacing = 1.2f;

    [Header("수비팀 등장 간격")]
    [Tooltip("설치 후 첫 등장까지의 시간이며, 이후 반복 생성에도 같은 값을 사용합니다.")]
    [SerializeField, Min(0.1f)]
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

    [Header("수비팀 해체")]
    [SerializeField, Min(0.1f)]
    private float defuseDuration = 3f;

    [Tooltip("적과 장치 사이의 수평 거리가 이 값 이하여야 해체할 수 있다.")]
    [SerializeField, Min(0.1f)]
    private float defuseDistance = 1.5f;

    private DefenseEnemy defusingEnemy;
    private float defuseElapsed;

    public DefenseEnemy DefusingEnemy => defusingEnemy;

    public float DefuseProgress =>
        defusingEnemy != null
            ? Mathf.Clamp01(
                defuseElapsed / Mathf.Max(0.1f, defuseDuration))
            : 0f;

    [Header("플레이어 체력")]
    [SerializeField, Min(1f)]
    private float maxPlayerHealth = 100f;

    [Header("실행 중 확인용")]
    [SerializeField]
    private float currentPlayerHealth;

    public float MaxPlayerHealth => Mathf.Max(1f, maxPlayerHealth);
    public float CurrentPlayerHealth => currentPlayerHealth;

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

        // 모드 시작과 재도전 때마다 체력을 전부 회복한다.
        currentPlayerHealth = MaxPlayerHealth;

        activationRemaining = Mathf.Max(1f, activationDuration);

        // 필요한 참조를 모두 확인한 뒤 진행을 시작한다.
        running = true;

        gameManager.SetDefenseStatus("설치 구역으로 이동하세요.");
        return true;
    }

    // GameManager.Update에서 호출한다.
    // 별도의 Update 함수는 만들지 않는다.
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

        // ----------------------------------------
        // 설치 완료 후: 작동 시간, 적 생성, 해체 처리
        // ----------------------------------------
        if (IsPlanted)
        {
            // 시간이 멈춘 상태에서는 생성과 해체도 진행하지 않는다.
            if (Time.deltaTime <= 0f)
                return;

            activationRemaining = Mathf.Max(
                0f,
                activationRemaining - Time.deltaTime
            );

            // 작동이 완료된 프레임에는 추가 적을 생성하지 않는다.
            if (activationRemaining <= 0f)
            {
                StopRun();

                gameManager.FinishDefense(
                    true,
                    "스파이크가 작동했습니다."
                );

                return;
            }

            // 해체 완료로 실패한 프레임에도 추가 생성하지 않는다.
            UpdateDefuse();

            if (!running)
                return;

            if (waitingForEnemies)
            {
                enemySpawnRemaining = Mathf.Max(
                    0f,
                    enemySpawnRemaining - Time.deltaTime
                );

                if (enemySpawnRemaining <= 0f)
                {
                    if (!SpawnEnemies())
                    {
                        Debug.LogError(
                            "수비팀 생성 위치 또는 이동 경로를 확인하세요.",
                            this
                        );

                        StopRun();
                        gameManager.CancelMode();
                        return;
                    }

                    // 생성 후 타이머를 다시 설정한다.
                    // waitingForEnemies는 종료할 때까지 유지한다.
                    enemySpawnRemaining = Mathf.Max(
                        0.1f,
                        enemySpawnDelay
                    );
                }
            }

            string message =
                "작동까지: " +
                activationRemaining.ToString("F1") +
                "초\n남은 수비팀: " +
                AliveEnemyCount;

            if (waitingForEnemies)
            {
                message +=
                    " / 다음 등장: " +
                    enemySpawnRemaining.ToString("F1") +
                    "초";
            }

            if (defusingEnemy != null)
            {
                message +=
                    "\n스파이크 해체 중: " +
                    Mathf.FloorToInt(DefuseProgress * 100f) +
                    "%";
            }

            gameManager.SetDefenseStatus(message);

            return;
        }

        // ----------------------------------------
        // 설치 전: 구역 확인 및 E키 입력 처리
        // ----------------------------------------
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

            gameManager.SetDefenseStatus(
                "설치 구역으로 이동하세요."
            );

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

        // 외부 요인으로 밀려도 수평 위치가 변하면 취소한다.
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

            gameManager.SetDefenseStatus(
                "설치가 취소되었습니다."
            );

            return;
        }

        plantElapsed += Time.deltaTime;

        float duration = Mathf.Max(0.1f, plantDuration);
        float progress = Mathf.Clamp01(plantElapsed / duration);

        gameManager.SetDefenseStatus(
            "설치 중: " +
            Mathf.FloorToInt(progress * 100f) +
            "%"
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

        // 설치 완료 후 설정된 시간만큼 기다렸다가 수비팀을 생성한다.
        enemySpawnRemaining = Mathf.Max(0.1f, enemySpawnDelay);
        waitingForEnemies = true;

        gameManager.SetDefenseStatus(
            "설치 완료!" +
            "\n수비팀 등장까지: " +
            enemySpawnRemaining.ToString("F1") +
            "초"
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
        if (!running ||
            gameManager == null ||
            objectiveInstance == null ||
            enemyPrefab == null ||
            enemySpawnPoints == null ||
            enemySpawnPoints.Length == 0)
        {
            return false;
        }

        int countPerPoint = Mathf.Max(
            1,
            enemiesPerSpawnPoint
        );

        // 기존 적을 제거하지 않고 새 적을 목록에 추가한다.
        for (int pointIndex = 0;
             pointIndex < enemySpawnPoints.Length;
             pointIndex++)
        {
            Transform spawnPoint = enemySpawnPoints[pointIndex];

            if (spawnPoint == null)
            {
                Debug.LogError(
                    "Enemy Spawn Points의 " +
                    pointIndex +
                    "번 항목이 비어 있습니다.",
                    this
                );

                return false;
            }

            for (int enemyIndex = 0;
                 enemyIndex < countPerPoint;
                 enemyIndex++)
            {
                if (!TryGetEnemySpawnPosition(
                    spawnPoint,
                    enemyIndex,
                    countPerPoint,
                    out Vector3 spawnPosition))
                {
                    Debug.LogError(
                        spawnPoint.name +
                        " 주변에서 " +
                        (enemyIndex + 1) +
                        "번째 적의 생성 위치를 찾지 못했습니다. " +
                        "스폰 지점 주변의 NavMesh 공간을 확인하세요.",
                        this
                    );

                    return false;
                }

                DefenseEnemy enemy = Instantiate(
                    enemyPrefab,
                    spawnPosition,
                    spawnPoint.rotation,
                    transform
                );

                enemy.gameObject.SetActive(true);

                // 초기화에 실패해도 모드 종료 시 정리되도록 등록한다.
                enemies.Add(enemy);

                int avoidancePriority =
                    40 + ((enemies.Count - 1) % 50);

                bool success = enemy.Initialize(
                    gameManager,
                    objectiveInstance.transform,
                    avoidancePriority
                );

                if (!success)
                    return false;
            }
        }

        // 최초 생성 이후에는 적이 잠시 0명이어도 유지한다.
        enemiesSpawned = true;

        return true;
    }

    private bool TryGetEnemySpawnPosition(
        Transform spawnPoint,
        int enemyIndex,
        int count,
        out Vector3 position)
    {
        position = Vector3.zero;

        NavMeshAgent prefabAgent =
            enemyPrefab.GetComponent<NavMeshAgent>();

        if (prefabAgent == null)
            return false;

        int columns = Mathf.CeilToInt(
            Mathf.Sqrt(count)
        );

        int rows = Mathf.CeilToInt(
            (float)count / columns
        );

        int column = enemyIndex % columns;
        int row = enemyIndex / columns;

        float spacing = Mathf.Max(
            0.1f,
            enemySpawnSpacing
        );

        // 스폰 지점을 중심으로 여러 적을 나누어 배치한다.
        Vector3 localOffset = new Vector3(
            (column - (columns - 1) * 0.5f) * spacing,
            0f,
            (row - (rows - 1) * 0.5f) * spacing
        );

        // 스폰 지점의 수평 회전만 배치 방향에 반영한다.
        Quaternion horizontalRotation = Quaternion.Euler(
            0f,
            spawnPoint.eulerAngles.y,
            0f
        );

        Vector3 candidate =
            spawnPoint.position +
            horizontalRotation * localOffset;

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };

        if (!NavMesh.SamplePosition(
            candidate,
            out NavMeshHit hit,
            0.3f,
            filter))
        {
            return false;
        }

        // 다른 층의 NavMesh로 생성되는 것을 방지한다.
        if (Mathf.Abs(
            hit.position.y - spawnPoint.position.y) > 0.2f)
        {
            return false;
        }

        position = hit.position;
        return true;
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
            // 해체 담당자를 처치하면 진행도를 즉시 초기화한다.
            if (defusingEnemy == enemy)
            {
                ResetDefuse();
            }

            enemies.Remove(enemy);
            defeatedEnemies++;

            if (AchievementManager.Instance != null)
            {
                AchievementManager.Instance.RecordCombatEnemyKill();
            }
        }

        return true;
    }

    public bool TakePlayerDamage(float damage)
    {
        // 방어 모드가 진행 중일 때만 피해를 받는다.
        if (!running ||
            gameManager == null ||
            !gameManager.IsDefense ||
            !gameManager.IsPlaying ||
            !gameManager.CanLook ||
            gameManager.Player == null ||
            currentPlayerHealth <= 0f ||
            damage <= 0f ||
            float.IsNaN(damage) ||
            float.IsInfinity(damage))
        {
            return false;
        }

        currentPlayerHealth = Mathf.Max(
            0f,
            currentPlayerHealth - damage
        );

        if (currentPlayerHealth <= 0f)
        {
            // 다른 적이 같은 프레임에 추가 공격하지 않도록 먼저 멈춘다.
            StopRun();

            gameManager.FinishDefense(
                false,
                "플레이어가 쓰러졌습니다."
            );
        }

        return true;
    }

    public void CheckEliminationVictory()
    {
        // 반복 증원 방식이므로 현재 적을 모두 처치해도 승리하지 않는다.
        // 성공은 Tick()에서 스파이크 작동 완료로 판정한다.
        //
        // 기존 GameManager의 호출과 호환되도록 함수는 유지한다.
    }

    public bool TryStartDefuse(DefenseEnemy enemy)
    {
        if (!running ||
            !enemiesSpawned ||
            !IsPlanted ||
            gameManager == null ||
            !gameManager.IsDefense ||
            !gameManager.IsPlaying ||
            !gameManager.CanLook ||
            enemy == null ||
            !enemy.IsAlive ||
            !enemies.Contains(enemy))
        {
            return false;
        }

        // 기존 담당자가 죽거나 범위를 벗어났으면 담당을 해제한다.
        if (!CanContinueDefuse())
        {
            ResetDefuse();
        }

        // 이미 다른 적이 해체하고 있으면 참여할 수 없다.
        if (defusingEnemy != null && defusingEnemy != enemy)
            return false;

        if (!enemy.CanDefuseObjective(
            ObjectiveTransform,
            defuseDistance))
        {
            return false;
        }

        if (defusingEnemy == null)
        {
            defusingEnemy = enemy;
            defuseElapsed = 0f;
        }

        return true;
    }

    private bool CanContinueDefuse()
    {
        return defusingEnemy != null &&
               defusingEnemy.IsAlive &&
               defusingEnemy.isActiveAndEnabled &&
               enemies.Contains(defusingEnemy) &&
               defusingEnemy.CanDefuseObjective(
                   ObjectiveTransform,
                   defuseDistance
               );
    }

    private void UpdateDefuse()
    {
        if (!CanContinueDefuse())
        {
            ResetDefuse();
            return;
        }

        // 적의 수와 관계없이 매 프레임 한 번만 증가한다.
        defuseElapsed += Time.deltaTime;

        if (defuseElapsed < Mathf.Max(0.1f, defuseDuration))
            return;

        StopRun();

        gameManager.FinishDefense(
            false,
            "수비팀이 스파이크를 해체했습니다."
        );
    }

    private void ResetDefuse()
    {
        defusingEnemy = null;
        defuseElapsed = 0f;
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
        ResetDefuse();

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