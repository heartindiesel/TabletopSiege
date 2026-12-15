using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Building : Structure
{
    [SerializeField] private GameObject previewPrefab;
    public GameObject PreviewPrefab => previewPrefab;

    [Header("Placement SFX")]
    [SerializeField] private AudioClip[] placementSounds;

    private static readonly HashSet<Building> active = new HashSet<Building>();
    private BoxCollider footprint;

    public static IReadOnlyCollection<Building> Active => active;
    public BoxCollider Footprint => footprint ? footprint : GetComponent<BoxCollider>();
    public virtual Collider ProjectileTarget => Footprint;
    public virtual bool CanBeTargetedBy(bool usesProjectile) => true;

    protected override void Awake()
    {
        base.Awake();
        footprint = GetComponent<BoxCollider>();
    }

    private void OnEnable() => active.Add(this);
    private void OnDisable() => active.Remove(this);

    public void PlayPlacementSound() => SoundManager.PlaySfx(placementSounds, transform.position);

    public Vector3 ClosestGroundPoint(Vector3 position)
    {
        Bounds bounds = Footprint.bounds;
        Vector3 edge = Footprint.ClosestPoint(new Vector3(position.x, bounds.center.y, position.z));
        edge.y = transform.position.y;
        return edge;
    }

    public Vector3 ApproachPoint(int side, float clearance)
    {
        return transform.TransformPoint(LocalApproachPoint(side, clearance));
    }

    protected Vector3 LocalApproachPoint(int side, float clearance)
    {
        Vector3 halfSize = Footprint.size * 0.5f;
        Vector3 point = side switch
        {
            0 => Vector3.right * (halfSize.x + clearance),
            1 => Vector3.left * (halfSize.x + clearance),
            2 => Vector3.forward * (halfSize.z + clearance),
            _ => Vector3.back * (halfSize.z + clearance)
        };
        return point + new Vector3(Footprint.center.x, 0f, Footprint.center.z);
    }
}
