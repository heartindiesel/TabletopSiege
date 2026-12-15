using System.Collections.Generic;
using UnityEngine;

public sealed class ExplosiveDecoy : Building
{
    [Header("Explosion")]
    [SerializeField, Min(0.01f)] private float blastRadius = 0.23f;
    [SerializeField, Min(1f)] private float blastDamage = 100f;

    protected override bool AllowsUpgrade => false;

    protected override void OnKilledByDamage()
    {
        BoardPlacement board = GetComponentInParent<BoardPlacement>();
        Vector3 center = transform.position;
        float radiusSquared = blastRadius * blastRadius;

        // Taking damage can remove an enemy from the active collection.
        foreach (Unit unit in new List<Unit>(Unit.ActiveUnits))
        {
            if (!unit || !unit.IsEnemy || unit.IsDead) continue;

            Transform root = unit.WorldRoot;
            bool sameBoard = board ? root.IsChildOf(board.transform) : root.gameObject.scene == gameObject.scene;
            if (sameBoard && (root.position - center).sqrMagnitude <= radiusSquared)
            {
                unit.TakeDamage(blastDamage);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, blastRadius);
    }
}
