using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class DefenseNavigationTest : MonoBehaviour
{
    [SerializeField] private Transform destination;

    private NavMeshAgent agent;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (destination == null)
        {
            Debug.LogError(
                "이동 목적지가 연결되지 않았습니다. Destination에 PlayPoint를 연결하세요.",
                this
            );
            return;
        }

        if (!agent.isOnNavMesh)
        {
            Debug.LogError(
                "테스트 적이 NavMesh 위에 없습니다. 시작 위치와 Bake 상태를 확인하세요.",
                this
            );
            return;
        }

        agent.isStopped = false;

        if (!agent.SetDestination(destination.position))
        {
            Debug.LogError(
                "이동 경로 요청에 실패했습니다.",
                this
            );
        }
    }
}