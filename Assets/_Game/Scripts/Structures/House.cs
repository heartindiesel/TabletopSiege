using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

public sealed class House : Building
{
    private enum FacingSide
    {
        Right,
        Left,
        Forward,
        Back
    }

    [SerializeField] private UnitBody citizenPrefab;
    [SerializeField, Min(0.1f)] private float birthInterval = 30f;
    [SerializeField, Min(1)] private int residentLimit = 5;
    [SerializeField] private TMP_Text birthTimer;
    [SerializeField] private AudioClip[] residentSpawnSounds;
    [SerializeField] private FacingSide frontSide = FacingSide.Forward;

    private readonly HashSet<UnitBody> residents = new HashSet<UnitBody>();
    private readonly Collider[] spawnOverlaps = new Collider[32];
    private BoardPlacement board;
    private WaveManager waves;
    private SettlementZone zone;
    private NavMeshQueryFilter filter;
    private NavMeshAgent citizenAgent;
    private float timeUntilBirth;
    private int shownSeconds = -1;
    private bool exitBlocked;
    private bool wasFull;

    public int ResidentLimit => Mathf.Max(1, residentLimit);

    public void IncreaseResidentLimit(int amount) => residentLimit = ResidentLimit + amount;

    protected override void Awake()
    {
        base.Awake();
        board = GetComponentInParent<BoardPlacement>();
        waves = board ? board.GetComponentInChildren<WaveManager>() : null;
        zone = GetComponentInParent<SettlementZone>();
        if (!zone && board) zone = board.GetComponentInChildren<SettlementZone>();
        timeUntilBirth = birthInterval;
        UpdateTimer();
        if (citizenPrefab && citizenPrefab.TryGetComponent(out citizenAgent))
        {
            filter = new NavMeshQueryFilter { agentTypeID = citizenAgent.agentTypeID, areaMask = citizenAgent.areaMask };
        }
    }

    private void Update()
    {
        if (IsDead || !citizenPrefab || !board || !board.IsReady || !zone || (waves && !waves.AllowsEconomy))
        {
            return;
        }

        residents.RemoveWhere(resident => !resident || !resident.CurrentUnit || resident.CurrentUnit.IsDead);
        bool isFull = residents.Count >= ResidentLimit;
        if (isFull)
        {
            if (!wasFull && birthTimer) birthTimer.text = "Full";
            wasFull = true;
            return;
        }
        if (wasFull)
        {
            wasFull = false;
            shownSeconds = -1;
        }

        timeUntilBirth -= Time.deltaTime;
        if (timeUntilBirth <= 0f)
        {
            exitBlocked = !TrySpawnCitizen();
            timeUntilBirth = exitBlocked ? 0.5f : birthInterval;
        }
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        int seconds = exitBlocked ? 0 : Mathf.CeilToInt(timeUntilBirth);
        if (birthTimer && seconds != shownSeconds)
        {
            shownSeconds = seconds;
            birthTimer.text = exitBlocked ? "Exit blocked" : $"{seconds} s";
        }
    }

    private bool TrySpawnCitizen()
    {
        if (!TryFindExit(transform.localToWorldMatrix, zone, filter, checkOccupancy: true, out Vector3 position))
        {
            return false;
        }

        UnitBody resident = Instantiate(citizenPrefab, position, transform.rotation, board.transform);
        resident.Home = this;
        residents.Add(resident);
        SoundManager.PlaySfx(residentSpawnSounds, position);
        return true;
    }

    public Vector3 ReturnPoint(float clearance, float offset)
    {
        Vector3 sideways = frontSide is FacingSide.Right or FacingSide.Left ? Vector3.forward : Vector3.right;
        return transform.TransformPoint(LocalApproachPoint((int)frontSide, clearance) + sideways * offset);
    }

    public bool HasSpawnExit(Vector3 position, Quaternion rotation, SettlementZone placementZone)
    {
        if (!citizenPrefab || !citizenPrefab.TryGetComponent(out NavMeshAgent agent))
        {
            return false;
        }

        var query = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var pose = Matrix4x4.TRS(position, rotation, transform.lossyScale);
        return TryFindExit(pose, placementZone, query, checkOccupancy: false, out _);
    }

    private bool TryFindExit(Matrix4x4 pose, SettlementZone placementZone, NavMeshQueryFilter query,
        bool checkOccupancy, out Vector3 position)
    {
        Vector3 origin = pose.GetColumn(3);
        Vector3 up = ((Vector3)pose.GetColumn(1)).normalized;
        // Вырез в NavMesh может отодвинуть доступное место от стены.
        for (float clearance = 0.028f; clearance <= 0.12f; clearance += 0.022f)
        {
            for (int side = 0; side < 4; side++)
            {
                Vector3 candidate = pose.MultiplyPoint3x4(LocalApproachPoint(side, clearance));
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 0.021f, query) &&
                    placementZone.ContainsPoint(hit.position) &&
                    Mathf.Abs(Vector3.Dot(hit.position - origin, up)) <= 0.015f &&
                    (!checkOccupancy ||
                     PlacementClearance.IsFreeForUnit(hit.position, transform.rotation, citizenAgent, spawnOverlaps)))
                {
                    position = hit.position;
                    return true;
                }
            }
        }
        position = default;
        return false;
    }

}
