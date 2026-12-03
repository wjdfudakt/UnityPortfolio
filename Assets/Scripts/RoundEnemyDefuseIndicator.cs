using UnityEngine;

[RequireComponent(typeof(RoundEnemy))]
public class RoundEnemyDefuseIndicator : MonoBehaviour
{
    [SerializeField] private GameObject defuseMarker;

    private RoundEnemy enemy;

    private void Awake()
    {
        enemy = GetComponent<RoundEnemy>();
        SetVisible(false);
    }

    private void LateUpdate()
    {
        bool visible =
            enemy != null &&
            enemy.isActiveAndEnabled &&
            enemy.IsDefusingRoundBomb;

        SetVisible(visible);
    }

    private void SetVisible(bool visible)
    {
        if (defuseMarker == null)
            return;

        if (defuseMarker.activeSelf != visible)
        {
            defuseMarker.SetActive(visible);
        }
    }

    private void OnDisable()
    {
        SetVisible(false);
    }
}