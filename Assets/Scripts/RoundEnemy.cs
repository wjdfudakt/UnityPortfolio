using UnityEngine;
using UnityEngine.AI;

public enum RoundEnemyRole
{
    Patrol,     // 지정한 경로 순찰
    Guard,      // 지상에서 제자리 경계
    RoofGuard   // 옥상에서 제자리 경계
}

[RequireComponent(typeof(NavMeshAgent))]
public class RoundEnemy : MonoBehaviour
{
    [Header("행동")]
    [SerializeField] private RoundEnemyRole role = RoundEnemyRole.Guard;

    [Header("시야 위치 - 이후 전투에서 사용")]
    [SerializeField] private Transform eyePoint;

    [Header("플레이어 탐지")]
    [SerializeField, Min(1f)]
    private float detectionDistance = 25f;

    [SerializeField, Range(10f, 360f)]
    private float fieldOfView = 120f;

    [Header("공격")]
    [SerializeField, Min(0.1f)]
    private float attackDamage = 10f;

    [SerializeField, Min(0.1f)]
    private float aimDuration = 0.8f;

    [SerializeField, Min(0.1f)]
    private float attackInterval = 1.2f;

    [SerializeField, Min(1f)]
    private float aimTurnSpeed = 360f;

    [Header("전투 상태 확인용")]
    [SerializeField] private bool engaging;
    [SerializeField] private float aimElapsed;
    [SerializeField] private float attackCooldown;

    private GameManager gameManager;

    [Header("체력")]
    [SerializeField, Min(1f)]
    private float maxHealth = 100f;

    [Header("피격 상태 확인용")]
    [SerializeField] private float currentHealth;
    [SerializeField] private bool isDead;

    private Renderer[] bodyRenderers;
    private bool[] originalRendererStates;

    private Collider[] bodyColliders;
    private bool[] originalColliderStates;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => Mathf.Max(1f, maxHealth);

    public bool IsAlive =>
        initialized && !isDead && currentHealth > 0f;

    [Header("시야 확인 - 실행 중 마지막 검사 결과")]
    [SerializeField] private string detectionStatus = "아직 검사하지 않음";
    [SerializeField] private string sightHitObject = "";
    [SerializeField] private float playerDistance;
    [SerializeField] private float playerAngle;
    [SerializeField] private bool playerVisible;

    private bool debugHasTarget;
    private bool debugHasHit;
    private Vector3 debugTargetPosition;
    private Vector3 debugHitPosition;

    [Header("순찰 경로")]
    [SerializeField] private Transform[] patrolPoints;

    [Tooltip("체크하면 마지막 지점에서 첫 지점으로 이동합니다. 해제하면 역순으로 돌아옵니다.")]
    [SerializeField] private bool loopRoute;

    [SerializeField, Min(0f)]
    private float waitAtPoint = 2f;

    [Header("실행 중 확인용")]
    [SerializeField] private int patrolIndex;
    [SerializeField] private bool waiting;
    [SerializeField] private float waitRemaining;

    private NavMeshAgent agent;
    private NavMeshPath patrolPath;

    private int patrolDirection = 1;
    private bool initialized;
    private bool simulationEnabled;

    private Transform spawnParent;
    private Vector3 spawnLocalPosition;
    private Quaternion spawnLocalRotation;

    public RoundEnemyRole Role => role;
    public Transform EyePoint => eyePoint;

    private bool AgentReady =>
        agent != null &&
        agent.isActiveAndEnabled &&
        agent.isOnNavMesh;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        patrolPath = new NavMeshPath();

        spawnParent = transform.parent;
        spawnLocalPosition = transform.localPosition;
        spawnLocalRotation = transform.localRotation;

