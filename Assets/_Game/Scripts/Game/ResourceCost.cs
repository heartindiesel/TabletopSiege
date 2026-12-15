using System;
using UnityEngine;

public enum ResourceType
{
    Gold,
    Stone,
    Wood,
    Meat
}

[Serializable]
public struct ResourceCost
{
    [SerializeField, Min(0)] private int gold;
    [SerializeField, Min(0)] private int stone;
    [SerializeField, Min(0)] private int wood;
    [SerializeField, Min(0)] private int meat;

    public ResourceCost(int gold = 0, int stone = 0, int wood = 0, int meat = 0)
    {
        this.gold = Mathf.Max(0, gold);
        this.stone = Mathf.Max(0, stone);
        this.wood = Mathf.Max(0, wood);
        this.meat = Mathf.Max(0, meat);
    }

    public int GetAmount(ResourceType type)
    {
        return Mathf.Max(0, type switch
        {
            ResourceType.Gold => gold,
            ResourceType.Stone => stone,
            ResourceType.Wood => wood,
            ResourceType.Meat => meat,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        });
    }
}
