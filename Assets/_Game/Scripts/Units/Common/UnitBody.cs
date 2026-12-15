using System;
using UnityEngine;

public sealed class UnitBody : MonoBehaviour
{
    [SerializeField] private Unit currentUnit;
    [SerializeField] private Transform roleStaging;

    public Unit CurrentUnit => currentUnit;
    public bool IsHeld { get; set; }
    public TowerStation Tower { get; set; }
    public bool IsProtectedByTower => Tower && Tower.ProtectsOccupant;
    public House Home { get; set; }
    public event Action UnitChanged;

    public bool CanReplaceWith(Unit prefab)
    {
        return roleStaging && !roleStaging.gameObject.activeSelf && currentUnit && !currentUnit.IsDead &&
               prefab && prefab.MaxHealth > 0f &&
               currentUnit.GetType() != prefab.GetType();
    }

    public bool TryReplaceWith(Unit prefab)
    {
        if (!CanReplaceWith(prefab))
        {
            return false;
        }

        // Назначаем здоровье и владельца до включения новой роли, чтобы их увидели Awake и OnEnable.
        Unit nextUnit = Instantiate(prefab, roleStaging, false);
        nextUnit.gameObject.SetActive(false);
        nextUnit.InheritHealth(currentUnit);
        nextUnit.transform.SetParent(transform, false);
        Unit previousUnit = currentUnit;
        currentUnit = nextUnit;
        previousUnit.gameObject.SetActive(false);
        nextUnit.gameObject.SetActive(true);
        UnitChanged?.Invoke();
        Destroy(previousUnit.gameObject);
        return true;
    }
}
