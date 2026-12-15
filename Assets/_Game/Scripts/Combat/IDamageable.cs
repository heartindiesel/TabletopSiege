using System;
using UnityEngine;

public abstract class IDamageable : MonoBehaviour
{
    private const int MaxUpgradeLevel = 3;

    [Header("Health")]
    [SerializeField, Min(0)]
    private float maxHealth = 10;

    [Header("Damage SFX")]
    [SerializeField] private AudioClip[] hurtSounds;
    [SerializeField] private AudioClip[] deathOrDestructionSounds;

    [Header("Death VFX")]
    [SerializeField] private ParticleSystem deathParticlesPrefab;
    [SerializeField] private Vector3 deathParticlesOffset;

    [Header("Upgrade")]
    [SerializeField] private UpgradeDefinition upgrade = new UpgradeDefinition();

    private float currentHealth;
    private bool healthInitialized;
    private bool isDead;

    public float CurrentHealth => currentHealth;
    public float MaxHealth => Mathf.Max(0f, maxHealth);
    public bool IsDead => isDead;
    public int UpgradeLevel { get; private set; } = 1;
    public UpgradeDefinition Upgrade => upgrade;
    protected virtual bool AllowsUpgrade => true;

    public bool CanShowUpgrade => AllowsUpgrade && isActiveAndEnabled && !isDead &&
        (this is not Unit unit || !unit.IsEnemy) &&
        upgrade != null && (UpgradeLevel > 1 || upgrade.IsConfiguredFor(this));

    public bool CanPurchaseUpgrade => UpgradeLevel < MaxUpgradeLevel && CanShowUpgrade &&
        (UpgradeLevel == 1 || upgrade.IsConfiguredFor(this));

    public bool TryApplyUpgrade()
    {
        if (!CanPurchaseUpgrade) return false;

        UpgradeLevel++;
        upgrade.Apply(this);
        return true;
    }

    public event Action<IDamageable> HealthChanged;
    public event Action<IDamageable> Died;

    protected virtual void Awake()
    {
        if (!healthInitialized)
        {
            InitializeHealth(MaxHealth);
        }
    }

    public void TakeDamage(int amount)
    {
        TakeDamage((float)amount);
    }

    public void TakeDamage(float amount)
    {
        if (!CanChangeHealth(amount))
        {
            return;
        }

        float effectiveDamage = CalculateDamage(amount);
        if (!(effectiveDamage > 0f))
        {
            return;
        }

        float remainingHealth = Mathf.Max(0f, currentHealth - effectiveDamage);
        if (remainingHealth == currentHealth && remainingHealth > 0f)
        {
            return;
        }

        currentHealth = remainingHealth;
        if (currentHealth > 0f)
        {
            SoundManager.PlaySfx(hurtSounds, transform.position);
            HealthChanged?.Invoke(this);
            return;
        }

        Die(fromDamage: true);
    }

    protected void Die(bool fromDamage = false)
    {
        if (isDead)
        {
            return;
        }

        currentHealth = 0f;
        isDead = true;
        try
        {
            PlayDeathEffects();
            HealthChanged?.Invoke(this);
            Died?.Invoke(this);
            if (fromDamage) OnKilledByDamage();
        }
        finally
        {
            OnDeath();
        }
    }

    protected virtual void OnKilledByDamage() { }

    private void PlayDeathEffects()
    {
        SoundManager.PlaySfx(deathOrDestructionSounds, transform.position, allowOverflow: true);
        if (!deathParticlesPrefab) return;

        BoardPlacement board = GetComponentInParent<BoardPlacement>();
        Vector3 position = transform.TransformPoint(deathParticlesOffset);
        CombatParticles.Spawn(deathParticlesPrefab, position, transform.rotation, board);
    }

    public float Heal(float amount)
    {
        if (!CanChangeHealth(amount) || currentHealth >= MaxHealth)
        {
            return 0f;
        }

        float previousHealth = currentHealth;
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        float restoredHealth = currentHealth - previousHealth;
        if (restoredHealth > 0f)
        {
            HealthChanged?.Invoke(this);
        }
        return restoredHealth;
    }

    private bool CanChangeHealth(float amount)
    {
        return isActiveAndEnabled && !isDead && amount > 0f && !float.IsInfinity(amount);
    }

    protected virtual float CalculateDamage(float amount)
    {
        return amount;
    }

    protected void InitializeHealth(float health)
    {
        currentHealth = Mathf.Clamp(health, 0f, MaxHealth);
        healthInitialized = true;
    }

    public void IncreaseMaxHealth(float amount)
    {
        maxHealth = MaxHealth + amount;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        HealthChanged?.Invoke(this);
    }

    protected abstract void OnDeath();
}
