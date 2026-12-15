using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class Unit : IDamageable
{
    private static readonly HashSet<Unit> activeUnits = new HashSet<Unit>();

    [Header("Armor")]
    [SerializeField, Range(0f, 100f)] private float armor = 1;

    [Header("Damage")]
    [SerializeField, Min(0f)] private float damage = 1;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkingSpeed = 0.08f;
    [SerializeField, Min(0f)] private float rotationSpeed = 120f;

    [Header("Idle Voice SFX")]
    [SerializeField] private AudioClip[] idleVoiceSounds;
    [SerializeField, Min(1f)] private float idleVoiceMinDelay = 12f;
    [SerializeField, Min(1f)] private float idleVoiceMaxDelay = 28f;

    private Coroutine idleVoice;

    public float Armor => Mathf.Clamp(armor, 0f, 100f);
    public float Damage => Mathf.Max(0f, damage);
    public void SetDamage(float value) => damage = value;
    public float WalkingSpeed => Mathf.Max(0f, walkingSpeed);
    public float RotationSpeed => Mathf.Max(0f, rotationSpeed);
    public UnitBody Body { get; private set; }
    public Transform WorldRoot => Body ? Body.transform : transform;
    public virtual bool IsEnemy => false;
    public bool CanFight => isActiveAndEnabled && !IsDead && (!Body || !Body.IsHeld);

    public static IReadOnlyCollection<Unit> ActiveUnits => activeUnits;

    protected override void Awake()
    {
        UnitBody parentBody = GetComponentInParent<UnitBody>();
        if (parentBody && parentBody.CurrentUnit == this)
        {
            Body = parentBody;
        }

        base.Awake();
    }

    protected virtual void OnEnable()
    {
        activeUnits.Add(this);
        if (idleVoiceSounds != null && idleVoiceSounds.Length > 0)
        {
            idleVoice = StartCoroutine(PlayIdleVoice());
        }
    }

    protected virtual void OnDisable()
    {
        activeUnits.Remove(this);
        if (idleVoice != null)
        {
            StopCoroutine(idleVoice);
            idleVoice = null;
        }
    }

    private IEnumerator PlayIdleVoice()
    {
        BoardPlacement board = GetComponentInParent<BoardPlacement>();
        while (!IsDead)
        {
            float minDelay = Mathf.Max(1f, idleVoiceMinDelay);
            yield return new WaitForSeconds(Random.Range(minDelay, Mathf.Max(minDelay, idleVoiceMaxDelay)));
            if (CanFight && (!board || board.IsReady))
            {
                SoundManager.PlaySfx(idleVoiceSounds, WorldRoot.position);
            }
        }
    }

    public void InheritHealth(Unit previousUnit)
    {
        float fraction = previousUnit.MaxHealth > 0f ? previousUnit.CurrentHealth / previousUnit.MaxHealth : 0f;
        InitializeHealth(MaxHealth * fraction);
    }

    public virtual bool CanStandAt(Vector3 position)
    {
        return true;
    }

    protected override float CalculateDamage(float amount)
    {
        if (Body && Body.IsProtectedByTower) return 0f;
        return amount * (1f - Armor / 100f);
    }

    protected override void OnDeath()
    {
        Destroy(Body && Body.CurrentUnit == this ? Body.gameObject : gameObject);
    }
}
