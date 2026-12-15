using UnityEngine;

public sealed class SiegeProjectile : MonoBehaviour
{
    private IDamageable target;
    private Transform targetRoot;
    private Collider targetCollider;
    private BoardPlacement board;
    private float damage;
    private float speed;
    private float remainingLifetime;
    private AudioClip[] impactSounds;
    private ParticleSystem impactParticlesPrefab;

    private Vector3 AimPoint => targetCollider ? targetCollider.bounds.center : targetRoot.position + targetRoot.up * 0.02f;

    public void Launch(IDamageable target, BoardPlacement board, float damage, float speed, AudioClip[] impactSounds,
        ParticleSystem impactParticlesPrefab)
    {
        this.target = target;
        this.board = board;
        this.damage = damage;
        this.speed = Mathf.Max(0.01f, speed);
        this.impactSounds = impactSounds;
        this.impactParticlesPrefab = impactParticlesPrefab;
        targetRoot = target is Unit unit ? unit.WorldRoot : target.transform;
        targetCollider = target is Building building ? building.ProjectileTarget : targetRoot.GetComponent<Collider>();
        remainingLifetime = Mathf.Max(5f, 2f * Vector3.Distance(transform.position, AimPoint) / this.speed);
    }

    private void Update()
    {
        if (!target || !target.isActiveAndEnabled || target.IsDead ||
            (target is Unit unit && !unit.CanFight) ||
            (target is ResourceProductionBuilding production && production.WorkingWorker))
        {
            Destroy(gameObject);
            return;
        }

        if (board && !board.IsReady)
        {
            return;
        }

        remainingLifetime -= Time.deltaTime;
        if (remainingLifetime <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 aimPoint = AimPoint;
        Vector3 direction = aimPoint - transform.position;
        float travel = speed * Time.deltaTime;
        if (direction.sqrMagnitude <= travel * travel)
        {
            SoundManager.PlaySfx(impactSounds, aimPoint);
            CombatParticles.Spawn(impactParticlesPrefab, aimPoint, transform.rotation, board);
            Destroy(gameObject);
            target.TakeDamage(damage);
            return;
        }

        if (direction.sqrMagnitude > 0.000001f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
        transform.position = Vector3.MoveTowards(transform.position, aimPoint, travel);
    }
}