        // 재도전 시 모델과 충돌체를 원래 상태로 복구하기 위해 저장한다.
        bodyRenderers = GetComponentsInChildren<Renderer>(true);
        originalRendererStates = new bool[bodyRenderers.Length];

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            originalRendererStates[i] = bodyRenderers[i].enabled;
        }

        bodyColliders = GetComponentsInChildren<Collider>(true);
        originalColliderStates = new bool[bodyColliders.Length];

        for (int i = 0; i < bodyColliders.Length; i++)
        {
            originalColliderStates[i] = bodyColliders[i].enabled;
        }
    }

    public bool BeginRun(GameManager manager)
    {
        EndRun();

        gameManager = manager;

        if (isDead && agent != null)
        {
            agent.enabled = true;
        }

        if (gameManager == null || gameManager.Player == null)
        {
            StopWithError("플레이어 또는 GameManager가 연결되지 않았습니다.");
            return false;
        }

        if (eyePoint == null)
        {
            StopWithError("Eye Point에 적의 시야 위치를 연결하세요.");
            return false;
        }

        if (!isActiveAndEnabled ||
            agent == null ||
            !agent.isActiveAndEnabled)
        {
            StopWithError("적과 NavMeshAgent가 활성화되어 있어야 합니다.");
            return false;
        }

        Vector3 spawnPosition = spawnParent != null
            ? spawnParent.TransformPoint(spawnLocalPosition)
            : spawnLocalPosition;

        Quaternion spawnRotation = spawnParent != null
            ? spawnParent.rotation * spawnLocalRotation
            : spawnLocalRotation;

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        if (!NavMesh.SamplePosition(
            spawnPosition,
            out NavMeshHit hit,
            0.5f,
            filter))
        {
            StopWithError(
                "적의 시작 위치 주변에 NavMesh가 없습니다."
            );
            return false;
        }

        if (!agent.Warp(hit.position))
        {
            StopWithError("적을 시작 위치로 이동하지 못했습니다.");
            return false;
        }

        transform.rotation = spawnRotation;

        agent.isStopped = true;
        agent.ResetPath();

        // 시작 위치로 돌아온 뒤 체력과 외형을 복구한다.
        currentHealth = MaxHealth;
        isDead = false;

        RestoreBody();

        patrolIndex = 0;
        patrolDirection = 1;
        waiting = false;
        waitRemaining = 0f;

        // 지상 경계병과 옥상 경계병은 시작 위치에 머문다.
        if (role != RoundEnemyRole.Patrol)
        {
            initialized = true;
            return true;
        }

        if (patrolPoints == null || patrolPoints.Length < 2)
        {
            StopWithError("순찰 지점을 최소 2개 연결하세요.");
            return false;
        }

        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null)
            {
                StopWithError(
                    "Patrol Points의 " + i + "번 지점이 비어 있습니다."
                );
                return false;
            }
        }

        initialized = true;

        // 경로만 준비하고, 실제 이동 허용은 GameManager가 결정한다.
        MoveToCurrentPoint();

        return initialized;
    }

    public void EndRun()
    {
        initialized = false;
        simulationEnabled = false;

        waiting = false;
        waitRemaining = 0f;

        engaging = false;
        aimElapsed = 0f;
        attackCooldown = 0f;

        gameManager = null;

        if (AgentReady)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.updateRotation = true;
        }
    }

    private void Update()
    {
        if (!initialized)
            return;

        if (!AgentReady)
        {
            StopWithError("적의 NavMesh 연결이 끊겼습니다.");
            return;
        }

        bool canAct =
            simulationEnabled &&
            Time.deltaTime > 0f &&
            gameManager != null &&
            gameManager.IsRoundSession &&
            gameManager.IsPlaying &&
            gameManager.CanLook;

        if (!canAct)
        {
            agent.isStopped = true;
            return;
        }

        attackCooldown = Mathf.Max(
            0f,
            attackCooldown - Time.deltaTime
        );

        // 플레이어가 보이면 이동보다 전투를 먼저 처리한다.
        if (CanSeePlayer(out Vector3 targetPosition))
        {
            UpdateAttack(targetPosition);
            return;
        }

        // 플레이어를 놓치면 다음 발견 시 다시 조준해야 한다.
        engaging = false;
        aimElapsed = 0f;

        if (role != RoundEnemyRole.Patrol)
        {
            agent.isStopped = true;
            agent.updateRotation = false;

            // 경계병은 처음 배치한 방향으로 돌아간다.
            Quaternion guardRotation = spawnParent != null
                ? spawnParent.rotation * spawnLocalRotation
                : spawnLocalRotation;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                guardRotation,
                aimTurnSpeed * Time.deltaTime
            );

            return;
        }

        // 순찰병은 전투 전에 이동하던 경로를 계속 사용한다.
        agent.updateRotation = true;

        if (waiting)
        {
            agent.isStopped = true;

            waitRemaining = Mathf.Max(
                0f,
                waitRemaining - Time.deltaTime
            );

            if (waitRemaining > 0f)
                return;

            SelectNextPoint();
            MoveToCurrentPoint();
            return;
        }

        agent.isStopped = false;

        if (agent.pathPending)
            return;

        if (agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            StopWithError("순찰 중 이동 경로가 끊겼습니다.");
            return;
        }

        float remaining = agent.remainingDistance;

        if (float.IsInfinity(remaining) || float.IsNaN(remaining))
            return;

        float arrivalDistance =
            Mathf.Max(0.05f, agent.stoppingDistance) + 0.05f;

        if (remaining > arrivalDistance)
            return;

        if (agent.velocity.sqrMagnitude > 0.01f)
            return;

        agent.isStopped = true;
        waiting = true;
        waitRemaining = waitAtPoint;
    }

    private bool CanSeePlayer(out Vector3 targetPosition)
    {
        targetPosition = Vector3.zero;

        playerVisible = false;
        debugHasTarget = false;
        debugHasHit = false;

        sightHitObject = "";
        playerDistance = 0f;
        playerAngle = 0f;

        if (gameManager == null || gameManager.Player == null)
        {
            detectionStatus = "GameManager 또는 플레이어 연결 없음";
            return false;
        }

        if (eyePoint == null)
        {
            detectionStatus = "Eye Point 연결 없음";
            return false;
        }

        HubPlayerController player = gameManager.Player;

        targetPosition = player.CenterPosition;

        debugHasTarget = true;
        debugTargetPosition = targetPosition;

        Vector3 toPlayer = targetPosition - eyePoint.position;
        playerDistance = toPlayer.magnitude;

        Vector3 flatDirection = toPlayer;
        flatDirection.y = 0f;

        if (flatDirection.sqrMagnitude > 0.0001f)
        {
            playerAngle = Vector3.Angle(
                transform.forward,
                flatDirection
            );
        }

        if (playerDistance < 0.001f)
        {
            detectionStatus = "플레이어와 시야 시작점이 겹침";
            return false;
        }

        if (playerDistance > detectionDistance)
        {
            detectionStatus = "탐지 거리 밖";
            return false;
        }

        if (playerAngle > fieldOfView * 0.5f)
        {
            detectionStatus = "좌우 시야각 밖";
            return false;
        }

        Physics.SyncTransforms();

        RaycastHit[] hits = Physics.RaycastAll(
            eyePoint.position,
            toPlayer / playerDistance,
            playerDistance + 0.05f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        Collider nearestCollider = null;
        float nearestDistance = float.PositiveInfinity;

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;

            // 자신의 몸은 시야 검사에서 제외한다.
            if (hitTransform == transform ||
                hitTransform.IsChildOf(transform))
            {
                continue;
            }

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                nearestCollider = hit.collider;
                debugHitPosition = hit.point;
            }
        }

        if (nearestCollider == null)
        {
            detectionStatus = "충돌체 감지 없음 - 플레이어 Layer와 Collider 확인";
            return false;
        }

        debugHasHit = true;

        sightHitObject =
            nearestCollider.name +
            " / Layer: " +
            LayerMask.LayerToName(nearestCollider.gameObject.layer);

        Transform nearestTransform = nearestCollider.transform;
        Transform playerTransform = player.transform;

        playerVisible =
            nearestTransform == playerTransform ||
            nearestTransform.IsChildOf(playerTransform);

        detectionStatus = playerVisible
            ? "플레이어 발견"
            : "다른 충돌체가 시야를 가림";

        return playerVisible;
    }

    private void UpdateAttack(Vector3 targetPosition)
    {
        agent.isStopped = true;

        // 이동 방향 회전과 조준 회전이 충돌하지 않도록 한다.
        agent.updateRotation = false;

        if (!engaging)
        {
            engaging = true;
            aimElapsed = 0f;
        }

        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(
                direction.normalized,
                Vector3.up
            );

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                aimTurnSpeed * Time.deltaTime
            );

            // 아직 플레이어 방향으로 충분히 돌아서지 않았다면 기다린다.
            if (Quaternion.Angle(
                transform.rotation,
                targetRotation) > 5f)
            {
                aimElapsed = 0f;
                return;
            }
        }

        aimElapsed += Time.deltaTime;

        if (aimElapsed < aimDuration || attackCooldown > 0f)
            return;

        attackCooldown = Mathf.Max(0.1f, attackInterval);

        // 현재 프레임에도 시야가 확보된 경우에만 여기까지 도달한다.
        // 사망 처리 중 EndRun이 호출될 수 있으므로 이후에는 상태를 수정하지 않는다.
        gameManager.ApplyRoundPlayerDamage(attackDamage);
    }

    private void MoveToCurrentPoint()
    {
        if (!AgentReady)
        {
            StopWithError("순찰 이동을 시작할 수 없습니다.");
            return;
        }

        Transform point = patrolPoints[patrolIndex];

        if (point == null)
        {
            StopWithError("순찰 지점이 삭제되었거나 연결이 해제되었습니다.");
            return;
        }

        // 이 적과 같은 Agent Type의 NavMesh만 찾는다.
        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        if (!NavMesh.SamplePosition(
            point.position,
            out NavMeshHit hit,
            0.5f,
            filter))
        {
            StopWithError(
                point.name + " 주변에 이동 가능한 NavMesh가 없습니다."
            );
            return;
        }

        bool foundPath = agent.CalculatePath(
            hit.position,
            patrolPath
        );

        if (!foundPath ||
            patrolPath.status != NavMeshPathStatus.PathComplete)
        {
            StopWithError(
                point.name + "까지 연결된 순찰 경로가 없습니다."
            );
            return;
        }

        if (!agent.SetPath(patrolPath))
        {
            StopWithError("순찰 경로 적용에 실패했습니다.");
            return;
        }

        waiting = false;
        waitRemaining = 0f;

        agent.isStopped =
            !simulationEnabled || Time.timeScale <= 0f;
    }

    private void SelectNextPoint()
    {
        if (loopRoute)
        {
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            return;
        }

        // 마지막 지점에 도착하면 역순으로 돌아온다.
        if (patrolIndex >= patrolPoints.Length - 1)
        {
            patrolDirection = -1;
        }
        else if (patrolIndex <= 0)
        {
            patrolDirection = 1;
        }

        patrolIndex += patrolDirection;
    }

    // 이후 게임 시작, 일시정지, 결과 화면에서 호출한다.
    public void SetSimulationEnabled(bool value)
    {
        simulationEnabled = value;

        if (AgentReady && !value)
        {
            agent.isStopped = true;
        }
    }

    private void StopWithError(string message)
    {
        initialized = false;

        if (AgentReady)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        Debug.LogError(
            "[" + name + "] " + message,
            this
        );
    }

    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying && isDead)
            return;

        Vector3 origin = eyePoint != null
            ? eyePoint.position
            : transform.position + Vector3.up * 1.6f;

        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.0001f)
            return;

        forward.Normalize();

        float distance = Mathf.Max(1f, detectionDistance);
        float halfAngle = Mathf.Clamp(fieldOfView, 10f, 360f) * 0.5f;

        // 눈 위치
        Gizmos.color = Color.cyan;
        Gizmos.DrawSphere(origin, 0.08f);

        // 실제 정면 방향
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(origin, origin + forward * 3f);

        // 좌우 시야 범위
        Gizmos.color = Application.isPlaying && playerVisible
            ? Color.green
            : Color.yellow;

        Vector3 leftDirection =
            Quaternion.AngleAxis(-halfAngle, Vector3.up) * forward;

        Vector3 rightDirection =
            Quaternion.AngleAxis(halfAngle, Vector3.up) * forward;

        Gizmos.DrawLine(
            origin,
            origin + leftDirection * distance
        );

        Gizmos.DrawLine(
            origin,
            origin + rightDirection * distance
        );

        const int segments = 32;

        Vector3 previous =
            origin + leftDirection * distance;

        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Lerp(
                -halfAngle,
                halfAngle,
                (float)i / segments
            );

            Vector3 direction =
                Quaternion.AngleAxis(angle, Vector3.up) * forward;

            Vector3 next = origin + direction * distance;

            Gizmos.DrawLine(previous, next);
            previous = next;
        }

        // 마지막 시야 검사에서 사용한 플레이어 위치
        if (Application.isPlaying && debugHasTarget)
        {
            Gizmos.color = playerVisible
                ? Color.green
                : Color.red;

            Gizmos.DrawLine(origin, debugTargetPosition);
            Gizmos.DrawWireSphere(debugTargetPosition, 0.15f);

            if (debugHasHit)
            {
                Gizmos.DrawSphere(debugHitPosition, 0.12f);
            }
        }
    }

    public bool TakeDamage(GameManager sourceManager, float damage)
    {
        if (!IsAlive ||
            !isActiveAndEnabled ||
            gameManager == null ||
            sourceManager != gameManager ||
            !gameManager.IsRoundSession ||
            !gameManager.IsPlaying ||
            !gameManager.CanLook ||
            damage <= 0f ||
            float.IsNaN(damage) ||
            float.IsInfinity(damage))
        {
            return false;
        }

        currentHealth = Mathf.Max(
            0f,
            currentHealth - damage
        );

        if (currentHealth <= 0f)
        {
            Die();
        }

        return true;
    }

    private void Die()
    {
        isDead = true;

        // 이동, 조준, 공격을 모두 종료한다.
        EndRun();

        // 죽은 적이 다른 적의 이동을 방해하지 않게 한다.
        if (agent != null)
        {
            agent.enabled = false;
        }

        // 같은 프레임의 다른 사격이나 시야 판정을 막지 않게 한다.
        foreach (Collider bodyCollider in bodyColliders)
        {
            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }
        }

        foreach (Renderer bodyRenderer in bodyRenderers)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = false;
            }
        }

        // 재도전 때 재사용하므로 Destroy나 SetActive(false)는 호출하지 않는다.
    }

    private void RestoreBody()
    {
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            if (bodyRenderers[i] != null)
            {
                bodyRenderers[i].enabled = originalRendererStates[i];
            }
        }

        for (int i = 0; i < bodyColliders.Length; i++)
        {
            if (bodyColliders[i] != null)
            {
                bodyColliders[i].enabled = originalColliderStates[i];
            }
        }
    }

    private void OnDisable()
    {
        EndRun();
    }
}