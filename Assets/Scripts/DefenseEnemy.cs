using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class DefenseEnemy : MonoBehaviour
{
    [Header("체력")]
    [SerializeField, Min(1f)]
    private float maxHealth = 100f;

    [Header("실행 중 확인용")]
    [SerializeField] private float currentHealth;

    [Header("플레이어 감지")]
    [SerializeField, Min(1f)]
    private float detectionRange = 18f;

    [Tooltip("적의 정면을 기준으로 좌우를 합친 감지 각도")]
    [SerializeField, Range(10f, 360f)]
    private float detectionAngle = 120f;

    [Tooltip("적의 발 위치를 기준으로 한 시야 검사 높이")]
    [SerializeField, Min(0.1f)]
    private float eyeHeight = 1.6f;

    [Header("공격")]
    [SerializeField, Min(0.1f)]
    private float attackDamage = 10f;

    [SerializeField, Min(0.1f)]
    private float attackInterval = 1.2f;

    [Tooltip("플레이어를 발견한 뒤 첫 공격까지 필요한 시간")]
    [SerializeField, Min(0f)]
    private float aimDuration = 0.8f;

    [SerializeField, Min(1f)]
    private float attackTurnSpeed = 360f;

    [Header("해체 표시")]
    [SerializeField] private GameObject defuseMarker;

    [Header("플레이어 발견 표시")]
    [SerializeField] private GameObject alertMarker;

    private bool playerDetected;

    private float aimElapsed;
    private float attackCooldown;

    private NavMeshAgent agent;
    private GameManager gameManager;
    private Transform objective;

    private bool initialized;
    private bool movementEnabled;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;

    public bool IsAlive =>
        initialized && currentHealth > 0f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        SetDefuseMarker(false);
        SetAlertMarker(false);
    }

    public bool Initialize(
        GameManager manager,
        Transform target,
        int avoidancePriority)
    {
        initialized = false;
        movementEnabled = false;
        playerDetected = false;

        SetAlertMarker(false);
        SetDefuseMarker(false);

        gameManager = manager;
        objective = target;

        currentHealth = Mathf.Max(1f, maxHealth);
        aimElapsed = 0f;
        attackCooldown = 0f;

        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        if (gameManager == null || objective == null)
        {
            Debug.LogError(
                "적의 GameManager 또는 목표 장치가 연결되지 않았습니다.",
                this
            );
            return false;
        }

        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh)
        {
            Debug.LogError(
                "적이 NavMesh 위에 없습니다. 생성 위치와 Agent Type을 확인하세요.",
                this
            );
            return false;
        }

        agent.isStopped = true;

        agent.avoidancePriority = Mathf.Clamp(
            avoidancePriority,
            0,
            99
        );

        NavMeshPath path = new NavMeshPath();

        bool foundPath = agent.CalculatePath(
            objective.position,
            path
        );

        if (!foundPath ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            Debug.LogError(
                "적의 생성 지점에서 스파이크까지 연결된 이동 경로가 없습니다.",
                this
            );
            return false;
        }

        if (!agent.SetPath(path))
        {
            Debug.LogError(
                "적에게 이동 경로를 적용하지 못했습니다.",
                this
            );
            return false;
        }

        initialized = true;
        movementEnabled = true;

        agent.isStopped =
            !gameManager.IsPlaying ||
            !gameManager.CanLook;

        return true;
    }

    private void Update()
    {
        // 이번 프레임에서 실제로 발견했을 때만 표시한다.
        playerDetected = false;

        if (!IsAlive || !movementEnabled)
            return;

        if (gameManager == null || objective == null)
        {
            StopMoving();
            return;
        }

        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh)
            return;

        bool canAct =
            gameManager.IsDefense &&
            gameManager.IsPlaying &&
            gameManager.CanLook;

        // 일시정지나 결과 표시 중에는 이동과 공격 시간을 멈춘다.
        if (!canAct)
        {
            agent.isStopped = true;
            return;
        }

        HubPlayerController player = gameManager.Player;
        DefenseModeController defense = gameManager.ActiveDefense;

        if (player == null || defense == null)
        {
            agent.isStopped = true;
            aimElapsed = 0f;
            return;
        }

        attackCooldown = Mathf.Max(
            0f,
            attackCooldown - Time.deltaTime
        );

        // 장치 근처에서는 해체를 우선 시도한다.
        // 다른 적이 이미 해체 중이라면 false가 반환된다.
        if (defense.TryStartDefuse(this))
        {
            agent.isStopped = true;
            agent.updateRotation = false;

            // 해체를 중단한 뒤 공격하려면 다시 조준해야 한다.
            aimElapsed = 0f;

            Vector3 direction =
                objective.position - transform.position;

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
                    Mathf.Max(1f, attackTurnSpeed) * Time.deltaTime
                );
            }

            // 해체 중에는 플레이어 발견 표시와 공격을 하지 않는다.
            return;
        }

        if (CanSeePlayer(player))
        {
            playerDetected = true;

            // 경로는 유지한 채 이동만 멈춘다.
            agent.isStopped = true;

            // 공격 중에는 직접 플레이어 쪽으로 회전한다.
            agent.updateRotation = false;

            bool facingPlayer = TurnTowardsPlayer(player);

            aimElapsed += Time.deltaTime;

            if (!facingPlayer ||
                aimElapsed < Mathf.Max(0f, aimDuration) ||
                attackCooldown > 0f)
            {
                return;
            }

            // 피해 처리에서 게임이 끝날 수 있으므로 먼저 설정한다.
            attackCooldown = Mathf.Max(0.1f, attackInterval);

            defense.TakePlayerDamage(attackDamage);
            return;
        }

        // 플레이어를 놓치면 다음 발견 시 다시 조준한다.
        aimElapsed = 0f;

        // 스파이크를 향하던 이동을 재개한다.
        agent.updateRotation = true;
        agent.isStopped = false;
    }

    private void LateUpdate()
    {
        bool canShow =
            IsAlive &&
            movementEnabled &&
            agent != null &&
            agent.isActiveAndEnabled &&
            agent.isOnNavMesh &&
            Time.deltaTime > 0f &&
            gameManager != null &&
            gameManager.IsDefense &&
            gameManager.IsPlaying &&
            gameManager.CanLook;

        DefenseModeController defense = canShow
            ? gameManager.ActiveDefense
            : null;

        bool isDefusing =
            defense != null &&
            defense.DefusingEnemy == this;

        // 실제 해체 담당자는 노란색 표시만 켠다.
        SetDefuseMarker(isDefusing);

        bool showAlert =
            canShow &&
            defense != null &&
            gameManager.Player != null &&
            playerDetected &&
            !isDefusing;

        SetAlertMarker(showAlert);
    }

    private void SetDefuseMarker(bool visible)
    {
        if (defuseMarker == null)
            return;

        if (defuseMarker.activeSelf != visible)
        {
            defuseMarker.SetActive(visible);
        }
    }

    private void SetAlertMarker(bool visible)
    {
        if (alertMarker == null)
            return;

        if (alertMarker.activeSelf != visible)
        {
            alertMarker.SetActive(visible);
        }
    }

    public bool CanDefuseObjective(
        Transform target,
        float allowedDistance)
    {
        if (!IsAlive ||
            !isActiveAndEnabled ||
            !movementEnabled ||
            target == null ||
            target != objective ||
            agent == null ||
            !agent.isActiveAndEnabled ||
            !agent.isOnNavMesh)
        {
            return false;
        }

        Vector3 difference =
            target.position - transform.position;

        // 다른 높이에 있는 장치를 해체하지 못하게 한다.
        if (Mathf.Abs(difference.y) > 0.6f)
            return false;

        difference.y = 0f;

        float distance = Mathf.Max(0.1f, allowedDistance);

        if (difference.sqrMagnitude > distance * distance)
            return false;

        // 장치와 가까워도 NavMesh 경계를 사이에 두면 해체할 수 없다.
        if (!NavMesh.SamplePosition(
            target.position,
            out NavMeshHit targetHit,
            0.3f,
            agent.areaMask))
        {
            return false;
        }

        bool blocked = NavMesh.Raycast(
            agent.nextPosition,
            targetHit.position,
            out _,
            agent.areaMask
        );

        return !blocked;
    }

    private bool CanSeePlayer(HubPlayerController player)
    {
        Vector3 eyePosition =
            transform.position + Vector3.up * eyeHeight;

        // 플레이어 몸통 중심까지의 시야를 검사한다.
        Vector3 targetPosition = player.CenterPosition;
        Vector3 toPlayer = targetPosition - eyePosition;

        float distance = toPlayer.magnitude;

        if (distance > Mathf.Max(1f, detectionRange))
            return false;

        // 감지 각도는 수평 방향을 기준으로 검사한다.
        Vector3 flatDirection = toPlayer;
        flatDirection.y = 0f;

        if (flatDirection.sqrMagnitude > 0.0001f)
        {
            float angle = Vector3.Angle(
                transform.forward,
                flatDirection
            );

            if (angle > Mathf.Clamp(
                detectionAngle,
                10f,
                360f) * 0.5f)
            {
                return false;
            }
        }

        if (distance <= 0.001f)
            return true;

        // 두 지점 사이의 장애물을 검사한다.
        RaycastHit[] hits = Physics.RaycastAll(
            eyePosition,
            toPlayer / distance,
            distance,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;

            // 자신의 몸과 플레이어의 몸은 장애물에서 제외한다.
            if (hitTransform.IsChildOf(transform))
                continue;

            if (hitTransform.IsChildOf(player.transform))
                continue;

            // 벽, 엄폐물, 다른 적 등이 사이에 있으면 보이지 않는다.
            return false;
        }

        return true;
    }

    private bool TurnTowardsPlayer(HubPlayerController player)
    {
        Vector3 direction =
            player.CenterPosition - transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.0001f)
            return true;

        Quaternion targetRotation = Quaternion.LookRotation(
            direction.normalized,
            Vector3.up
        );

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            Mathf.Max(1f, attackTurnSpeed) * Time.deltaTime
        );

        // 몸이 플레이어 쪽을 충분히 향한 뒤에만 공격한다.
        return Quaternion.Angle(
            transform.rotation,
            targetRotation
        ) <= 5f;
    }

    public bool TakeDamage(float damage)
    {
        if (!IsAlive ||
            !isActiveAndEnabled ||
            gameManager == null ||
            !gameManager.IsDefense ||
            !gameManager.IsPlaying ||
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
        StopMoving();

        // 처치된 적이 같은 프레임의 다른 판정을 막지 않게 한다.
        foreach (Collider bodyCollider
                 in GetComponentsInChildren<Collider>())
        {
            bodyCollider.enabled = false;
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    public void StopMoving()
    {
        movementEnabled = false;
        playerDetected = false;

        SetDefuseMarker(false);
        SetAlertMarker(false);

        if (agent != null &&
            agent.isActiveAndEnabled &&
            agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void OnDisable()
    {
        StopMoving();
    }
}