using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ZombieSpawner))]
public sealed class WaveManager : MonoBehaviour
{
    public const string BestWaveKey = "TabletopSiege.BestWaveReached";

    private const int MaxSpawnAttempts = 10;
    private const int MaxScheduledPerFrame = 16;

    [Serializable]
    public sealed class EnemyRule
    {
        [SerializeField] private Unit prefab;
        [SerializeField, Min(1)] private int startWave = 1;
        [SerializeField, Min(0)] private int weight = 1;
        [SerializeField] private bool guaranteedOnStartWave;
        [SerializeField, Min(0)] private int maxPerWave;

        public Unit Prefab => prefab;
        public int StartWave => Mathf.Max(1, startWave);
        public int Weight => Mathf.Max(0, weight);
        public bool GuaranteedOnStartWave => guaranteedOnStartWave;
        public int MaxPerWave => maxPerWave;
    }

    [Serializable]
    private struct EnemyGroup
    {
        public Unit prefab;
        [Min(1)] public int count;
    }

    [Serializable]
    private struct WavePlan
    {
        [Min(0f)] public float preparationSeconds;
        [Min(0f)] public float spawnInterval;
        [Min(1f)] public float healthMultiplier;
        [Min(1f)] public float damageMultiplier;
        public EnemyGroup[] groups;
    }

    public enum WavePhase
    {
        Preparing,
        Spawning,
        Fighting,
        Completed,
        BaseDestroyed,
        WaitingForStart
    }

    [Header("Wave Settings")]
    [SerializeField] private bool manualFirstWave;
    [SerializeField, Min(0f)] private float preparationSeconds = 30f;
    [SerializeField, Min(1)] private int initialEnemyCount = 6;
    [SerializeField, Min(0)] private int additionalEnemiesPerWave = 1;
    [SerializeField, Min(0), Tooltip("Zero leaves the wave size uncapped.")]
    private int maximumEnemyCount;
    [SerializeField, Min(0f)] private float spawnInterval;
    [SerializeField, Min(0f)] private float spawnWarningSeconds;
    [SerializeField, Min(1f), UnityEngine.Serialization.FormerlySerializedAs("lastEnemyTimeout")]
    private float stalledEnemyTimeout = 40f;
    [Header("Planned Waves")]
    [SerializeField] private WavePlan[] plannedWaves = Array.Empty<WavePlan>();
    [SerializeField, Min(0f)] private float endlessGrowthPerWave;
    [Header("Enemy Types")]
    [SerializeField] private EnemyRule[] enemyRules = Array.Empty<EnemyRule>();

    [Header("Wave SFX")]
    [SerializeField] private AudioClip[] waveStartedSounds;
    [SerializeField] private AudioClip[] waveClearedSounds;
    [SerializeField] private AudioClip[] baseDestroyedSounds;

    private readonly HashSet<Unit> enemies = new HashSet<Unit>();
    private readonly Dictionary<EnemyRule, int> spawnedByRule = new Dictionary<EnemyRule, int>();
    private readonly Queue<(int Point, float Time)> scheduledSpawns = new Queue<(int, float)>();
    private readonly Queue<Unit> plannedEnemies = new Queue<Unit>();
    private ZombieSpawner spawner;
    private BoardPlacement board;
    private MainBase mainBase;
    private int remainingToSpawn;
    private float currentSpawnInterval;
    private float currentHealthMultiplier;
    private float currentDamageMultiplier;
    private float spawnClock;
    private float nextSpawnTime;
    private float fightTime;
    private int failedSpawnAttempts;
    private float lastBaseHealth;
    private bool baseDamagedThisWave;
    private bool waveIncomplete;

    public WavePhase Phase { get; private set; }
    public int WaveNumber { get; private set; } = 1;
    public float SecondsRemaining { get; private set; }
    public int EnemiesRemaining => enemies.Count;
    public bool AllowsEconomy => Phase != WavePhase.WaitingForStart && Phase != WavePhase.BaseDestroyed;
    public bool CanStartFirstWave => isActiveAndEnabled && Phase == WavePhase.WaitingForStart &&
                                     mainBase && !mainBase.IsDead && (!board || board.IsReady);
    // Номер волны, чистая защита и время боя, если побеждены все запланированные враги.
    public event Action<int, bool, float?> WaveFinished;
    public event Action<WavePhase> PhaseChanged;

    private void Start()
    {
        spawner = GetComponent<ZombieSpawner>();
        board = GetComponentInParent<BoardPlacement>();
        mainBase = board ? board.GetComponentInChildren<MainBase>() : null;
        if (mainBase)
        {
            lastBaseHealth = mainBase.CurrentHealth;
            mainBase.HealthChanged += HandleBaseHealthChanged;
        }
        BeginPreparation();
    }

    private void OnDestroy()
    {
        if (mainBase) mainBase.HealthChanged -= HandleBaseHealthChanged;
    }

