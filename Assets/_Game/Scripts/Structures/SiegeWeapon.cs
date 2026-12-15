using UnityEngine;

public class SiegeWeapon : Building
{
    private const float TargetCheckInterval = 0.12f;

    [Header("Attack")]
    [SerializeField, Min(0f)] private float detectionRadius = 0.25f;
    [SerializeField, Min(0f)] private float firingRadius = 0.18f;
    [SerializeField, Min(0.05f), Tooltip("Time between attacks in seconds.")]
    private float attackInterval = 1f;
    [SerializeField, Min(0f)] private float attackDamage = 1f;

    [Header("Projectile")]
    [SerializeField] private SiegeProjectile projectilePrefab;
    [SerializeField, Min(0.01f)] private float projectileSpeed = 0.5f;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform aimPivot;

    [Header("Weapon SFX")]
    [SerializeField] private AudioClip[] shotSounds;
    [SerializeField] private AudioClip[] impactSounds;
    [SerializeField] private ParticleSystem impactParticlesPrefab;

    private BoardPlacement board;
    private float timeUntilCheck;
    private float timeUntilShot;

    public float AttackInterval => attackInterval;
    public float AttackDamage => attackDamage;
    public float FiringRadius => firingRadius;
    private float EffectiveDetectionRadius => Mathf.Max(detectionRadius, firingRadius);

    public void SetAttackDamage(float value) => attackDamage = value;

    public void SetAttackInterval(float seconds)
    {
        attackInterval = seconds;
        timeUntilShot = Mathf.Min(timeUntilShot, attackInterval);
    }

    protected override void Awake()
    {
        base.Awake();
        board = GetComponentInParent<BoardPlacement>();
    }

    private void Update()
    {
        if (IsDead || (board && !board.IsReady))
        {
            return;
        }

        timeUntilShot -= Time.deltaTime;
        timeUntilCheck -= Time.deltaTime;
        if (timeUntilCheck > 0f)
        {
            return;
        }

        Vector3 up = board ? board.transform.up : Vector3.up;
        Unit target = FindTarget(up, out Vector3 direction);
        if (target && aimPivot && direction.sqrMagnitude > 0.000001f)
        {
            aimPivot.rotation = Quaternion.LookRotation(direction, up);
        }

        if (target && timeUntilShot <= 0f && direction.sqrMagnitude <= firingRadius * firingRadius)
        {
            timeUntilShot = Mathf.Max(0.05f, AttackInterval);
            Fire(target);
        }

        timeUntilCheck = timeUntilShot > 0f ? Mathf.Min(TargetCheckInterval, timeUntilShot) : TargetCheckInterval;
    }

    private Unit FindTarget(Vector3 up, out Vector3 direction)
    {
        Unit nearest = null;
        direction = Vector3.zero;
        Vector3 origin = transform.position;
        float radius = EffectiveDetectionRadius;
        float bestDistanceSquared = radius * radius;

        foreach (Unit candidate in Unit.ActiveUnits)
        {
            if (!candidate || !candidate.IsEnemy || !candidate.CanFight)
            {
                continue;
            }

            Transform targetRoot = candidate.WorldRoot;
            bool onSameBoard = board ? targetRoot.IsChildOf(board.transform) : candidate.gameObject.scene == gameObject.scene;
            if (!onSameBoard)
            {
                continue;
            }

            Vector3 offset = Vector3.ProjectOnPlane(targetRoot.position - origin, up);
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared <= bestDistanceSquared)
            {
                nearest = candidate;
                direction = offset;
                bestDistanceSquared = distanceSquared;
            }
        }

        return nearest;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        BoardPlacement parentBoard = GetComponentInParent<BoardPlacement>();
        Vector3 normal = parentBoard ? parentBoard.transform.up : Vector3.up;
        Vector3 center = transform.position + normal * 0.008f;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal);
        Color previousColor = Gizmos.color;
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(center, rotation, Vector3.one);
        DrawRadius(EffectiveDetectionRadius, Color.cyan);
        DrawRadius(FiringRadius, new Color(1f, 0.75f, 0.25f));
        Gizmos.color = previousColor;
        Gizmos.matrix = previousMatrix;
    }

    private static void DrawRadius(float radius, Color color)
    {
        if (radius <= 0f)
        {
            return;
        }

        const int segments = 64;
        Gizmos.color = color;
        Vector3 previous = Vector3.right * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (2f * Mathf.PI / segments);
            Vector3 point = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }
#endif

    protected virtual void PlayInstantShotEffect(Vector3 origin, Vector3 hitPoint) { }

    private void Fire(Unit target)
    {
        Transform origin = muzzle ? muzzle : transform;
        SoundManager.PlaySfx(shotSounds, origin.position);
        if (!projectilePrefab)
        {
            Vector3 hitPoint = CombatParticles.HitPoint(target, origin.position);
            PlayInstantShotEffect(origin.position, hitPoint);
            SoundManager.PlaySfx(impactSounds, hitPoint);
            CombatParticles.Spawn(impactParticlesPrefab, hitPoint, origin.rotation, board);
            target.TakeDamage(AttackDamage);
            return;
        }

        Transform parent = board ? board.transform : transform;
        SiegeProjectile projectile = Instantiate(projectilePrefab, origin.position, origin.rotation, parent);
        projectile.Launch(target, board, AttackDamage, projectileSpeed, impactSounds,
            impactParticlesPrefab);
    }
}
