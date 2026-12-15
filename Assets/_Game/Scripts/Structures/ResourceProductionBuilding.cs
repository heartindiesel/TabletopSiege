using UnityEngine;

public abstract class ResourceProductionBuilding : Building
{
    [SerializeField, Min(0.1f)] private float productionInterval = 1f;
    [SerializeField] private AudioClip[] productionSounds;

    protected abstract WorkerRole RequiredJob { get; }
    protected abstract void Produce();

    private BoardPlacement board;
    private ResourceBank bank;
    private WaveManager waves;
    private ResourceWorker worker;
    private float elapsed;

    public ResourceWorker WorkingWorker => worker && worker.IsWorkingAt(this) ? worker : null;
    public int OutputMultiplier { get; private set; } = 1;
    public float ProductionInterval => Mathf.Max(0.1f, productionInterval);

    public void SetOutputMultiplier(float factor) =>
        OutputMultiplier = (int)System.Math.Min(int.MaxValue, (double)factor);

    public void SetProductionInterval(float seconds)
    {
        elapsed *= seconds / ProductionInterval;
        productionInterval = seconds;
    }

    protected void ProduceResource(ResourceType type, int amount)
    {
        int output = (int)System.Math.Min(int.MaxValue, (long)amount * OutputMultiplier);
        bank.Add(type, output, worker ? worker.WorldRoot : null);
    }

    protected override void Awake()
    {
        base.Awake();
        board = GetComponentInParent<BoardPlacement>();
        bank = board ? board.GetComponent<ResourceBank>() : null;
        waves = board ? board.GetComponentInChildren<WaveManager>() : null;
    }

    public bool CanReserve(WorkerRole job)
    {
        return isActiveAndEnabled && !IsDead && (!worker || !worker.CanFight) && job == RequiredJob;
    }

    public void Reserve(ResourceWorker candidate)
    {
        worker = candidate;
        elapsed = 0f;
    }

    public void Release(ResourceWorker candidate)
    {
        if (worker == candidate)
        {
            worker = null;
            elapsed = 0f;
        }
    }

    private void Update()
    {
        ResourceWorker currentWorker = WorkingWorker;
        if (IsDead || !currentWorker || !board || !board.IsReady || !bank ||
            (waves && !waves.AllowsEconomy))
        {
            if (worker) worker.ShowWorkProgress(false, 0f);
            return;
        }

        float interval = ProductionInterval;
        elapsed += Time.deltaTime;
        bool produced = elapsed >= interval;
        while (elapsed >= interval)
        {
            elapsed -= interval;
            Produce();
        }
        if (produced) SoundManager.PlaySfx(productionSounds, currentWorker.WorldRoot.position);
        currentWorker.ShowWorkProgress(true, elapsed / interval);
    }
}
