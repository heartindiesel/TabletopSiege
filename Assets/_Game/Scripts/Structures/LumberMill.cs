using UnityEngine;

public sealed class LumberMill : ResourceProductionBuilding
{
    [SerializeField, Min(1)] private int woodPerCycle = 1;

    protected override WorkerRole RequiredJob => WorkerRole.Forester;

    protected override void Produce()
    {
        ProduceResource(ResourceType.Wood, woodPerCycle);
    }
}