    private void OnDisable()
    {
        if (spawner) spawner.ClearWarnings();
    }

    private void OnEnable()
    {
        if (!spawner || spawnWarningSeconds <= 0f) return;
        foreach (var spawn in scheduledSpawns) spawner.ShowWarning(spawn.Point);
    }

    private void HandleBaseHealthChanged(IDamageable target)
    {
        if ((Phase == WavePhase.Spawning || Phase == WavePhase.Fighting) &&
            target.CurrentHealth < lastBaseHealth)
        {
            baseDamagedThisWave = true;
        }
        lastBaseHealth = target.CurrentHealth;
    }

    public void StartFirstWave()
    {
        if (!CanStartFirstWave) return;

        // Give the first spawn its normal warning after the player presses Start Wave.
        SecondsRemaining = spawnWarningSeconds;
        spawnClock = -SecondsRemaining;
        SetPhase(WavePhase.Preparing);
        ScheduleSpawns();
    }

    private void Update()
    {
        if (Phase == WavePhase.BaseDestroyed)
        {
            return;
        }
        if (!mainBase || mainBase.IsDead)
        {
            scheduledSpawns.Clear();
            spawner.ClearWarnings();
            SetPhase(WavePhase.BaseDestroyed);
            SoundManager.PlaySfx(baseDestroyedSounds);
            return;
        }
        if (board && !board.IsReady)
        {
            return;
        }

        enemies.RemoveWhere(enemy => !enemy || enemy.IsDead);
        switch (Phase)
        {
            case WavePhase.Preparing:
                spawnClock += Time.deltaTime;
                SecondsRemaining = Mathf.Max(0f, -spawnClock);
                ScheduleSpawns();
                if (spawnClock >= 0f)
                {
                    StartWave();
                    SpawnReadyEnemies();
                }
                break;
            case WavePhase.Spawning:
                spawnClock += Time.deltaTime;
                ScheduleSpawns();
                SpawnReadyEnemies();
                break;
            case WavePhase.Fighting:
                fightTime += Time.deltaTime;
                UpdateFight();
                break;
        }
    }

    private void BeginPreparation()
    {
        SecondsRemaining = Mathf.Max(0f, preparationSeconds);
        currentSpawnInterval = Mathf.Max(0f, spawnInterval);
        currentHealthMultiplier = 1f;
        currentDamageMultiplier = 1f;
        plannedEnemies.Clear();
        if (plannedWaves.Length > 0)
        {
            WavePlan plan = plannedWaves[Mathf.Min(WaveNumber, plannedWaves.Length) - 1];
            QueuePlannedEnemies(plan.groups);
            SecondsRemaining = Mathf.Max(0f, plan.preparationSeconds);
            currentSpawnInterval = Mathf.Max(0f, plan.spawnInterval);
            float endlessGrowth = Mathf.Max(0, WaveNumber - plannedWaves.Length) * endlessGrowthPerWave;
            currentHealthMultiplier = Mathf.Max(1f, plan.healthMultiplier) + endlessGrowth;
            currentDamageMultiplier = Mathf.Max(1f, plan.damageMultiplier) + endlessGrowth;
        }

        long count = (long)Mathf.Max(1, initialEnemyCount) +
                     (long)(WaveNumber - 1) * Mathf.Max(0, additionalEnemiesPerWave);
        int limit = maximumEnemyCount > 0 ? maximumEnemyCount : int.MaxValue;
        remainingToSpawn = plannedEnemies.Count > 0 ? plannedEnemies.Count : (int)Math.Min(count, limit);
        spawnedByRule.Clear();
        spawnClock = -SecondsRemaining;
        nextSpawnTime = 0f;
        fightTime = 0f;
        failedSpawnAttempts = 0;
        baseDamagedThisWave = false;
        waveIncomplete = false;
        if (manualFirstWave && WaveNumber == 1)
        {
            SecondsRemaining = 0f;
            SetPhase(WavePhase.WaitingForStart);
        }
        else
        {
            SetPhase(WavePhase.Preparing);
        }
    }

    private void QueuePlannedEnemies(EnemyGroup[] groups)
    {
        if (groups == null) return;

        int largestGroup = 0;
        foreach (EnemyGroup group in groups)
        {
            if (group.prefab && group.prefab.IsEnemy) largestGroup = Mathf.Max(largestGroup, group.count);
        }

        // Один боец из каждой группы за проход, чтобы прикрытие и дальний бой появлялись вместе.
        for (int round = 0; round < largestGroup; round++)
        {
            foreach (EnemyGroup group in groups)
            {
                if (group.count > round && group.prefab && group.prefab.IsEnemy)
                    plannedEnemies.Enqueue(group.prefab);
            }
        }
    }

    private void StartWave()
    {
        SetPhase(WavePhase.Spawning);
        SoundManager.PlaySfx(waveStartedSounds);
    }

