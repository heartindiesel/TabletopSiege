using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public enum WorkerRole
{
    Miner = 1,
    Forester = 2,
    Farmer = 3
}

public sealed class ResourceWorker : Citizen
{
    private const float SearchInterval = 0.35f;
    private const float ArrivalDistance = 0.012f;
    private static readonly float[] WorkClearances = { 0.02f, 0.035f, 0.055f, 0.075f };
    private static readonly float[] WorkSideOffsets = { 0f, -0.75f, 0.75f };

    [SerializeField, FormerlySerializedAs("producedResource")] private WorkerRole job = WorkerRole.Forester;

    private readonly Collider[] workPointOverlaps = new Collider[32];
    private UnitHealthBar healthBar;
    private BoardPlacement board;
    private NavMeshAgent agent;
    private NavMeshPath path;
    private ResourceProductionBuilding workplace;
    private Vector3 localWorkPoint;
    private float nextSearch;
    private bool atWork;

    public WorkerRole Job => job;
    protected override bool CanWander => false;

    protected override void Awake()
    {
        base.Awake();
        healthBar = GetComponentInChildren<UnitHealthBar>(true);
        // Работник сам выбирает маршрут, а границы для посадки берёт из CitizenWander.
        agent = GetComponentInParent<NavMeshAgent>();
        board = GetComponentInParent<BoardPlacement>();
        path = new NavMeshPath();
        if (agent) agent.updateRotation = true;
    }

    protected override void OnDisable()
    {
        LeaveWorkplace();
        base.OnDisable();
    }

    private void Update()
    {
        if (!CanFight || !board || !board.IsReady || !agent || !agent.isOnNavMesh)
        {
            return;
        }

        if (workplace && (!workplace.isActiveAndEnabled || workplace.IsDead))
        {
            LeaveWorkplace();
        }

        if (!workplace)
        {
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + SearchInterval;
                FindWorkplace();
            }
            return;
        }

        if (atWork || agent.pathPending)
        {
            return;
        }

        Vector3 destination = workplace.transform.TransformPoint(localWorkPoint);
        if ((agent.nextPosition - destination).sqrMagnitude <= ArrivalDistance * ArrivalDistance)
        {
            StopAtWorkplace();
        }
        else if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            LeaveWorkplace();
        }
    }

    private void FindWorkplace()
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        ResourceProductionBuilding closest = null;
        Vector3 destination = default;
        float bestDistance = float.PositiveInfinity;
        foreach (Building building in Building.Active)
        {
            if (building is not ResourceProductionBuilding station || !station.CanReserve(Job) ||
                !station.transform.IsChildOf(board.transform))
            {
                continue;
            }

            for (int side = 0; side < 4; side++)
            {
                if (!TryFindWorkPoint(station, side, filter, out Vector3 point, out float distance))
                {
                    continue;
                }
                if (distance < bestDistance)
                {
                    closest = station;
                    destination = point;
                    bestDistance = distance;
                }
            }
        }

        if (closest && agent.SetDestination(destination))
        {
            ReserveWorkplace(closest, destination);
            agent.stoppingDistance = ArrivalDistance * 0.5f;
            agent.isStopped = false;
        }
    }

    private bool TryFindWorkPoint(ResourceProductionBuilding station, int side, NavMeshQueryFilter filter,
        out Vector3 point, out float distance)
    {
        foreach (float clearance in WorkClearances)
        foreach (float sideOffset in WorkSideOffsets)
        {
            if (!TrySampleWorkPoint(station, side, clearance, sideOffset, filter, Body, agent, workPointOverlaps, out point) ||
                !agent.CalculatePath(point, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            Vector3 previous = agent.nextPosition;
            distance = 0f;
            foreach (Vector3 corner in path.corners)
            {
                distance += Vector3.Distance(previous, corner);
                previous = corner;
            }
            return true;
        }

        point = default;
        distance = 0f;
        return false;
    }

    public static bool TryFindHiringPoint(ResourceProductionBuilding station, UnitBody resident, NavMeshAgent agent,
        Collider[] overlaps, out Vector3 point)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        for (int side = 0; side < 4; side++)
        foreach (float clearance in WorkClearances)
        foreach (float sideOffset in WorkSideOffsets)
        {
            if (TrySampleWorkPoint(station, side, clearance, sideOffset, filter, resident, agent, overlaps, out point))
            {
                return true;
            }
        }

        point = default;
        return false;
    }

    private static bool TrySampleWorkPoint(ResourceProductionBuilding station, int side, float clearance,
        float sideOffset, NavMeshQueryFilter filter, UnitBody resident, NavMeshAgent agent, Collider[] overlaps,
        out Vector3 point)
    {
        Vector3 halfSize = station.Footprint.size * 0.5f;
        Vector3 offset = side < 2 ? Vector3.forward * halfSize.z : Vector3.right * halfSize.x;
        Vector3 candidate = station.ApproachPoint(side, clearance) + station.transform.TransformVector(offset * sideOffset);
        bool found = NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.018f, filter);
        point = hit.position;
        return found && resident.CurrentUnit.CanStandAt(point) &&
               PlacementClearance.IsFreeForUnit(point, station.transform.rotation, agent, overlaps, resident);
    }

    public void StartAtWorkplace(ResourceProductionBuilding station, Vector3 point)
    {
        ReserveWorkplace(station, point);
        StopAtWorkplace();
    }

    private void ReserveWorkplace(ResourceProductionBuilding station, Vector3 point)
    {
        workplace = station;
        localWorkPoint = station.transform.InverseTransformPoint(point);
        station.Reserve(this);
    }

    private void StopAtWorkplace()
    {
        agent.ResetPath();
        agent.isStopped = true;
        Vector3 facing = Vector3.ProjectOnPlane(workplace.transform.position - agent.nextPosition, board.transform.up);
        if (facing.sqrMagnitude > 0.000001f)
        {
            WorldRoot.rotation = Quaternion.LookRotation(facing, board.transform.up);
        }
        atWork = true;
    }

    public bool IsWorkingAt(ResourceProductionBuilding station)
    {
        return atWork && workplace == station && CanFight && agent && agent.isOnNavMesh;
    }

    public void LeaveWorkplace()
    {
        if (workplace)
        {
            workplace.Release(this);
        }
        if ((workplace || atWork) && agent && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.isStopped = true;
        }
        workplace = null;
        atWork = false;
        nextSearch = Time.time + SearchInterval;
        ShowWorkProgress(false, 0f);
    }

    public void ShowWorkProgress(bool show, float progress)
    {
        if (healthBar) healthBar.SetWorkProgress(show, progress);
    }
}
