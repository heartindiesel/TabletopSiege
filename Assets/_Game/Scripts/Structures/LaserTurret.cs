using UnityEngine;

public sealed class LaserTurret : SiegeWeapon
{
    [Header("Hover")]
    [SerializeField] private Transform hoverPivot;
    [SerializeField] private Collider hull;
    [SerializeField, Min(0f)] private float hoverAmplitude = 0.006f;
    [SerializeField, Min(0f)] private float hoverFrequency = 0.85f;

    [Header("Laser")]
    [SerializeField] private LineRenderer beam;
    [SerializeField, Min(0.01f)] private float beamDuration = 0.16f;

    private Vector3 restPosition;
    private float beamEndTime;

    public override Collider ProjectileTarget => hull ? hull : base.ProjectileTarget;
    public override bool CanBeTargetedBy(bool usesProjectile) => usesProjectile;

    protected override void Awake()
    {
        base.Awake();
        if (hoverPivot) restPosition = hoverPivot.localPosition;
    }

    private void LateUpdate()
    {
        if (hoverPivot)
        {
            float height = Mathf.Sin(Time.time * hoverFrequency * 2f * Mathf.PI) * hoverAmplitude;
            hoverPivot.localPosition = restPosition + Vector3.up * height;
        }

        if (Time.time < beamEndTime) return;

        if (beam && beam.enabled) beam.enabled = false;
    }

    protected override void PlayInstantShotEffect(Vector3 origin, Vector3 hitPoint)
    {
        if (!beam) return;

        beamEndTime = Time.time + beamDuration;
        beam.SetPosition(0, beam.transform.InverseTransformPoint(origin));
        beam.SetPosition(1, beam.transform.InverseTransformPoint(hitPoint));
        beam.enabled = true;
    }
}