    private void ScheduleSpawns()
    {
        float warningLead = Mathf.Max(0f, spawnWarningSeconds);
        float horizon = spawnClock + warningLead;
        for (int i = 0; i < MaxScheduledPerFrame; i++)
        {
            bool timeToSchedule = nextSpawnTime <= horizon;
            if (!timeToSchedule || scheduledSpawns.Count >= remainingToSpawn) break;

            int point = spawner.NextSpawnPoint();
            scheduledSpawns.Enqueue((point, horizon));
            if (warningLead > 0f) spawner.ShowWarning(point);
            nextSpawnTime = horizon + currentSpawnInterval;
        }
    }

    private void SpawnReadyEnemies()
    {
        while (scheduledSpawns.TryPeek(out var spawn) && spawn.Time <= spawnClock)
        {
            scheduledSpawns.Dequeue();
            spawner.HideWarning(spawn.Point);
            bool planned = plannedEnemies.TryPeek(out Unit prefab);
            EnemyRule rule = planned ? null : ChooseEnemy();
            if (rule != null) prefab = rule.Prefab;
            Unit enemy = prefab && spawn.Point >= 0 ? spawner.Spawn(prefab, spawn.Point) : null;
            if (!enemy)
            {
                failedSpawnAttempts++;
                if (failedSpawnAttempts >= MaxSpawnAttempts)
                {
                    Debug.LogWarning($"Wave {WaveNumber} is missing {remainingToSpawn} enemies after {MaxSpawnAttempts} spawn attempts.", this);
                    remainingToSpawn = 0;
                    waveIncomplete = true;
                    scheduledSpawns.Clear();
                    spawner.ClearWarnings();
                    break;
                }
                if (failedSpawnAttempts == 1)
                {
                    Debug.LogWarning("Wave cannot spawn. Check eligible enemy rules, spawn points and NavMesh.", this);
                }
                nextSpawnTime = Mathf.Max(nextSpawnTime, spawnClock + 1f);
                continue;
            }

            failedSpawnAttempts = 0;
            if (planned) plannedEnemies.Dequeue();
            else spawnedByRule[rule] = GetSpawnedCount(rule) + 1;
            if (currentHealthMultiplier > 1f) enemy.IncreaseMaxHealth(enemy.MaxHealth * (currentHealthMultiplier - 1f));
            if (currentDamageMultiplier > 1f) enemy.SetDamage(enemy.Damage * currentDamageMultiplier);
            enemies.Add(enemy);
            remainingToSpawn--;
        }
        if (remainingToSpawn == 0) SetPhase(WavePhase.Fighting);
    }

    private void UpdateFight()
    {
        if (enemies.RemoveWhere(RemoveStalledEnemy) > 0) waveIncomplete = true;
        if (enemies.Count > 0) return;

        bool fullyCleared = !waveIncomplete;
        bool cleanDefense = fullyCleared && !baseDamagedThisWave;
        if (cleanDefense)
        {
            SoundManager.PlaySfx(waveClearedSounds);
        }
        WaveFinished?.Invoke(WaveNumber, cleanDefense, fullyCleared ? fightTime : null);
        WaveNumber++;
        BeginPreparation();
    }

    private bool RemoveStalledEnemy(Unit enemy)
    {
        if (enemy is not Zombie zombie || !zombie.HasStalled(stalledEnemyTimeout)) return false;

        GameObject root = enemy.WorldRoot.gameObject;
        root.SetActive(false);
        Destroy(root);
        return true;
    }

    private int GetSpawnedCount(EnemyRule rule) =>
        spawnedByRule.TryGetValue(rule, out int count) ? count : 0;

    private bool CanSpawn(EnemyRule rule)
    {
        if (rule == null || !rule.Prefab || rule.Prefab.gameObject.scene.IsValid() ||
            !rule.Prefab.IsEnemy || rule.StartWave > WaveNumber || rule.Weight <= 0)
            return false;

        int limit = rule.GuaranteedOnStartWave && rule.StartWave == WaveNumber ? 1 : rule.MaxPerWave;
        return limit <= 0 || GetSpawnedCount(rule) < limit;
    }

    private EnemyRule ChooseEnemy()
    {
        double totalWeight = 0;
        foreach (EnemyRule rule in enemyRules)
        {
            if (!CanSpawn(rule)) continue;
            if (rule.GuaranteedOnStartWave && rule.StartWave == WaveNumber && GetSpawnedCount(rule) == 0)
                return rule;
            totalWeight += rule.Weight;
        }
        if (totalWeight <= 0)
        {
            return null;
        }

        double selection = UnityEngine.Random.value * totalWeight;
        EnemyRule lastEligible = null;
        foreach (EnemyRule rule in enemyRules)
        {
            if (!CanSpawn(rule)) continue;
            lastEligible = rule;
            selection -= rule.Weight;
            if (selection < 0)
            {
                return lastEligible;
            }
        }
        return lastEligible;
    }

    private void SetPhase(WavePhase phase)
    {
        if (Phase != phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
