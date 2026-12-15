using UnityEngine;

[RequireComponent(typeof(Unit))]
public sealed class UnitAttack : MonoBehaviour
{
    private static readonly int AttackState = Animator.StringToHash("Base Layer.Attack");

    [SerializeField, Min(0.001f)] private float range = 0.035f;
    [SerializeField, Min(0f)] private float buildingRange = 0.065f;
    [SerializeField, Min(0.05f)] private float interval = 1f;
    [SerializeField, Min(0f)] private float windup = 0.22f;

    [Header("Ranged Attack")]
    [SerializeField] private SiegeProjectile projectilePrefab;
    [SerializeField] private Transform muzzle;
    [SerializeField, Min(0.01f)] private float projectileSpeed = 0.6f;

    [Header("Attack SFX")]
    [SerializeField] private AudioClip[] attackSounds;
    [SerializeField] private AudioClip[] attackVoiceSounds;
    [SerializeField, Range(0f, 1f)] private float attackVoiceChance = 0.25f;

    [Header("Hit Effects")]
    [SerializeField] private AudioClip[] hitSounds;
    [SerializeField] private ParticleSystem hitParticlesPrefab;

    private Unit unit;
    private BoardPlacement board;
    private Animator animator;
    private IDamageable assignedTarget;
    private IDamageable pendingTarget;
    private float timeUntilReady;
    private float timeUntilHit;

    public float Range => range;
    public bool UsesProjectile => projectilePrefab;
    public bool HasTargetInRange => isActiveAndEnabled && IsOpponent(assignedTarget) && IsInRange(assignedTarget);
    public float BuildingRange => Mathf.Max(range, buildingRange);
    public float AttackInterval => Mathf.Max(interval, windup);
    public float GetScaledInterval(float multiplier) => Mathf.Max(windup, Mathf.Max(0.05f, interval * multiplier));

    public void SetAttackInterval(float seconds)
    {
        interval = seconds;
        timeUntilReady = Mathf.Min(timeUntilReady, interval);
    }

    private void Awake()
    {
        unit = GetComponent<Unit>();
        board = GetComponentInParent<BoardPlacement>();
        animator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (!unit.CanFight || (board && !board.IsReady))
        {
            pendingTarget = null;
            return;
        }

        timeUntilReady -= Time.deltaTime;
        if (pendingTarget)
        {
            timeUntilHit -= Time.deltaTime;
            if (timeUntilHit <= 0f)
            {
                HitTarget();
            }
            return;
        }

        if (timeUntilReady > 0f)
        {
            return;
        }

        pendingTarget = unit.IsEnemy ? assignedTarget : FindTarget();
        if (!IsOpponent(pendingTarget) || !IsInRange(pendingTarget))
        {
            pendingTarget = null;
        }
        if (!pendingTarget)
        {
            timeUntilReady = 0.12f;
            return;
        }

        FaceTarget(pendingTarget);
        if (attackVoiceSounds != null && attackVoiceSounds.Length > 0 && Random.value < attackVoiceChance)
        {
            SoundManager.PlaySfx(attackVoiceSounds, unit.WorldRoot.position);
        }
        if (animator && animator.HasState(0, AttackState))
        {
            animator.Play(AttackState, 0, 0f);
        }
        timeUntilReady = AttackInterval;
        timeUntilHit = windup;
        if (windup <= 0f)
        {
            HitTarget();
        }
    }

    public void SetTarget(IDamageable target)
    {
        assignedTarget = target;
    }

    private Unit FindTarget()
    {
        Unit nearest = null;
        float bestDistance = range * range;
        Vector3 origin = unit.WorldRoot.position;
        foreach (Unit candidate in Unit.ActiveUnits)
        {
            if (!IsOpponent(candidate))
            {
                continue;
            }

            float distance = TargetDistanceSquared(candidate.WorldRoot.position, origin);
            if (distance <= bestDistance)
            {
                nearest = candidate;
                bestDistance = distance;
            }
        }
        return nearest;
    }

    private void HitTarget()
    {
        IDamageable target = pendingTarget;
        pendingTarget = null;
        SoundManager.PlaySfx(attackSounds, unit.WorldRoot.position);
        if (IsOpponent(target) && IsInRange(target) && (!unit.IsEnemy || assignedTarget == target))
        {
            if (!projectilePrefab)
            {
                PlayHitEffects(target);
                target.TakeDamage(unit.Damage);
                return;
            }

            Transform root = unit.WorldRoot;
            Vector3 origin = muzzle ? muzzle.position : root.position + root.up * 0.023f;
            Transform parent = board ? board.transform : root.parent;
            SiegeProjectile projectile = Instantiate(projectilePrefab, origin, root.rotation, parent);
            projectile.Launch(target, board, unit.Damage, projectileSpeed,
                hitSounds, hitParticlesPrefab);
        }
    }

    public void PlayHitEffects(IDamageable target)
    {
        Transform root = unit.WorldRoot;
        Vector3 position = CombatParticles.HitPoint(target, root.position + root.up * 0.02f);
        SoundManager.PlaySfx(hitSounds, position);
        CombatParticles.Spawn(hitParticlesPrefab, position, root.rotation, board);
    }

    private bool IsOpponent(IDamageable target)
    {
        if (!target || !target.isActiveAndEnabled || target.IsDead || target.gameObject.scene != gameObject.scene)
        {
            return false;
        }

        if (target is Unit other)
        {
            if (other.IsEnemy == unit.IsEnemy || !other.CanFight) return false;
            return !unit.IsEnemy || !other.Body || !other.Body.IsProtectedByTower;
        }

        if (!unit.IsEnemy || target is not Building building || !building.CanBeTargetedBy(UsesProjectile)) return false;

        ResourceProductionBuilding production = target as ResourceProductionBuilding;
        return !production || !production.WorkingWorker;
    }

    public bool IsInRange(IDamageable target)
    {
        Vector3 origin = unit.WorldRoot.position;
        float reach = target is Building ? BuildingRange : range;
        return TargetDistanceSquared(TargetPosition(target, origin), origin) <= reach * reach;
    }

    private float TargetDistanceSquared(Vector3 target, Vector3 origin)
    {
        Vector3 difference = target - origin;
        if (unit.Body && unit.Body.IsProtectedByTower) difference.y = 0f;
        return difference.sqrMagnitude;
    }

    private static Vector3 TargetPosition(IDamageable target, Vector3 origin)
    {
        return target is Building building ? building.ClosestGroundPoint(origin) : ((Unit)target).WorldRoot.position;
    }

    private void FaceTarget(IDamageable target)
    {
        Transform root = unit.WorldRoot;
        Vector3 direction = Vector3.ProjectOnPlane(TargetPosition(target, root.position) - root.position, Vector3.up);
        if (direction.sqrMagnitude > 0.000001f)
        {
            root.rotation = Quaternion.LookRotation(direction);
        }
    }
}
