using UnityEngine;
using UnityEngine.AI;

public sealed class CitizenWander : MonoBehaviour
{
    private enum State
    {
        Idle,
        Walking
    }

    [SerializeField, Min(0f)] private float stateChangeDelay = 3f;
    [SerializeField, Min(0f)] private float wanderRadius = 0.15f;

    private State currentState = State.Idle;
    private SettlementZone settlementZone;
    private NavMeshAgent navMeshAgent;
    private float rotationSpeed;
    private NavMeshPath wanderPath;
    private float idleTime;
    private bool canWander;

    public bool CanStandAt(Vector3 position)
    {
        return !settlementZone || settlementZone.ContainsPoint(position);
    }

    public void Configure(float walkingSpeed, float turnSpeed, bool allowWandering)
    {
        navMeshAgent = GetComponentInParent<NavMeshAgent>();
        rotationSpeed = turnSpeed;
        canWander = allowWandering;
        if (navMeshAgent)
        {
            navMeshAgent.speed = walkingSpeed;
            navMeshAgent.angularSpeed = turnSpeed;
            navMeshAgent.updateRotation = false;
        }

        if (!canWander)
        {
            StopAgent();
            return;
        }

        wanderPath = new NavMeshPath();
        idleTime = stateChangeDelay;
    }

    private void Start()
    {
        int zoneLayer = LayerMask.NameToLayer("Settlement Zone");
        if (zoneLayer < 0)
        {
            return;
        }

        BoardPlacement board = GetComponentInParent<BoardPlacement>();
        SettlementZone[] zones = board
            ? board.GetComponentsInChildren<SettlementZone>()
            : FindObjectsByType<SettlementZone>(FindObjectsSortMode.None);

        foreach (SettlementZone zone in zones)
        {
            if (zone.gameObject.scene == gameObject.scene &&
                zone.gameObject.layer == zoneLayer &&
                zone.isActiveAndEnabled &&
                zone.ContainsPoint(transform.position))
            {
                settlementZone = zone;
                return;
            }
        }
    }

    private void Update()
    {
        if (!navMeshAgent || !navMeshAgent.isOnNavMesh)
        {
            return;
        }

        if (!canWander)
        {
            return;
        }

        if (currentState == State.Walking)
        {
            if (navMeshAgent.pathPending)
            {
                return;
            }

            if (navMeshAgent.hasPath && navMeshAgent.remainingDistance > navMeshAgent.stoppingDistance)
            {
                TurnTowardPath();
                return;
            }

            navMeshAgent.ResetPath();
            currentState = State.Idle;
            idleTime = stateChangeDelay;
            return;
        }

        idleTime -= Time.deltaTime;
        if (idleTime > 0f)
        {
            return;
        }

        idleTime = stateChangeDelay;
        if (TryWalkToRandomPoint())
        {
            currentState = State.Walking;
        }
    }

    private void StopAgent()
    {
        if (!navMeshAgent || !navMeshAgent.isOnNavMesh)
        {
            return;
        }

        navMeshAgent.ResetPath();
        navMeshAgent.isStopped = true;
    }

    private bool TryWalkToRandomPoint()
    {
        if (wanderRadius <= 0f)
        {
            return false;
        }

        Vector3 origin = navMeshAgent.nextPosition;
        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        Vector3 candidate = origin + new Vector3(offset.x, 0f, offset.y);
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = navMeshAgent.agentTypeID,
            areaMask = navMeshAgent.areaMask
        };

        if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, wanderRadius, filter))
        {
            return false;
        }

        Vector3 displacement = hit.position - origin;
        displacement.y = 0f;
        if (displacement.sqrMagnitude > wanderRadius * wanderRadius ||
            displacement.sqrMagnitude <= navMeshAgent.stoppingDistance * navMeshAgent.stoppingDistance)
        {
            return false;
        }

        if (settlementZone && !settlementZone.ContainsPoint(hit.position))
        {
            return false;
        }

        if (!navMeshAgent.CalculatePath(hit.position, wanderPath) ||
            wanderPath.status != NavMeshPathStatus.PathComplete)
        {
            return false;
        }

        if (settlementZone)
        {
            foreach (Vector3 corner in wanderPath.corners)
            {
                if (!settlementZone.ContainsPoint(corner))
                {
                    return false;
                }
            }
        }

        if (!navMeshAgent.SetPath(wanderPath))
        {
            return false;
        }

        navMeshAgent.isStopped = true;
        return true;
    }

    private void TurnTowardPath()
    {
        Vector3 direction = navMeshAgent.steeringTarget - navMeshAgent.nextPosition;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.00000001f)
        {
            navMeshAgent.isStopped = false;
            return;
        }

        Quaternion target = Quaternion.LookRotation(direction);
        navMeshAgent.transform.rotation = Quaternion.RotateTowards(navMeshAgent.transform.rotation, target, rotationSpeed * Time.deltaTime);
        navMeshAgent.isStopped = rotationSpeed > 0f && Quaternion.Angle(navMeshAgent.transform.rotation, target) > 10f;
    }
}
