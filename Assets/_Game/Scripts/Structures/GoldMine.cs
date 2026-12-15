using UnityEngine;

public sealed class GoldMine : ResourceProductionBuilding
{
    [SerializeField, Min(0)] private int goldPerCycle = 5;
    [SerializeField, Min(0)] private int stonePerCycle = 1;

    protected override WorkerRole RequiredJob => WorkerRole.Miner;

    protected override void Produce()
    {
        ProduceResource(ResourceType.Gold, goldPerCycle);
        ProduceResource(ResourceType.Stone, stonePerCycle);
    }
}
