using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class DefenseEnemy : MonoBehaviour
{
    [Header("체력")]
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    [Header("실행 중 확인용")]
    [SerializeField] private float currentHealth;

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
    }

    public bool Initialize(
        GameManager manager,
        Transform target,
        int avoidancePriority)
    {
        initialized = false;
        movementEnabled = false;

        gameManager = manager;
        objective = target;

        currentHealth = Mathf.Max(1f, maxHealth);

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
        if (!IsAlive || !movementEnabled)
            return;

        if (gameManager == null || objective == null)
        {
            StopMoving();
            return;
        }

        if (!agent.isActiveAndEnabled || !agent.isOnNavMesh)
            return;

        bool canMove =
            gameManager.IsDefense &&
            gameManager.IsPlaying &&
            gameManager.CanLook;

        agent.isStopped = !canMove;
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