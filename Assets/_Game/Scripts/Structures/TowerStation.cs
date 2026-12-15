using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Building))]
public sealed class TowerStation : MonoBehaviour
{
    private static readonly HashSet<TowerStation> active = new HashSet<TowerStation>();

    [SerializeField] private Vector3 standingPosition = new Vector3(0f, 0.075f, 0f);
    [SerializeField, Min(0.001f)] private float placementRadius = 0.05f;
    [SerializeField] private bool allowAnyAlly;
    [SerializeField] private bool protectOccupant = true;

    private Building building;
    private UnitBody occupant;

    public Vector3 StandingPosition => transform.TransformPoint(standingPosition);
    public bool ProtectsOccupant => protectOccupant;

    private void Awake()
    {
        building = GetComponent<Building>();
    }

    private void OnEnable()
    {
        active.Add(this);
        building.Died += HandleDestroyed;
    }

    private void OnDisable()
    {
        active.Remove(this);
        building.Died -= HandleDestroyed;
        EjectOccupant();
    }

    public static bool TryPlace(UnitBody body, Vector3 position, BoardPlacement board)
    {
        TowerStation closest = null;
        float nearest = float.PositiveInfinity;
        foreach (TowerStation station in active)
        {
            if (!station.CanMount(body) || (board && !station.transform.IsChildOf(board.transform))) continue;
            float distance = (position - station.StandingPosition).sqrMagnitude;
            if (distance <= station.placementRadius * station.placementRadius && distance < nearest)
            {
                closest = station;
                nearest = distance;
            }
        }
        return closest && closest.Mount(body);
    }

    public static bool TryPlaceDuringFall(UnitBody body, Ray ray, float distance, BoardPlacement board)
    {
        TowerStation closest = null;
        foreach (TowerStation station in active)
        {
            if (!station.CanMount(body) || !station.transform.IsChildOf(board.transform)) continue;

            Vector3 offset = station.StandingPosition - ray.origin;
            float height = Vector3.Dot(offset, ray.direction);
            if (height >= 0f && height <= distance &&
                (offset - ray.direction * height).sqrMagnitude <= station.placementRadius * station.placementRadius)
            {
                closest = station;
                distance = height;
            }
        }
        return closest && closest.Mount(body);
    }

    public bool Mount(UnitBody body)
    {
        if (!CanMount(body)) return false;
        occupant = body;
        body.Tower = this;
        body.UnitChanged += HandleRoleChanged;
        body.transform.position = StandingPosition;
        return true;
    }

    public void Release(UnitBody body)
    {
        if (occupant != body) return;
        body.UnitChanged -= HandleRoleChanged;
        occupant = null;
        body.Tower = null;
    }

    private bool CanMount(UnitBody body)
    {
        return isActiveAndEnabled && building && !building.IsDead && !occupant && body && CanUse(body.CurrentUnit);
    }

    private bool CanUse(Unit unit) => unit && !unit.IsDead && !unit.IsEnemy &&
        (allowAnyAlly || unit is Archer || unit is Mage);

    private void HandleDestroyed(IDamageable source) => EjectOccupant();

    private void HandleRoleChanged()
    {
        if (occupant && !CanUse(occupant.CurrentUnit)) EjectOccupant();
    }

    private void EjectOccupant()
    {
        if (!occupant) return;
        UnitBody previous = occupant;
        Release(previous);
        UnitGrab grab = previous.GetComponent<UnitGrab>();
        if (grab) grab.EjectFromTower(building);
    }
}
