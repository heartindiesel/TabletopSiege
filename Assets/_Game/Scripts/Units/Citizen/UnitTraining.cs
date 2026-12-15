using System;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoardPlacement), typeof(ResourceBank))]
public sealed class UnitTraining : MonoBehaviour
{
    [Serializable]
    private struct Offer
    {
        public Unit rolePrefab;
        public ResourceCost price;
    }

    [SerializeField] private Offer[] offers = Array.Empty<Offer>();
    [SerializeField] private AudioClip[] trainingCompletedSounds;

    private readonly Collider[] workPointOverlaps = new Collider[32];
    private BoardPlacement board;
    private ResourceBank bank;

    private void Awake()
    {
        board = GetComponent<BoardPlacement>();
        bank = GetComponent<ResourceBank>();
    }

    public ResourceCost GetPrice(int index) => offers[index].price;

    public int FindOffer(Unit prefab)
    {
        if (!prefab) return -1;

        for (int i = 0; i < offers.Length; i++)
        {
            if (offers[i].rolePrefab == prefab) return i;
        }
        return -1;
    }

    public string Train(int index)
    {
        if (!board.IsReady || index < 0 || index >= offers.Length)
        {
            return "Training unavailable";
        }

        Offer offer = offers[index];
        bool needsNavMesh = offer.rolePrefab is ResourceWorker;
        UnitBody nearest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Unit candidate in Unit.ActiveUnits)
        {
            if (!candidate.CanFight || !IsFreeResident(candidate.Body) ||
                (needsNavMesh && (!candidate.Body.TryGetComponent(out NavMeshAgent agent) || !agent.isOnNavMesh)))
            {
                continue;
            }

            float distance = (candidate.WorldRoot.position - transform.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                nearest = candidate.Body;
                bestDistance = distance;
            }
        }

        return Train(offer, nearest);
    }

    public bool TryTrainRole(Unit rolePrefab, UnitBody resident)
    {
        int index = FindOffer(rolePrefab);
        if (index < 0) return false;

        if (board.IsReady) Train(offers[index], resident);
        return true;
    }

    private string Train(Offer offer, UnitBody resident)
    {
        if (!IsFreeResident(resident))
        {
            return "No idle villagers";
        }

        if (!offer.rolePrefab || !resident.CanReplaceWith(offer.rolePrefab))
        {
            return "Role unavailable";
        }

        if (offer.rolePrefab is ResourceWorker worker)
        {
            return HireWorker(offer, worker, resident);
        }

        if (!bank.TrySpend(offer.price))
        {
            return "Not enough resources";
        }

        if (!resident.TryReplaceWith(offer.rolePrefab))
        {
            bank.Refund(offer.price);
            return "Training unavailable";
        }

        SoundManager.PlaySfx(trainingCompletedSounds, resident.transform.position);
        return "Unit trained";
    }

    private string HireWorker(Offer offer, ResourceWorker worker, UnitBody resident)
    {
        if (resident.IsHeld || !resident.TryGetComponent(out NavMeshAgent agent) || !agent.isOnNavMesh)
        {
            return "No idle villagers";
        }

        ResourceProductionBuilding workplace = null;
        Vector3 workPoint = default;
        Vector3 origin = agent.nextPosition;
        float closestDistance = float.PositiveInfinity;
        foreach (Building building in Building.Active)
        {
            if (building is not ResourceProductionBuilding station || !station.CanReserve(worker.Job) ||
                !station.transform.IsChildOf(board.transform) ||
                !ResourceWorker.TryFindHiringPoint(station, resident, agent, workPointOverlaps, out Vector3 candidate))
            {
                continue;
            }

            float distance = (candidate - origin).sqrMagnitude;
            if (distance < closestDistance)
            {
                workplace = station;
                workPoint = candidate;
                closestDistance = distance;
            }
        }

        if (!workplace)
        {
            return "A free workstation is required";
        }
        if (!bank.TrySpend(offer.price))
        {
            return "Not enough resources";
        }
        if (!agent.Warp(workPoint))
        {
            bank.Refund(offer.price);
            return "Workstation unavailable";
        }
        if (!resident.TryReplaceWith(worker))
        {
            agent.Warp(origin);
            bank.Refund(offer.price);
            return "Training unavailable";
        }

        var workerInstance = (ResourceWorker)resident.CurrentUnit;
        workerInstance.StartAtWorkplace(workplace, workPoint);
        SoundManager.PlaySfx(trainingCompletedSounds, resident.transform.position);
        return "Worker hired";
    }

    private bool IsFreeResident(UnitBody resident)
    {
        return resident && resident.isActiveAndEnabled && resident.transform.IsChildOf(transform) &&
               resident.CurrentUnit && !resident.CurrentUnit.IsDead &&
               resident.CurrentUnit.GetType() == typeof(Citizen);
    }
}
