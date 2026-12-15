using UnityEngine;

public sealed class Farm : ResourceProductionBuilding
{
    [SerializeField, Min(1)] private int meatPerCycle = 1;

    protected override WorkerRole RequiredJob => WorkerRole.Farmer;

    protected override void Produce()
    {
        ProduceResource(ResourceType.Meat, meatPerCycle);
    }
}
