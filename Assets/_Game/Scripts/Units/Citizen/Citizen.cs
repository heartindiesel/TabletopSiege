using UnityEngine;

[RequireComponent(typeof(CitizenWander))]
public class Citizen : Unit
{
    private CitizenWander wander;

    protected virtual bool CanWander => true;
    protected override bool AllowsUpgrade => GetType() != typeof(Citizen);

    protected override void Awake()
    {
        base.Awake();
        wander = GetComponent<CitizenWander>();
        wander.Configure(WalkingSpeed, RotationSpeed, CanWander);
    }

    public override bool CanStandAt(Vector3 position)
    {
        return wander.CanStandAt(position);
    }
}
