using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Unit), typeof(UnitAttack))]
public sealed class AllyPursuit : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float retargetInterval = 0.25f;

    private Unit unit;
    private UnitAttack attack;
    private NavMeshAgent agent;
    private BoardPlacement board;
    private NavMeshPath candidatePath;
    private float nextRetarget;

    private void Start()
    {
        unit = GetComponent<Unit>();
        attack = GetComponent<UnitAttack>();
        agent = unit.WorldRoot.GetComponent<NavMeshAgent>();
        board = GetComponentInParent<BoardPlacement>();
        candidatePath = new NavMeshPath();

        if (agent)
        {
            agent.speed = unit.WalkingSpeed;
            agent.angularSpeed = unit.RotationSpeed;
            agent.stoppingDistance = attack.Range * 0.85f;
            agent.updateRotation = true;
        }
    }

    private void Update()
    {
        if (!agent || !agent.isOnNavMesh || !unit.CanFight || (board && !board.IsReady) ||
            Time.time < nextRetarget)
        {
            return;
        }
        nextRetarget = Time.time + retargetInterval;
        UpdatePath();
    }

    private void UpdatePath()
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        float closestDistance = float.PositiveInfinity;
        Vector3 destination = default;
        foreach (Unit enemy in Unit.ActiveUnits)
        {
            if (!enemy.IsEnemy || !enemy.CanFight || enemy.gameObject.scene != gameObject.scene ||
                (board && !enemy.WorldRoot.IsChildOf(board.transform)))
            {
                continue;
            }

            Vector3 position = enemy.WorldRoot.position;
            float distance = (position - agent.nextPosition).sqrMagnitude;
            if (distance >= closestDistance ||
                !NavMesh.SamplePosition(position, out NavMeshHit hit, 0.025f, filter) ||
                !agent.CalculatePath(hit.position, candidatePath) ||
                candidatePath.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            closestDistance = distance;
            destination = hit.position;
        }

        if (closestDistance <= attack.Range * attack.Range || float.IsPositiveInfinity(closestDistance))
        {
            Stop();
        }
        else
        {
            agent.isStopped = false;
            if (!agent.SetDestination(destination))
            {
                Stop();
            }
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    private void Stop()
    {
        if (agent && agent.isOnNavMesh && agent.hasPath)
        {
            agent.ResetPath();
        }
    }
}
