using UnityEngine;
using UnityEngine.AI;

public sealed class ZombieSpawner : MonoBehaviour
{
    [SerializeField] private Transform[] spawnPoints = System.Array.Empty<Transform>();
    [SerializeField, Min(0.001f)] private float navMeshSnapDistance = 0.025f;
    [SerializeField] private SpawnWarning warningPrefab;
    [SerializeField, Min(0f)] private float warningHeight = 0.105f;

    private readonly Collider[] spawnOverlaps = new Collider[32];
    private SpawnWarning[] warnings;
    private int[] warningCounts;
    private int nextPoint;

    private void Awake()
    {
        if (!warningPrefab) return;
        warnings = new SpawnWarning[spawnPoints.Length];
        warningCounts = new int[spawnPoints.Length];
    }

    public int NextSpawnPoint()
    {
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            int index = nextPoint;
            nextPoint = (nextPoint + 1) % spawnPoints.Length;
            if (spawnPoints[index]) return index;
        }
        return -1;
    }

    public void ShowWarning(int index)
    {
        if (warnings == null || index < 0 || !spawnPoints[index]) return;
        Transform point = spawnPoints[index];
        if (!warnings[index])
        {
            warnings[index] = Instantiate(warningPrefab, point.position + transform.up * warningHeight,
                transform.rotation, point);
        }
        warningCounts[index]++;
        warnings[index].gameObject.SetActive(true);
    }

    public void HideWarning(int index)
    {
        if (warnings == null || index < 0 || warningCounts[index] == 0) return;

        warningCounts[index]--;
        if (warningCounts[index] == 0 && warnings[index]) warnings[index].gameObject.SetActive(false);
    }

    public void ClearWarnings()
    {
        if (warnings == null) return;
        for (int i = 0; i < warnings.Length; i++)
        {
            warningCounts[i] = 0;
            if (warnings[i]) warnings[i].gameObject.SetActive(false);
        }
    }

    public Unit Spawn(Unit prefab, int pointIndex)
    {
        if (!prefab || prefab.gameObject.scene.IsValid() || !prefab.IsEnemy ||
            pointIndex < 0 || pointIndex >= spawnPoints.Length || !spawnPoints[pointIndex])
        {
            return null;
        }

        Transform point = spawnPoints[pointIndex];
        Vector3 position = point.position;
        if (!prefab.TryGetComponent(out NavMeshAgent agent))
        {
            if (!PlacementClearance.IsFreeForUnit(position, point.rotation, null, spawnOverlaps)) return null;
        }
        else
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!TryFindSpawnPoint(point, agent, filter, out position)) return null;
        }

        return Instantiate(prefab, position, point.rotation, transform);
    }

    private bool TryFindSpawnPoint(Transform point, NavMeshAgent agent, NavMeshQueryFilter filter, out Vector3 position)
    {
        const int directions = 8;
        Vector3 up = transform.up;
        for (int probe = 0; probe <= directions * 2; probe++)
        {
            Vector3 sample = point.position;
            if (probe > 0)
            {
                int offset = probe - 1;
                float radius = (offset / directions + 1) * 0.03f;
                sample += Quaternion.AngleAxis(offset % directions * 45f, up) * transform.right * radius;
            }
            if (NavMesh.SamplePosition(sample, out NavMeshHit hit, navMeshSnapDistance, filter) &&
                Mathf.Abs(Vector3.Dot(hit.position - point.position, up)) <= navMeshSnapDistance &&
                PlacementClearance.IsFreeForUnit(hit.position, point.rotation, agent, spawnOverlaps))
            {
                position = hit.position;
                return true;
            }
        }

        position = default;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        foreach (Transform point in spawnPoints)
        {
            if (point)
            {
                Gizmos.DrawWireSphere(point.position, 0.012f);
            }
        }
    }
}
