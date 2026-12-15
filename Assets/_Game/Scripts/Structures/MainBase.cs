using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class MainBase : Structure
{
    [SerializeField] private Vector3 upgradeCardAnchor = new Vector3(-0.015f, 0.34f, 0.1191f);

    public Vector3 UpgradeCardAnchor => transform.TransformPoint(upgradeCardAnchor);

    private const float ApproachClearance = 0.015f;
    private const float GroundHeightTolerance = 0.012f;
    private BoxCollider hitbox;

    protected override void Awake()
    {
        base.Awake();
        hitbox = GetComponent<BoxCollider>();
    }

    public bool Touches(Vector3 position, float radius)
    {
        if (Mathf.Abs(position.y - hitbox.bounds.min.y) > GroundHeightTolerance)
        {
            return false;
        }
        Vector3 point = new Vector3(position.x, hitbox.bounds.center.y, position.z);
        float reach = radius + ApproachClearance;
        return (hitbox.ClosestPoint(point) - point).sqrMagnitude <= reach * reach;
    }

    public Vector3 ApproachPoint(int side, float clearance = ApproachClearance)
    {
        Vector3 outward = side switch
        {
            0 => Vector3.right,
            1 => Vector3.left,
            2 => Vector3.forward,
            _ => Vector3.back
        };
        Vector3 halfSize = hitbox.size * 0.5f;
        Vector3 groundCenter = hitbox.center - Vector3.up * halfSize.y;
        Vector3 wall = transform.TransformPoint(groundCenter + Vector3.Scale(halfSize, outward));
        return wall + transform.TransformDirection(outward) * clearance;
    }
}
