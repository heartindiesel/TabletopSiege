using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public sealed class Zombie : Unit
{
    private const float DecoyTargetRadius = 0.32f;

    [SerializeField] private string displayName = "Skeleton";
    [SerializeField, Min(0.05f)] private float retargetInterval = 0.3f;
    [SerializeField, Min(0.001f)] private float targetSnapDistance = 0.025f;
    [SerializeField, Min(0f)] private float targetRadius = 0.20f;
    [SerializeField, Min(0.01f)] private float baseImpactDamage = 1f;
    [SerializeField, Min(0)] private int killGoldReward = 2;

    private NavMeshAgent agent;
    private Animator animator;
    private UnitAttack attack;
    private float unitStoppingDistance;
    private BoardPlacement board;
    private MainBase mainBase;
    private ResourceBank bank;
    private NavMeshPath candidatePath;
    private float nextRetargetTime;
    private float stalledTime;
    private bool pausedByBoard;
    private int boardChangedFrame = -1;

    public override bool IsEnemy => true;
    public string DisplayName => displayName;

    public bool HasStalled(float timeout)
    {
        bool moving = agent.isOnNavMesh && agent.velocity.sqrMagnitude > 0.000001f;
        bool fighting = attack && attack.HasTargetInRange;
        stalledTime = moving || fighting ? 0f : stalledTime + Time.deltaTime;
        return stalledTime >= timeout;
    }

    protected override void Awake()
    {
        base.Awake();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        attack = GetComponent<UnitAttack>();
        unitStoppingDistance = agent.stoppingDistance;
        board = GetComponentInParent<BoardPlacement>();
        mainBase = board ? board.GetComponentInChildren<MainBase>() : null;
        bank = board ? board.GetComponent<ResourceBank>() : null;
        candidatePath = new NavMeshPath();
        agent.speed = WalkingSpeed;
        agent.angularSpeed = RotationSpeed;
    }

    protected override void OnKilledByDamage()
    {
        if (mainBase && !mainBase.IsDead && bank) bank.Add(ResourceType.Gold, killGoldReward, WorldRoot);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        nextRetargetTime = Time.time;
        if (board)
        {
            board.MovementChanged += HandleBoardMovement;
            HandleBoardMovement();
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (board)
        {
            board.MovementChanged -= HandleBoardMovement;
        }
        if (agent && agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
    }

    private void Update()
    {
        if (IsDead || (board && !board.IsReady))
        {
            return;
        }
        if (pausedByBoard && Time.frameCount > boardChangedFrame)
        {
            agent.enabled = true;
            pausedByBoard = false;
        }
        if (!agent.isOnNavMesh)
        {
            return;
        }
        if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController &&
            (!animator.isInitialized || animator.GetCurrentAnimatorStateInfo(0).IsTag("Spawning")))
        {
            return;
        }
        if (Time.time < nextRetargetTime)
        {
            return;
        }

        nextRetargetTime = Time.time + retargetInterval;
        UpdatePath();
    }

    private void UpdatePath()
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        IDamageable target = FindTarget(filter, out Vector3 destination);
        if (target && FollowTarget(target, destination, target is Building ? 0.002f : unitStoppingDistance))
        {
            return;
        }

        FollowBase(filter);
    }

    private IDamageable FindTarget(NavMeshQueryFilter filter, out Vector3 destination)
    {
        IDamageable target = null;
        destination = default;
        Vector3 origin = agent.nextPosition;
        float nearestDistance = targetRadius * targetRadius;
        bool hasDecoyTarget = false;
        foreach (Building building in Building.Active)
        {
            bool isDecoy = building is ExplosiveDecoy;
            if ((hasDecoyTarget && !isDecoy) || building.IsDead || !IsOnThisBoard(building.transform) ||
                !building.CanBeTargetedBy(attack && attack.UsesProjectile))
            {
                continue;
            }
            float distance = (building.ClosestGroundPoint(origin) - origin).sqrMagnitude;
            float maxDistance = isDecoy && !hasDecoyTarget ? DecoyTargetRadius * DecoyTargetRadius : nearestDistance;
            if (distance > maxDistance)
            {
                continue;
            }

            if (building is ResourceProductionBuilding production && production.WorkingWorker is ResourceWorker worker)
            {
                if (TryGetUnitApproach(worker, filter, out Vector3 workerApproach))
                {
                    target = worker;
                    nearestDistance = distance;
                    destination = workerApproach;
                }
                continue;
            }

            if (FindBuildingApproach(building, origin, filter, out Vector3 approach))
            {
                target = building;
                nearestDistance = distance;
                destination = approach;
                hasDecoyTarget = isDecoy;
            }
        }

        if (hasDecoyTarget) return target;

        foreach (Unit unit in ActiveUnits)
        {
            if (unit.IsEnemy || unit.IsDead || !unit.CanFight ||
                (unit.Body && unit.Body.IsProtectedByTower) || !IsOnThisBoard(unit.WorldRoot))
            {
                continue;
            }
            Vector3 position = unit.WorldRoot.position;
            float distance = (position - origin).sqrMagnitude;
            if (distance <= nearestDistance && TryGetUnitApproach(unit, filter, out Vector3 approach))
            {
                target = unit;
                nearestDistance = distance;
                destination = approach;
            }
        }
        return target;
    }

    private bool FindBuildingApproach(Building building, Vector3 origin, NavMeshQueryFilter filter,
        out Vector3 destination)
    {
        if (CanShootFromHere(building))
        {
            destination = origin;
            return true;
        }

        destination = default;
        float range = attack ? attack.BuildingRange : unitStoppingDistance;
        float nearestApproach = float.PositiveInfinity;
        for (int side = 0; side < 4; side++)
        {
            Vector3 point = building.ApproachPoint(side, range * 0.65f);
            if (!TryGetPath(point, filter, out Vector3 hit) ||
                (hit - building.ClosestGroundPoint(hit)).sqrMagnitude > range * range)
            {
                continue;
            }

            float distance = (hit - origin).sqrMagnitude;
            if (distance < nearestApproach)
            {
                nearestApproach = distance;
                destination = hit;
            }
        }

        return nearestApproach < float.PositiveInfinity;
    }

    private bool TryGetUnitApproach(Unit unit, NavMeshQueryFilter filter, out Vector3 destination)
    {
        if (CanShootFromHere(unit))
        {
            destination = agent.nextPosition;
            return true;
        }
        return TryGetPath(unit.WorldRoot.position, filter, out destination);
    }

    private bool CanShootFromHere(IDamageable target) => attack && attack.UsesProjectile && attack.IsInRange(target);

    private bool TryGetPath(Vector3 destination, NavMeshQueryFilter filter, out Vector3 hitPoint)
    {
        hitPoint = destination;
        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, targetSnapDistance, filter))
        {
            return false;
        }

        hitPoint = hit.position;
        return agent.CalculatePath(hitPoint, candidatePath) && candidatePath.status == NavMeshPathStatus.PathComplete;
    }

    private bool IsOnThisBoard(Transform target)
    {
        return board ? target.IsChildOf(board.transform) : target.gameObject.scene == gameObject.scene;
    }

    private bool FollowTarget(IDamageable target, Vector3 destination, float stoppingDistance)
    {
        if (CanShootFromHere(target))
        {
            if (agent.hasPath || agent.pathPending) agent.ResetPath();
            attack.SetTarget(target);
            return true;
        }

        agent.stoppingDistance = stoppingDistance;
        if (!agent.SetDestination(destination))
        {
            return false;
        }
        if (attack)
        {
            attack.SetTarget(target);
        }
        return true;
    }

    private void FollowBase(NavMeshQueryFilter filter)
    {
        if (attack)
        {
            attack.SetTarget(null);
        }
        if (mainBase && !mainBase.IsDead && mainBase.Touches(transform.position, agent.radius))
        {
            if (attack) attack.PlayHitEffects(mainBase);
            mainBase.TakeDamage(baseImpactDamage);
            Die();
            return;
        }

        if (mainBase && !mainBase.IsDead)
        {
            agent.stoppingDistance = 0f;
            if ((agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete &&
                 mainBase.Touches(agent.destination, agent.radius)) ||
                (TryFindBaseApproach(filter, out Vector3 destination) && agent.SetDestination(destination)))
            {
                return;
            }
        }
        agent.ResetPath();
    }

    private bool TryFindBaseApproach(NavMeshQueryFilter filter, out Vector3 destination)
    {
        destination = default;
        float nearestDistance = float.PositiveInfinity;
        Vector3 origin = agent.nextPosition;
        for (int side = 0; side < 4; side++)
        {
            if (!TryGetPath(mainBase.ApproachPoint(side), filter, out Vector3 point) ||
                !mainBase.Touches(point, agent.radius))
            {
                continue;
            }

            float distance = (point - origin).sqrMagnitude;
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                destination = point;
            }
        }
        return nearestDistance < float.PositiveInfinity;
    }

    private void HandleBoardMovement()
    {
        boardChangedFrame = Time.frameCount;
        nextRetargetTime = Time.time;
        if (!board.IsReady && agent.enabled)
        {
            agent.enabled = false;
            pausedByBoard = true;
        }
    }
}
